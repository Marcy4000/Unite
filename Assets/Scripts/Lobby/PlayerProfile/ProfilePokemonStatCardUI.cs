using TMPro;
using Unite.Statistics;
using Unite.UI.ControllerNavigation;
using UnityEngine;
using UnityEngine.UI;

namespace Unite.UI.PlayerProfile
{
    public class ProfilePokemonStatCardUI : MonoBehaviour
    {
        [SerializeField] private Image portraitImage;
        [SerializeField] private Image portraitBackdrop;
        [SerializeField] private TMP_Text pokemonNameText;
        [SerializeField] private TMP_Text totalBattlesValueText;
        [SerializeField] private TMP_Text winRateValueText;

        private Selectable cardSelectable;

        public Selectable Selectable
        {
            get
            {
                EnsureFocusable();
                return cardSelectable;
            }
        }

        private void Awake()
        {
            EnsureFocusable();
        }

        private void EnsureFocusable()
        {
            if (cardSelectable == null)
            {
                cardSelectable = GetComponent<Selectable>();
                if (cardSelectable == null)
                {
                    cardSelectable = gameObject.AddComponent<Selectable>();
                    cardSelectable.transition = Selectable.Transition.None;
                }
            }

            var focusTarget = GetComponent<ControllerFocusTarget>();
            if (focusTarget == null)
            {
                focusTarget = gameObject.AddComponent<ControllerFocusTarget>();
                focusTarget.ConfigureVisual(ControllerFocusFrameStyle.RoundedRect, new Vector4(4f, 4f, 4f, 4f), true, ControllerArrowSide.Left);
                focusTarget.SetConfirmPrompt(string.Empty, hide: true);
            }
        }

        public void Bind(string pokemonName, StatBucket stats)
        {
            var info = ProfileCharacterLookup.ResolveCharacterByName(pokemonName);

            if (pokemonNameText != null)
            {
                pokemonNameText.text = info != null && !string.IsNullOrEmpty(info.pokemonName)
                    ? info.pokemonName
                    : pokemonName;
            }

            if (portraitImage != null)
            {
                Sprite sprite = null;
                if (info != null)
                {
                    sprite = info.portrait != null ? info.portrait : info.icon;
                }

                portraitImage.sprite = sprite;
                portraitImage.enabled = sprite != null;
                portraitImage.preserveAspect = info == null || info.portrait == null;
            }

            if (portraitBackdrop != null && info != null)
            {
                portraitBackdrop.color = GetClassColor(info.pClass);
            }

            if (totalBattlesValueText != null)
            {
                totalBattlesValueText.text = ProfileCharacterLookup.FormatCount(stats != null ? stats.matchesPlayed : 0);
            }

            if (winRateValueText != null)
            {
                winRateValueText.text = ProfileCharacterLookup.FormatWinRateWhole(stats);
            }
        }

        private static Color GetClassColor(PokemonClass pClass)
        {
            switch (pClass)
            {
                case PokemonClass.Attacker: return new Color(0.86f, 0.30f, 0.16f, 1f);
                case PokemonClass.Defender: return new Color(0.42f, 0.78f, 0.22f, 1f);
                case PokemonClass.Supporter: return new Color(0.92f, 0.72f, 0.24f, 1f);
                case PokemonClass.AllRounder: return new Color(0.62f, 0.30f, 0.78f, 1f);
                case PokemonClass.Speedster: return new Color(0.18f, 0.56f, 0.88f, 1f);
                default: return new Color(0.30f, 0.26f, 0.52f, 1f);
            }
        }
    }
}
