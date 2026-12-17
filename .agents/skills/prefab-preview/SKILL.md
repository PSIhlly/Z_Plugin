---
name: prefab-preview
description: >-
  Generate accurate visual preview images (PNG + standalone HTML) directly from a Unity/Tuanjie UI Prefab without launching Unity Editor. Use when the user asks to preview, render, screenshot, or visualize how a Unity UI `.prefab` looks under specific runtime states or scenarios.
---

# Unity UI Prefab Preview

Generate high-fidelity preview images from a Unity/Tuanjie UI `.prefab` by following a strict three-stage pipeline: **code analysis -> static prefab extraction -> state-driven frontend layout & screenshot**.

## Core Rule: Ask When Display Scenario Is Unspecified

Before generating final preview images (Step 3), inspect the UI's runtime code (Step 1). If the UI has multiple meaningful visual states or parameters (for example: browse vs. search mode, empty vs. populated list, tab selection, `Sta` state branches, `returnType` / `editorStyle` filters, language `cn` vs. `en`, or resolution) and the user did not specify which one(s) to preview, **always ask the user to confirm the target scenario(s) before rendering**.

## Workflow

### Step 1: Read UI Code and Determine Display Rules

1. Locate the prefab's generated bindings (`Assets/GameSample/UiBase/Ui{Name}Base.cs`), partial controller (`Assets/GameSample/MyScripts/**/Ui{Name}Ctrl.cs`), and key callers (`ShowUi<Ui{Name}Ctrl>`).
2. Extract all runtime display rules that affect appearance:
   - **Visibility toggles**: `SetActive(...)` branches and empty-state hiding.
   - **State switches**: `Sta.ChangeState(index)` mappings (`0`, `1`, ...).
   - **Dynamic lists / templates**: `UiContainer`, `UiScrViewContainer`, or manual `Instantiate(template)` lists (whether the template is hidden, what data populates each row, and row ordering).
   - **Runtime-injected widgets**: programmatic controls created in `OnCreate`/`OnShow` (such as `UiRuntimeWidgetHelper.AttachSearchInput` or `AttachCloseButton`).
   - **Text & localization rules**: `Txt.oriText` (translated via `CommonText_TextBase.xlsx` / `ModText_TextBase.xlsx`) vs. `Txt.text` (raw runtime override) and `TMP` auto-size bounds.
   - **Layout / sizing logic**: `LayoutGroup`, `ContentSizeFitter`, `ScrollRect` content sizing, or manual `sizeDelta` changes.
3. If multiple scenarios exist and the user has not chosen, pause and ask the user which scenario(s), language, and data filter to render.

### Step 2: Parse Prefab Structure and Asset References

Run [parse_prefab.py](./scripts/parse_prefab.py) to convert the `.prefab` into a frontend static UI IR (`*.static.json`):

```powershell
python .agents/skills/prefab-preview/scripts/parse_prefab.py `
  "Assets/GameSample/Prefabs/Ui/standard/Module/<PrefabName>.prefab" `
  -o "<scratch_or_output_dir>/<PrefabName>.static.json"
```

What `parse_prefab.py` resolves automatically:
- Recursive `PrefabInstance` expansion (including multi-level nested prefabs via Unity's per-instance XOR `fileID` mask, `m_Modifications`, `m_AddedGameObjects`, `m_AddedComponents`, `m_RemovedComponents`, and `m_RemovedGameObjects`).
- Asset GUID lookup using `Library/SourceAssetDB` (resolving Tuanjie encrypted `.meta` GUIDs) with fallback to standard 32-hex `.meta` files.
- Sprite metadata (`width`, `height`, 9-slice `spriteBorder`, `spritePixelsToUnits`) and TextMeshPro font assets (`m_SourceFontFileGUID` -> `.ttf`).
- Component metadata (`RectTransform`, `Image`/`Img`/`RawImage`, `Txt`/`TextMeshProUGUI`, `Sta`, `VerticalLayoutGroup`, `HorizontalLayoutGroup`, `GridLayoutGroup`, `ContentSizeFitter`, `LayoutElement`, `Mask`/`RectMask2D`, `ScrollRect`/`ScrView`, `Outline`, `CanvasGroup`, `UiHolder`).

Inspect the generated `*.static.json` to verify all expected nodes, sprites, and fonts resolved cleanly before writing scenario rules.

### Step 3: Apply Scenario Rules and Render the Preview Image

1. Write a scenario JSON file (`*.scenario.json`) encoding the Step 1 display rules for the user-confirmed scenario (see [schema.md](./references/schema.md) for all supported keys: `canvas`, `language`, `backdrop`, `injectNodes`, `cloneList`, `setActive`, `setSta`, `setText`, `setOriText`, `setImage`, `setRect`).
   - Use realistic project data (e.g., actual entries from `GameCmdData_CmdData.xlsx`, `CmdLab_Lab.xlsx`, `CommonText_TextBase.xlsx`, `ModText_TextBase.xlsx`) rather than dummy placeholders whenever the UI renders static Form tables.
2. Run [render_preview.py](./scripts/render_preview.py) to solve Unity UGUI layout, generate standalone HTML/CSS (with Pillow sprite tinting, CSS `border-image` 9-slicing, embedded `.ttf` fonts, and TMP auto-size fitting), and capture the final PNG via headless Edge/Chrome:

```powershell
python .agents/skills/prefab-preview/scripts/render_preview.py `
  "<dir>/<PrefabName>.static.json" `
  --scenario "<dir>/<PrefabName>.scenario.json" `
  -o "<dir>/<PrefabName>_preview.png"
```

3. **Visually verify the output PNG**: open the generated PNG with `read_file` and check alignment, clipping, 9-slice borders, text readability, overlap with runtime-injected widgets, and state highlights. If anything is off, refine the scenario or renderer and re-render before reporting back.

## Prerequisites & Notes

- Requires Python 3 with `Pillow`, `PyYAML`, `openpyxl` (for Excel localization lookup), and Microsoft Edge or Chrome installed (override path with `--edge`).
- Put temporary `.static.json`, `.scenario.json`, `.html`, and preview `.png` files in the conversation scratch/artifact directory unless the user asks to save them inside the workspace.
- Do not modify `.prefab`, `.meta`, or `UiBase/*` files during preview generation.
