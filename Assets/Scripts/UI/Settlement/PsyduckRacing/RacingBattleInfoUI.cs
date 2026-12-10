using System;
using System.Collections.Generic;
using TMPro;
using Unite.Statistics;
using Unite.UI.ControllerNavigation;
using Unite.UI.PlayerProfile;
using UnityEngine;
using UnityEngine.UI;

public class RacingBattleInfoUI : MonoBehaviour, IControllerActionProvider
{
    private static readonly Color VictoryBadgeColor = new Color(1f, 0.78f, 0.16f, 1f);
    private static readonly Color DefeatBadgeColor = new Color(0.32f, 0.60f, 0.92f, 1f);
    private static readonly Color NeutralBadgeColor = new Color(0.55f, 0.56f, 0.68f, 1f);

    [Header("Navigation & Tabs")]
    [SerializeField] private Toggle[] menuOptions;
    [SerializeField] private GameObject[] menuPanels;
    [SerializeField] private Button closeHeaderButton;
    [SerializeField] private Button continueButton;

    [Header("Background & Header")]
    [SerializeField] private GameObject standaloneBackground;
    [SerializeField] private GameObject matchHeaderRoot;
    [SerializeField] private TMP_Text matchModeMapText;
    [SerializeField] private TMP_Text matchMetaText;
    [SerializeField] private Image matchOutcomeBadge;
    [SerializeField] private TMP_Text matchOutcomeText;

    [Header("Board Header Summary")]
    [SerializeField] private TMP_Text[] racerCountTexts;
    [SerializeField] private TMP_Text[] totalRaceTimeTexts;

    [Header("Row Containers & Prefabs")]
    [SerializeField] private Transform resultsListContainer;
    [SerializeField] private Transform statsListContainer;
    [SerializeField] private RacingPlayerInfoUI resultsRowPrefab;
    [SerializeField] private RacingPlayerInfoUI statsRowPrefab;

    private readonly List<RacingPlayerInfoUI> spawnedRows = new List<RacingPlayerInfoUI>();
    private bool wired;
    private int currentTabIndex;

    public event Action OnClosed;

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
                name: "RacingBattleInfoOverlay",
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

    public void Initialize(RaceGameResults raceResults)
    {
        MatchStatisticsReport? lastReport = LobbyController.Instance != null
            ? LobbyController.Instance.LastMatchStatisticsReport
            : null;
        var matchData = BattleInfoMatchData.FromLiveRace(raceResults, lastReport);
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
        ClearSpawnedRows();

        if (matchData == null)
        {
            ClosePanel();
            return;
        }

        if (standaloneBackground != null)
        {
            standaloneBackground.SetActive(matchData.useStandaloneBackground);
        }

        ConfigureMatchHeader(matchData);

        var sortedRacers = SortRacers(matchData.players);
        int leaderFinishMs = FindLeaderFinishTimeMs(sortedRacers);

        float totalBoxes = 0f;
        float totalEnergy = 0f;
        float totalDashPads = 0f;
        for (int i = 0; i < sortedRacers.Count; i++)
        {
            totalBoxes += Mathf.Max(0, sortedRacers[i].raceItemBoxesCollected);
            totalEnergy += Mathf.Max(0, sortedRacers[i].raceEnergyPickups);
            totalDashPads += Mathf.Max(0, sortedRacers[i].raceDashPadsUsed);
        }

        for (int i = 0; i < sortedRacers.Count; i++)
        {
            var racer = sortedRacers[i];
            int displayPlacement = racer.placement > 0 ? racer.placement : (i + 1);

            if (resultsListContainer != null && resultsRowPrefab != null)
            {
                var row = Instantiate(resultsRowPrefab, resultsListContainer);
                row.SetRacerResults(racer, displayPlacement, leaderFinishMs);
                spawnedRows.Add(row);
            }

            if (statsListContainer != null && statsRowPrefab != null)
            {
                var row = Instantiate(statsRowPrefab, statsListContainer);
                row.SetRacerStats(racer, displayPlacement, totalBoxes, totalEnergy, totalDashPads);
                spawnedRows.Add(row);
            }
        }

        UpdateBoardSummary(sortedRacers.Count, matchData.matchDurationSeconds, leaderFinishMs);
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
            matchModeMapText.text = string.IsNullOrEmpty(matchData.mapName)
                ? "Psyduck Racing"
                : matchData.mapName;
        }

        if (matchMetaText != null)
        {
            string lobbyLabel = matchData.lobbyKind == MatchLobbyKind.Matchmaking ? "Matchmaking" : "Custom";
            string dateLabel = ProfileCharacterLookup.FormatTimestamp(matchData.timestampUtcSeconds);
            matchMetaText.text = $"{lobbyLabel} · {dateLabel}";
        }

        if (matchOutcomeText != null)
        {
            string label;
            Color badgeColor;
            if (matchData.localPlacement > 0)
            {
                label = $"{BattleInfoMatchData.FormatOrdinal(matchData.localPlacement)} PLACE";
                badgeColor = matchData.localPlacement <= 3 ? VictoryBadgeColor : DefeatBadgeColor;
            }
            else if (matchData.localOutcome == MatchOutcome.Win)
            {
                label = "PODIUM";
                badgeColor = VictoryBadgeColor;
            }
            else if (matchData.localOutcome == MatchOutcome.Loss)
            {
                label = "FINISHED";
                badgeColor = DefeatBadgeColor;
            }
            else
            {
                label = "RACE";
                badgeColor = NeutralBadgeColor;
            }

            matchOutcomeText.text = label;
            matchOutcomeText.color = badgeColor == VictoryBadgeColor
                ? new Color(0.14f, 0.09f, 0.25f, 1f)
                : Color.white;

            if (matchOutcomeBadge != null)
            {
                matchOutcomeBadge.color = badgeColor;
            }
        }
    }

    private void UpdateBoardSummary(int racerCount, float matchDurationSeconds, int leaderFinishMs)
    {
        string racersLabel = racerCount == 1 ? "1 RACER" : $"{racerCount} RACERS";
        if (racerCountTexts != null)
        {
            for (int i = 0; i < racerCountTexts.Length; i++)
            {
                if (racerCountTexts[i] != null) racerCountTexts[i].text = racersLabel;
            }
        }

        string timeLabel;
        if (leaderFinishMs > 0)
        {
            timeLabel = $"BEST TIME  {BattleInfoMatchData.FormatRaceTime(leaderFinishMs)}";
        }
        else if (matchDurationSeconds > 0f)
        {
            int totalMs = Mathf.RoundToInt(matchDurationSeconds * 1000f);
            timeLabel = $"RACE TIME  {BattleInfoMatchData.FormatRaceTime(totalMs)}";
        }
        else
        {
            timeLabel = "PSYDUCK RACING";
        }

        if (totalRaceTimeTexts != null)
        {
            for (int i = 0; i < totalRaceTimeTexts.Length; i++)
            {
                if (totalRaceTimeTexts[i] != null) totalRaceTimeTexts[i].text = timeLabel;
            }
        }
    }

    private static List<BattleInfoPlayerData> SortRacers(BattleInfoPlayerData[] players)
    {
        var list = new List<BattleInfoPlayerData>();
        if (players == null) return list;

        list.AddRange(players);
        list.Sort((a, b) =>
        {
            int aPlace = a.placement > 0 ? a.placement : int.MaxValue;
            int bPlace = b.placement > 0 ? b.placement : int.MaxValue;
            int cmp = aPlace.CompareTo(bPlace);
            if (cmp != 0) return cmp;

            int aTime = a.raceFinishTimeMs > 0 ? a.raceFinishTimeMs : int.MaxValue;
            int bTime = b.raceFinishTimeMs > 0 ? b.raceFinishTimeMs : int.MaxValue;
            cmp = aTime.CompareTo(bTime);
            if (cmp != 0) return cmp;

            return b.raceLapsCompleted.CompareTo(a.raceLapsCompleted);
        });

        return list;
    }

    private static int FindLeaderFinishTimeMs(List<BattleInfoPlayerData> sortedRacers)
    {
        for (int i = 0; i < sortedRacers.Count; i++)
        {
            if (sortedRacers[i].raceFinishTimeMs > 0)
            {
                return sortedRacers[i].raceFinishTimeMs;
            }
        }
        return 0;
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
                menuPanels[i].SetActive(i == index);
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

    public void ClearSpawnedRows()
    {
        for (int i = 0; i < spawnedRows.Count; i++)
        {
            if (spawnedRows[i] != null)
            {
                if (Application.isPlaying) Destroy(spawnedRows[i].gameObject);
                else DestroyImmediate(spawnedRows[i].gameObject);
            }
        }
        spawnedRows.Clear();

        DestroyAllChildren(resultsListContainer);
        DestroyAllChildren(statsListContainer);
    }

    private static void DestroyAllChildren(Transform parent)
    {
        if (parent == null) return;
        for (int i = parent.childCount - 1; i >= 0; i--)
        {
            var child = parent.GetChild(i);
            if (Application.isPlaying) Destroy(child.gameObject);
            else DestroyImmediate(child.gameObject);
        }
    }
}
