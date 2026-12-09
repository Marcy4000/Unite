using JSAM;
using Unite.Statistics;
using UnityEngine;
using UnityEngine.UI;

namespace Unite.UI.PlayerProfile
{
    public class PlayerProfileMenuUI : MonoBehaviour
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

        public ProfileOverviewPanelUI OverviewPanel => overviewPanel;
        public ProfileBattleDataPanelUI BattleDataPanel => battleDataPanel;
        public ProfileMostPickedPanelUI MostPickedPanel => mostPickedPanel;

        private void Awake()
        {
            EnsureWired();
        }

        private void OnEnable()
        {
            EnsureWired();
            CloseMatchDetailOverlays();
            PlayerStatisticsService.Instance.OnCareerStatsUpdated += HandleCareerStatsUpdated;
            SelectTab(TabProfile, playSound: false);
        }

        private void OnDisable()
        {
            CloseMatchDetailOverlays();
            PlayerStatisticsService.Instance.OnCareerStatsUpdated -= HandleCareerStatsUpdated;
        }

        private void EnsureWired()
        {
            if (wired) return;
            wired = true;

            if (backButton != null)
            {
                backButton.onClick.AddListener(HandleBackClicked);
            }

            if (overviewPanel != null)
            {
                overviewPanel.BindEditAction(HandleEditCardClicked);
            }

            if (battleDataPanel != null)
            {
                battleDataPanel.OnMatchSelected += HandleMatchSelected;
            }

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
            }
        }

        public void Open(int initialTabIndex = TabProfile)
        {
            EnsureWired();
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

            if (overviewPanel != null)
            {
                bool active = tabIndex == TabProfile;
                overviewPanel.gameObject.SetActive(active);
                if (active) overviewPanel.Refresh();
            }

            if (battleDataPanel != null)
            {
                bool active = tabIndex == TabBattleData;
                battleDataPanel.gameObject.SetActive(active);
                if (active) battleDataPanel.Refresh();
            }

            if (mostPickedPanel != null)
            {
                bool active = tabIndex == TabMostPicked;
                mostPickedPanel.gameObject.SetActive(active);
                if (active) mostPickedPanel.Refresh();
            }
        }

        private void HandleCareerStatsUpdated(CareerStatisticsData _)
        {
            if (!isActiveAndEnabled) return;
            ApplyTabState(currentTabIndex, playSound: false);
        }

        private void HandleBackClicked()
        {
            if (AudioManager.Instance != null)
            {
                AudioManager.PlaySound(DefaultAudioSounds.Game_ui_cancel_01);
            }

            if (mainMenuUI != null)
            {
                mainMenuUI.ShowMainMenuUI();
            }
            else
            {
                gameObject.SetActive(false);
            }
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
