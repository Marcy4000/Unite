using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace Unite.UI.ControllerNavigation
{
    /// <summary>
    /// Shared visual theme for the NS focus frame, animated arrow, and bottom controller prompt bar.
    /// Place at Resources/ControllerNavigation/DefaultControllerPromptTheme for automatic runtime loading.
    /// </summary>
    [CreateAssetMenu(fileName = "DefaultControllerPromptTheme", menuName = "Unite/UI/Controller Prompt Theme")]
    public class ControllerPromptTheme : ScriptableObject
    {
        [Serializable]
        public struct ButtonIconEntry
        {
            public ControllerPromptButton button;
            public Sprite sprite;
        }

        [Header("NS Focus Frame Sprites")]
        public Sprite roundedRectFrameSprite;
        public Sprite pillFrameSprite;
        public Sprite circleFrameSprite;
        public Color frameTint = Color.white;
        public Vector4 defaultFramePadding = new Vector4(4f, 4f, 4f, 4f);

        [Header("NS Selection Arrow")]
        public Sprite arrowSprite;
        public Vector2 arrowSize = new Vector2(36f, 36f);
        public float arrowBaseGap = 6f;
        [Tooltip("Horizontal sine-wave amplitude (px) for DOTween left/right oscillation.")]
        public float arrowWaveAmplitude = 6f;
        [Tooltip("Half-cycle duration (seconds) for DOTween sine-wave yoyo loop.")]
        public float arrowWaveHalfPeriod = 0.45f;

        [Header("Boundary Feedback")]
        [Tooltip("Peak displacement (px) when wiggling the NS frame against a navigation boundary.")]
        public float boundaryWiggleAmplitude = 10f;
        [Tooltip("Total duration (seconds) of the DOTween boundary wiggle animation.")]
        public float boundaryWiggleDuration = 0.2f;

        [Header("Bottom Prompt Bar")]
        public TMP_FontAsset promptFont;
        public Color barBackgroundColor = new Color(0f, 0f, 0f, 0.94f);
        public Color promptTextColor = Color.white;
        public Color promptDisabledTextColor = new Color(0.6f, 0.6f, 0.6f, 0.85f);
        public float barHeight = 46f;
        public float iconSize = 28f;
        public float promptFontSize = 22f;
        public float itemSpacing = 28f;
        public float iconTextSpacing = 8f;
        public float horizontalPadding = 34f;
        public float barFadeDuration = 0.12f;

        [Header("Button Prompt Icons")]
        public List<ButtonIconEntry> buttonIcons = new List<ButtonIconEntry>();

        public Sprite GetButtonSprite(ControllerPromptButton button)
        {
            if (buttonIcons != null)
            {
                for (int i = 0; i < buttonIcons.Count; i++)
                {
                    if (buttonIcons[i].button == button && buttonIcons[i].sprite != null)
                    {
                        return buttonIcons[i].sprite;
                    }
                }
            }

            return null;
        }

        public Sprite GetFrameSprite(ControllerFocusFrameStyle style, Sprite customSprite = null)
        {
            if (style != ControllerFocusFrameStyle.None && customSprite != null)
            {
                return customSprite;
            }

            switch (style)
            {
                case ControllerFocusFrameStyle.Pill:
                    return pillFrameSprite != null ? pillFrameSprite : roundedRectFrameSprite;
                case ControllerFocusFrameStyle.Circle:
                    return circleFrameSprite != null ? circleFrameSprite : roundedRectFrameSprite;
                case ControllerFocusFrameStyle.CustomSprite:
                    return customSprite != null ? customSprite : roundedRectFrameSprite;
                case ControllerFocusFrameStyle.None:
                    return null;
                case ControllerFocusFrameStyle.RoundedRect:
                default:
                    return roundedRectFrameSprite;
            }
        }
    }
}
