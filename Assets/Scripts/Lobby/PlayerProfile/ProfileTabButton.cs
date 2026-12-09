using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Unite.UI.PlayerProfile
{
    public class ProfileTabButton : MonoBehaviour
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

        public Toggle Toggle => toggle;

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

            if (selectedOutline != null)
            {
                selectedOutline.SetActive(selected);
            }

            if (pointerArrow != null)
            {
                pointerArrow.SetActive(selected);
            }

            if (labelText != null)
            {
                labelText.color = selected ? SelectedTextColor : UnselectedTextColor;
            }
        }
    }
}
