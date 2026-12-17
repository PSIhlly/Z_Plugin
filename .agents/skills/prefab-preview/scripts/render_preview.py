#!/usr/bin/env python3
"""Render a Unity UI static IR (.static.json) + optional scenario rules (.scenario.json)
into a standalone HTML preview and a PNG screenshot via headless Edge/Chrome.

Usage:
    python render_preview.py <static.json> -o <out.png> [--scenario <scenario.json>] [--html <out.html>]
"""

from __future__ import annotations

import argparse
import base64
import copy
import html as html_lib
import io
import json
import math
import os
import shutil
import subprocess
import sys
import tempfile
from pathlib import Path
from typing import Any, Dict, List, Optional, Tuple

from PIL import Image

try:
    import openpyxl
except ImportError:
    openpyxl = None


def find_project_root(start: Path) -> Optional[Path]:
    cur = start.resolve()
    if cur.is_file():
        cur = cur.parent
    for parent in [cur] + list(cur.parents):
        if (parent / "Assets").is_dir():
            return parent
    cwd = Path.cwd().resolve()
    if (cwd / "Assets").is_dir():
        return cwd
    return None


def find_browser(explicit: Optional[str] = None) -> str:
    if explicit and Path(explicit).is_file():
        return explicit
    candidates = [
        r"C:\Program Files (x86)\Microsoft\Edge\Application\msedge.exe",
        r"C:\Program Files\Microsoft\Edge\Application\msedge.exe",
        r"C:\Program Files\Google\Chrome\Application\chrome.exe",
        r"C:\Program Files (x86)\Google\Chrome\Application\chrome.exe",
    ]
    for c in candidates:
        if Path(c).is_file():
            return c
    for name in ("msedge", "chrome", "chromium", "google-chrome"):
        found = shutil.which(name)
        if found:
            return found
    raise FileNotFoundError(
        "Could not find Edge or Chrome executable for headless screenshot. Pass --edge <path>."
    )


def load_localization(project_root: Optional[Path]) -> Dict[str, Tuple[str, str]]:
    """Return {key: (en, cn)} from CommonText_TextBase.xlsx and ModText_TextBase.xlsx."""
    table: Dict[str, Tuple[str, str]] = {}
    if not project_root or openpyxl is None:
        return table
    workbooks = [
        project_root / "Assets/GameSample/Forms/Excels/CommonText_TextBase.xlsx",
        project_root / "Assets/GameSample/Forms/Excels/Story/ModText_TextBase.xlsx",
    ]
    for wb_path in workbooks:
        if not wb_path.is_file():
            continue
        wb = openpyxl.load_workbook(wb_path, read_only=True)
        ws = wb.active
        for row in ws.iter_rows(min_row=5, values_only=True):
            if row and len(row) >= 4 and row[1]:
                table[str(row[1])] = (str(row[2] or ""), str(row[3] or ""))
        wb.close()
    return table


def translate_key(key: str, lang: str, table: Dict[str, Tuple[str, str]]) -> str:
    if key not in table:
        return key
    en, cn = table[key]
    if lang == "en":
        return en or cn or key
    return cn or en or key


def _index_nodes(root: Dict[str, Any]) -> Tuple[Dict[str, Dict[str, Any]], Dict[str, Dict[str, Any]], Dict[str, Dict[str, Any]]]:
    by_id: Dict[str, Dict[str, Any]] = {}
    by_path: Dict[str, Dict[str, Any]] = {}
    parent_of: Dict[str, Dict[str, Any]] = {}

    def walk(node: Dict[str, Any], parent: Optional[Dict[str, Any]]) -> None:
        by_id[node["id"]] = node
        by_path[node["path"]] = node
        if parent is not None:
            parent_of[node["id"]] = parent
        for ch in node.get("children") or []:
            walk(ch, node)

    walk(root, None)
    return by_id, by_path, parent_of


def _find_node(root: Dict[str, Any], query: str) -> Optional[Dict[str, Any]]:
    by_id, by_path, _ = _index_nodes(root)
    if query in by_id:
        return by_id[query]
    if query in by_path:
        return by_path[query]
    # Suffix path match
    suffix = "/" + query.lstrip("/")
    for path, node in by_path.items():
        if path.endswith(suffix):
            return node
    # Exact node name match (first hit)
    for node in by_id.values():
        if node.get("name") == query:
            return node
    return None


def _find_first_with_key(root: Dict[str, Any], key: str) -> Optional[Dict[str, Any]]:
    if key in root:
        return root
    for ch in root.get("children") or []:
        found = _find_first_with_key(ch, key)
        if found is not None:
            return found
    return None


def _find_in_subtree(subtree: Dict[str, Any], query: str, fallback_key: Optional[str] = None) -> Optional[Dict[str, Any]]:
    if query == "*" and fallback_key:
        return _find_first_with_key(subtree, fallback_key)
    if query == "." or query == "":
        return subtree
    return _find_node(subtree, query)


def _apply_sta(root: Dict[str, Any], sta_node: Dict[str, Any], state_index: int) -> None:
    sta = sta_node.get("sta")
    if not sta:
        return
    by_id, _, _ = _index_nodes(root)
    states = sta.get("states") or []
    for i, target_id in enumerate(states):
        if target_id and target_id in by_id:
            by_id[target_id]["active"] = (i == state_index)


def _clone_subtree(template: Dict[str, Any], suffix: str) -> Dict[str, Any]:
    cloned = copy.deepcopy(template)
    id_remap: Dict[str, str] = {}

    def collect_ids(node: Dict[str, Any]) -> None:
        old_id = node["id"]
        new_id = f"{old_id}_{suffix}"
        id_remap[old_id] = new_id
        node["id"] = new_id
        for ch in node.get("children") or []:
            collect_ids(ch)

    collect_ids(cloned)

    base_parent_path = template["path"].rsplit("/", 1)[0] if "/" in template["path"] else ""
    cloned["name"] = f"{template['name']}_{suffix}"

    def fix_refs_and_paths(node: Dict[str, Any], parent_path: str, is_root: bool) -> None:
        node["path"] = f"{parent_path}/{node['name']}" if parent_path else node["name"]
        if "sta" in node and node["sta"].get("states"):
            node["sta"]["states"] = [id_remap.get(s, s) for s in node["sta"]["states"]]
        for ch in node.get("children") or []:
            fix_refs_and_paths(ch, node["path"], False)

    fix_refs_and_paths(cloned, base_parent_path, True)
    return cloned


def _normalize_injected_node(spec: Dict[str, Any], parent_path: str, counter: List[int]) -> Dict[str, Any]:
    counter[0] += 1
    name = spec.get("name", f"Injected_{counter[0]}")
    node_path = f"{parent_path}/{name}" if parent_path else name
    r = spec.get("rect") or {}
    node: Dict[str, Any] = {
        "id": spec.get("id", f"inj_{counter[0]}"),
        "name": name,
        "path": node_path,
        "active": spec.get("active", True),
        "rect": {
            "anchorMin": r.get("anchorMin", [0.5, 0.5]),
            "anchorMax": r.get("anchorMax", [0.5, 0.5]),
            "pivot": r.get("pivot", [0.5, 0.5]),
            "anchoredPosition": r.get("anchoredPosition", [0.0, 0.0]),
            "sizeDelta": r.get("sizeDelta", [0.0, 0.0]),
            "scale": r.get("scale", [1.0, 1.0]),
            "rotationZ": float(r.get("rotationZ", 0.0)),
        },
        "components": [],
        "children": [],
    }
    if "image" in spec:
        img = spec["image"]
        node["image"] = {
            "enabled": img.get("enabled", True),
            "sprite": img.get("sprite"),
            "color": img.get("color", [1.0, 1.0, 1.0, 1.0]),
            "type": int(img.get("type", 0)),
            "preserveAspect": bool(img.get("preserveAspect", False)),
            "fillCenter": bool(img.get("fillCenter", True)),
            "ppuMultiplier": float(img.get("ppuMultiplier", 1.0)),
        }
    if "text" in spec:
        txt = spec["text"]
        node["text"] = {
            "enabled": txt.get("enabled", True),
            "text": str(txt.get("text", "")),
            "fontSize": float(txt.get("fontSize", 24.0)),
            "fontSizeMin": float(txt.get("fontSizeMin", 10.0)),
            "fontSizeMax": float(txt.get("fontSizeMax", 72.0)),
            "autoSize": bool(txt.get("autoSize", False)),
            "color": txt.get("color", [1.0, 1.0, 1.0, 1.0]),
            "hAlign": int(txt.get("hAlign", 1)),
            "vAlign": int(txt.get("vAlign", 512)),
            "wordWrap": bool(txt.get("wordWrap", True)),
            "overflow": int(txt.get("overflow", 0)),
            "font": txt.get("font"),
            "translatable": bool(txt.get("translatable", False)),
            "margin": txt.get("margin", [0.0, 0.0, 0.0, 0.0]),
        }
    if "outline" in spec:
        ol = spec["outline"]
        node["outline"] = {
            "enabled": ol.get("enabled", True),
            "color": ol.get("color", [0.0, 0.0, 0.0, 0.5]),
            "distance": ol.get("distance", [1.0, -1.0]),
        }
    if "mask" in spec:
        mk = spec["mask"]
        node["mask"] = {
            "kind": mk.get("kind", "rectMask2D"),
            "enabled": mk.get("enabled", True),
            "showMaskGraphic": bool(mk.get("showMaskGraphic", True)),
        }
    for ch in spec.get("children") or []:
        node["children"].append(_normalize_injected_node(ch, node_path, counter))
    return node


def apply_scenario(ir: Dict[str, Any], scenario: Dict[str, Any]) -> Dict[str, Any]:
    ir = copy.deepcopy(ir)
    root = ir["root"]

    if "canvas" in scenario:
        ir["canvas"].update(scenario["canvas"])

    # 1. Inject runtime nodes (e.g. AttachSearchInput, AttachCloseButton)
    inj_counter = [0]
    for inj in scenario.get("injectNodes") or []:
        parent = _find_node(root, inj["parent"])
        if parent is None:
            print(f"WARN: injectNodes parent not found: {inj['parent']}", file=sys.stderr)
            continue
        new_node = _normalize_injected_node(inj["node"], parent["path"], inj_counter)
        insert_idx = inj.get("insertIndex", -1)
        children = parent.setdefault("children", [])
        if isinstance(insert_idx, int) and 0 <= insert_idx <= len(children):
            children.insert(insert_idx, new_node)
        else:
            children.append(new_node)

    # 2. Clone template lists
    for cl in scenario.get("cloneList") or []:
        tmpl = _find_node(root, cl["template"])
        if tmpl is None:
            print(f"WARN: cloneList template not found: {cl['template']}", file=sys.stderr)
            continue
        _, _, parent_of = _index_nodes(root)
        parent = parent_of.get(tmpl["id"])
        if parent is None:
            continue
        if cl.get("hideTemplate", True):
            tmpl["active"] = False

        items = cl.get("items") or []
        siblings = parent["children"]
        insert_pos = siblings.index(tmpl) + 1
        for idx, item in enumerate(items):
            row = _clone_subtree(tmpl, f"item{idx}")
            row["active"] = item.get("active", True)

            # Text overrides
            txt_spec = item.get("text")
            if isinstance(txt_spec, str):
                tnode = _find_in_subtree(row, "*", "text")
                if tnode and "text" in tnode:
                    tnode["text"]["text"] = txt_spec
                    tnode["text"]["translatable"] = False
            elif isinstance(txt_spec, dict):
                for k, v in txt_spec.items():
                    tnode = _find_in_subtree(row, k, "text")
                    if tnode and "text" in tnode:
                        tnode["text"]["text"] = str(v)
                        tnode["text"]["translatable"] = False

            ori_spec = item.get("oriText")
            if isinstance(ori_spec, str):
                tnode = _find_in_subtree(row, "*", "text")
                if tnode and "text" in tnode:
                    tnode["text"]["text"] = ori_spec
                    tnode["text"]["translatable"] = True
            elif isinstance(ori_spec, dict):
                for k, v in ori_spec.items():
                    tnode = _find_in_subtree(row, k, "text")
                    if tnode and "text" in tnode:
                        tnode["text"]["text"] = str(v)
                        tnode["text"]["translatable"] = True

            # Sta overrides
            sta_spec = item.get("sta")
            if isinstance(sta_spec, int):
                snode = _find_in_subtree(row, "*", "sta")
                if snode:
                    _apply_sta(row, snode, sta_spec)
            elif isinstance(sta_spec, dict):
                for k, v in sta_spec.items():
                    snode = _find_in_subtree(row, k, "sta")
                    if snode:
                        _apply_sta(row, snode, int(v))

            # Per-item setActive / setImage
            for k, v in (item.get("setActive") or {}).items():
                target = _find_in_subtree(row, k)
                if target:
                    target["active"] = bool(v)
            for k, v in (item.get("setImage") or {}).items():
                target = _find_in_subtree(row, k, "image")
                if target and "image" in target:
                    target["image"].update(v)

            siblings.insert(insert_pos, row)
            insert_pos += 1

    # 3. Direct overrides
    for target_q, val in (scenario.get("setActive") or {}).items():
        node = _find_node(root, target_q)
        if node:
            node["active"] = bool(val)

    for target_q, val in (scenario.get("setSta") or {}).items():
        node = _find_node(root, target_q)
        if node:
            _apply_sta(root, node, int(val))

    for target_q, val in (scenario.get("setText") or {}).items():
        node = _find_node(root, target_q)
        if node and "text" in node:
            node["text"]["text"] = str(val)
            node["text"]["translatable"] = False

    for target_q, val in (scenario.get("setOriText") or {}).items():
        node = _find_node(root, target_q)
        if node and "text" in node:
            node["text"]["text"] = str(val)
            node["text"]["translatable"] = True

    for target_q, patch in (scenario.get("setImage") or {}).items():
        node = _find_node(root, target_q)
        if node and "image" in node and isinstance(patch, dict):
            node["image"].update(patch)

    for target_q, patch in (scenario.get("setRect") or {}).items():
        node = _find_node(root, target_q)
        if node and isinstance(patch, dict):
            node["rect"].update(patch)

    return ir


def _compute_rect_in_parent(rect: Dict[str, Any], pw: float, ph: float) -> Tuple[float, float, float, float]:
    """Compute (css_left, css_top, width, height) relative to parent (pw, ph)."""
    amin_x, amin_y = rect["anchorMin"]
    amax_x, amax_y = rect["anchorMax"]
    piv_x, piv_y = rect["pivot"]
    ap_x, ap_y = rect["anchoredPosition"]
    sd_x, sd_y = rect["sizeDelta"]

    ar_left = amin_x * pw
    ar_right = amax_x * pw
    ar_bottom = amin_y * ph
    ar_top = amax_y * ph

    w = (ar_right - ar_left) + sd_x
    h = (ar_top - ar_bottom) + sd_y

    pivot_x = ar_left + (ar_right - ar_left) * piv_x + ap_x
    pivot_y = ar_bottom + (ar_top - ar_bottom) * piv_y + ap_y

    left = pivot_x - w * piv_x
    bottom = pivot_y - h * piv_y
    top = ph - (bottom + h)
    return left, top, w, h


def _is_ignored_by_layout(node: Dict[str, Any]) -> bool:
    le = node.get("layoutElement")
    return bool(le and le.get("enabled", True) and le.get("ignoreLayout", False))


def _alignment_axes(child_alignment: int) -> Tuple[int, int]:
    # Unity TextAnchor: 0=UL,1=UC,2=UR,3=ML,4=MC,5=MR,6=LL,7=LC,8=LR
    row = child_alignment // 3  # 0=top, 1=middle, 2=bottom
    col = child_alignment % 3   # 0=left, 1=center, 2=right
    return col, row


def solve_layout(node: Dict[str, Any], pw: float, ph: float, forced_box: Optional[Tuple[float, float, float, float]] = None) -> None:
    """Recursively compute node['_box'] = (css_left, css_top, w, h) relative to parent."""
    if forced_box is not None:
        left, top, w, h = forced_box
    else:
        left, top, w, h = _compute_rect_in_parent(node["rect"], pw, ph)

    node["_box"] = (left, top, w, h)

    children = node.get("children") or []

    # Propagate Z_Ui ScrView virtualization layout config down to its Content node
    sr = node.get("scrollRect")
    if sr and sr.get("enabled", True) and sr.get("isScrView") and sr.get("content"):
        by_id, _, _ = _index_nodes(node)
        content_node = by_id.get(sr["content"])
        if content_node is not None:
            content_node["_scrView"] = sr

    lg = node.get("layoutGroup")
    csf = node.get("contentSizeFitter")
    sv = node.get("_scrView")

    if lg and lg.get("enabled", True):
        active_layout_children = [c for c in children if c.get("active", True) and not _is_ignored_by_layout(c)]
        ignored_children = [c for c in children if c.get("active", True) and _is_ignored_by_layout(c)]
        pad_l, pad_r, pad_t, pad_b = lg["padding"]
        kind = lg["kind"]

        if kind == "grid":
            cell_w, cell_h = lg["cellSize"]
            sp_x, sp_y = lg["spacing"]
            constraint = lg.get("constraint", 0)
            constraint_cnt = max(1, int(lg.get("constraintCount", 1)))
            avail_w = max(0.0, w - pad_l - pad_r)
            if constraint == 1:  # FixedColumnCount
                cols = constraint_cnt
            elif constraint == 2:  # FixedRowCount
                rows_cnt = constraint_cnt
                cols = max(1, math.ceil(len(active_layout_children) / rows_cnt)) if active_layout_children else 1
            else:  # Flexible
                cols = max(1, int(math.floor((avail_w + sp_x + 1e-4) / max(cell_w + sp_x, 1e-4))))

            n = len(active_layout_children)
            rows_cnt = math.ceil(n / cols) if n > 0 else 0
            pref_w = pad_l + pad_r + (cols * cell_w + max(0, cols - 1) * sp_x if n > 0 else 0)
            pref_h = pad_t + pad_b + (rows_cnt * cell_h + max(0, rows_cnt - 1) * sp_y if n > 0 else 0)

            if csf and csf.get("enabled", True):
                if csf.get("horizontalFit") == 2:
                    w = pref_w
                if csf.get("verticalFit") == 2:
                    h = pref_h
                node["_box"] = (left, top, w, h)

            h_align, v_align = _alignment_axes(lg.get("childAlignment", 0))
            grid_w = cols * cell_w + max(0, cols - 1) * sp_x if n > 0 else 0
            grid_h = rows_cnt * cell_h + max(0, rows_cnt - 1) * sp_y if n > 0 else 0
            start_x = pad_l
            if h_align == 1:
                start_x = pad_l + max(0.0, (w - pad_l - pad_r - grid_w) * 0.5)
            elif h_align == 2:
                start_x = w - pad_r - grid_w
            start_y = pad_t
            if v_align == 1:
                start_y = pad_t + max(0.0, (h - pad_t - pad_b - grid_h) * 0.5)
            elif v_align == 2:
                start_y = h - pad_b - grid_h

            for idx, ch in enumerate(active_layout_children):
                r_idx = idx // cols
                c_idx = idx % cols
                cx = start_x + c_idx * (cell_w + sp_x)
                cy = start_y + r_idx * (cell_h + sp_y)
                solve_layout(ch, w, h, forced_box=(cx, cy, cell_w, cell_h))

        elif kind == "vertical":
            spacing = float(lg.get("spacing", 0.0))
            h_align, v_align = _alignment_axes(lg.get("childAlignment", 0))
            ctrl_w = lg.get("controlWidth", False)
            ctrl_h = lg.get("controlHeight", False)
            expand_w = lg.get("forceExpandWidth", False)
            inner_w = max(0.0, w - pad_l - pad_r)

            ordered = list(reversed(active_layout_children)) if lg.get("reverse") else active_layout_children
            child_sizes: List[Tuple[float, float]] = []
            for ch in ordered:
                _, _, cw, ch_h = _compute_rect_in_parent(ch["rect"], w, h)
                le = ch.get("layoutElement") or {}
                if ctrl_w and expand_w:
                    cw = inner_w
                elif ctrl_w and le.get("preferredWidth", -1) >= 0:
                    cw = float(le["preferredWidth"])
                if ctrl_h and le.get("preferredHeight", -1) >= 0:
                    ch_h = float(le["preferredHeight"])
                # Resolve child's own CSF if nested layout
                if ch.get("contentSizeFitter") and ch["contentSizeFitter"].get("enabled", True):
                    solve_layout(ch, w, h, forced_box=(0.0, 0.0, cw, ch_h))
                    _, _, cw, ch_h = ch["_box"]
                child_sizes.append((cw, ch_h))

            total_h = sum(s[1] for s in child_sizes) + spacing * max(0, len(child_sizes) - 1)
            pref_w = pad_l + pad_r + (max((s[0] for s in child_sizes), default=0.0))
            pref_h = pad_t + pad_b + total_h
            if csf and csf.get("enabled", True):
                if csf.get("horizontalFit") == 2:
                    w = pref_w
                if csf.get("verticalFit") == 2:
                    h = pref_h
                node["_box"] = (left, top, w, h)

            cur_y = pad_t
            if v_align == 1:
                cur_y = pad_t + max(0.0, (h - pad_t - pad_b - total_h) * 0.5)
            elif v_align == 2:
                cur_y = h - pad_b - total_h

            for ch, (cw, ch_h) in zip(ordered, child_sizes):
                if h_align == 1:
                    cx = pad_l + (w - pad_l - pad_r - cw) * 0.5
                elif h_align == 2:
                    cx = w - pad_r - cw
                else:
                    cx = pad_l
                solve_layout(ch, w, h, forced_box=(cx, cur_y, cw, ch_h))
                cur_y += ch_h + spacing

        elif kind == "horizontal":
            spacing = float(lg.get("spacing", 0.0))
            h_align, v_align = _alignment_axes(lg.get("childAlignment", 0))
            ctrl_w = lg.get("controlWidth", False)
            ctrl_h = lg.get("controlHeight", False)
            expand_h = lg.get("forceExpandHeight", False)
            inner_h = max(0.0, h - pad_t - pad_b)

            ordered = list(reversed(active_layout_children)) if lg.get("reverse") else active_layout_children
            child_sizes = []
            for ch in ordered:
                _, _, cw, ch_h = _compute_rect_in_parent(ch["rect"], w, h)
                le = ch.get("layoutElement") or {}
                if ctrl_h and expand_h:
                    ch_h = inner_h
                elif ctrl_h and le.get("preferredHeight", -1) >= 0:
                    ch_h = float(le["preferredHeight"])
                if ctrl_w and le.get("preferredWidth", -1) >= 0:
                    cw = float(le["preferredWidth"])
                child_sizes.append((cw, ch_h))

            total_w = sum(s[0] for s in child_sizes) + spacing * max(0, len(child_sizes) - 1)
            pref_w = pad_l + pad_r + total_w
            pref_h = pad_t + pad_b + (max((s[1] for s in child_sizes), default=0.0))
            if csf and csf.get("enabled", True):
                if csf.get("horizontalFit") == 2:
                    w = pref_w
                if csf.get("verticalFit") == 2:
                    h = pref_h
                node["_box"] = (left, top, w, h)

            cur_x = pad_l
            if h_align == 1:
                cur_x = pad_l + max(0.0, (w - pad_l - pad_r - total_w) * 0.5)
            elif h_align == 2:
                cur_x = w - pad_r - total_w

            for ch, (cw, ch_h) in zip(ordered, child_sizes):
                if v_align == 1:
                    cy = pad_t + (h - pad_t - pad_b - ch_h) * 0.5
                elif v_align == 2:
                    cy = h - pad_b - ch_h
                else:
                    cy = pad_t
                solve_layout(ch, w, h, forced_box=(cur_x, cy, cw, ch_h))
                cur_x += cw + spacing

        for ch in ignored_children:
            solve_layout(ch, w, h)
    elif sv:
        # Z_Ui.Base.ScrView virtualized grid/list layout
        active_children = [c for c in children if c.get("active", True)]
        cell_node = next((c for c in children if c["id"] == sv.get("cell")), None)
        if cell_node is None and children:
            cell_node = children[0]
        if cell_node is not None:
            _, _, cell_w, cell_h = _compute_rect_in_parent(cell_node["rect"], pw, ph)
        else:
            cell_w, cell_h = 100.0, 100.0
        cell_w = max(1.0, cell_w)
        cell_h = max(1.0, cell_h)
        pad_l = float(sv.get("left", 0.0))
        pad_t = float(sv.get("top", 0.0))
        sp_x = float(sv.get("xSpacing", 0.0))
        sp_y = float(sv.get("ySpacing", 0.0))
        direction = int(sv.get("dir", 1))  # 0=Horizon, 1=Vertical
        fill_type = int(sv.get("fillType", 0))  # 0=None, 1=Average, 2=Fill

        if direction == 1:  # Vertical
            col_cnt = max(1, int((pw - pad_l) / max(cell_w + sp_x, 1e-4)))
            unit_w = (pw / col_cnt) if fill_type == 1 else cell_w
            unit_h = cell_h
            for idx, ch in enumerate(active_children):
                row_i = idx // col_cnt
                col_i = idx % col_cnt
                cx = pad_l + col_i * (unit_w + sp_x) + 0.5 * (unit_w - cell_w)
                cy = pad_t + row_i * (unit_h + sp_y)
                solve_layout(ch, w, h, forced_box=(cx, cy, cell_w, cell_h))
        else:  # Horizontal
            row_cnt = max(1, int((ph - pad_t) / max(cell_h + sp_y, 1e-4)))
            unit_h = (ph / row_cnt) if fill_type == 1 else cell_h
            unit_w = cell_w
            for idx, ch in enumerate(active_children):
                col_i = idx // row_cnt
                row_i = idx % row_cnt
                cx = pad_l + col_i * (unit_w + sp_x)
                cy = pad_t + row_i * (unit_h + sp_y) + 0.5 * (unit_h - cell_h)
                solve_layout(ch, w, h, forced_box=(cx, cy, cell_w, cell_h))
    else:
        for ch in children:
            if ch.get("active", True):
                solve_layout(ch, w, h)


class SpriteCache:
    def __init__(self, project_root: Optional[Path]):
        self.project_root = project_root
        self._cache: Dict[Tuple[str, Tuple[int, int, int, int]], str] = {}

    def get_data_uri(self, rel_path: str, color: List[float]) -> Optional[str]:
        if not self.project_root:
            return None
        full = self.project_root / rel_path
        if not full.is_file():
            return None
        c_key = tuple(max(0, min(255, int(round(c * 255)))) for c in color)
        key = (rel_path, c_key)
        if key in self._cache:
            return self._cache[key]

        if c_key == (255, 255, 255, 255) and full.suffix.lower() == ".png":
            b64 = base64.b64encode(full.read_bytes()).decode("ascii")
            uri = f"data:image/png;base64,{b64}"
            self._cache[key] = uri
            return uri

        with Image.open(full).convert("RGBA") as im:
            if c_key != (255, 255, 255, 255):
                r_m, g_m, b_m, a_m = [v / 255.0 for v in c_key]
                r, g, b, a = im.split()
                r = r.point(lambda p: int(p * r_m))
                g = g.point(lambda p: int(p * g_m))
                b = b.point(lambda p: int(p * b_m))
                a = a.point(lambda p: int(p * a_m))
                im = Image.merge("RGBA", (r, g, b, a))
            buf = io.BytesIO()
            im.save(buf, format="PNG")
            b64 = base64.b64encode(buf.getvalue()).decode("ascii")
            uri = f"data:image/png;base64,{b64}"
            self._cache[key] = uri
            return uri


def _rgba_css(color: List[float]) -> str:
    r = max(0, min(255, int(round(color[0] * 255))))
    g = max(0, min(255, int(round(color[1] * 255))))
    b = max(0, min(255, int(round(color[2] * 255))))
    a = max(0.0, min(1.0, float(color[3])))
    return f"rgba({r},{g},{b},{a:.4f})"


def _halign_css(h_align: int) -> Tuple[str, str]:
    # TMP HorizontalAlignmentOptions: 1=Left, 2=Center, 4=Right, 8=Justified, 16=Flush
    if h_align == 2:
        return "center", "center"
    if h_align == 4:
        return "flex-end", "right"
    return "flex-start", "left"


def _valign_css(v_align: int) -> str:
    # TMP VerticalAlignmentOptions: 256=Top, 512=Middle, 1024=Bottom, 2048=Baseline, 4096=Geometry
    if v_align == 256:
        return "flex-start"
    if v_align == 1024:
        return "flex-end"
    return "center"


def render_html(
    ir: Dict[str, Any],
    project_root: Optional[Path],
    lang: str,
    loc_table: Dict[str, Tuple[str, str]],
    backdrop: str,
) -> str:
    canvas_w = int(ir["canvas"].get("width", 1920))
    canvas_h = int(ir["canvas"].get("height", 1080))
    sprites_meta = ir["assets"].get("sprites") or {}
    fonts_meta = ir["assets"].get("fonts") or {}
    sprite_cache = SpriteCache(project_root)

    # Build @font-face rules
    font_faces: List[str] = []
    font_family_by_asset: Dict[str, str] = {}
    default_font_family = "sans-serif"
    for idx, (asset_path, finfo) in enumerate(fonts_meta.items()):
        fam = f"UnityFont_{idx}"
        font_family_by_asset[asset_path] = fam
        if idx == 0:
            default_font_family = f"'{fam}', 'Microsoft YaHei', sans-serif"
        ttf_rel = finfo.get("ttf")
        if ttf_rel and project_root and (project_root / ttf_rel).is_file():
            ttf_url = (project_root / ttf_rel).resolve().as_uri()
            font_faces.append(
                f"@font-face {{ font-family: '{fam}'; src: url('{ttf_url}'); font-weight: normal; font-style: normal; }}"
            )

    def emit_node(node: Dict[str, Any]) -> str:
        if not node.get("active", True) or "_box" not in node:
            return ""
        left, top, w, h = node["_box"]
        styles = [
            "position:absolute",
            f"left:{left:.2f}px",
            f"top:{top:.2f}px",
            f"width:{max(0.0, w):.2f}px",
            f"height:{max(0.0, h):.2f}px",
            "box-sizing:border-box",
        ]

        scale = node["rect"].get("scale", [1.0, 1.0])
        rot_z = float(node["rect"].get("rotationZ", 0.0))
        transforms: List[str] = []
        if abs(rot_z) > 1e-3:
            transforms.append(f"rotate({-rot_z:.2f}deg)")
        if abs(scale[0] - 1.0) > 1e-3 or abs(scale[1] - 1.0) > 1e-3:
            transforms.append(f"scale({scale[0]:.4f},{scale[1]:.4f})")
        if transforms:
            piv = node["rect"].get("pivot", [0.5, 0.5])
            styles.append(f"transform-origin:{piv[0]*100:.2f}% {(1.0-piv[1])*100:.2f}%")
            styles.append("transform:" + " ".join(transforms))

        cg = node.get("canvasGroup")
        if cg and cg.get("alpha", 1.0) < 0.999:
            styles.append(f"opacity:{cg['alpha']:.4f}")

        mask = node.get("mask")
        hide_mask_graphic = False
        if mask and mask.get("enabled", True):
            styles.append("overflow:hidden")
            if mask.get("kind") == "mask" and not mask.get("showMaskGraphic", True):
                hide_mask_graphic = True

        # Image rendering
        img = node.get("image")
        if img and img.get("enabled", True) and not hide_mask_graphic:
            col = img.get("color", [1.0, 1.0, 1.0, 1.0])
            sp_rel = img.get("sprite")
            if sp_rel and col[3] > 0.001:
                uri = sprite_cache.get_data_uri(sp_rel, col)
                if uri:
                    smeta = sprites_meta.get(sp_rel) or {}
                    border = smeta.get("border", [0.0, 0.0, 0.0, 0.0])  # [L, B, R, T]
                    ppu = float(smeta.get("ppu", 100.0)) or 100.0
                    ppu_mul = float(img.get("ppuMultiplier", 1.0)) or 1.0
                    is_sliced = int(img.get("type", 0)) == 1 and any(b > 0 for b in border)
                    if is_sliced:
                        b_l, b_b, b_r, b_t = border
                        scale_b = (100.0 / ppu) / max(ppu_mul, 1e-4)
                        w_t = b_t * scale_b
                        w_r = b_r * scale_b
                        w_b = b_b * scale_b
                        w_l = b_l * scale_b
                        styles.append("border-style:solid")
                        styles.append("border-color:transparent")
                        styles.append("border-width:0")
                        styles.append(f"border-image-source:url('{uri}')")
                        fill_kw = " fill" if img.get("fillCenter", True) else ""
                        styles.append(
                            f"border-image-slice:{b_t:.2f} {b_r:.2f} {b_b:.2f} {b_l:.2f}{fill_kw}"
                        )
                        styles.append(
                            f"border-image-width:{w_t:.2f}px {w_r:.2f}px {w_b:.2f}px {w_l:.2f}px"
                        )
                        styles.append("border-image-repeat:stretch")
                    else:
                        bg_size = "contain" if img.get("preserveAspect") else "100% 100%"
                        styles.append(f"background-image:url('{uri}')")
                        styles.append(f"background-size:{bg_size}")
                        styles.append("background-position:center")
                        styles.append("background-repeat:no-repeat")
            elif col[3] > 0.001:
                styles.append(f"background-color:{_rgba_css(col)}")

        # Outline rendering
        ol = node.get("outline")
        if ol and ol.get("enabled", True):
            dist = ol.get("distance", [1.0, -1.0])
            thick = max(abs(dist[0]), abs(dist[1]), 1.0)
            styles.append(f"box-shadow:0 0 0 {thick:.2f}px {_rgba_css(ol['color'])}")

        # Text rendering
        inner_html_parts: List[str] = []
        txt = node.get("text")
        extra_attrs = ""
        if txt and txt.get("enabled", True):
            raw_text = txt.get("text", "")
            display_text = translate_key(raw_text, lang, loc_table) if txt.get("translatable") else raw_text
            jc, ta = _halign_css(int(txt.get("hAlign", 1)))
            ai = _valign_css(int(txt.get("vAlign", 512)))
            fam_key = txt.get("font")
            fam_css = (
                f"'{font_family_by_asset[fam_key]}', 'Microsoft YaHei', sans-serif"
                if fam_key in font_family_by_asset
                else default_font_family
            )
            fs = float(txt.get("fontSize", 24.0))
            auto = bool(txt.get("autoSize", False))
            fs_min = float(txt.get("fontSizeMin", 10.0))
            fs_max = float(txt.get("fontSizeMax", 72.0))
            if auto:
                fs = fs_max
            m_l, m_t, m_r, m_b = txt.get("margin", [0.0, 0.0, 0.0, 0.0])
            wrap_css = "white-space:pre-wrap;word-break:break-word;" if txt.get("wordWrap", True) else "white-space:pre;"
            overflow_css = "overflow:visible;" if int(txt.get("overflow", 0)) == 0 else "overflow:hidden;"
            text_div_style = (
                f"position:absolute;inset:0;display:flex;justify-content:{jc};align-items:{ai};"
                f"text-align:{ta};color:{_rgba_css(txt['color'])};font-family:{fam_css};"
                f"font-size:{fs:.2f}px;line-height:1.15;padding:{m_t:.1f}px {m_r:.1f}px {m_b:.1f}px {m_l:.1f}px;"
                f"{overflow_css}pointer-events:none;"
            )
            auto_attr = f' data-auto="1" data-fmin="{fs_min:.2f}" data-fmax="{fs_max:.2f}"' if auto else ""
            escaped = html_lib.escape(display_text)
            inner_html_parts.append(
                f'<div class="u-txt" style="{text_div_style}"{auto_attr}><span style="{wrap_css}max-width:100%;">{escaped}</span></div>'
            )

        for ch in node.get("children") or []:
            inner_html_parts.append(emit_node(ch))

        data_name = html_lib.escape(node.get("name", ""), quote=True)
        return f'<div class="u-node" data-name="{data_name}" style="{";".join(styles)}"{extra_attrs}>{"".join(inner_html_parts)}</div>'

    body_nodes = emit_node(ir["root"])
    font_css = "\n".join(font_faces)

    return f"""<!DOCTYPE html>
<html lang="zh-CN">
<head>
<meta charset="utf-8" />
<title>{html_lib.escape(ir.get('prefab', 'Prefab Preview'))}</title>
<style>
{font_css}
html, body {{
  margin: 0;
  padding: 0;
  width: {canvas_w}px;
  height: {canvas_h}px;
  overflow: hidden;
  background: {backdrop};
}}
#canvas {{
  position: relative;
  width: {canvas_w}px;
  height: {canvas_h}px;
  overflow: hidden;
}}
</style>
</head>
<body>
<div id="canvas">{body_nodes}</div>
<script>
function fitAutoTexts() {{
  const els = document.querySelectorAll('.u-txt[data-auto="1"]');
  for (const el of els) {{
    const span = el.firstElementChild;
    if (!span || !span.textContent.trim()) continue;
    const minS = parseFloat(el.dataset.fmin) || 10;
    const maxS = parseFloat(el.dataset.fmax) || 36;
    const cs = getComputedStyle(el);
    const maxW = el.clientWidth - parseFloat(cs.paddingLeft) - parseFloat(cs.paddingRight);
    const maxH = el.clientHeight - parseFloat(cs.paddingTop) - parseFloat(cs.paddingBottom);
    if (maxW <= 1 || maxH <= 1) continue;
    let lo = minS, hi = maxS, best = minS;
    for (let iter = 0; iter < 12; iter++) {{
      const mid = (lo + hi) * 0.5;
      el.style.fontSize = mid.toFixed(2) + 'px';
      const rect = span.getBoundingClientRect();
      if (rect.width <= maxW + 0.5 && rect.height <= maxH + 0.5) {{
        best = mid;
        lo = mid;
      }} else {{
        hi = mid;
      }}
    }}
    el.style.fontSize = best.toFixed(2) + 'px';
  }}
}}
if (document.fonts && document.fonts.ready) {{
  document.fonts.ready.then(fitAutoTexts);
}} else {{
  window.addEventListener('load', fitAutoTexts);
}}
fitAutoTexts();
</script>
</body>
</html>
"""


def capture_png(html_path: Path, png_path: Path, width: int, height: int, browser_exe: str) -> None:
    png_path.parent.mkdir(parents=True, exist_ok=True)
    with tempfile.TemporaryDirectory(prefix="prefab_preview_profile_") as tmp_profile:
        cmd = [
            browser_exe,
            "--headless=new",
            "--disable-gpu",
            "--no-sandbox",
            "--hide-scrollbars",
            "--allow-file-access-from-files",
            "--force-device-scale-factor=1",
            "--virtual-time-budget=2500",
            f"--user-data-dir={tmp_profile}",
            f"--window-size={width},{height}",
            f"--screenshot={png_path.resolve()}",
            html_path.resolve().as_uri(),
        ]
        res = subprocess.run(cmd, capture_output=True, text=True, timeout=60)
        if res.returncode != 0 or not png_path.is_file():
            raise RuntimeError(
                f"Headless browser screenshot failed (code={res.returncode}):\nSTDOUT: {res.stdout}\nSTDERR: {res.stderr}"
            )


def main() -> int:
    parser = argparse.ArgumentParser(description="Render Unity Prefab static JSON + scenario rules into HTML and PNG.")
    parser.add_argument("static_json", help="Path to .static.json generated by parse_prefab.py")
    parser.add_argument("-s", "--scenario", help="Optional .scenario.json with runtime state/list/visibility rules")
    parser.add_argument("-o", "--output", required=True, help="Output PNG path")
    parser.add_argument("--html", help="Optional output HTML path (default: sibling .html next to PNG)")
    parser.add_argument("--lang", default=None, help="Language override: cn or en (default from scenario or cn)")
    parser.add_argument("--backdrop", default=None, help="CSS background color/gradient behind UI canvas")
    parser.add_argument("--project-root", help="Unity project root containing Assets/")
    parser.add_argument("--edge", help="Explicit path to msedge.exe or chrome.exe")
    args = parser.parse_args()

    static_path = Path(args.static_json).resolve()
    ir = json.loads(static_path.read_text(encoding="utf-8"))

    scenario: Dict[str, Any] = {}
    if args.scenario:
        scenario = json.loads(Path(args.scenario).read_text(encoding="utf-8"))

    project_root = Path(args.project_root).resolve() if args.project_root else find_project_root(Path.cwd())
    lang = args.lang or scenario.get("language", "cn")
    backdrop = args.backdrop or scenario.get(
        "backdrop",
        "radial-gradient(circle at 50% 45%, #2b303a 0%, #181b22 100%)",
    )

    ir = apply_scenario(ir, scenario)
    canvas_w = float(ir["canvas"].get("width", 1920))
    canvas_h = float(ir["canvas"].get("height", 1080))
    solve_layout(ir["root"], canvas_w, canvas_h)

    loc_table = load_localization(project_root)
    html_content = render_html(ir, project_root, lang, loc_table, backdrop)

    out_png = Path(args.output).resolve()
    out_html = Path(args.html).resolve() if args.html else out_png.with_suffix(".html")
    out_html.parent.mkdir(parents=True, exist_ok=True)
    out_html.write_text(html_content, encoding="utf-8")

    browser_exe = find_browser(args.edge)
    capture_png(out_html, out_png, int(canvas_w), int(canvas_h), browser_exe)

    with Image.open(out_png) as im:
        w, h = im.size
    print(f"Rendered preview -> {out_png} ({w}x{h})")
    print(f"Frontend HTML    -> {out_html}")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
