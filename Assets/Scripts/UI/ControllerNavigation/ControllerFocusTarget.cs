using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Unite.UI.ControllerNavigation
{
    /// <summary>
    /// Optional per-element component attached to any UI Selectable to customize:
    /// - NS focus frame graphic, style, color, image type, PPU multiplier, material, target rect, padding, and offset
    /// - Selection arrow visibility, graphic, color, size, side, gap, offset, and DOTween wave parameters
    /// - Bottom prompt bar Confirm (A) label override
    /// - Item-specific controller button shortcuts active only while this element is selected
    /// - Optional explicit directional navigation overrides
    /// </summary>
    [DisallowMultipleComponent]
    public class ControllerFocusTarget : MonoBehaviour
    {
        [Header("NS Focus Frame Graphic & Settings")]
        [SerializeField] private ControllerFocusFrameStyle frameStyle = ControllerFocusFrameStyle.Auto;
        [Tooltip("Optional custom sprite that overrides the default NS frame graphic for this element.")]
        [SerializeField] private Sprite customFrameSprite;
        [SerializeField] private bool overrideFrameColor;
        [SerializeField] private Color frameColor = Color.white;
        [SerializeField] private bool overrideFrameImageType;
        [SerializeField] private Image.Type frameImageType = Image.Type.Sliced;
        [SerializeField] private bool overridePixelsPerUnitMultiplier;
        [SerializeField, Min(0.01f)] private float framePixelsPerUnitMultiplier = 1f;
        [SerializeField] private Material customFrameMaterial;
        [SerializeField] private RectTransform customTargetRect;
        [Tooltip("Padding around the target rect (X=Left, Y=Bottom, Z=Right, W=Top).")]
        [SerializeField] private Vector4 framePadding = new Vector4(4f, 4f, 4f, 4f);
        [Tooltip("Optional positional offset (px) applied to the focus frame center.")]
        [SerializeField] private Vector2 frameOffset = Vector2.zero;

        [Header("NS Selection Arrow Overrides")]
        [SerializeField] private bool showArrow = true;
        [SerializeField] private Sprite customArrowSprite;
        [SerializeField] private bool overrideArrowColor;
        [SerializeField] private Color arrowColor = Color.white;
        [SerializeField] private bool overrideArrowSize;
        [SerializeField] private Vector2 arrowSize = new Vector2(36f, 36f);
        [SerializeField] private ControllerArrowSide arrowSide = ControllerArrowSide.Left;
        [SerializeField] private bool overrideArrowGap;
        [SerializeField] private float arrowBaseGap = 6f;
        [SerializeField] private Vector2 arrowOffset = Vector2.zero;
        [SerializeField] private bool overrideArrowWave;
        [SerializeField, Min(0f)] private float arrowWaveAmplitude = 6f;
        [SerializeField, Min(0.05f)] private float arrowWaveHalfPeriod = 0.45f;

        [Header("Bottom Prompt Bar")]
        [SerializeField] private bool overrideConfirmLabel;
        [SerializeField] private string confirmLabel = "OK";
        [SerializeField] private bool hideConfirmPrompt;

        [Header("Item-Specific Shortcuts (Active Only While Selected)")]
        [SerializeField] private List<ControllerActionBinding> itemActions = new List<ControllerActionBinding>();

        [Header("Optional Navigation Overrides")]
        [SerializeField] private bool overrideNavigation;
        [SerializeField] private Selectable selectOnUp;
        [SerializeField] private Selectable selectOnDown;
        [SerializeField] private Selectable selectOnLeft;
        [SerializeField] private Selectable selectOnRight;

        private readonly List<ControllerActionBinding> runtimeActions = new List<ControllerActionBinding>();

        public ControllerFocusFrameStyle FrameStyle => frameStyle;
        public Sprite CustomFrameSprite => customFrameSprite;
        public bool OverrideFrameColor => overrideFrameColor;
        public Color FrameColor => frameColor;
        public bool OverrideFrameImageType => overrideFrameImageType;
        public Image.Type FrameImageType => frameImageType;
        public bool OverridePixelsPerUnitMultiplier => overridePixelsPerUnitMultiplier;
        public float FramePixelsPerUnitMultiplier => framePixelsPerUnitMultiplier;
        public Material CustomFrameMaterial => customFrameMaterial;
        public RectTransform TargetRect => customTargetRect != null ? customTargetRect : transform as RectTransform;
        public Vector4 FramePadding => framePadding;
        public Vector2 FrameOffset => frameOffset;

        public bool ShowArrow => showArrow;
        public Sprite CustomArrowSprite => customArrowSprite;
        public bool OverrideArrowColor => overrideArrowColor;
        public Color ArrowColor => arrowColor;
        public bool OverrideArrowSize => overrideArrowSize;
        public Vector2 ArrowSize => arrowSize;
        public ControllerArrowSide ArrowSide => arrowSide;
        public bool OverrideArrowGap => overrideArrowGap;
        public float ArrowBaseGap => arrowBaseGap;
        public Vector2 ArrowOffset => arrowOffset;
        public bool OverrideArrowWave => overrideArrowWave;
        public float ArrowWaveAmplitude => arrowWaveAmplitude;
        public float ArrowWaveHalfPeriod => arrowWaveHalfPeriod;

        public bool OverrideConfirmLabel => overrideConfirmLabel;
        public string ConfirmLabel => confirmLabel;
        public bool HideConfirmPrompt => hideConfirmPrompt;
        public List<ControllerActionBinding> ItemActions => itemActions;
        public IReadOnlyList<ControllerActionBinding> RuntimeActions => runtimeActions;

        private void OnEnable()
        {
            ApplyNavigationOverrides();
        }

        public void ApplyNavigationOverrides()
        {
            if (!overrideNavigation) return;
            if (!TryGetComponent<Selectable>(out var selectable)) return;

            var nav = selectable.navigation;
            nav.mode = Navigation.Mode.Explicit;
            if (selectOnUp != null) nav.selectOnUp = selectOnUp;
            if (selectOnDown != null) nav.selectOnDown = selectOnDown;
            if (selectOnLeft != null) nav.selectOnLeft = selectOnLeft;
            if (selectOnRight != null) nav.selectOnRight = selectOnRight;
            selectable.navigation = nav;
        }

        public void ConfigureVisual(
            ControllerFocusFrameStyle style,
            Vector4? padding = null,
            bool displayArrow = true,
            ControllerArrowSide side = ControllerArrowSide.Left,
            Vector2? offset = null,
            RectTransform targetRectOverride = null,
            Sprite customSprite = null)
        {
            frameStyle = style;
            if (padding.HasValue) framePadding = padding.Value;
            showArrow = displayArrow;
            arrowSide = side;
            if (offset.HasValue) arrowOffset = offset.Value;
            if (targetRectOverride != null) customTargetRect = targetRectOverride;
            if (customSprite != null) customFrameSprite = customSprite;
        }

        public void ConfigureFrameOverrides(
            Sprite sprite = null,
            Color? tint = null,
            Image.Type? imageType = null,
            float? ppuMultiplier = null,
            Material material = null,
            Vector2? centerOffset = null)
        {
            if (sprite != null)
            {
                customFrameSprite = sprite;
                if (frameStyle == ControllerFocusFrameStyle.Auto || frameStyle == ControllerFocusFrameStyle.None)
                {
                    frameStyle = ControllerFocusFrameStyle.CustomSprite;
                }
            }

            if (tint.HasValue)
            {
                overrideFrameColor = true;
                frameColor = tint.Value;
            }

            if (imageType.HasValue)
            {
                overrideFrameImageType = true;
                frameImageType = imageType.Value;
            }

            if (ppuMultiplier.HasValue)
            {
                overridePixelsPerUnitMultiplier = true;
                framePixelsPerUnitMultiplier = Mathf.Max(0.01f, ppuMultiplier.Value);
            }

            if (material != null)
            {
                customFrameMaterial = material;
            }

            if (centerOffset.HasValue)
            {
                frameOffset = centerOffset.Value;
            }
        }

        public void ConfigureArrowOverrides(
            Sprite sprite = null,
            Color? tint = null,
            Vector2? size = null,
            float? gap = null,
            float? waveAmplitude = null,
            float? waveHalfPeriod = null)
        {
            if (sprite != null) customArrowSprite = sprite;

            if (tint.HasValue)
            {
                overrideArrowColor = true;
                arrowColor = tint.Value;
            }

            if (size.HasValue)
            {
                overrideArrowSize = true;
                arrowSize = size.Value;
            }

            if (gap.HasValue)
            {
                overrideArrowGap = true;
                arrowBaseGap = gap.Value;
            }

            if (waveAmplitude.HasValue || waveHalfPeriod.HasValue)
            {
                overrideArrowWave = true;
                if (waveAmplitude.HasValue) arrowWaveAmplitude = Mathf.Max(0f, waveAmplitude.Value);
                if (waveHalfPeriod.HasValue) arrowWaveHalfPeriod = Mathf.Max(0.05f, waveHalfPeriod.Value);
            }
        }

        public void SetConfirmPrompt(string label, bool hide = false)
        {
            hideConfirmPrompt = hide;
            overrideConfirmLabel = !string.IsNullOrEmpty(label);
            if (!string.IsNullOrEmpty(label))
            {
                confirmLabel = label;
            }
        }

        public void SetRuntimeAction(
            ControllerPromptButton button,
            string label,
            Action callback,
            Func<bool> condition = null,
            int promptOrder = 30,
            bool playConfirmSound = true,
            Button targetButton = null)
        {
            for (int i = 0; i < runtimeActions.Count; i++)
            {
                if (runtimeActions[i].button == button)
                {
                    runtimeActions[i].promptLabel = label;
                    runtimeActions[i].promptOrder = promptOrder;
                    runtimeActions[i].playConfirmSound = playConfirmSound;
                    runtimeActions[i].targetButton = targetButton;
                    runtimeActions[i].enabled = true;
                    runtimeActions[i].showInPromptBar = true;
                    runtimeActions[i].SetRuntimeCallback(callback, condition);
                    return;
                }
            }

            var binding = new ControllerActionBinding
            {
                button = button,
                promptLabel = label,
                promptOrder = promptOrder,
                playConfirmSound = playConfirmSound,
                targetButton = targetButton,
                enabled = true,
                showInPromptBar = true
            };
            binding.SetRuntimeCallback(callback, condition);
            runtimeActions.Add(binding);
        }

        public void RemoveRuntimeAction(ControllerPromptButton button)
        {
            for (int i = runtimeActions.Count - 1; i >= 0; i--)
            {
                if (runtimeActions[i].button == button)
                {
                    runtimeActions.RemoveAt(i);
                }
            }
        }

        public void CollectShortcutButtons(List<Selectable> output)
        {
            if (output == null) return;
            CollectButtonsFromList(runtimeActions, output);
            CollectButtonsFromList(itemActions, output);
        }

        public void CollectItemPrompts(List<ControllerPromptEntry> results)
        {
            CollectFromList(runtimeActions, results);
            CollectFromList(itemActions, results);
        }

        public bool TryHandleItemAction(ControllerPromptButton button, out bool playConfirmSound)
        {
            if (TryInvokeFromList(runtimeActions, button, out playConfirmSound)) return true;
            if (TryInvokeFromList(itemActions, button, out playConfirmSound)) return true;
            playConfirmSound = false;
            return false;
        }

        private static void CollectButtonsFromList(List<ControllerActionBinding> list, List<Selectable> output)
        {
            if (list == null) return;
            for (int i = 0; i < list.Count; i++)
            {
                var binding = list[i];
                if (binding != null && binding.enabled && binding.targetButton != null)
                {
                    output.Add(binding.targetButton);
                }
            }
        }

        private static void CollectFromList(List<ControllerActionBinding> list, List<ControllerPromptEntry> results)
        {
            if (list == null) return;
            for (int i = 0; i < list.Count; i++)
            {
                var binding = list[i];
                if (binding == null || !binding.showInPromptBar || !binding.IsAvailable()) continue;
                results.Add(new ControllerPromptEntry(binding.button, binding.ResolveLabel(), binding.promptOrder, true));
            }
        }

        private static bool TryInvokeFromList(List<ControllerActionBinding> list, ControllerPromptButton button, out bool playSound)
        {
            playSound = false;
            if (list == null) return false;
            for (int i = 0; i < list.Count; i++)
            {
                var binding = list[i];
                if (binding == null || binding.button != button) continue;
                if (binding.TryInvoke())
                {
                    playSound = binding.playConfirmSound;
                    return true;
                }
            }

            return false;
        }
    }
}
