using System;
using System.Collections.Generic;
using JSAM;
using TMPro;
using Unite.Statistics;
using Unite.UI.ControllerNavigation;
using Unite.UI.LobbyNavigation;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Unite.UI.PlayerProfile
{
    public class ProfileBattleDataPanelUI : MonoBehaviour, ILobbyBackHandler, IControllerActionProvider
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
        private ControllerNavigationGroup matchListGroup;
        private ControllerMenuScope filterPopupScope;
        private Selectable sidebarEscapeTarget;
        private bool wired;

        /// <summary>
        /// Invoked when a player clicks a recorded match row.
        /// Future match-detail viewing (after Settlement UI refactoring) can subscribe directly here.
        /// </summary>
        public event Action<MatchHistoryEntry> OnMatchSelected;

        public MatchHistoryEntry SelectedMatch => selectedRow != null ? selectedRow.Entry : null;
        public BattleDataFilterKind ActiveFilter => activeFilter;
        public bool IsFilterPopupOpen => filterPopupRoot != null && filterPopupRoot.activeInHierarchy;
        public Transform FilterPopupFocusRoot => IsFilterPopupOpen ? filterPopupRoot.transform : null;

        public void SetSidebarEscapeTarget(Selectable sidebarTab)
        {
            sidebarEscapeTarget = sidebarTab;
            if (matchListGroup != null)
            {
                matchListGroup.SetEscapeTargets(left: sidebarEscapeTarget);
            }
        }

        public Selectable GetPrimaryContentSelectable()
        {
            if (selectedRow != null && selectedRow.gameObject.activeInHierarchy && selectedRow.Button != null)
            {
                return selectedRow.Button;
            }

            for (int i = 0; i < spawnedRows.Count; i++)
            {
                if (spawnedRows[i] != null && spawnedRows[i].gameObject.activeInHierarchy && spawnedRows[i].Button != null)
                {
                    return spawnedRows[i].Button;
                }
            }

            return null;
        }

        public bool TryHandleBack()
        {
            if (!IsFilterPopupOpen) return false;
            if (AudioManager.Instance != null)
            {
                AudioManager.PlaySound(DefaultAudioSounds.Home_ui_back_01);
            }
            CloseFilterPopup();
            return true;
        }

        public void CollectControllerPrompts(List<ControllerPromptEntry> prompts, GameObject selectedObject)
        {
            var parentScope = GetComponentInParent<ControllerMenuScope>();
            if (parentScope != null && !parentScope.ShouldUseCodeFallbackActions()) return;
            if (IsFilterPopupOpen) return;
            if (filterToggleButton != null && filterToggleButton.gameObject.activeInHierarchy && filterToggleButton.IsInteractable())
            {
                prompts.Add(new ControllerPromptEntry(ControllerPromptButton.ActionX, "Filter", 30));
            }
        }

        public bool TryHandleControllerAction(ControllerPromptButton button, GameObject selectedObject)
        {
            var parentScope = GetComponentInParent<ControllerMenuScope>();
            if (parentScope != null && !parentScope.ShouldUseCodeFallbackActions()) return false;
            if (IsFilterPopupOpen) return false;
            if (button == ControllerPromptButton.ActionX && filterToggleButton != null &&
                filterToggleButton.gameObject.activeInHierarchy && filterToggleButton.IsInteractable())
            {
                ToggleFilterPopup();
                return true;
            }
            return false;
        }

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
                var filterNav = filterToggleButton.navigation;
                filterNav.mode = Navigation.Mode.None;
                filterToggleButton.navigation = filterNav;
                GetComponentInParent<ControllerMenuScope>()?.RegisterControllerOnlySelectable(filterToggleButton);
            }

            if (filterPopupBackdrop != null)
            {
                filterPopupBackdrop.onClick.AddListener(CloseFilterPopup);
                var nav = filterPopupBackdrop.navigation;
                nav.mode = Navigation.Mode.None;
                filterPopupBackdrop.navigation = nav;
            }

            if (filterPopupRoot != null)
            {
                filterPopupScope = filterPopupRoot.GetComponent<ControllerMenuScope>();
                if (filterPopupScope == null)
                {
                    filterPopupScope = filterPopupRoot.AddComponent<ControllerMenuScope>();
                    filterPopupScope.Configure(
                        name: "BattleDataFilterPopup",
                        scopePriority: 20,
                        cancelLabel: "Back",
                        showCancel: true,
                        handleCancel: true,
                        rememberSelection: false,
                        confine: true);
                }

                filterPopupScope.ExcludeFromAutoFocus(filterPopupBackdrop);
                filterPopupScope.SetRuntimeCancelHandler(TryHandleBack, () => IsFilterPopupOpen, "Back");
                filterPopupScope.SetDefaultSelectableProvider(GetActiveFilterButton);
            }

            if (filterOptions != null)
            {
                for (int i = 0; i < filterOptions.Length; i++)
                {
                    var opt = filterOptions[i];
                    if (opt.button == null) continue;
                    var capturedKind = opt.filterKind;
                    opt.button.onClick.AddListener(() => SelectFilter(capturedKind));

                    var focusTarget = opt.button.GetComponent<ControllerFocusTarget>();
                    if (focusTarget == null)
                    {
                        focusTarget = opt.button.gameObject.AddComponent<ControllerFocusTarget>();
                        focusTarget.ConfigureVisual(ControllerFocusFrameStyle.Pill, new Vector4(4f, 4f, 4f, 4f), true, ControllerArrowSide.Left);
                    }
                }

                WireFilterOptionNavigation();
            }

            if (matchListContent != null)
            {
                matchListGroup = matchListContent.GetComponent<ControllerNavigationGroup>();
                if (matchListGroup == null)
                {
                    matchListGroup = matchListContent.gameObject.AddComponent<ControllerNavigationGroup>();
                    matchListGroup.Configure(ControllerNavigationGroupLayout.VerticalList, wrapH: false, wrapV: false);
                }
                matchListGroup.SetEscapeTargets(left: sidebarEscapeTarget);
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
                ControllerNavigationManager.Instance?.RequestFocusRefresh();
            }
        }

        private void CloseFilterPopup()
        {
            if (filterPopupRoot != null && filterPopupRoot.activeSelf)
            {
                filterPopupRoot.SetActive(false);
                ControllerNavigationManager.Instance?.RequestFocusRefresh();
            }
        }

        private Selectable GetActiveFilterButton()
        {
            if (filterOptions == null) return null;
            for (int i = 0; i < filterOptions.Length; i++)
            {
                if (filterOptions[i].filterKind == activeFilter && filterOptions[i].button != null)
                {
                    return filterOptions[i].button;
                }
            }

            return filterOptions.Length > 0 ? filterOptions[0].button : null;
        }

        private void WireFilterOptionNavigation()
        {
            if (filterOptions == null || filterOptions.Length == 0) return;
            for (int i = 0; i < filterOptions.Length; i++)
            {
                var btn = filterOptions[i].button;
                if (btn == null) continue;
                var nav = new Navigation
                {
                    mode = Navigation.Mode.Explicit,
                    selectOnUp = filterOptions[(i - 1 + filterOptions.Length) % filterOptions.Length].button,
                    selectOnDown = filterOptions[(i + 1) % filterOptions.Length].button
                };
                btn.navigation = nav;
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

                // Shared ControllerFocusOverlay renders the scalable NS frame + DOTween arrow.
                if (opt.selectedOutline != null && opt.selectedOutline.activeSelf)
                    opt.selectedOutline.SetActive(false);

                if (opt.pointerArrow != null && opt.pointerArrow.activeSelf)
                    opt.pointerArrow.SetActive(false);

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

                row.Bind(matches[i], (i % 2) == 1, HandleRowClicked, HandleRowFocused);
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

            if (matchListGroup != null)
            {
                matchListGroup.SetEscapeTargets(left: sidebarEscapeTarget);
                matchListGroup.RebuildNavigation();
            }

            if (matchListScrollRect != null)
            {
                matchListScrollRect.verticalNormalizedPosition = 1f;
            }
        }

        private void HandleRowFocused(ProfileMatchHistoryItemUI focusedRow)
        {
            if (focusedRow == null || selectedRow == focusedRow) return;
            if (selectedRow != null)
            {
                selectedRow.SetSelected(false);
            }
            selectedRow = focusedRow;
            selectedRow.SetSelected(true);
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
