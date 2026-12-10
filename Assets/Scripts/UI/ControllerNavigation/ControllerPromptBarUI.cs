using System.Collections.Generic;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Unite.UI.ControllerNavigation
{
    /// <summary>
    /// Nintendo Switch-style bottom black prompt bar showing contextual controller button actions
    /// (excluding stick movement) when controller navigation mode is active.
    /// </summary>
    public class ControllerPromptBarUI : MonoBehaviour
    {
        private sealed class PromptItemView
        {
            public GameObject Root;
            public Image IconImage;
            public TMP_Text LabelText;
            public LayoutElement IconLayout;
        }

        [Header("References")]
        [SerializeField] private Canvas barCanvas;
        [SerializeField] private CanvasGroup barCanvasGroup;
        [SerializeField] private RectTransform barRoot;
        [SerializeField] private Image barBackground;
        [SerializeField] private RectTransform itemsContainer;
        [SerializeField] private HorizontalLayoutGroup itemsLayout;

        private readonly List<PromptItemView> pooledItems = new List<PromptItemView>(8);
        private readonly List<ControllerPromptEntry> displayedPrompts = new List<ControllerPromptEntry>(8);

        private ControllerPromptTheme theme;
        private Tween fadeTween;
        private bool isVisible;

        public bool IsVisible => isVisible;
        public float BarHeight => theme != null ? theme.barHeight : 46f;

        public void Initialize(ControllerPromptTheme promptTheme)
        {
            theme = promptTheme;
            EnsureVisualHierarchy();
            ApplyThemeStyle();
            SetVisible(false, instant: true);
        }

        private void OnDestroy()
        {
            if (fadeTween != null)
            {
                fadeTween.Kill();
                fadeTween = null;
            }
        }

        public void SetVisible(bool visible, bool instant = false)
        {
            EnsureVisualHierarchy();

            if (isVisible == visible && !instant)
            {
                return;
            }

            isVisible = visible;

            if (fadeTween != null)
            {
                fadeTween.Kill();
                fadeTween = null;
            }

            float duration = (!instant && theme != null) ? theme.barFadeDuration : 0f;

            if (visible)
            {
                if (!barRoot.gameObject.activeSelf)
                {
                    barRoot.gameObject.SetActive(true);
                }

                if (duration <= 0.001f)
                {
                    barCanvasGroup.alpha = 1f;
                }
                else
                {
                    fadeTween = barCanvasGroup.DOFade(1f, duration).SetUpdate(true);
                }
            }
            else
            {
                if (duration <= 0.001f)
                {
                    barCanvasGroup.alpha = 0f;
                    barRoot.gameObject.SetActive(false);
                }
                else
                {
                    fadeTween = barCanvasGroup.DOFade(0f, duration)
                        .SetUpdate(true)
                        .OnComplete(() =>
                        {
                            if (!isVisible && barRoot != null)
                            {
                                barRoot.gameObject.SetActive(false);
                            }
                        });
                }
            }
        }

        public void SetPrompts(IReadOnlyList<ControllerPromptEntry> prompts)
        {
            EnsureVisualHierarchy();

            if (ArePromptsEqual(prompts))
            {
                return;
            }

            displayedPrompts.Clear();
            if (prompts != null)
            {
                for (int i = 0; i < prompts.Count; i++)
                {
                    displayedPrompts.Add(prompts[i]);
                }
            }

            int count = displayedPrompts.Count;
            EnsurePoolSize(count);

            float iconSize = theme != null ? theme.iconSize : 28f;
            Color activeColor = theme != null ? theme.promptTextColor : Color.white;
            Color disabledColor = theme != null ? theme.promptDisabledTextColor : new Color(0.6f, 0.6f, 0.6f, 0.85f);

            for (int i = 0; i < pooledItems.Count; i++)
            {
                var view = pooledItems[i];
                bool active = i < count;
                if (view.Root.activeSelf != active)
                {
                    view.Root.SetActive(active);
                }

                if (!active) continue;

                var entry = displayedPrompts[i];
                Sprite iconSprite = theme != null ? theme.GetButtonSprite(entry.Button) : null;
                view.IconImage.sprite = iconSprite;
                view.IconImage.enabled = iconSprite != null;
                view.IconImage.color = entry.Interactable ? Color.white : disabledColor;

                // Shoulder/trigger icons (L, R, ZL, ZR) are wider than circular face buttons; keep crisp aspect!
                float iconWidth = iconSize;
                if (iconSprite != null && iconSprite.rect.height > 0.01f)
                {
                    float aspect = iconSprite.rect.width / iconSprite.rect.height;
                    iconWidth = Mathf.Clamp(iconSize * aspect, iconSize, iconSize * 1.45f);
                }

                view.IconLayout.preferredWidth = iconWidth;
                view.IconLayout.preferredHeight = iconSize;

                view.LabelText.text = entry.Label;
                view.LabelText.color = entry.Interactable ? activeColor : disabledColor;
            }

            LayoutRebuilder.ForceRebuildLayoutImmediate(itemsContainer);
        }

        private bool ArePromptsEqual(IReadOnlyList<ControllerPromptEntry> incoming)
        {
            int incomingCount = incoming != null ? incoming.Count : 0;
            if (incomingCount != displayedPrompts.Count) return false;
            for (int i = 0; i < incomingCount; i++)
            {
                if (!displayedPrompts[i].Equals(incoming[i])) return false;
            }
            return true;
        }

        private void EnsurePoolSize(int required)
        {
            while (pooledItems.Count < required)
            {
                pooledItems.Add(CreatePromptItemView(pooledItems.Count));
            }
        }

        private PromptItemView CreatePromptItemView(int index)
        {
            var itemGo = new GameObject($"PromptItem_{index}", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            itemGo.transform.SetParent(itemsContainer, false);

            var hlg = itemGo.GetComponent<HorizontalLayoutGroup>();
            hlg.childAlignment = TextAnchor.MiddleLeft;
            hlg.spacing = theme != null ? theme.iconTextSpacing : 8f;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = false;
            hlg.childForceExpandHeight = false;

            var iconGo = new GameObject("Icon", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
            iconGo.transform.SetParent(itemGo.transform, false);
            var iconImage = iconGo.GetComponent<Image>();
            iconImage.raycastTarget = false;
            iconImage.preserveAspect = true;
            var iconLayout = iconGo.GetComponent<LayoutElement>();
            float iconSize = theme != null ? theme.iconSize : 28f;
            iconLayout.preferredWidth = iconSize;
            iconLayout.preferredHeight = iconSize;

            var labelGo = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI));
            labelGo.transform.SetParent(itemGo.transform, false);
            var tmp = labelGo.GetComponent<TextMeshProUGUI>();
            tmp.raycastTarget = false;
            tmp.fontSize = theme != null ? theme.promptFontSize : 22f;
            tmp.color = theme != null ? theme.promptTextColor : Color.white;
            tmp.alignment = TextAlignmentOptions.MidlineLeft;
            tmp.textWrappingMode = TextWrappingModes.NoWrap;
            tmp.overflowMode = TextOverflowModes.Overflow;
            if (theme != null && theme.promptFont != null)
            {
                tmp.font = theme.promptFont;
            }

            return new PromptItemView
            {
                Root = itemGo,
                IconImage = iconImage,
                LabelText = tmp,
                IconLayout = iconLayout
            };
        }

        private void ApplyThemeStyle()
        {
            if (theme == null) return;

            if (barRoot != null)
            {
                barRoot.sizeDelta = new Vector2(0f, theme.barHeight);
            }

            if (barBackground != null)
            {
                barBackground.color = theme.barBackgroundColor;
            }

            if (itemsLayout != null)
            {
                itemsLayout.spacing = theme.itemSpacing;
                int pad = Mathf.RoundToInt(theme.horizontalPadding);
                itemsLayout.padding = new RectOffset(pad, pad, 0, 0);
            }
        }

        private void EnsureVisualHierarchy()
        {
            if (barCanvas == null)
            {
                barCanvas = GetComponent<Canvas>();
                if (barCanvas == null) barCanvas = gameObject.AddComponent<Canvas>();
                barCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
                barCanvas.sortingOrder = 95;

                var scaler = GetComponent<CanvasScaler>();
                if (scaler == null) scaler = gameObject.AddComponent<CanvasScaler>();
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.referenceResolution = new Vector2(1920f, 1080f);
                scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
                scaler.matchWidthOrHeight = 0.5f;
            }

            if (barRoot == null)
            {
                var rootGo = new GameObject("BottomPromptBar", typeof(RectTransform), typeof(Image), typeof(CanvasGroup));
                rootGo.transform.SetParent(transform, false);
                barRoot = rootGo.GetComponent<RectTransform>();
                barRoot.anchorMin = new Vector2(0f, 0f);
                barRoot.anchorMax = new Vector2(1f, 0f);
                barRoot.pivot = new Vector2(0.5f, 0f);
                barRoot.anchoredPosition = Vector2.zero;
                barRoot.sizeDelta = new Vector2(0f, theme != null ? theme.barHeight : 46f);

                barBackground = rootGo.GetComponent<Image>();
                barBackground.color = theme != null ? theme.barBackgroundColor : new Color(0f, 0f, 0f, 0.94f);
                barBackground.raycastTarget = false;

                barCanvasGroup = rootGo.GetComponent<CanvasGroup>();
                barCanvasGroup.blocksRaycasts = false;
                barCanvasGroup.interactable = false;
            }

            if (itemsContainer == null)
            {
                var containerGo = new GameObject("PromptItems", typeof(RectTransform), typeof(HorizontalLayoutGroup));
                containerGo.transform.SetParent(barRoot, false);
                itemsContainer = containerGo.GetComponent<RectTransform>();
                itemsContainer.anchorMin = Vector2.zero;
                itemsContainer.anchorMax = Vector2.one;
                itemsContainer.offsetMin = Vector2.zero;
                itemsContainer.offsetMax = Vector2.zero;

                itemsLayout = containerGo.GetComponent<HorizontalLayoutGroup>();
                itemsLayout.childAlignment = TextAnchor.MiddleRight;
                itemsLayout.spacing = theme != null ? theme.itemSpacing : 28f;
                int pad = Mathf.RoundToInt(theme != null ? theme.horizontalPadding : 34f);
                itemsLayout.padding = new RectOffset(pad, pad, 0, 0);
                itemsLayout.childControlWidth = true;
                itemsLayout.childControlHeight = true;
                itemsLayout.childForceExpandWidth = false;
                itemsLayout.childForceExpandHeight = false;
            }
        }
    }
}
