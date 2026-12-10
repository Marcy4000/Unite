using System.Collections.Generic;
using Unite.Statistics;
using Unite.UI.ControllerNavigation;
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
        private ControllerNavigationGroup gridGroup;
        private Selectable sidebarEscapeTarget;

        public void SetSidebarEscapeTarget(Selectable sidebarTab)
        {
            sidebarEscapeTarget = sidebarTab;
            if (gridGroup != null)
            {
                gridGroup.SetEscapeTargets(left: sidebarEscapeTarget);
            }
        }

        public Selectable GetPrimaryContentSelectable()
        {
            for (int i = 0; i < spawnedCards.Count; i++)
            {
                if (spawnedCards[i] != null && spawnedCards[i].gameObject.activeInHierarchy)
                {
                    return spawnedCards[i].Selectable;
                }
            }
            return null;
        }

        private void EnsureGridGroup()
        {
            if (gridGroup != null || gridContent == null) return;
            gridGroup = gridContent.GetComponent<ControllerNavigationGroup>();
            if (gridGroup == null)
            {
                gridGroup = gridContent.gameObject.AddComponent<ControllerNavigationGroup>();
                gridGroup.Configure(ControllerNavigationGroupLayout.Grid, wrapH: false, wrapV: false, columns: 4);
            }
            gridGroup.SetEscapeTargets(left: sidebarEscapeTarget);
        }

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

            EnsureGridGroup();
            if (gridGroup != null)
            {
                gridGroup.SetEscapeTargets(left: sidebarEscapeTarget);
                gridGroup.RebuildNavigation();
            }

            if (gridScrollRect != null)
            {
                gridScrollRect.verticalNormalizedPosition = 1f;
            }
        }
    }
}
