using System;
using System.Collections.Generic;
using JSAM;
using Unite.Statistics;
using Unite.UI.ControllerNavigation;
using Unite.UI.LobbyNavigation;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Unite.UI.PlayerProfile
{
    public class PlayerProfileMenuUI : MonoBehaviour, ILobbyBackHandler, ILobbyFocusProvider, IControllerActionProvider
    {
        public const int TabProfile = 0;
        public const int TabBattleData = 1;
        public const int TabMostPicked = 2;

        [Header("Navigation")]
        [SerializeField] private MainMenuUI mainMenuUI;
        [SerializeField] private Button backButton;

        [Header("Sidebar Tabs")]
        [SerializeField] private ToggleGroup sidebarToggleGroup;
        [SerializeField] private ProfileTabButton[] tabButtons;

        [Header("Submenus")]
        [SerializeField] private ProfileOverviewPanelUI overviewPanel;
        [SerializeField] private ProfileBattleDataPanelUI battleDataPanel;
        [SerializeField] private ProfileMostPickedPanelUI mostPickedPanel;

        [Header("Match Detail Overlays")]
        [SerializeField] private BattleInfoUI matchBattleInfoUI;
        [SerializeField] private RacingBattleInfoUI matchRacingInfoUI;

        private int currentTabIndex = TabProfile;
        private bool wired;
        private bool suppressTabSound;
        private bool suppressOnEnableInit;
        private bool subscribedToLocalStats;
        private PlayerProfileViewData activeData;
        private Action onBackOverride;
        private ControllerMenuScope profileScope;

        public ProfileOverviewPanelUI OverviewPanel => overviewPanel;
        public ProfileBattleDataPanelUI BattleDataPanel => battleDataPanel;
        public ProfileMostPickedPanelUI MostPickedPanel => mostPickedPanel;
        public bool IsViewingRemotePlayer => activeData != null && !activeData.IsLocalPlayer;
        public bool HasOpenMatchDetailOverlay =>
            (matchBattleInfoUI != null && matchBattleInfoUI.gameObject.activeSelf) ||
            (matchRacingInfoUI != null && matchRacingInfoUI.gameObject.activeSelf);

        private void Awake()
        {
            EnsureWired();
        }

        private void OnEnable()
        {
            EnsureWired();
            if (suppressOnEnableInit) return;

            activeData = PlayerProfileViewData.ForLocalPlayer(mainMenuUI != null);
            onBackOverride = null;
            CloseMatchDetailOverlays();
            if (battleDataPanel != null) battleDataPanel.ResetFilter();
            UpdateLocalStatsSubscription(true);
            SelectTab(TabProfile, playSound: false);
        }

        private void OnDisable()
        {
            CloseMatchDetailOverlays();
            UpdateLocalStatsSubscription(false);
            activeData = null;
            onBackOverride = null;
        }

        private void UpdateLocalStatsSubscription(bool subscribe)
        {
            if (subscribe == subscribedToLocalStats) return;
            subscribedToLocalStats = subscribe;
            if (subscribe)
            {
                PlayerStatisticsService.Instance.OnCareerStatsUpdated += HandleCareerStatsUpdated;
            }
            else
            {
                PlayerStatisticsService.Instance.OnCareerStatsUpdated -= HandleCareerStatsUpdated;
            }
        }

        private void EnsureWired()
        {
            if (wired) return;
            wired = true;

            if (backButton != null)
            {
                backButton.onClick.AddListener(HandleBackClicked);
            }

            profileScope = GetComponent<ControllerMenuScope>();
            if (profileScope == null)
            {
                profileScope = gameObject.AddComponent<ControllerMenuScope>();
                profileScope.Configure(
                    name: "PlayerProfile",
                    scopePriority: 15,
                    cancelButton: backButton,
                    cancelLabel: "Back",
                    showCancel: true,
                    handleCancel: true,
                    rememberSelection: true,
                    confine: true);
            }

            if (matchBattleInfoUI != null && matchBattleInfoUI.GetComponent<ControllerMenuScope>() == null)
            {
                var detailScope = matchBattleInfoUI.gameObject.AddComponent<ControllerMenuScope>();
                detailScope.Configure(name: "MatchBattleDetail", scopePriority: 30, cancelLabel: "Back");
                detailScope.SetRuntimeCancelHandler(TryHandleBack, () => HasOpenMatchDetailOverlay, "Back");
            }

            if (matchRacingInfoUI != null && matchRacingInfoUI.GetComponent<ControllerMenuScope>() == null)
            {
                var racingScope = matchRacingInfoUI.gameObject.AddComponent<ControllerMenuScope>();
                racingScope.Configure(name: "MatchRacingDetail", scopePriority: 30, cancelLabel: "Back");
                racingScope.SetRuntimeCancelHandler(TryHandleBack, () => HasOpenMatchDetailOverlay, "Back");
            }

            if (overviewPanel != null)
            {
                overviewPanel.BindEditAction(HandleEditCardClicked);
                profileScope.RegisterControllerOnlySelectable(overviewPanel.EditCardButton);
            }

            if (battleDataPanel != null)
            {
                battleDataPanel.OnMatchSelected += HandleMatchSelected;
            }

            profileScope.RegisterControllerOnlySelectable(backButton);

            if (tabButtons != null)
            {
                for (int i = 0; i < tabButtons.Length; i++)
                {
                    var tab = tabButtons[i];
                    if (tab == null || tab.Toggle == null) continue;

                    if (sidebarToggleGroup != null)
                    {
                        tab.Toggle.group = sidebarToggleGroup;
                    }

                    int capturedIndex = i;
                    tab.BindFocusHandler(() =>
                    {
                        if (currentTabIndex != capturedIndex)
                        {
                            SelectTab(capturedIndex, playSound: true);
                        }
                    });
                    tab.Toggle.onValueChanged.AddListener(isOn =>
                    {
                        if (isOn)
                        {
                            OnTabSelected(capturedIndex);
                        }
                        else
                        {
                            tab.SetSelectedVisual(false);
                        }
                    });
                }

                WireSidebarTabNavigation();
            }
        }

        public void Open(int initialTabIndex = TabProfile)
        {
            Open(PlayerProfileViewData.ForLocalPlayer(mainMenuUI != null), null, initialTabIndex);
        }

        public void Open(PlayerProfileViewData profileData, Action onBack = null, int initialTabIndex = TabProfile)
        {
            EnsureWired();
            activeData = profileData ?? PlayerProfileViewData.ForLocalPlayer(mainMenuUI != null);
            onBackOverride = onBack;

            if (battleDataPanel != null)
            {
                battleDataPanel.ResetFilter();
            }

            if (!gameObject.activeSelf)
            {
                suppressOnEnableInit = true;
                gameObject.SetActive(true);
                suppressOnEnableInit = false;
            }

            CloseMatchDetailOverlays();
            UpdateLocalStatsSubscription(activeData.IsLocalPlayer);
            SelectTab(initialTabIndex, playSound: false);
        }

        public void SelectTab(int tabIndex, bool playSound = true)
        {
            if (tabButtons == null || tabButtons.Length == 0) return;
            tabIndex = Mathf.Clamp(tabIndex, 0, tabButtons.Length - 1);

            suppressTabSound = !playSound;
            if (tabButtons[tabIndex] != null && tabButtons[tabIndex].Toggle != null)
            {
                tabButtons[tabIndex].Toggle.SetIsOnWithoutNotify(true);
                for (int i = 0; i < tabButtons.Length; i++)
                {
                    if (i != tabIndex && tabButtons[i] != null && tabButtons[i].Toggle != null)
                    {
                        tabButtons[i].Toggle.SetIsOnWithoutNotify(false);
                    }
                }
            }

            ApplyTabState(tabIndex, playSound);
            suppressTabSound = false;
        }

        private void OnTabSelected(int tabIndex)
        {
            ApplyTabState(tabIndex, !suppressTabSound);
        }

        private void ApplyTabState(int tabIndex, bool playSound)
        {
            currentTabIndex = tabIndex;
            CloseMatchDetailOverlays();

            if (playSound && AudioManager.Instance != null)
            {
                AudioManager.PlaySound(DefaultAudioSounds.Play_Home_UI_Commom_02);
            }

            if (tabButtons != null)
            {
                for (int i = 0; i < tabButtons.Length; i++)
                {
                    if (tabButtons[i] != null)
                    {
                        tabButtons[i].SetSelectedVisual(i == tabIndex);
                    }
                }
            }

            var data = activeData ?? PlayerProfileViewData.ForLocalPlayer(mainMenuUI != null);

            if (overviewPanel != null)
            {
                bool active = tabIndex == TabProfile;
                overviewPanel.gameObject.SetActive(active);
                if (active) overviewPanel.Refresh(data);
            }

            if (battleDataPanel != null)
            {
                bool active = tabIndex == TabBattleData;
                battleDataPanel.gameObject.SetActive(active);
                if (active) battleDataPanel.Refresh(data.CareerData, resetFilter: false);
            }

            if (mostPickedPanel != null)
            {
                bool active = tabIndex == TabMostPicked;
                mostPickedPanel.gameObject.SetActive(active);
                if (active) mostPickedPanel.Refresh(data.CareerData);
            }

            RefreshDirectionalFlow();
        }

        private void WireSidebarTabNavigation()
        {
            if (tabButtons == null || tabButtons.Length == 0) return;

            for (int i = 0; i < tabButtons.Length; i++)
            {
                var tab = tabButtons[i];
                if (tab == null || tab.Toggle == null) continue;

                var nav = new Navigation
                {
                    mode = Navigation.Mode.Explicit,
                    selectOnUp = i > 0 ? tabButtons[i - 1]?.Toggle : tabButtons[tabButtons.Length - 1]?.Toggle,
                    selectOnDown = i < tabButtons.Length - 1 ? tabButtons[i + 1]?.Toggle : tabButtons[0]?.Toggle
                };
                tab.Toggle.navigation = nav;
            }
        }

        private void RefreshDirectionalFlow()
        {
            Selectable activeTabToggle = GetActiveTabToggle();
            Selectable contentEntry = GetActiveTabContentSelectable();

            if (tabButtons != null)
            {
                for (int i = 0; i < tabButtons.Length; i++)
                {
                    if (tabButtons[i]?.Toggle == null) continue;
                    var nav = tabButtons[i].Toggle.navigation;
                    nav.mode = Navigation.Mode.Explicit;
                    nav.selectOnRight = contentEntry;
                    tabButtons[i].Toggle.navigation = nav;
                }
            }

            if (battleDataPanel != null)
            {
                battleDataPanel.SetSidebarEscapeTarget(activeTabToggle);
            }

            if (mostPickedPanel != null)
            {
                mostPickedPanel.SetSidebarEscapeTarget(activeTabToggle);
            }
        }

        private Selectable GetActiveTabToggle()
        {
            if (tabButtons != null && currentTabIndex >= 0 && currentTabIndex < tabButtons.Length)
            {
                return tabButtons[currentTabIndex]?.Toggle;
            }
            return null;
        }

        private Selectable GetActiveTabContentSelectable()
        {
            switch (currentTabIndex)
            {
                case TabProfile:
                    return null; // Edit Card is triggered via Y shortcut (no redundant stick navigation).
                case TabBattleData:
                    return battleDataPanel != null ? battleDataPanel.GetPrimaryContentSelectable() : null;
                case TabMostPicked:
                    return mostPickedPanel != null ? mostPickedPanel.GetPrimaryContentSelectable() : null;
                default:
                    return null;
            }
        }

        public void CollectControllerPrompts(List<ControllerPromptEntry> prompts, GameObject selectedObject)
        {
            if (profileScope != null && !profileScope.ShouldUseCodeFallbackActions()) return;
            if (HasOpenMatchDetailOverlay) return;
            if (battleDataPanel != null && battleDataPanel.IsFilterPopupOpen) return;

            if (currentTabIndex == TabProfile && overviewPanel != null && overviewPanel.CanEditCard)
            {
                prompts.Add(new ControllerPromptEntry(ControllerPromptButton.ActionY, "Edit Card", 25));
            }
        }

        public bool TryHandleControllerAction(ControllerPromptButton button, GameObject selectedObject)
        {
            if (profileScope != null && !profileScope.ShouldUseCodeFallbackActions()) return false;
            if (HasOpenMatchDetailOverlay) return false;
            if (battleDataPanel != null && battleDataPanel.IsFilterPopupOpen) return false;

            if (button == ControllerPromptButton.ActionY && currentTabIndex == TabProfile &&
                overviewPanel != null && overviewPanel.CanEditCard)
            {
                overviewPanel.TriggerEditCard();
                return true;
            }

            return false;
        }

        private void FocusActiveTab()
        {
            var tab = GetActiveTabToggle();
            if (tab != null && EventSystem.current != null)
            {
                EventSystem.current.SetSelectedGameObject(tab.gameObject);
            }
        }

        private void HandleCareerStatsUpdated(CareerStatisticsData _)
        {
            if (!isActiveAndEnabled) return;
            if (activeData != null && !activeData.IsLocalPlayer) return;

            bool allowEdit = activeData != null ? activeData.AllowEditCard : mainMenuUI != null;
            activeData = PlayerProfileViewData.ForLocalPlayer(allowEdit);
            ApplyTabState(currentTabIndex, playSound: false);
        }

        private void HandleBackClicked()
        {
            if (AudioManager.Instance != null)
            {
                AudioManager.PlaySound(DefaultAudioSounds.Game_ui_cancel_01);
            }

            if (onBackOverride != null)
            {
                var callback = onBackOverride;
                callback.Invoke();
                return;
            }

            if (mainMenuUI != null)
            {
                mainMenuUI.NavigateBack();
            }
            else
            {
                gameObject.SetActive(false);
            }
        }

        public bool TryHandleBack()
        {
            if (battleDataPanel != null && battleDataPanel.TryHandleBack())
            {
                return true;
            }

            if (!HasOpenMatchDetailOverlay) return false;

            if (AudioManager.Instance != null)
            {
                AudioManager.PlaySound(DefaultAudioSounds.Game_ui_cancel_01);
            }

            CloseMatchDetailOverlays();
            return true;
        }

        public Transform ActiveFocusRoot
        {
            get
            {
                if (matchBattleInfoUI != null && matchBattleInfoUI.gameObject.activeInHierarchy)
                {
                    return matchBattleInfoUI.transform;
                }

                if (matchRacingInfoUI != null && matchRacingInfoUI.gameObject.activeInHierarchy)
                {
                    return matchRacingInfoUI.transform;
                }

                if (battleDataPanel != null && battleDataPanel.IsFilterPopupOpen)
                {
                    return battleDataPanel.FilterPopupFocusRoot;
                }

                return transform;
            }
        }

        public Selectable GetDefaultSelectable()
        {
            if (HasOpenMatchDetailOverlay) return null;

            if (tabButtons != null && currentTabIndex >= 0 && currentTabIndex < tabButtons.Length &&
                tabButtons[currentTabIndex] != null && tabButtons[currentTabIndex].Toggle != null &&
                tabButtons[currentTabIndex].Toggle.gameObject.activeInHierarchy &&
                tabButtons[currentTabIndex].Toggle.IsInteractable())
            {
                return tabButtons[currentTabIndex].Toggle;
            }

            return backButton;
        }

        private void HandleMatchSelected(MatchHistoryEntry entry)
        {
            if (entry == null) return;

            CloseMatchDetailOverlays();

            if (entry.context.modeKind == MatchModeKind.PsyduckRacing)
            {
                if (matchRacingInfoUI != null)
                {
                    matchRacingInfoUI.Initialize(entry, useStandaloneBackground: true, autoOpen: true);
                }
            }
            else
            {
                if (matchBattleInfoUI != null)
                {
                    matchBattleInfoUI.Initialize(entry, useStandaloneBackground: true, autoOpen: true);
                }
            }
        }

        public void CloseMatchDetailOverlays()
        {
            if (matchBattleInfoUI != null && matchBattleInfoUI.gameObject.activeSelf)
            {
                matchBattleInfoUI.ClosePanel();
            }

            if (matchRacingInfoUI != null && matchRacingInfoUI.gameObject.activeSelf)
            {
                matchRacingInfoUI.ClosePanel();
            }
        }

        private void HandleEditCardClicked()
        {
            if (mainMenuUI != null)
            {
                mainMenuUI.ShowTrainerCardEditorMenu();
            }
        }
    }
}
