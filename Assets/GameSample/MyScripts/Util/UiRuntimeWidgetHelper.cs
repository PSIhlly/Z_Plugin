using System;
using TMPro;
using Ui.Notify;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Z_Text;
using Z_Ui;
using Z_Ui.Base;

namespace Ui
{
    public static class UiRuntimeWidgetHelper
    {
        public static bool IsTypingInInputField()
        {
            var current = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
            if (current == null)
                return false;

            var tmpInput = current.GetComponent<TMP_InputField>();
            if (tmpInput != null && tmpInput.isFocused)
                return true;

            var legacyInput = current.GetComponent<InputField>();
            return legacyInput != null && legacyInput.isFocused;
        }

        public static bool HasBlockingNotifyModal()
        {
            var notify = UiManager.instance != null ? UiManager.instance.GetUi<UiNotifyCtrl>() : null;
            if (notify == null || !notify.active || notify.model == null)
                return false;

            return notify.model.popupInfos.Count > 0
                || notify.model.inputAreaInfos.Count > 0
                || notify.model.chooseInfos.Count > 0
                || notify.model.multipleChooseInfos.Count > 0;
        }

        public static TMP_FontAsset FindTemplateFont(Transform root)
        {
            if (root != null)
            {
                var existing = root.GetComponentInChildren<TMP_Text>(true);
                if (existing != null && existing.font != null)
                    return existing.font;
            }
            return TMP_Settings.defaultFontAsset;
        }

        public static Button AttachCloseButton(RectTransform container, Action onClose, Vector2? offsetFromTopRight = null, float size = 54f)
        {
            if (container == null || onClose == null)
                return null;

            var existing = container.Find("RuntimeCloseButton");
            if (existing != null)
                return existing.GetComponent<Button>();

            var go = new GameObject("RuntimeCloseButton", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
            var rt = go.GetComponent<RectTransform>();
            rt.SetParent(container, false);
            rt.anchorMin = new Vector2(1f, 1f);
            rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(1f, 1f);
            rt.sizeDelta = new Vector2(size, size);
            rt.anchoredPosition = offsetFromTopRight ?? new Vector2(-14f, -14f);
            rt.SetAsLastSibling();

            var bg = go.GetComponent<Image>();
            bg.color = new Color(0.27f, 0.17f, 0.11f, 0.94f);
            bg.raycastPadding = new Vector4(-8f, -8f, -8f, -8f);

            var outline = go.AddComponent<Outline>();
            outline.effectColor = new Color(0.76f, 0.59f, 0.30f, 0.9f);
            outline.effectDistance = new Vector2(2f, -2f);

            var labelGo = new GameObject("Label", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
            var labelRt = labelGo.GetComponent<RectTransform>();
            labelRt.SetParent(rt, false);
            labelRt.anchorMin = Vector2.zero;
            labelRt.anchorMax = Vector2.one;
            labelRt.offsetMin = Vector2.zero;
            labelRt.offsetMax = Vector2.zero;

            var tmp = labelGo.GetComponent<TextMeshProUGUI>();
            tmp.font = FindTemplateFont(container);
            tmp.text = "×";
            tmp.fontSize = 36f;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.color = new Color(0.95f, 0.84f, 0.60f, 1f);
            tmp.raycastTarget = false;

            var btn = go.GetComponent<Button>();
            var colors = btn.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(1.15f, 1.08f, 0.95f, 1f);
            colors.pressedColor = new Color(0.82f, 0.72f, 0.60f, 1f);
            btn.colors = colors;
            btn.targetGraphic = bg;
            btn.onClick.AddListener(() => onClose());
            return btn;
        }

        public static TMP_InputField AttachSearchInput(
            RectTransform container,
            string placeholderKey,
            Action<string> onChanged,
            Vector2 anchorMin,
            Vector2 anchorMax,
            Vector2 pivot,
            Vector2 anchoredPos,
            Vector2 sizeDelta)
        {
            if (container == null)
                return null;

            var existing = container.Find("RuntimeSearchBar");
            if (existing != null)
                return existing.GetComponent<TMP_InputField>();

            var font = FindTemplateFont(container);

            var rootGo = new GameObject("RuntimeSearchBar", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(TMP_InputField));
            var rootRt = rootGo.GetComponent<RectTransform>();
            rootRt.SetParent(container, false);
            rootRt.anchorMin = anchorMin;
            rootRt.anchorMax = anchorMax;
            rootRt.pivot = pivot;
            rootRt.anchoredPosition = anchoredPos;
            rootRt.sizeDelta = sizeDelta;
            rootRt.SetAsLastSibling();

            var bg = rootGo.GetComponent<Image>();
            bg.color = new Color(0.16f, 0.11f, 0.08f, 0.95f);

            var outline = rootGo.AddComponent<Outline>();
            outline.effectColor = new Color(0.68f, 0.53f, 0.28f, 0.85f);
            outline.effectDistance = new Vector2(1.5f, -1.5f);

            var viewportGo = new GameObject("TextArea", typeof(RectTransform), typeof(RectMask2D));
            var viewportRt = viewportGo.GetComponent<RectTransform>();
            viewportRt.SetParent(rootRt, false);
            viewportRt.anchorMin = Vector2.zero;
            viewportRt.anchorMax = Vector2.one;
            viewportRt.offsetMin = new Vector2(14f, 4f);
            viewportRt.offsetMax = new Vector2(-46f, -4f);

            var placeholderGo = new GameObject("Placeholder", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
            var placeholderRt = placeholderGo.GetComponent<RectTransform>();
            placeholderRt.SetParent(viewportRt, false);
            placeholderRt.anchorMin = Vector2.zero;
            placeholderRt.anchorMax = Vector2.one;
            placeholderRt.offsetMin = Vector2.zero;
            placeholderRt.offsetMax = Vector2.zero;

            var placeholder = placeholderGo.GetComponent<TextMeshProUGUI>();
            placeholder.font = font;
            placeholder.text = TextManager.instance.GetTxt(placeholderKey);
            placeholder.fontSize = 24f;
            placeholder.alignment = TextAlignmentOptions.MidlineLeft;
            placeholder.color = new Color(0.72f, 0.64f, 0.52f, 0.72f);
            placeholder.raycastTarget = false;

            var textGo = new GameObject("Text", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
            var textRt = textGo.GetComponent<RectTransform>();
            textRt.SetParent(viewportRt, false);
            textRt.anchorMin = Vector2.zero;
            textRt.anchorMax = Vector2.one;
            textRt.offsetMin = Vector2.zero;
            textRt.offsetMax = Vector2.zero;

            var textComp = textGo.GetComponent<TextMeshProUGUI>();
            textComp.font = font;
            textComp.fontSize = 24f;
            textComp.alignment = TextAlignmentOptions.MidlineLeft;
            textComp.color = new Color(0.96f, 0.91f, 0.81f, 1f);
            textComp.raycastTarget = false;

            var clearGo = new GameObject("ClearButton", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
            var clearRt = clearGo.GetComponent<RectTransform>();
            clearRt.SetParent(rootRt, false);
            clearRt.anchorMin = new Vector2(1f, 0.5f);
            clearRt.anchorMax = new Vector2(1f, 0.5f);
            clearRt.pivot = new Vector2(1f, 0.5f);
            clearRt.sizeDelta = new Vector2(36f, 36f);
            clearRt.anchoredPosition = new Vector2(-6f, 0f);

            var clearBg = clearGo.GetComponent<Image>();
            clearBg.color = new Color(0.32f, 0.22f, 0.14f, 0.85f);

            var clearTextGo = new GameObject("Label", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
            var clearTextRt = clearTextGo.GetComponent<RectTransform>();
            clearTextRt.SetParent(clearRt, false);
            clearTextRt.anchorMin = Vector2.zero;
            clearTextRt.anchorMax = Vector2.one;
            clearTextRt.offsetMin = Vector2.zero;
            clearTextRt.offsetMax = Vector2.zero;

            var clearTmp = clearTextGo.GetComponent<TextMeshProUGUI>();
            clearTmp.font = font;
            clearTmp.text = "×";
            clearTmp.fontSize = 24f;
            clearTmp.alignment = TextAlignmentOptions.Center;
            clearTmp.color = new Color(0.95f, 0.85f, 0.65f, 1f);
            clearTmp.raycastTarget = false;

            var input = rootGo.GetComponent<TMP_InputField>();
            input.textViewport = viewportRt;
            input.textComponent = textComp;
            input.placeholder = placeholder;
            input.targetGraphic = bg;
            input.caretColor = new Color(0.96f, 0.82f, 0.45f, 1f);
            input.selectionColor = new Color(0.76f, 0.58f, 0.25f, 0.4f);
            input.lineType = TMP_InputField.LineType.SingleLine;

            clearGo.SetActive(false);
            var clearBtn = clearGo.GetComponent<Button>();
            clearBtn.targetGraphic = clearBg;
            clearBtn.onClick.AddListener(() =>
            {
                input.text = string.Empty;
                input.ActivateInputField();
            });

            input.onValueChanged.AddListener(val =>
            {
                clearGo.SetActive(!string.IsNullOrEmpty(val));
                onChanged?.Invoke(val ?? string.Empty);
            });

            return input;
        }

        public static void TintButton(Selectable btn, Color tint, Color? textColor = null)
        {
            if (btn == null)
                return;
            var graphic = btn.targetGraphic ?? btn.GetComponent<Graphic>() ?? btn.GetComponentInChildren<Image>(true);
            if (graphic != null)
                graphic.color = tint;
            if (textColor.HasValue)
            {
                var tmp = btn.GetComponentInChildren<TMP_Text>(true);
                if (tmp != null)
                    tmp.color = textColor.Value;
            }
        }
    }
}
