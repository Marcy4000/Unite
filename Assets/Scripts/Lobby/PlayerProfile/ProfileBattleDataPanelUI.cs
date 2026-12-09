using System;
using System.Collections.Generic;
using JSAM;
using TMPro;
using Unite.Statistics;
using UnityEngine;
using UnityEngine.UI;

namespace Unite.UI.PlayerProfile
{
    public class ProfileBattleDataPanelUI : MonoBehaviour
    {
        [Serializable]
        public struct FilterOptionBinding
        {
            public BattleDataFilterKind filterKind;
            public Button button;
            public Image backgroundImage;
            public GameObject selectedOutline;
            public GameObject pointerArrow;
            public TMP_Text labelText;
        }

        private static readonly Color FilterSelectedBg = new Color(1f, 0.82f, 0.22f, 1f);
        private static readonly Color FilterNormalBg = new Color(0.49f, 0.34f, 0.96f, 1f);
        private static readonly Color FilterSelectedText = new Color(0.15f, 0.10f, 0.28f, 1f);

        [Header("Summary Column")]
        [SerializeField] private TMP_Text avgScoreValueText;
        [SerializeField] private TMP_Text totalBattlesValueText;
        [SerializeField] private TMP_Text winRateValueText;

        [Header("Top 3 Most Picked Header")]
        [SerializeField] private GameObject[] topPokemonSlots;
        [SerializeField] private Image[] topPokemonIcons;

        [Header("Filter Controls")]
        [SerializeField] private Button filterToggleButton;
        [SerializeField] private TMP_Text filterLabelText;
        [SerializeField] private GameObject filterPopupRoot;
        [SerializeField] private Button filterPopupBackdrop;
        [SerializeField] private FilterOptionBinding[] filterOptions;

        [Header("Match List")]
        [SerializeField] private Transform matchListContent;
        [SerializeField] private ScrollRect matchListScrollRect;
        [SerializeField] private ProfileMatchHistoryItemUI matchItemPrefab;
        [SerializeField] private GameObject emptyStateRoot;

        private readonly List<ProfileMatchHistoryItemUI> spawnedRows = new List<ProfileMatchHistoryItemUI>();
        private BattleDataFilterKind activeFilter = BattleDataFilterKind.All;
        private CareerStatisticsData currentData;
        private ProfileMatchHistoryItemUI selectedRow;
        private bool wired;

        /// <summary>
        /// Invoked when a player clicks a recorded match row.
        /// Future match-detail viewing (after Settlement UI refactoring) can subscribe directly here.
        /// </summary>
        public event Action<MatchHistoryEntry> OnMatchSelected;

        public MatchHistoryEntry SelectedMatch => selectedRow != null ? selectedRow.Entry : null;
        public BattleDataFilterKind ActiveFilter => activeFilter;

        private void Awake()
        {
            EnsureWired();
        }

        private void OnDisable()
        {
            CloseFilterPopup();
        }

        private void EnsureWired()
        {
            if (wired) return;
            wired = true;

            if (filterToggleButton != null)
            {
                filterToggleButton.onClick.AddListener(ToggleFilterPopup);
            }

            if (filterPopupBackdrop != null)
            {
                filterPopupBackdrop.onClick.AddListener(CloseFilterPopup);
            }

            if (filterOptions != null)
            {
                for (int i = 0; i < filterOptions.Length; i++)
                {
                    var opt = filterOptions[i];
                    if (opt.button == null) continue;
                    var capturedKind = opt.filterKind;
                    opt.button.onClick.AddListener(() => SelectFilter(capturedKind));
                }
            }
        }

        public void Refresh()
        {
            Refresh(PlayerStatisticsService.Instance.CareerData, resetFilter: false);
        }

        public void Refresh(CareerStatisticsData data, bool resetFilter = false)
        {
            EnsureWired();
            CloseFilterPopup();
            if (resetFilter)
            {
                activeFilter = BattleDataFilterKind.All;
            }

            currentData = data ?? new CareerStatisticsData();
            currentData.EnsureInitialized();

            UpdateFilterVisuals();
            RefreshSummary(currentData);
            RefreshTopThreePokemon(currentData);
            RefreshMatchHistory(currentData);
        }

        public void ResetFilter()
        {
            activeFilter = BattleDataFilterKind.All;
        }

        public void SelectFilter(BattleDataFilterKind filter)
        {
            activeFilter = filter;
            if (AudioManager.Instance != null)
            {
                AudioManager.PlaySound(DefaultAudioSounds.Play_Home_UI_Commom_02);
            }
            Refresh(currentData ?? PlayerStatisticsService.Instance.CareerData, resetFilter: false);
        }

        private void ToggleFilterPopup()
        {
            if (filterPopupRoot == null) return;
            if (AudioManager.Instance != null)
            {
                AudioManager.PlaySound(DefaultAudioSounds.Play_Home_UI_Commom_02);
            }

            bool nextState = !filterPopupRoot.activeSelf;
            filterPopupRoot.SetActive(nextState);
            if (nextState)
            {
                UpdateFilterVisuals();
            }
        }

        private void CloseFilterPopup()
        {
            if (filterPopupRoot != null && filterPopupRoot.activeSelf)
            {
                filterPopupRoot.SetActive(false);
            }
        }

        private void UpdateFilterVisuals()
        {
            if (filterLabelText != null)
            {
                filterLabelText.text = ProfileCharacterLookup.GetFilterDisplayName(activeFilter);
            }

            if (filterOptions == null) return;
            for (int i = 0; i < filterOptions.Length; i++)
            {
                var opt = filterOptions[i];
                bool isSelected = opt.filterKind == activeFilter;

                if (opt.backgroundImage != null)
                    opt.backgroundImage.color = isSelected ? FilterSelectedBg : FilterNormalBg;

                if (opt.selectedOutline != null)
                    opt.selectedOutline.SetActive(isSelected);

                if (opt.pointerArrow != null)
                    opt.pointerArrow.SetActive(isSelected);

                if (opt.labelText != null)
                    opt.labelText.color = isSelected ? FilterSelectedText : Color.white;
            }
        }

        private void RefreshSummary(CareerStatisticsData data)
        {
            var bucket = ProfileCharacterLookup.QueryFilteredStats(data, activeFilter);

            if (avgScoreValueText != null)
                avgScoreValueText.text = ProfileCharacterLookup.FormatAverageScore(bucket);

            if (totalBattlesValueText != null)
                totalBattlesValueText.text = ProfileCharacterLookup.FormatCount(bucket.matchesPlayed);

            if (winRateValueText != null)
                winRateValueText.text = ProfileCharacterLookup.FormatWinRateDetailed(bucket);
        }

        private void RefreshTopThreePokemon(CareerStatisticsData data)
        {
            if (topPokemonIcons == null || topPokemonIcons.Length == 0) return;

            var breakdown = ProfileCharacterLookup.GetFilteredPokemonBreakdown(data, activeFilter);

            for (int i = 0; i < topPokemonIcons.Length; i++)
            {
                bool hasEntry = i < breakdown.Count;
                Sprite sprite = null;

                if (hasEntry)
                {
                    var info = ProfileCharacterLookup.ResolveCharacterByName(breakdown[i].Key);
                    if (info != null)
                    {
                        sprite = info.icon != null ? info.icon : info.portrait;
                    }
                }

                if (topPokemonSlots != null && i < topPokemonSlots.Length && topPokemonSlots[i] != null)
                {
                    topPokemonSlots[i].SetActive(hasEntry);
                }

                if (topPokemonIcons[i] != null)
                {
                    topPokemonIcons[i].sprite = sprite;
                    topPokemonIcons[i].enabled = hasEntry && sprite != null;
                }
            }
        }

        private void RefreshMatchHistory(CareerStatisticsData data)
        {
            var matches = ProfileCharacterLookup.GetFilteredRecentMatches(data, activeFilter);
            selectedRow = null;

            bool hasMatches = matches.Count > 0;
            if (emptyStateRoot != null)
            {
                emptyStateRoot.SetActive(!hasMatches);
            }

            if (matchListContent == null || matchItemPrefab == null) return;

            for (int i = 0; i < matches.Count; i++)
            {
                ProfileMatchHistoryItemUI row;
                if (i < spawnedRows.Count)
                {
                    row = spawnedRows[i];
                    row.gameObject.SetActive(true);
                }
                else
                {
                    row = Instantiate(matchItemPrefab, matchListContent);
                    spawnedRows.Add(row);
                }

                row.Bind(matches[i], (i % 2) == 1, HandleRowClicked);
            }

            for (int i = matches.Count; i < spawnedRows.Count; i++)
            {
                spawnedRows[i].gameObject.SetActive(false);
            }

            if (hasMatches && spawnedRows.Count > 0)
            {
                selectedRow = spawnedRows[0];
                selectedRow.SetSelected(true);
            }

            if (matchListScrollRect != null)
            {
                matchListScrollRect.verticalNormalizedPosition = 1f;
            }
        }

        private void HandleRowClicked(ProfileMatchHistoryItemUI clickedRow)
        {
            if (clickedRow == null) return;

            if (selectedRow != null && selectedRow != clickedRow)
            {
                selectedRow.SetSelected(false);
            }

            selectedRow = clickedRow;
            selectedRow.SetSelected(true);

            if (AudioManager.Instance != null)
            {
                AudioManager.PlaySound(DefaultAudioSounds.Play_Home_UI_Commom_02);
            }

            OnMatchSelected?.Invoke(clickedRow.Entry);
        }
    }
}
