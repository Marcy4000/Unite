using System;
using System.Collections.Generic;
using TMPro;
using Unite.Statistics;
using Unite.UI.ControllerNavigation;
using Unite.UI.PlayerProfile;
using UnityEngine;
using UnityEngine.UI;

public class BattleInfoUI : MonoBehaviour, IControllerActionProvider
{
    private static readonly Color VictoryBadgeColor = new Color(1f, 0.78f, 0.16f, 1f);
    private static readonly Color DefeatBadgeColor = new Color(0.32f, 0.60f, 0.92f, 1f);
    private static readonly Color DrawBadgeColor = new Color(0.55f, 0.56f, 0.68f, 1f);

    [SerializeField] private TMP_Text[] blueTeamScore, orangeTeamScore;
    [SerializeField] private Toggle[] menuOptions;
    [SerializeField] private BattleInfoMenuUI[] menuPanels;

    [SerializeField] private bool relativeMode = false;

    [Header("Standalone / Match History Configuration")]
    [SerializeField] private GameObject standaloneBackground;
    [SerializeField] private GameObject matchHeaderRoot;
    [SerializeField] private TMP_Text matchModeMapText;
    [SerializeField] private TMP_Text matchMetaText;
    [SerializeField] private Image matchOutcomeBadge;
    [SerializeField] private TMP_Text matchOutcomeText;
    [SerializeField] private Button closeHeaderButton;
    [SerializeField] private Button continueButton;

    private bool wired;
    private int currentTabIndex;

    public event Action OnClosed;

    public bool RelativeMode
    {
        get => relativeMode;
        set => relativeMode = value;
    }

    private void Awake()
    {
        EnsureWired();
    }

    private void OnEnable()
    {
        SyncToggleVisuals(currentTabIndex);
    }

    private void EnsureWired()
    {
        if (wired) return;
        wired = true;

        if (menuOptions != null)
        {
            for (int i = 0; i < menuOptions.Length; i++)
            {
                if (menuOptions[i] == null) continue;
                int index = i;
                menuOptions[i].onValueChanged.AddListener(isOn =>
                {
                    if (isOn) SetMenuPanel(index);
                });
            }
        }

        if (closeHeaderButton != null)
        {
            closeHeaderButton.onClick.AddListener(ClosePanel);
        }

        if (continueButton != null && continueButton.onClick.GetPersistentEventCount() == 0)
        {
            continueButton.onClick.AddListener(ClosePanel);
        }

        var scope = GetComponent<ControllerMenuScope>();
        if (scope == null)
        {
            scope = gameObject.AddComponent<ControllerMenuScope>();
            scope.Configure(
                name: "BattleInfoOverlay",
                scopePriority: 20,
                cancelButton: closeHeaderButton != null ? closeHeaderButton : continueButton,
                cancelLabel: "Back");
        }

        scope.SetRuntimeCancelHandler(() =>
        {
            if (!gameObject.activeInHierarchy) return false;
            ClosePanel();
            return true;
        }, () => gameObject.activeInHierarchy, "Back");

        scope.RegisterControllerOnlySelectable(closeHeaderButton);
        scope.RegisterControllerOnlySelectable(continueButton);
        scope.RegisterControllerOnlySelectables(menuOptions);
    }

    public void CollectControllerPrompts(List<ControllerPromptEntry> prompts, GameObject selectedObject)
    {
        if (menuOptions != null && menuOptions.Length > 1)
        {
            prompts.Add(new ControllerPromptEntry(ControllerPromptButton.LeftBumper, "Prev Tab", 60));
            prompts.Add(new ControllerPromptEntry(ControllerPromptButton.RightBumper, "Next Tab", 61));
        }
    }

    public bool TryHandleControllerAction(ControllerPromptButton button, GameObject selectedObject)
    {
        if (menuOptions == null || menuOptions.Length <= 1) return false;

        if (button == ControllerPromptButton.LeftBumper)
        {
            SelectTab((currentTabIndex - 1 + menuOptions.Length) % menuOptions.Length);
            return true;
        }

        if (button == ControllerPromptButton.RightBumper)
        {
            SelectTab((currentTabIndex + 1) % menuOptions.Length);
            return true;
        }

        return false;
    }

    public void Initialize(GameResults gameResults)
    {
        var matchData = BattleInfoMatchData.FromLiveLobby(gameResults, relativeMode);
        Initialize(matchData, autoOpen: false);
    }

    public void Initialize(MatchHistoryEntry entry, bool useStandaloneBackground = true, bool autoOpen = true)
    {
        var matchData = BattleInfoMatchData.FromMatchHistoryEntry(entry, useStandaloneBackground);
        Initialize(matchData, autoOpen);
    }

    public void Initialize(BattleInfoMatchData matchData, bool autoOpen = false)
    {
        EnsureWired();

        if (matchData == null)
        {
            ClosePanel();
            return;
        }

        relativeMode = matchData.relativeMode;

        if (standaloneBackground != null)
        {
            standaloneBackground.SetActive(matchData.useStandaloneBackground);
        }

        ConfigureMatchHeader(matchData);

        if (menuPanels != null)
        {
            foreach (var panel in menuPanels)
            {
                if (panel == null) continue;
                panel.relativeMode = relativeMode;
                panel.InitializeMenu(matchData);
            }
        }

        if (matchData.showTeamScores)
        {
            SetScore(matchData.blueTeamScore, matchData.orangeTeamScore);
        }
        else if (matchData.modeKind == MatchModeKind.UniteRoyale)
        {
            string leftLabel = matchData.localPlacement > 0
                ? BattleInfoMatchData.FormatOrdinal(matchData.localPlacement)
                : "YOU";
            SetScoreLabels(leftLabel, "RIVALS");
        }
        else
        {
            SetScoreLabels(string.Empty, string.Empty);
        }

        SelectTab(0);

        if (autoOpen)
        {
            OpenPanel();
        }
        else
        {
            ClosePanel();
        }
    }

    private void ConfigureMatchHeader(BattleInfoMatchData matchData)
    {
        if (matchHeaderRoot == null) return;

        bool showHeader = matchData.useStandaloneBackground;
        matchHeaderRoot.SetActive(showHeader);
        if (!showHeader) return;

        if (matchModeMapText != null)
        {
            string modeLabel = ProfileCharacterLookup.FormatModeKind(matchData.modeKind);
            string mapLabel = string.IsNullOrEmpty(matchData.mapName) ? string.Empty : matchData.mapName;
            bool mapContainsMode = !string.IsNullOrEmpty(mapLabel) &&
                mapLabel.IndexOf(modeLabel, StringComparison.OrdinalIgnoreCase) >= 0;
            if (string.IsNullOrEmpty(mapLabel))
                matchModeMapText.text = modeLabel;
            else if (mapContainsMode)
                matchModeMapText.text = mapLabel;
            else
                matchModeMapText.text = $"{modeLabel} · {mapLabel}";
        }

        if (matchMetaText != null)
        {
            string lobbyLabel = matchData.lobbyKind == MatchLobbyKind.Matchmaking ? "Matchmaking" : "Custom";
            string dateLabel = ProfileCharacterLookup.FormatTimestamp(matchData.timestampUtcSeconds);
            int mins = Mathf.FloorToInt(matchData.matchDurationSeconds / 60f);
            int secs = Mathf.FloorToInt(matchData.matchDurationSeconds % 60f);
            string durLabel = matchData.matchDurationSeconds > 0f ? $" · {mins:00}:{secs:00}" : string.Empty;
            matchMetaText.text = $"{lobbyLabel} · {dateLabel}{durLabel}";
        }

        if (matchOutcomeText != null)
        {
            string text;
            Color badgeColor;
            if (matchData.modeKind == MatchModeKind.UniteRoyale && matchData.localPlacement > 0)
            {
                text = $"{BattleInfoMatchData.FormatOrdinal(matchData.localPlacement)} PLACE";
                badgeColor = matchData.localPlacement <= 2 ? VictoryBadgeColor : DefeatBadgeColor;
            }
            else
            {
                switch (matchData.localOutcome)
                {
                    case MatchOutcome.Win:
                        text = "VICTORY";
                        badgeColor = VictoryBadgeColor;
                        break;
                    case MatchOutcome.Loss:
                        text = "DEFEAT";
                        badgeColor = DefeatBadgeColor;
                        break;
                    case MatchOutcome.Draw:
                        text = "DRAW";
                        badgeColor = DrawBadgeColor;
                        break;
                    default:
                        text = "MATCH";
                        badgeColor = DrawBadgeColor;
                        break;
                }
            }

            matchOutcomeText.text = text;
            matchOutcomeText.color = badgeColor == VictoryBadgeColor
                ? new Color(0.14f, 0.09f, 0.25f, 1f)
                : Color.white;

            if (matchOutcomeBadge != null)
            {
                matchOutcomeBadge.color = badgeColor;
            }
        }
    }

    public void SetScore(int blueScore, int orangeScore)
    {
        SetScoreLabels(blueScore.ToString(), orangeScore.ToString());
    }

    public void SetScoreLabels(string blueLabel, string orangeLabel)
    {
        if (blueTeamScore != null)
        {
            foreach (var score in blueTeamScore)
            {
                if (score != null) score.text = blueLabel ?? string.Empty;
            }
        }

        if (orangeTeamScore != null)
        {
            foreach (var score in orangeTeamScore)
            {
                if (score != null) score.text = orangeLabel ?? string.Empty;
            }
        }
    }

    public void SelectTab(int index)
    {
        if (menuOptions != null && menuOptions.Length > 0)
        {
            index = Mathf.Clamp(index, 0, menuOptions.Length - 1);
        }
        else
        {
            index = 0;
        }

        currentTabIndex = index;
        SyncToggleVisuals(index);
        SetMenuPanel(index);
    }

    private void SyncToggleVisuals(int index)
    {
        if (menuOptions == null) return;
        for (int i = 0; i < menuOptions.Length; i++)
        {
            var toggle = menuOptions[i];
            if (toggle == null) continue;
            bool isOn = i == index;
            toggle.SetIsOnWithoutNotify(isOn);
            if (toggle.graphic != null)
            {
                toggle.graphic.canvasRenderer.SetAlpha(isOn ? 1f : 0f);
            }
        }
    }

    public void SetMenuPanel(int index)
    {
        currentTabIndex = index;
        if (menuPanels == null) return;
        for (int i = 0; i < menuPanels.Length; i++)
        {
            if (menuPanels[i] != null)
            {
                menuPanels[i].gameObject.SetActive(i == index);
            }
        }
    }

    public void OpenPanel()
    {
        gameObject.SetActive(true);
        SyncToggleVisuals(currentTabIndex);
    }

    public void ClosePanel()
    {
        bool wasActive = gameObject.activeSelf;
        gameObject.SetActive(false);
        if (wasActive)
        {
            OnClosed?.Invoke();
        }
    }
}
