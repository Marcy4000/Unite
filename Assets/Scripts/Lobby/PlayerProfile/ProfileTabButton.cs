using System;
using TMPro;
using Unite.UI.ControllerNavigation;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Unite.UI.PlayerProfile
{
    public class ProfileTabButton : MonoBehaviour, ISelectHandler
    {
        private static readonly Color SelectedBgColor = new Color(1f, 0.82f, 0.22f, 1f);
        private static readonly Color UnselectedBgColor = new Color(0.18f, 0.13f, 0.44f, 0.72f);
        private static readonly Color SelectedTextColor = new Color(0.15f, 0.10f, 0.28f, 1f);
        private static readonly Color UnselectedTextColor = Color.white;

        [SerializeField] private Toggle toggle;
        [SerializeField] private Image backgroundImage;
        [SerializeField] private GameObject selectedPattern;
        [SerializeField] private GameObject selectedOutline;
        [SerializeField] private GameObject pointerArrow;
        [SerializeField] private TMP_Text labelText;

        private Action onFocusedCallback;

        public Toggle Toggle => toggle;

        private void Awake()
        {
            HideLegacyIndicators();
            EnsureFocusTarget();
        }

        public void BindFocusHandler(Action onFocused)
        {
            onFocusedCallback = onFocused;
        }

        public void OnSelect(BaseEventData eventData)
        {
            if (ControllerNavigationManager.Instance != null && ControllerNavigationManager.Instance.IsControllerMode)
            {
                onFocusedCallback?.Invoke();
            }
        }

        public void SetSelectedVisual(bool selected)
        {
            if (backgroundImage != null)
            {
                backgroundImage.color = selected ? SelectedBgColor : UnselectedBgColor;
            }

            if (selectedPattern != null)
            {
                selectedPattern.SetActive(selected);
            }

            // Legacy per-button indicators stay off; ControllerFocusOverlay renders the scalable NS frame + DOTween arrow.
            HideLegacyIndicators();

            if (labelText != null)
            {
                labelText.color = selected ? SelectedTextColor : UnselectedTextColor;
            }
        }

        private void HideLegacyIndicators()
        {
            if (selectedOutline != null && selectedOutline.activeSelf)
            {
                selectedOutline.SetActive(false);
            }

            if (pointerArrow != null && pointerArrow.activeSelf)
            {
                pointerArrow.SetActive(false);
            }
        }

        private void EnsureFocusTarget()
        {
            var host = toggle != null ? toggle.gameObject : gameObject;
            var target = host.GetComponent<ControllerFocusTarget>();
            if (target == null)
            {
                target = host.AddComponent<ControllerFocusTarget>();
                target.ConfigureVisual(ControllerFocusFrameStyle.Pill, new Vector4(4f, 4f, 4f, 4f), true, ControllerArrowSide.Left);
            }
        }
    }
}
