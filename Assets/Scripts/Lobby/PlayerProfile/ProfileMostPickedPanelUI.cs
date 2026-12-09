using System.Collections.Generic;
using Unite.Statistics;
using UnityEngine;
using UnityEngine.UI;

namespace Unite.UI.PlayerProfile
{
    public class ProfileMostPickedPanelUI : MonoBehaviour
    {
        [SerializeField] private Transform gridContent;
        [SerializeField] private ScrollRect gridScrollRect;
        [SerializeField] private ProfilePokemonStatCardUI cardPrefab;
        [SerializeField] private GameObject emptyStateRoot;

        private readonly List<ProfilePokemonStatCardUI> spawnedCards = new List<ProfilePokemonStatCardUI>();

        public void Refresh()
        {
            Refresh(PlayerStatisticsService.Instance.CareerData);
        }

        public void Refresh(CareerStatisticsData data)
        {
            data ??= new CareerStatisticsData();
            data.EnsureInitialized();
            var breakdown = ProfileCharacterLookup.GetFilteredPokemonBreakdown(data, BattleDataFilterKind.All);

            bool hasAny = breakdown.Count > 0;
            if (emptyStateRoot != null)
            {
                emptyStateRoot.SetActive(!hasAny);
            }

            if (gridContent == null || cardPrefab == null) return;

            for (int i = 0; i < breakdown.Count; i++)
            {
                ProfilePokemonStatCardUI card;
                if (i < spawnedCards.Count)
                {
                    card = spawnedCards[i];
                    card.gameObject.SetActive(true);
                }
                else
                {
                    card = Instantiate(cardPrefab, gridContent);
                    spawnedCards.Add(card);
                }

                card.Bind(breakdown[i].Key, breakdown[i].Stats);
            }

            for (int i = breakdown.Count; i < spawnedCards.Count; i++)
            {
                spawnedCards[i].gameObject.SetActive(false);
            }

            if (gridScrollRect != null)
            {
                gridScrollRect.verticalNormalizedPosition = 1f;
            }
        }
    }
}
