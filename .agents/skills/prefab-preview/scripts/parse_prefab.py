#!/usr/bin/env python3
"""Parse a Unity/Tuanjie UI Prefab (including nested PrefabInstances and variants)
into a clean, frontend-ready static UI JSON IR.

Usage:
    python parse_prefab.py <prefab_path> --output <out.static.json> [--project-root <dir>]
"""

from __future__ import annotations

import argparse
import copy
import json
import os
import re
import sys
from pathlib import Path
from typing import Any, Dict, List, Optional, Tuple

import yaml
from PIL import Image


BUILTIN_SCRIPT_GUIDS: Dict[str, str] = {
    "fe87c0e1cc204ed48ad3b37840f39efc": "Image",
    "8fabdbf5eb270cf4b9f106ee39dc282a": "Img",
    "1344c3c82d62a2a41a3576d8abb8e3ea": "RawImage",
    "f4688fdb7df04437aeb418b961361dc5": "TextMeshProUGUI",
    "0fa1c62a52597984e816f08676c6f4bc": "Txt",
    "5f7201a12d95ffc409449d95f23cf332": "Text",
    "4e29b1a8efbd4b44bb3f3716e73f07ff": "Button",
    "c4e0d97629666294ba69a8aa3c0312c4": "Btn",
    "a65f74d403eb03440b0c55df1c1f1ac3": "Sta",
    "cd567c6ff12180d4d8c28926a7cb57ab": "UiHolder",
    "1aa08ab6e0800fa44ae55d278d1423e3": "ScrollRect",
    "a67b0125a3689ea44869b99c6238e114": "ScrView",
    "31a19414c41e5ae4aae2af33fee712f6": "Mask",
    "3312d7739989d2b4e91e6319e9a96d76": "RectMask2D",
    "59f8146938fff824cb5fd77236b75775": "VerticalLayoutGroup",
    "30649d3a9faa99c48a7b1166b86bf2a0": "HorizontalLayoutGroup",
    "8a8695521f0d02e499659fee002a26c2": "GridLayoutGroup",
    "3245ec927659c4140ac4f8d17403cc18": "ContentSizeFitter",
    "306cc8c2b49d7114eaa3623786fc2126": "LayoutElement",
    "e19747de3f5aca642ab2be37e372fb86": "Outline",
    "cfabb0440166ab443bba8876756fdfa9": "Shadow",
    "2da0c512f12947e489f739169773d7ca": "TMP_InputField",
    "dc42784cf147c0c48a680349fa168899": "GraphicRaycaster",
    "0cd44c1031e13a943bb63640046fad76": "CanvasScaler",
}


def find_project_root(start: Path) -> Path:
    cur = start.resolve()
    if cur.is_file():
        cur = cur.parent
    for parent in [cur] + list(cur.parents):
        if (parent / "Assets").is_dir():
            return parent
    raise FileNotFoundError(f"Could not locate Unity project root (Assets/) above {start}")


def _swap_nibbles_hex(b16: bytes) -> str:
    hx = b16.hex()
    return "".join(hx[i + 1] + hx[i] for i in range(0, 32, 2))


def build_guid_index(project_root: Path) -> Dict[str, str]:
    """Map 32-char Unity GUID -> project-relative POSIX path.

    Reads Library/SourceAssetDB first (which resolves Tuanjie encrypted .meta GUIDs),
    then fills any remaining standard 32-hex GUIDs from Assets/**/*.meta.
    """
    guid_map: Dict[str, str] = {}

    source_db = project_root / "Library" / "SourceAssetDB"
    if source_db.is_file():
        data = source_db.read_bytes()
        for m in re.finditer(rb"\x00\x10\x00(.{16})((?:Assets|Packages)/[^\x00]{3,320})\x00", data, re.DOTALL):
            guid = _swap_nibbles_hex(m.group(1))
            rel_path = m.group(2).decode("utf-8", errors="ignore").replace("\\", "/")
            if rel_path.startswith("Assets/") and (project_root / rel_path).exists():
                guid_map[guid] = rel_path
            elif guid not in guid_map:
                guid_map[guid] = rel_path

    assets_dir = project_root / "Assets"
    if assets_dir.is_dir():
        for root, _, files in os.walk(assets_dir):
            for fn in files:
                if not fn.endswith(".meta"):
                    continue
                meta_path = Path(root) / fn
                try:
                    with open(meta_path, "r", encoding="utf-8", errors="ignore") as f:
                        head = f.read(256)
                except OSError:
                    continue
                m = re.search(r"guid:\s*([0-9a-f]{32})\b", head)
                if m:
                    rel = meta_path.relative_to(project_root).as_posix()[:-5]
                    guid_map.setdefault(m.group(1), rel)

    return guid_map


def parse_unity_yaml_docs(file_path: Path) -> List[Dict[str, Any]]:
    """Parse Unity multi-document YAML into a list of records with class_id, file_id, stripped, type, data."""
    text = file_path.read_text(encoding="utf-8", errors="replace")
    parts = re.split(r"(?m)^--- !u!", text)
    docs: List[Dict[str, Any]] = []
    for part in parts[1:]:
        nl = part.find("\n")
        if nl == -1:
            continue
        header = part[:nl].strip()
        body = part[nl + 1 :]
        hm = re.match(r"(\d+)\s+&(-?\d+)(\s+stripped)?", header)
        if not hm:
            continue
        class_id = int(hm.group(1))
        file_id = int(hm.group(2))
        stripped = bool(hm.group(3))

        # Guard against unquoted Unity values that confuse PyYAML (rare, e.g. empty tags)
        try:
            parsed = yaml.safe_load(body)
        except yaml.YAMLError:
            # Strip unknown tags if any and retry
            cleaned = re.sub(r"![^\s]+", "", body)
            parsed = yaml.safe_load(cleaned)

        if not isinstance(parsed, dict) or not parsed:
            continue
        root_type = next(iter(parsed.keys()))
        payload = parsed[root_type]
        if payload is None:
            payload = {}
        docs.append(
            {
                "class_id": class_id,
                "file_id": file_id,
                "stripped": stripped,
                "type": root_type,
                "data": payload,
            }
        )
    return docs


def get_script_kind(comp_data: Dict[str, Any], guid_map: Dict[str, str]) -> str:
    script = comp_data.get("m_Script")
    if isinstance(script, dict):
        guid = script.get("guid")
        if guid in BUILTIN_SCRIPT_GUIDS:
            return BUILTIN_SCRIPT_GUIDS[guid]
        if guid and guid in guid_map:
            return Path(guid_map[guid]).stem
    return "MonoBehaviour"


def _set_nested_property(obj: Dict[str, Any], prop_path: str, value: Any, obj_ref: Any) -> None:
    """Apply a Unity PrefabInstance modification propertyPath to a parsed YAML dict."""
    # Determine whether to use objectReference or scalar value
    use_ref = False
    if isinstance(obj_ref, dict):
        if obj_ref.get("fileID", 0) != 0 or obj_ref.get("guid"):
            use_ref = True
        elif value is None or value == "":
            # Explicit nulling of an object reference (e.g. m_Sprite -> {fileID: 0})
            if prop_path in ("m_Sprite", "m_TargetGraphic", "m_Material", "m_Texture", "m_fontAsset"):
                use_ref = True

    val = copy.deepcopy(obj_ref) if use_ref else _coerce_scalar(prop_path, value)

    # Support array element paths like stateGo.Array.data[0]
    tokens = re.split(r"\.", prop_path)
    cur: Any = obj
    i = 0
    while i < len(tokens):
        tok = tokens[i]
        is_last = i == len(tokens) - 1
        if tok == "Array" and i + 1 < len(tokens):
            nxt = tokens[i + 1]
            if nxt == "size":
                if isinstance(cur, list):
                    target_len = int(val)
                    while len(cur) < target_len:
                        cur.append(None)
                    del cur[target_len:]
                return
            m = re.match(r"data\[(\d+)\]", nxt)
            if m and isinstance(cur, list):
                idx = int(m.group(1))
                while len(cur) <= idx:
                    cur.append(None)
                if i + 1 == len(tokens) - 1:
                    cur[idx] = val
                    return
                if not isinstance(cur[idx], dict):
                    cur[idx] = {}
                cur = cur[idx]
                i += 2
                continue
        if is_last:
            if isinstance(cur, dict):
                cur[tok] = val
            return
        if isinstance(cur, dict):
            if tok not in cur or cur[tok] is None:
                # Look ahead for Array
                cur[tok] = [] if (i + 1 < len(tokens) and tokens[i + 1] == "Array") else {}
            cur = cur[tok]
        else:
            return
        i += 1


def _coerce_scalar(prop_path: str, value: Any) -> Any:
    if value is None:
        return "" if prop_path.endswith(("m_text", "m_Name")) else None
    if isinstance(value, (int, float, bool)):
        return value
    s = str(value)
    if prop_path.endswith(("m_text", "m_Name", "m_TagString", "uiName", "path")):
        return s
    # Try numeric conversion for Unity YAML scalar strings
    if re.fullmatch(r"-?\d+", s):
        return int(s)
    if re.fullmatch(r"-?\d+\.\d+(?:[eE][+-]?\d+)?", s):
        return float(s)
    return s


class PrefabResolver:
    def __init__(self, project_root: Path, guid_map: Dict[str, str]):
        self.project_root = project_root
        self.guid_map = guid_map
        self._doc_cache: Dict[Path, List[Dict[str, Any]]] = {}
        self._id_counter = 0

    def _next_uid(self) -> str:
        self._id_counter += 1
        return f"n{self._id_counter}"

    def _load_docs(self, prefab_path: Path) -> List[Dict[str, Any]]:
        rp = prefab_path.resolve()
        if rp not in self._doc_cache:
            self._doc_cache[rp] = parse_unity_yaml_docs(rp)
        return self._doc_cache[rp]

    def resolve_prefab(self, prefab_path: Path) -> Dict[str, Any]:
        """Return a flat dict of instantiated objects plus root transform UIDs.

        Structure:
            objects: { uid: { class_id, type, data, source_file_id, ... } }
            roots: [ transform_uid, ... ]
            file_id_map: { original_file_id_in_this_prefab: uid }
        """
        docs = self._load_docs(prefab_path)
        objects: Dict[str, Dict[str, Any]] = {}
        file_id_to_uid: Dict[int, str] = {}
        prefab_instances: Dict[int, Dict[str, Any]] = {}
        stripped_docs: List[Dict[str, Any]] = []

        # Pass 1: Collect PrefabInstances, stripped stubs, and concrete objects
        for doc in docs:
            fid = doc["file_id"]
            if doc["class_id"] == 1001:
                prefab_instances[fid] = doc["data"]
                continue
            if doc["stripped"]:
                stripped_docs.append(doc)
                continue
            uid = self._next_uid()
            file_id_to_uid[fid] = uid
            objects[uid] = {
                "uid": uid,
                "class_id": doc["class_id"],
                "type": doc["type"],
                "data": copy.deepcopy(doc["data"]),
            }

        # Pass 2: Recursively instantiate every PrefabInstance
        # Map (inst_id, source_file_id) -> uid in this resolved graph
        inst_maps: Dict[int, Dict[int, str]] = {}
        inst_roots: Dict[int, List[str]] = {}
        for inst_id, inst_data in prefab_instances.items():
            src_ref = inst_data.get("m_SourcePrefab") or {}
            src_guid = src_ref.get("guid")
            if not src_guid or src_guid not in self.guid_map:
                inst_maps[inst_id] = {}
                inst_roots[inst_id] = []
                continue
            src_path = self.project_root / self.guid_map[src_guid]
            if not src_path.is_file():
                inst_maps[inst_id] = {}
                inst_roots[inst_id] = []
                continue

            child_res = self.resolve_prefab(src_path)
            # Merge child objects into our objects dict
            objects.update(child_res["objects"])
            inst_maps[inst_id] = child_res["file_id_map"]
            inst_roots[inst_id] = child_res["roots"]

        # Pass 3: Bind stripped docs in outer prefab -> their instantiated UIDs,
        # and propagate Unity's per-PrefabInstance XOR fileID mask so outer prefabs
        # can target un-stripped nested objects (e.g. Txt/GameObject inside nested prefabs).
        inst_xor_masks: Dict[int, int] = {}
        for sdoc in stripped_docs:
            sdata = sdoc["data"]
            pi_ref = sdata.get("m_PrefabInstance") or {}
            corr_ref = sdata.get("m_CorrespondingSourceObject") or {}
            pi_id = pi_ref.get("fileID", 0)
            corr_fid = corr_ref.get("fileID", 0)
            target_uid = inst_maps.get(pi_id, {}).get(corr_fid)
            if target_uid:
                file_id_to_uid[sdoc["file_id"]] = target_uid
                if pi_id and corr_fid and pi_id not in inst_xor_masks:
                    inst_xor_masks[pi_id] = sdoc["file_id"] ^ corr_fid

        for pi_id, mask in inst_xor_masks.items():
            for src_fid, uid in inst_maps.get(pi_id, {}).items():
                derived_fid = src_fid ^ mask
                file_id_to_uid.setdefault(derived_fid, uid)

        # Helper to remap local fileID references inside outer concrete objects
        def remap_refs(val: Any) -> Any:
            if isinstance(val, dict):
                if "fileID" in val and "guid" not in val:
                    fid = val.get("fileID", 0)
                    if fid in file_id_to_uid:
                        return {"__uid__": file_id_to_uid[fid]}
                return {k: remap_refs(v) for k, v in val.items()}
            if isinstance(val, list):
                return [remap_refs(x) for x in val]
            return val

        # Remap references on concrete (non-instantiated) outer objects
        for fid, uid in list(file_id_to_uid.items()):
            # Only remap outer concrete objects (instantiated objects were already remapped inside their recursion)
            if any(uid in m.values() for m in inst_maps.values()):
                continue
            objects[uid]["data"] = remap_refs(objects[uid]["data"])

        # Pass 4: Apply PrefabInstance modifications, added/removed objects & components, and transform parenting
        for inst_id, inst_data in prefab_instances.items():
            mod = inst_data.get("m_Modification") or {}
            imap = inst_maps.get(inst_id, {})

            def lookup_target(target_ref: Any) -> Optional[str]:
                if not isinstance(target_ref, dict):
                    return None
                tfid = target_ref.get("fileID", 0)
                return imap.get(tfid)

            # 4a. Removed components
            for rem in mod.get("m_RemovedComponents") or []:
                rem_uid = lookup_target(rem)
                if rem_uid and rem_uid in objects:
                    comp_obj = objects[rem_uid]
                    go_uid = _extract_uid(comp_obj["data"].get("m_GameObject"))
                    if go_uid and go_uid in objects:
                        comps = objects[go_uid]["data"].get("m_Component") or []
                        objects[go_uid]["data"]["m_Component"] = [
                            c for c in comps if _extract_uid(c.get("component")) != rem_uid
                        ]
                    del objects[rem_uid]

            # 4b. Removed GameObjects
            for rem in mod.get("m_RemovedGameObjects") or []:
                rem_uid = lookup_target(rem)
                if rem_uid and rem_uid in objects:
                    objects[rem_uid]["data"]["__removed__"] = True

            # 4c. Added components
            for add in mod.get("m_AddedComponents") or []:
                target_go_uid = lookup_target(add.get("targetCorrespondingSourceObject"))
                added_ref = add.get("addedObject") or {}
                added_uid = file_id_to_uid.get(added_ref.get("fileID", 0))
                if target_go_uid and added_uid and target_go_uid in objects and added_uid in objects:
                    objects[added_uid]["data"]["m_GameObject"] = {"__uid__": target_go_uid}
                    comps = objects[target_go_uid]["data"].setdefault("m_Component", [])
                    if not any(_extract_uid(c.get("component")) == added_uid for c in comps):
                        comps.append({"component": {"__uid__": added_uid}})

            # 4d. Added GameObjects (child transforms added into an instantiated prefab's RectTransform)
            for add in mod.get("m_AddedGameObjects") or []:
                target_tr_uid = lookup_target(add.get("targetCorrespondingSourceObject"))
                added_ref = add.get("addedObject") or {}
                added_tr_uid = file_id_to_uid.get(added_ref.get("fileID", 0))
                insert_idx = add.get("insertIndex", -1)
                if target_tr_uid and added_tr_uid and target_tr_uid in objects and added_tr_uid in objects:
                    objects[added_tr_uid]["data"]["m_Father"] = {"__uid__": target_tr_uid}
                    children = objects[target_tr_uid]["data"].setdefault("m_Children", [])
                    children = [c for c in children if _extract_uid(c) != added_tr_uid]
                    if isinstance(insert_idx, int) and 0 <= insert_idx <= len(children):
                        children.insert(insert_idx, {"__uid__": added_tr_uid})
                    else:
                        children.append({"__uid__": added_tr_uid})
                    objects[target_tr_uid]["data"]["m_Children"] = children

            # 4e. Transform parent of the PrefabInstance root
            parent_ref = mod.get("m_TransformParent") or {}
            parent_uid = file_id_to_uid.get(parent_ref.get("fileID", 0))
            if parent_uid and parent_uid in objects:
                for root_tr_uid in inst_roots.get(inst_id, []):
                    if root_tr_uid in objects:
                        objects[root_tr_uid]["data"]["m_Father"] = {"__uid__": parent_uid}
                        p_children = objects[parent_uid]["data"].setdefault("m_Children", [])
                        if not any(_extract_uid(c) == root_tr_uid for c in p_children):
                            p_children.append({"__uid__": root_tr_uid})

            # 4f. Property modifications
            for entry in mod.get("m_Modifications") or []:
                target_uid = lookup_target(entry.get("target"))
                if not target_uid or target_uid not in objects:
                    continue
                prop_path = entry.get("propertyPath", "")
                if not prop_path:
                    continue
                obj_ref = remap_refs(entry.get("objectReference"))
                _set_nested_property(objects[target_uid]["data"], prop_path, entry.get("value"), obj_ref)

        # Determine root transforms (RectTransform=224 or Transform=4 with no valid m_Father)
        roots: List[str] = []
        for uid, obj in objects.items():
            if obj["class_id"] not in (4, 224):
                continue
            go_uid = _extract_uid(obj["data"].get("m_GameObject"))
            if go_uid and objects.get(go_uid, {}).get("data", {}).get("__removed__"):
                continue
            father_uid = _extract_uid(obj["data"].get("m_Father"))
            if not father_uid or father_uid not in objects:
                roots.append(uid)

        return {
            "objects": objects,
            "roots": roots,
            "file_id_map": file_id_to_uid,
        }


def _extract_uid(ref: Any) -> Optional[str]:
    if isinstance(ref, dict):
        return ref.get("__uid__")
    return None


def _vec2(d: Any, dx: float = 0.0, dy: float = 0.0) -> List[float]:
    if isinstance(d, dict):
        return [float(d.get("x", dx)), float(d.get("y", dy))]
    return [dx, dy]


def _vec4(d: Any, default: Tuple[float, float, float, float] = (0.0, 0.0, 0.0, 0.0)) -> List[float]:
    if isinstance(d, dict):
        return [
            float(d.get("x", default[0])),
            float(d.get("y", default[1])),
            float(d.get("z", default[2])),
            float(d.get("w", default[3])),
        ]
    return list(default)


def _color(d: Any, default: Tuple[float, float, float, float] = (1.0, 1.0, 1.0, 1.0)) -> List[float]:
    if isinstance(d, dict):
        return [
            float(d.get("r", default[0])),
            float(d.get("g", default[1])),
            float(d.get("b", default[2])),
            float(d.get("a", default[3])),
        ]
    return list(default)


def inspect_sprite_meta(project_root: Path, rel_path: str) -> Dict[str, Any]:
    full = project_root / rel_path
    info: Dict[str, Any] = {
        "path": rel_path,
        "width": 0,
        "height": 0,
        "border": [0.0, 0.0, 0.0, 0.0],  # Unity order: [left, bottom, right, top]
        "ppu": 100.0,
    }
    if full.is_file():
        try:
            with Image.open(full) as im:
                info["width"], info["height"] = im.size
        except Exception:
            pass
    meta = Path(str(full) + ".meta")
    if meta.is_file():
        mt = meta.read_text(encoding="utf-8", errors="ignore")
        mb = re.search(
            r"spriteBorder:\s*\{x:\s*([0-9.\-]+),\s*y:\s*([0-9.\-]+),\s*z:\s*([0-9.\-]+),\s*w:\s*([0-9.\-]+)\}",
            mt,
        )
        if mb:
            info["border"] = [float(mb.group(i)) for i in range(1, 5)]
        mp = re.search(r"spritePixelsToUnits:\s*([0-9.]+)", mt)
        if mp:
            info["ppu"] = float(mp.group(1))
    return info


def inspect_font_asset(project_root: Path, rel_path: str, guid_map: Dict[str, str]) -> Dict[str, Any]:
    full = project_root / rel_path
    info: Dict[str, Any] = {
        "asset": rel_path,
        "ttf": None,
        "family": Path(rel_path).stem,
    }
    if full.is_file():
        txt = full.read_text(encoding="utf-8", errors="ignore")
        mg = re.search(r"m_SourceFontFileGUID:\s*([0-9a-f]{32})", txt)
        if mg and mg.group(1) in guid_map:
            info["ttf"] = guid_map[mg.group(1)]
        mf = re.search(r"m_FamilyName:\s*(.+)", txt)
        if mf:
            info["family"] = mf.group(1).strip()
    return info


def build_static_ir(
    project_root: Path,
    prefab_path: Path,
    resolved: Dict[str, Any],
    guid_map: Dict[str, str],
) -> Dict[str, Any]:
    objects = resolved["objects"]
    sprites: Dict[str, Dict[str, Any]] = {}
    fonts: Dict[str, Dict[str, Any]] = {}

    # Map GameObject uid -> transform uid so Sta/ScrollRect refs resolve cleanly
    go_to_tr: Dict[str, str] = {}
    for uid, obj in objects.items():
        if obj["class_id"] in (4, 224):
            go_uid = _extract_uid(obj["data"].get("m_GameObject"))
            if go_uid:
                go_to_tr[go_uid] = uid

    def register_sprite(ref: Any) -> Optional[str]:
        if not isinstance(ref, dict):
            return None
        guid = ref.get("guid")
        if not guid or guid == "0000000000000000f000000000000000":
            return None
        rel = guid_map.get(guid)
        if not rel:
            return None
        if rel not in sprites:
            sprites[rel] = inspect_sprite_meta(project_root, rel)
        return rel

    def register_font(ref: Any) -> Optional[str]:
        if not isinstance(ref, dict):
            return None
        guid = ref.get("guid")
        if not guid:
            return None
        rel = guid_map.get(guid)
        if not rel:
            return None
        if rel not in fonts:
            fonts[rel] = inspect_font_asset(project_root, rel, guid_map)
        return rel

    def build_node(tr_uid: str, parent_path: str, sibling_counts: Dict[str, int]) -> Optional[Dict[str, Any]]:
        tr_obj = objects.get(tr_uid)
        if not tr_obj:
            return None
        tr_data = tr_obj["data"]
        go_uid = _extract_uid(tr_data.get("m_GameObject"))
        go_obj = objects.get(go_uid) if go_uid else None
        if not go_obj:
            return None
        go_data = go_obj["data"]
        if go_data.get("__removed__"):
            return None

        name = str(go_data.get("m_Name", "GameObject"))
        # Unique path segment for duplicate sibling names
        idx = sibling_counts.get(name, 0)
        sibling_counts[name] = idx + 1
        seg = name if idx == 0 else f"{name}[{idx}]"
        node_path = f"{parent_path}/{seg}" if parent_path else seg

        rot = tr_data.get("m_LocalEulerAnglesHint") or {}
        scale = tr_data.get("m_LocalScale") or {}

        node: Dict[str, Any] = {
            "id": tr_uid,
            "goId": go_uid,
            "name": name,
            "path": node_path,
            "active": bool(go_data.get("m_IsActive", 1)),
            "rect": {
                "anchorMin": _vec2(tr_data.get("m_AnchorMin"), 0.5, 0.5),
                "anchorMax": _vec2(tr_data.get("m_AnchorMax"), 0.5, 0.5),
                "pivot": _vec2(tr_data.get("m_Pivot"), 0.5, 0.5),
                "anchoredPosition": _vec2(tr_data.get("m_AnchoredPosition"), 0.0, 0.0),
                "sizeDelta": _vec2(tr_data.get("m_SizeDelta"), 0.0, 0.0),
                "scale": _vec2(scale, 1.0, 1.0),
                "rotationZ": float(rot.get("z", 0.0)) if isinstance(rot, dict) else 0.0,
            },
            "components": [],
        }

        # Inspect attached components
        for comp_entry in go_data.get("m_Component") or []:
            comp_uid = _extract_uid(comp_entry.get("component"))
            comp_obj = objects.get(comp_uid) if comp_uid else None
            if not comp_obj or comp_obj["class_id"] in (4, 224, 222):
                continue
            cdata = comp_obj["data"]
            enabled = bool(cdata.get("m_Enabled", 1))
            if comp_obj["class_id"] == 225:  # CanvasGroup
                node["canvasGroup"] = {"alpha": float(cdata.get("m_Alpha", 1.0))}
                node["components"].append("CanvasGroup")
                continue
            if comp_obj["class_id"] != 114:
                continue

            kind = get_script_kind(cdata, guid_map)
            node["components"].append(kind)

            if kind in ("Image", "Img"):
                node["image"] = {
                    "enabled": enabled,
                    "sprite": register_sprite(cdata.get("m_Sprite")),
                    "color": _color(cdata.get("m_Color")),
                    "type": int(cdata.get("m_Type", 0)),
                    "preserveAspect": bool(cdata.get("m_PreserveAspect", 0)),
                    "fillCenter": bool(cdata.get("m_FillCenter", 1)),
                    "ppuMultiplier": float(cdata.get("m_PixelsPerUnitMultiplier", 1.0)),
                }
            elif kind == "RawImage":
                node["image"] = {
                    "enabled": enabled,
                    "sprite": register_sprite(cdata.get("m_Texture")),
                    "color": _color(cdata.get("m_Color")),
                    "type": 0,
                    "preserveAspect": False,
                    "fillCenter": True,
                    "ppuMultiplier": 1.0,
                }
            elif kind in ("TextMeshProUGUI", "Txt"):
                font_color = _color(cdata.get("m_fontColor"), (1.0, 1.0, 1.0, 1.0))
                node["text"] = {
                    "enabled": enabled,
                    "text": str(cdata.get("m_text", "") or ""),
                    "fontSize": float(cdata.get("m_fontSize", 24.0)),
                    "fontSizeMin": float(cdata.get("m_fontSizeMin", 10.0)),
                    "fontSizeMax": float(cdata.get("m_fontSizeMax", 72.0)),
                    "autoSize": bool(cdata.get("m_enableAutoSizing", 0)),
                    "color": font_color,
                    "hAlign": int(cdata.get("m_HorizontalAlignment", 1)),
                    "vAlign": int(cdata.get("m_VerticalAlignment", 256)),
                    "wordWrap": bool(cdata.get("m_enableWordWrapping", 1)),
                    "overflow": int(cdata.get("m_overflowMode", 0)),
                    "font": register_font(cdata.get("m_fontAsset")),
                    "translatable": bool(cdata.get("languageTranslatable", 0)),
                    "margin": _vec4(cdata.get("m_margin")),
                }
            elif kind == "Sta":
                state_tr_ids: List[Optional[str]] = []
                for sref in cdata.get("stateGo") or []:
                    s_go_uid = _extract_uid(sref)
                    state_tr_ids.append(go_to_tr.get(s_go_uid) if s_go_uid else None)
                node["sta"] = {"enabled": enabled, "states": state_tr_ids}
            elif kind in ("VerticalLayoutGroup", "HorizontalLayoutGroup"):
                pad = cdata.get("m_Padding") or {}
                node["layoutGroup"] = {
                    "kind": "vertical" if kind == "VerticalLayoutGroup" else "horizontal",
                    "enabled": enabled,
                    "padding": [
                        float(pad.get("m_Left", 0)),
                        float(pad.get("m_Right", 0)),
                        float(pad.get("m_Top", 0)),
                        float(pad.get("m_Bottom", 0)),
                    ],
                    "spacing": float(cdata.get("m_Spacing", 0.0)),
                    "childAlignment": int(cdata.get("m_ChildAlignment", 0)),
                    "controlWidth": bool(cdata.get("m_ChildControlWidth", 0)),
                    "controlHeight": bool(cdata.get("m_ChildControlHeight", 0)),
                    "forceExpandWidth": bool(cdata.get("m_ChildForceExpandWidth", 0)),
                    "forceExpandHeight": bool(cdata.get("m_ChildForceExpandHeight", 0)),
                    "reverse": bool(cdata.get("m_ReverseArrangement", 0)),
                }
            elif kind == "GridLayoutGroup":
                pad = cdata.get("m_Padding") or {}
                node["layoutGroup"] = {
                    "kind": "grid",
                    "enabled": enabled,
                    "padding": [
                        float(pad.get("m_Left", 0)),
                        float(pad.get("m_Right", 0)),
                        float(pad.get("m_Top", 0)),
                        float(pad.get("m_Bottom", 0)),
                    ],
                    "cellSize": _vec2(cdata.get("m_CellSize"), 100.0, 100.0),
                    "spacing": _vec2(cdata.get("m_Spacing"), 0.0, 0.0),
                    "childAlignment": int(cdata.get("m_ChildAlignment", 0)),
                    "startCorner": int(cdata.get("m_StartCorner", 0)),
                    "startAxis": int(cdata.get("m_StartAxis", 0)),
                    "constraint": int(cdata.get("m_Constraint", 0)),
                    "constraintCount": int(cdata.get("m_ConstraintCount", 2)),
                }
            elif kind == "ContentSizeFitter":
                node["contentSizeFitter"] = {
                    "enabled": enabled,
                    "horizontalFit": int(cdata.get("m_HorizontalFit", 0)),
                    "verticalFit": int(cdata.get("m_VerticalFit", 0)),
                }
            elif kind == "LayoutElement":
                node["layoutElement"] = {
                    "enabled": enabled,
                    "ignoreLayout": bool(cdata.get("m_IgnoreLayout", 0)),
                    "minWidth": float(cdata.get("m_MinWidth", -1)),
                    "minHeight": float(cdata.get("m_MinHeight", -1)),
                    "preferredWidth": float(cdata.get("m_PreferredWidth", -1)),
                    "preferredHeight": float(cdata.get("m_PreferredHeight", -1)),
                    "flexibleWidth": float(cdata.get("m_FlexibleWidth", -1)),
                    "flexibleHeight": float(cdata.get("m_FlexibleHeight", -1)),
                }
            elif kind == "Mask":
                node["mask"] = {
                    "kind": "mask",
                    "enabled": enabled,
                    "showMaskGraphic": bool(cdata.get("m_ShowMaskGraphic", 1)),
                }
            elif kind == "RectMask2D":
                node["mask"] = {"kind": "rectMask2D", "enabled": enabled, "showMaskGraphic": True}
            elif kind in ("ScrollRect", "ScrView"):
                sr: Dict[str, Any] = {
                    "enabled": enabled,
                    "isScrView": kind == "ScrView",
                    "horizontal": bool(cdata.get("m_Horizontal", 0)),
                    "vertical": bool(cdata.get("m_Vertical", 1)),
                    "viewport": _extract_uid(cdata.get("m_Viewport")),
                    "content": _extract_uid(cdata.get("m_Content")),
                }
                if kind == "ScrView":
                    sr.update(
                        {
                            "dir": int(cdata.get("dir", 1)),
                            "xSpacing": float(cdata.get("xSpacing", 0.0)),
                            "ySpacing": float(cdata.get("ySpacing", 0.0)),
                            "top": float(cdata.get("top", 0.0)),
                            "left": float(cdata.get("left", 0.0)),
                            "fillType": int(cdata.get("fiilType", 0)),
                            "cell": _extract_uid(cdata.get("cell")),
                        }
                    )
                node["scrollRect"] = sr
            elif kind == "Outline":
                node["outline"] = {
                    "enabled": enabled,
                    "color": _color(cdata.get("m_EffectColor"), (0, 0, 0, 0.5)),
                    "distance": _vec2(cdata.get("m_EffectDistance"), 1.0, -1.0),
                }
            elif kind == "UiHolder":
                node["uiHolder"] = {
                    "uiName": str(cdata.get("uiName", "")),
                    "elements": [_extract_uid(r) for r in (cdata.get("elementTrsLst") or [])],
                }

        # Children in exact RectTransform sibling order
        children: List[Dict[str, Any]] = []
        child_counts: Dict[str, int] = {}
        for cref in tr_data.get("m_Children") or []:
            c_uid = _extract_uid(cref)
            if not c_uid:
                continue
            cnode = build_node(c_uid, node_path, child_counts)
            if cnode is not None:
                children.append(cnode)
        node["children"] = children
        return node

    roots_ir: List[Dict[str, Any]] = []
    root_counts: Dict[str, int] = {}
    for r_uid in resolved["roots"]:
        rnode = build_node(r_uid, "", root_counts)
        if rnode is not None:
            roots_ir.append(rnode)

    if not roots_ir:
        raise RuntimeError(f"No root GameObject found in {prefab_path}")

    return {
        "prefab": prefab_path.resolve().relative_to(project_root.resolve()).as_posix(),
        "canvas": {"width": 1920, "height": 1080},
        "assets": {
            "sprites": sprites,
            "fonts": fonts,
        },
        "root": roots_ir[0],
    }


def main() -> int:
    parser = argparse.ArgumentParser(description="Parse a Unity UI Prefab into a static UI JSON IR.")
    parser.add_argument("prefab", help="Path to the .prefab file")
    parser.add_argument("-o", "--output", required=True, help="Output .static.json path")
    parser.add_argument("--project-root", help="Unity project root containing Assets/ (auto-detected if omitted)")
    args = parser.parse_args()

    prefab_path = Path(args.prefab).resolve()
    if not prefab_path.is_file():
        print(f"ERROR: Prefab not found: {prefab_path}", file=sys.stderr)
        return 1

    project_root = Path(args.project_root).resolve() if args.project_root else find_project_root(prefab_path)
    guid_map = build_guid_index(project_root)
    resolver = PrefabResolver(project_root, guid_map)
    resolved = resolver.resolve_prefab(prefab_path)
    ir = build_static_ir(project_root, prefab_path, resolved, guid_map)

    out_path = Path(args.output)
    out_path.parent.mkdir(parents=True, exist_ok=True)
    out_path.write_text(json.dumps(ir, ensure_ascii=False, indent=2), encoding="utf-8")

    print(f"Parsed {ir['prefab']} -> {out_path}")
    print(f"  Sprites resolved: {len(ir['assets']['sprites'])}")
    print(f"  Fonts resolved:   {len(ir['assets']['fonts'])}")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
