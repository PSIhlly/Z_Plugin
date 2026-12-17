# Prefab Preview IR & Scenario Schema Reference

## 1. Static UI IR (`*.static.json`)

Produced by `scripts/parse_prefab.py`:

```json
{
  "prefab": "Assets/GameSample/Prefabs/Ui/standard/Module/ModStoryEventCmdChooseWindow.prefab",
  "canvas": { "width": 1920, "height": 1080 },
  "assets": {
    "sprites": {
      "Assets/GameSample/Imgs/bg/btnBg2.png": {
        "path": "Assets/GameSample/Imgs/bg/btnBg2.png",
        "width": 241,
        "height": 94,
        "border": [26.0, 26.0, 26.0, 26.0],
        "ppu": 100.0
      }
    },
    "fonts": {
      "Assets/TextMesh Pro/Resources/Fonts & Materials/Alibaba-PuHuiTi-Light SDF.asset": {
        "asset": "...",
        "ttf": "Assets/TextMesh Pro/Fonts/Alibaba-PuHuiTi-Light.ttf",
        "family": "Alibaba PuHuiTi"
      }
    }
  },
  "root": { "...recursive UI node tree..." }
}
```

Key conventions:
- `sprite.border` follows Unity's `Vector4` order: `[left, bottom, right, top]`.
- `rect` uses Unity's native `anchorMin`, `anchorMax`, `pivot`, `anchoredPosition`, `sizeDelta`, `scale`, `rotationZ`.
- Duplicate sibling GameObject names get indexed path segments: `scr`, `scr[1]`, etc.

## 2. Scenario Override File (`*.scenario.json`)

Consumed by `scripts/render_preview.py`. Nodes can be targeted by exact `path`, path suffix (e.g. `area/title`), `id`, or first matching `name`.

```json
{
  "canvas": { "width": 1920, "height": 1080 },
  "language": "cn",
  "backdrop": "radial-gradient(circle at 50% 45%, #2b303a 0%, #181b22 100%)",
  "injectNodes": [
    {
      "parent": "ModStoryEventCmdChooseWindow/area/title",
      "insertIndex": -1,
      "node": {
        "name": "RuntimeSearchBar",
        "active": true,
        "rect": {
          "anchorMin": [0.5, 0.5],
          "anchorMax": [0.5, 0.5],
          "pivot": [0.5, 0.5],
          "anchoredPosition": [-40, 0],
          "sizeDelta": [520, 50]
        },
        "image": { "color": [0.16, 0.11, 0.08, 0.95] },
        "outline": { "color": [0.68, 0.53, 0.28, 0.85], "distance": [1.5, -1.5] },
        "children": []
      }
    }
  ],
  "cloneList": [
    {
      "template": "ModStoryEventCmdChooseWindow/area/scr/Viewport/Content/itemSmall",
      "hideTemplate": true,
      "items": [
        { "text": "基础", "sta": 1 },
        { "text": "角色", "sta": 0 }
      ]
    }
  ],
  "setActive": { "RuntimeSearchBar/ClearButton": false },
  "setSta": { "someNodeWithSta": 1 },
  "setText": { "someTxtNode": "Literal text" },
  "setOriText": { "someTxtNode": "translationKey" },
  "setImage": { "someImgNode": { "color": [1, 1, 1, 0.5], "enabled": true } },
  "setRect": { "someNode": { "sizeDelta": [400, 80] } }
}
```

### Order of Application in `render_preview.py`

1. `canvas` update
2. `injectNodes` (runtime-constructed subtrees)
3. `cloneList` (hides template by default, clones subtrees with fresh IDs and remapped `sta.states`, applies per-item `text`, `oriText`, `sta`, `setActive`, `setImage`)
4. Direct overrides: `setActive`, `setSta`, `setText`, `setOriText`, `setImage`, `setRect`
5. Unity UGUI layout solve (`RectTransform` anchors/pivot -> `VerticalLayoutGroup` / `HorizontalLayoutGroup` / `GridLayoutGroup` / `Z_Ui.Base.ScrView` + `ContentSizeFitter`)
6. HTML/CSS generation (Pillow sprite tinting, CSS `border-image` 9-slice, `@font-face` `.ttf`, JS TMP AutoSize fitting) -> headless Edge/Chrome PNG screenshot

## 3. Unity UGUI Layout & Visual Mapping Notes

- **9-slice (`Image.m_Type == 1`)**: Unity `border = [L, B, R, T]` maps to CSS `border-image-slice: T R B L fill` and `border-image-width: T R B L` scaled by `(100 / spritePpu) / ppuMultiplier`.
- **Mask (`m_ShowMaskGraphic == 0`)**: Clips children with `overflow: hidden` without rendering the mask node's own Image.
- **TMP AutoSize (`m_enableAutoSizing == 1`) & Overflow (`m_overflowMode == 0`)**: Clamps text to `[m_fontSizeMin, m_fontSizeMax]` (ignoring stale serialized `m_fontSize` outside that range, matching Unity runtime TMP behavior), and allows `overflow: visible` when `m_overflowMode == 0` (`Overflow`).
- **`Z_Ui.Base.ScrView`**: Parsed from MonoBehaviour fields (`dir`, `xSpacing`, `ySpacing`, `top`, `left`, `fiilType`, `cell`) and laid out in `render_preview.py` matching `ScrView.cs` virtualized cell placement.
- **Text translation**: `languageTranslatable == 1` translates via `CommonText_TextBase.xlsx` and `ModText_TextBase.xlsx`; `setText` / `cloneList.items[].text` sets raw runtime text (`translatable = false`), while `setOriText` / `cloneList.items[].oriText` keeps translation enabled.
