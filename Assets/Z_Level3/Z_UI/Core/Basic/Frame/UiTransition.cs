using System;
using UnityEngine;
using UnityEngine.UI;

namespace Z_Ui.Base
{
    public enum UiTransitionStyle
    {
        Default = 0,
        None = 1,
        Fade = 2,
        FadeScale = 3,
        PopScale = 4,
        FastFade = 5
    }

    public static class UiTransitionPolicy
    {
        public static UiTransitionStyle Resolve(UiCtrl ctrl)
        {
            if (ctrl == null)
                return UiTransitionStyle.None;

            if (ctrl.TransitionStyle != UiTransitionStyle.Default)
                return ctrl.TransitionStyle;

            var holder = ctrl.uiHolder;
            if (holder == null || holder.uiType != UiType.Panel || holder.parent != null)
                return UiTransitionStyle.None;

            var name = holder.uiName ?? string.Empty;
            if (name == "Loading" || name == "Notify" || name == "Dialog"
                || name == "PlayEffect" || name == "PlayAsset")
            {
                return UiTransitionStyle.None;
            }

            if (name == "PlaySceneMain" || name == "ModSceneMain")
                return UiTransitionStyle.Fade;

            if (holder.layer == UiLayer.Window
                || name.EndsWith("Window", StringComparison.Ordinal)
                || name.EndsWith("Menu", StringComparison.Ordinal)
                || name == "PlayDataBackpack"
                || name == "PlayDataCharacter"
                || name == "PlayDataCharacterSkill"
                || name == "PlayMap"
                || name == "PlayMission"
                || name == "CmdInputArea"
                || name == "ModSceneUnit"
                || name == "ModSceneBehaviourUnit")
            {
                return UiTransitionStyle.PopScale;
            }

            return UiTransitionStyle.FadeScale;
        }
    }

    [DisallowMultipleComponent]
    public sealed class UiTransitionRunner : MonoBehaviour
    {
        private enum Phase
        {
            Idle,
            Opening,
            Closing
        }

        private CanvasGroup canvasGroup;
        private Vector3 baseScale = Vector3.one;
        private bool baseScaleCaptured;
        private bool baseBlocksRaycasts = true;
        private bool baseInteractable = true;

        private Phase phase = Phase.Idle;
        private UiTransitionStyle activeStyle = UiTransitionStyle.None;
        private float elapsed;
        private float duration;
        private float startAlpha;
        private float targetAlpha;
        private float startScale;
        private float targetScale;
        private Action onCloseComplete;

        public bool IsClosing => phase == Phase.Closing;
        public bool IsAnimating => phase != Phase.Idle;

        public static UiTransitionRunner GetOrAdd(GameObject go)
        {
            if (go == null)
                return null;
            if (!go.TryGetComponent<UiTransitionRunner>(out var runner))
                runner = go.AddComponent<UiTransitionRunner>();
            return runner;
        }

        private void EnsureInitialized()
        {
            if (canvasGroup == null)
            {
                if (!TryGetComponent(out canvasGroup))
                    canvasGroup = gameObject.AddComponent<CanvasGroup>();
                baseBlocksRaycasts = canvasGroup.blocksRaycasts;
                baseInteractable = canvasGroup.interactable;
            }
            if (!baseScaleCaptured)
            {
                baseScale = transform.localScale;
                if (baseScale == Vector3.zero)
                    baseScale = Vector3.one;
                baseScaleCaptured = true;
            }
        }

        public void PlayOpen(UiTransitionStyle style)
        {
            EnsureInitialized();
            onCloseComplete = null;

            if (style == UiTransitionStyle.None || style == UiTransitionStyle.Default)
            {
                SnapReset();
                return;
            }

            activeStyle = style;
            phase = Phase.Opening;
            elapsed = 0f;
            canvasGroup.blocksRaycasts = baseBlocksRaycasts;
            canvasGroup.interactable = baseInteractable;

            switch (style)
            {
                case UiTransitionStyle.Fade:
                    duration = 0.18f;
                    startAlpha = 0f;
                    targetAlpha = 1f;
                    startScale = 1f;
                    targetScale = 1f;
                    break;
                case UiTransitionStyle.FastFade:
                    duration = 0.11f;
                    startAlpha = 0f;
                    targetAlpha = 1f;
                    startScale = 1f;
                    targetScale = 1f;
                    break;
                case UiTransitionStyle.PopScale:
                    duration = 0.18f;
                    startAlpha = 0f;
                    targetAlpha = 1f;
                    startScale = 0.92f;
                    targetScale = 1f;
                    break;
                case UiTransitionStyle.FadeScale:
                default:
                    duration = 0.20f;
                    startAlpha = 0f;
                    targetAlpha = 1f;
                    startScale = 0.985f;
                    targetScale = 1f;
                    break;
            }

            ApplySample(0f);
        }

        public void PlayClose(UiTransitionStyle style, Action onComplete)
        {
            EnsureInitialized();

            if (style == UiTransitionStyle.None || style == UiTransitionStyle.Default
                || style == UiTransitionStyle.FastFade || !gameObject.activeInHierarchy)
            {
                SnapReset();
                onComplete?.Invoke();
                return;
            }

            activeStyle = style;
            phase = Phase.Closing;
            elapsed = 0f;
            onCloseComplete = onComplete;
            canvasGroup.blocksRaycasts = false;

            switch (style)
            {
                case UiTransitionStyle.PopScale:
                    duration = 0.12f;
                    startAlpha = canvasGroup.alpha;
                    targetAlpha = 0f;
                    startScale = 1f;
                    targetScale = 0.95f;
                    break;
                case UiTransitionStyle.Fade:
                    duration = 0.12f;
                    startAlpha = canvasGroup.alpha;
                    targetAlpha = 0f;
                    startScale = 1f;
                    targetScale = 1f;
                    break;
                case UiTransitionStyle.FadeScale:
                default:
                    duration = 0.14f;
                    startAlpha = canvasGroup.alpha;
                    targetAlpha = 0f;
                    startScale = 1f;
                    targetScale = 0.992f;
                    break;
            }
        }

        public void SnapReset()
        {
            phase = Phase.Idle;
            onCloseComplete = null;
            if (canvasGroup != null)
            {
                canvasGroup.alpha = 1f;
                canvasGroup.blocksRaycasts = baseBlocksRaycasts;
                canvasGroup.interactable = baseInteractable;
            }
            if (baseScaleCaptured)
                transform.localScale = baseScale;
        }

        private void Update()
        {
            if (phase == Phase.Idle)
                return;

            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            elapsed += dt;
            float t = duration > 0f ? Mathf.Clamp01(elapsed / duration) : 1f;
            ApplySample(t);

            if (t >= 1f)
            {
                if (phase == Phase.Opening)
                {
                    SnapReset();
                }
                else
                {
                    var callback = onCloseComplete;
                    SnapReset();
                    callback?.Invoke();
                }
            }
        }

        private void ApplySample(float t)
        {
            if (canvasGroup == null)
                return;

            float alphaEase = phase == Phase.Opening ? EaseOutCubic(t) : EaseInCubic(t);
            float scaleEase;
            if (phase == Phase.Opening && activeStyle == UiTransitionStyle.PopScale)
                scaleEase = EaseOutBack(t, 1.35f);
            else
                scaleEase = alphaEase;

            canvasGroup.alpha = Mathf.LerpUnclamped(startAlpha, targetAlpha, alphaEase);
            if (!Mathf.Approximately(startScale, targetScale))
            {
                float s = Mathf.LerpUnclamped(startScale, targetScale, scaleEase);
                transform.localScale = baseScale * s;
            }
            else if (baseScaleCaptured)
            {
                transform.localScale = baseScale;
            }
        }

        private void OnDisable()
        {
            SnapReset();
        }

        private static float EaseOutCubic(float t)
        {
            float inv = 1f - t;
            return 1f - inv * inv * inv;
        }

        private static float EaseInCubic(float t)
        {
            return t * t * t;
        }

        private static float EaseOutBack(float t, float overshoot)
        {
            float c3 = overshoot + 1f;
            float u = t - 1f;
            return 1f + c3 * u * u * u + overshoot * u * u;
        }
    }

    /// <summary>
    /// Lightweight JRPG magitech reveal curtain for scene entry/exit transitions.
    /// Zero input-blocking, zero added load delay.
    /// </summary>
    public sealed class UiSceneCurtain : MonoBehaviour
    {
        private CanvasGroup rootGroup;
        private Image veilImg;
        private Image glowBandImg;
        private Image coreLineImg;
        private RectTransform glowBandRt;
        private RectTransform coreLineRt;

        private bool playing;
        private float elapsed;
        private float duration = 0.28f;

        public static UiSceneCurtain Create(Transform canvasParent)
        {
            var go = new GameObject("UiSceneCurtain", typeof(RectTransform), typeof(CanvasGroup));
            var rt = go.GetComponent<RectTransform>();
            rt.SetParent(canvasParent, false);
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            rt.SetAsLastSibling();

            var curtain = go.AddComponent<UiSceneCurtain>();
            curtain.BuildVisuals();
            go.SetActive(false);
            return curtain;
        }

        private void BuildVisuals()
        {
            rootGroup = GetComponent<CanvasGroup>();
            rootGroup.blocksRaycasts = false;
            rootGroup.interactable = false;
            rootGroup.alpha = 0f;

            // Warm deep-oak dark veil (Palette B)
            var veilGo = new GameObject("Veil", typeof(RectTransform), typeof(Image));
            var veilRt = veilGo.GetComponent<RectTransform>();
            veilRt.SetParent(transform, false);
            veilRt.anchorMin = Vector2.zero;
            veilRt.anchorMax = Vector2.one;
            veilRt.offsetMin = Vector2.zero;
            veilRt.offsetMax = Vector2.zero;
            veilImg = veilGo.GetComponent<Image>();
            veilImg.color = new Color(0.106f, 0.086f, 0.071f, 0.90f);
            veilImg.raycastTarget = false;

            // Pale-cyan magitech outer shimmer band
            var glowGo = new GameObject("MagitechGlow", typeof(RectTransform), typeof(Image));
            glowBandRt = glowGo.GetComponent<RectTransform>();
            glowBandRt.SetParent(transform, false);
            glowBandRt.anchorMin = new Vector2(0f, 0.5f);
            glowBandRt.anchorMax = new Vector2(1f, 0.5f);
            glowBandRt.pivot = new Vector2(0.5f, 0.5f);
            glowBandRt.sizeDelta = new Vector2(0f, 22f);
            glowBandRt.anchoredPosition = Vector2.zero;
            glowBandImg = glowGo.GetComponent<Image>();
            glowBandImg.color = new Color(0.42f, 0.89f, 0.98f, 0.34f);
            glowBandImg.raycastTarget = false;

            // Warm-gold inner core line
            var coreGo = new GameObject("GoldCoreLine", typeof(RectTransform), typeof(Image));
            coreLineRt = coreGo.GetComponent<RectTransform>();
            coreLineRt.SetParent(transform, false);
            coreLineRt.anchorMin = new Vector2(0f, 0.5f);
            coreLineRt.anchorMax = new Vector2(1f, 0.5f);
            coreLineRt.pivot = new Vector2(0.5f, 0.5f);
            coreLineRt.sizeDelta = new Vector2(0f, 4f);
            coreLineRt.anchoredPosition = Vector2.zero;
            coreLineImg = coreGo.GetComponent<Image>();
            coreLineImg.color = new Color(0.96f, 0.84f, 0.55f, 0.85f);
            coreLineImg.raycastTarget = false;
        }

        public void PlayReveal(float revealDuration = 0.28f)
        {
            duration = Mathf.Max(0.12f, revealDuration);
            elapsed = 0f;
            playing = true;
            transform.SetAsLastSibling();
            gameObject.SetActive(true);
            ApplySample(0f);
        }

        private void Update()
        {
            if (!playing)
                return;

            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            elapsed += dt;
            float t = Mathf.Clamp01(elapsed / duration);
            ApplySample(t);

            if (t >= 1f)
            {
                playing = false;
                rootGroup.alpha = 0f;
                gameObject.SetActive(false);
            }
        }

        private void ApplySample(float t)
        {
            // Veil fades smoothly from 1 -> 0 with EaseOutCubic
            float inv = 1f - t;
            float veilFactor = inv * inv * inv;
            rootGroup.alpha = veilFactor;

            // Magitech horizontal shimmer expands quickly and thins out
            float streakEase = 1f - inv * inv;
            float sx = Mathf.Lerp(0.28f, 1.25f, streakEase);
            float sy = Mathf.Lerp(1.2f, 0.15f, t);
            if (glowBandRt != null)
                glowBandRt.localScale = new Vector3(sx, sy, 1f);
            if (coreLineRt != null)
                coreLineRt.localScale = new Vector3(sx * 1.08f, Mathf.Lerp(1f, 0.2f, t), 1f);
        }
    }
}
