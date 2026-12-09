using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Unite.Statistics;
using UnityEngine;
using Player = Unite.Multiplayer.GameSessionPlayer;

public struct BattleInfoPlayerData
{
    public string playerId;
    public string playerName;
    public bool isLocalPlayer;
    public bool isBot;
    public Team team;

    public short pokemonId;
    public string pokemonName;

    public int score;
    public int kills;
    public int deaths;
    public int assists;
    public int battleScore;

    public int damageDealt;
    public int damageTaken;
    public int healingDone;

    public AvailableMoves moveA;
    public AvailableMoves moveB;
    public AvailableMoves uniteMove;

    public int placement;
    public bool isMvp;
    public MatchOutcome outcome;

    // Psyduck Racing specific stats
    public int raceFinishTimeMs;
    public int raceLapsCompleted;
    public int raceItemBoxesCollected;
    public int raceEnergyPickups;
    public int raceDashPadsUsed;
    public int distanceTraveledMeters;
    public int hindrancesInflicted;
    public int hindrancesSuffered;
}

public sealed class BattleInfoMatchData
{
    public MatchModeKind modeKind;
    public MatchLobbyKind lobbyKind;
    public string mapName;
    public long timestampUtcSeconds;
    public float matchDurationSeconds;

    public int blueTeamScore;
    public int orangeTeamScore;
    public Team winningTeam;
    public bool surrendered;

    public Team perspectiveTeam;
    public string localPlayerId;
    public MatchOutcome localOutcome;
    public int localPlacement;

    public bool relativeMode;
    public bool useStandaloneBackground;
    public bool showTeamScores = true;

    public BattleInfoPlayerData[] players = Array.Empty<BattleInfoPlayerData>();

    public static BattleInfoMatchData FromMatchHistoryEntry(MatchHistoryEntry entry, bool useStandaloneBackground = true)
    {
        if (entry == null)
        {
            return new BattleInfoMatchData
            {
                useStandaloneBackground = useStandaloneBackground,
                perspectiveTeam = Team.Blue,
                players = Array.Empty<BattleInfoPlayerData>()
            };
        }

        string localId = entry.localPlayer.playerId ?? string.Empty;
        var sourcePlayers = entry.participants != null && entry.participants.Length > 0
            ? entry.participants
            : new[] { entry.localPlayer };

        bool isRoyale = entry.context.modeKind == MatchModeKind.UniteRoyale;
        Team perspective = entry.localPlayer.team != Team.Neutral ? entry.localPlayer.team : Team.Blue;

        var data = new BattleInfoMatchData
        {
            modeKind = entry.context.modeKind,
            lobbyKind = entry.context.lobbyKind,
            mapName = entry.context.mapName ?? string.Empty,
            timestampUtcSeconds = entry.context.timestampUtcSeconds,
            matchDurationSeconds = entry.context.matchDurationSeconds,
            blueTeamScore = entry.context.blueTeamScore,
            orangeTeamScore = entry.context.orangeTeamScore,
            winningTeam = entry.context.winningTeam,
            surrendered = entry.context.surrendered,
            perspectiveTeam = perspective,
            localPlayerId = localId,
            localOutcome = entry.localPlayer.outcome,
            localPlacement = ResolvePlacement(entry.localPlayer, entry.context.modeKind),
            relativeMode = isRoyale,
            useStandaloneBackground = useStandaloneBackground,
            showTeamScores = !isRoyale && entry.context.modeKind != MatchModeKind.PsyduckRacing,
            players = ConvertParticipants(sourcePlayers, localId, entry.context.modeKind)
        };

        return data;
    }

    public static BattleInfoMatchData FromMatchStatisticsReport(
        MatchStatisticsReport report,
        string localPlayerId,
        bool? relativeModeOverride = null,
        bool useStandaloneBackground = false)
    {
        bool isRoyale = report.context.modeKind == MatchModeKind.UniteRoyale;
        bool useRelative = relativeModeOverride ?? isRoyale;

        PlayerMatchSummary localSummary = default;
        bool hasLocal = !string.IsNullOrEmpty(localPlayerId) && report.TryGetPlayer(localPlayerId, out localSummary);
        Team perspective = hasLocal && localSummary.team != Team.Neutral ? localSummary.team : Team.Blue;

        return new BattleInfoMatchData
        {
            modeKind = report.context.modeKind,
            lobbyKind = report.context.lobbyKind,
            mapName = report.context.mapName ?? string.Empty,
            timestampUtcSeconds = report.context.timestampUtcSeconds,
            matchDurationSeconds = report.context.matchDurationSeconds,
            blueTeamScore = report.context.blueTeamScore,
            orangeTeamScore = report.context.orangeTeamScore,
            winningTeam = report.context.winningTeam,
            surrendered = report.context.surrendered,
            perspectiveTeam = perspective,
            localPlayerId = localPlayerId ?? string.Empty,
            localOutcome = hasLocal ? localSummary.outcome : MatchOutcome.Unknown,
            localPlacement = hasLocal ? ResolvePlacement(localSummary, report.context.modeKind) : 0,
            relativeMode = useRelative,
            useStandaloneBackground = useStandaloneBackground,
            showTeamScores = !useRelative && report.context.modeKind != MatchModeKind.PsyduckRacing,
            players = ConvertParticipants(report.players, localPlayerId ?? string.Empty, report.context.modeKind)
        };
    }

    public static BattleInfoMatchData FromLiveLobby(GameResults gameResults, bool relativeMode)
    {
        var lobby = LobbyController.Instance;
        if (lobby == null)
        {
            return new BattleInfoMatchData
            {
                relativeMode = relativeMode,
                useStandaloneBackground = false,
                perspectiveTeam = Team.Blue,
                blueTeamScore = gameResults.BlueTeamScore,
                orangeTeamScore = gameResults.OrangeTeamScore,
                winningTeam = gameResults.WinningTeam,
                surrendered = gameResults.Surrendered,
                matchDurationSeconds = gameResults.TotalGameTime,
                showTeamScores = !relativeMode,
                players = Array.Empty<BattleInfoPlayerData>()
            };
        }

        string localId = !lobby.IsLocalSpectator && lobby.Player != null ? lobby.Player.Id : string.Empty;
        Team perspective = lobby.ResultsPerspectiveTeam;
        if (perspective == Team.Neutral) perspective = Team.Blue;

        var playersList = new List<BattleInfoPlayerData>();
        var allStats = gameResults.PlayerStats ?? Array.Empty<PlayerStats>();
        var royalePlacements = new Dictionary<string, int>(StringComparer.Ordinal);
        if (relativeMode && lobby.UniteRoyaleGameResults.PlayerStats != null)
        {
            foreach (var r in lobby.UniteRoyaleGameResults.PlayerStats)
            {
                string id = r.PlayerStats.playerId.ToString();
                if (!string.IsNullOrEmpty(id))
                {
                    royalePlacements[id] = r.position;
                }
            }
        }

        IEnumerable<Player> sourcePlayers;
        if (relativeMode)
        {
            sourcePlayers = lobby.Combatants ?? Array.Empty<Player>();
        }
        else
        {
            var blue = lobby.GetTeamPlayers(Team.Blue) ?? Array.Empty<Player>();
            var orange = lobby.GetTeamPlayers(Team.Orange) ?? Array.Empty<Player>();
            sourcePlayers = blue.Concat(orange);
        }

        foreach (var p in sourcePlayers)
        {
            if (p == null) continue;
            PlayerStats stats = allStats.FirstOrDefault(s => s.playerId.ToString() == p.Id);

            // Fallback to UniteRoyaleGameResults if GameResults lacked an entry
            if (string.IsNullOrEmpty(stats.playerId.ToString()) && relativeMode && lobby.UniteRoyaleGameResults.PlayerStats != null)
            {
                var found = lobby.UniteRoyaleGameResults.PlayerStats.FirstOrDefault(r => r.PlayerStats.playerId.ToString() == p.Id);
                if (!string.IsNullOrEmpty(found.PlayerStats.playerId.ToString()))
                {
                    stats = found.PlayerStats;
                }
            }

            Team playerTeam = Team.Blue;
            if (p.Data != null && p.Data.TryGetValue("PlayerTeam", out var teamProp) && teamProp != null)
            {
                playerTeam = TeamMember.GetTeamFromString(teamProp.Value);
            }

            string playerName = p.Data != null && p.Data.TryGetValue("PlayerName", out var nameProp) && nameProp != null
                ? nameProp.Value
                : p.Id;

            short pokemonId = -1;
            string pokemonName = string.Empty;
            if (p.Data != null && p.Data.TryGetValue("SelectedCharacter", out var charProp) && charProp != null && !string.IsNullOrEmpty(charProp.Value))
            {
                try
                {
                    pokemonId = NumberEncoder.FromBase64<short>(charProp.Value);
                    var info = CharactersList.Instance != null ? CharactersList.Instance.GetCharacterFromID(pokemonId) : null;
                    if (info != null) pokemonName = info.pokemonName ?? string.Empty;
                }
                catch { }
            }

            royalePlacements.TryGetValue(p.Id, out int placement);

            playersList.Add(new BattleInfoPlayerData
            {
                playerId = p.Id,
                playerName = playerName,
                isLocalPlayer = !string.IsNullOrEmpty(localId) && string.Equals(p.Id, localId, StringComparison.Ordinal),
                team = playerTeam,
                pokemonId = pokemonId,
                pokemonName = pokemonName,
                score = stats.score,
                kills = stats.kills,
                deaths = stats.deaths,
                assists = stats.assists,
                battleScore = stats.CalculateBattleScore(),
                damageDealt = (int)Math.Min(stats.damageDealt, int.MaxValue),
                damageTaken = (int)Math.Min(stats.damageTaken, int.MaxValue),
                healingDone = (int)Math.Min(stats.healingDone, int.MaxValue),
                moveA = stats.moveA,
                moveB = stats.moveB,
                uniteMove = stats.uniteMove,
                placement = placement
            });
        }

        int localPlace = 0;
        if (!string.IsNullOrEmpty(localId))
        {
            royalePlacements.TryGetValue(localId, out localPlace);
        }

        return new BattleInfoMatchData
        {
            modeKind = relativeMode ? MatchModeKind.UniteRoyale : MatchModeKind.StandardTimed,
            blueTeamScore = gameResults.BlueTeamScore,
            orangeTeamScore = gameResults.OrangeTeamScore,
            winningTeam = gameResults.WinningTeam,
            surrendered = gameResults.Surrendered,
            matchDurationSeconds = gameResults.TotalGameTime,
            perspectiveTeam = perspective,
            localPlayerId = localId,
            localPlacement = localPlace,
            relativeMode = relativeMode,
            useStandaloneBackground = false,
            showTeamScores = !relativeMode,
            players = playersList.ToArray()
        };
    }

    public static BattleInfoMatchData FromLiveRace(RaceGameResults raceResults, MatchStatisticsReport? lastReport = null)
    {
        var lobby = LobbyController.Instance;
        string localId = lobby != null && !lobby.IsLocalSpectator && lobby.Player != null ? lobby.Player.Id : string.Empty;

        if (lastReport.HasValue && lastReport.Value.IsValid && lastReport.Value.context.modeKind == MatchModeKind.PsyduckRacing)
        {
            return FromMatchStatisticsReport(lastReport.Value, localId, relativeModeOverride: false, useStandaloneBackground: false);
        }

        var playersList = new List<BattleInfoPlayerData>();
        var results = raceResults.PlayerResults ?? Array.Empty<RacePlayerResult>();
        int localPlacement = 0;

        for (int i = 0; i < results.Length; i++)
        {
            var r = results[i];
            Player lobbyPlayer = lobby != null ? lobby.GetPlayerByID(r.PlayerID) : null;
            string playerName = r.PlayerID ?? "Racer";
            short pokemonId = -1;
            string pokemonName = "Psyduck";

            if (lobbyPlayer != null && lobbyPlayer.Data != null)
            {
                if (lobbyPlayer.Data.TryGetValue("PlayerName", out var nameProp) && nameProp != null && !string.IsNullOrEmpty(nameProp.Value))
                {
                    playerName = nameProp.Value;
                }
                if (lobbyPlayer.Data.TryGetValue("SelectedCharacter", out var charProp) && charProp != null && !string.IsNullOrEmpty(charProp.Value))
                {
                    try
                    {
                        pokemonId = NumberEncoder.FromBase64<short>(charProp.Value);
                        var info = CharactersList.Instance != null ? CharactersList.Instance.GetCharacterFromID(pokemonId) : null;
                        if (info != null) pokemonName = info.pokemonName ?? pokemonName;
                    }
                    catch { }
                }
            }

            bool isLocal = !string.IsNullOrEmpty(localId) && string.Equals(r.PlayerID, localId, StringComparison.Ordinal);
            if (isLocal) localPlacement = r.Position;

            playersList.Add(new BattleInfoPlayerData
            {
                playerId = r.PlayerID ?? string.Empty,
                playerName = playerName,
                isLocalPlayer = isLocal,
                team = Team.Blue,
                pokemonId = pokemonId,
                pokemonName = pokemonName,
                placement = r.Position,
                isMvp = r.Position == 1,
                outcome = r.Position > 0 && r.Position <= 3 ? MatchOutcome.Win : MatchOutcome.Loss,
                raceFinishTimeMs = Mathf.RoundToInt(Mathf.Max(0f, r.FinishTime) * 1000f),
                raceLapsCompleted = RaceManager.TOTAL_LAPS
            });
        }

        return new BattleInfoMatchData
        {
            modeKind = MatchModeKind.PsyduckRacing,
            mapName = "Psyduck Racing",
            matchDurationSeconds = raceResults.TotalRaceTime,
            perspectiveTeam = Team.Blue,
            localPlayerId = localId,
            localPlacement = localPlacement,
            localOutcome = localPlacement > 0 && localPlacement <= 3 ? MatchOutcome.Win : MatchOutcome.Loss,
            relativeMode = false,
            useStandaloneBackground = false,
            showTeamScores = false,
            players = playersList.ToArray()
        };
    }

    private static BattleInfoPlayerData[] ConvertParticipants(PlayerMatchSummary[] summaries, string localId, MatchModeKind modeKind)
    {
        if (summaries == null || summaries.Length == 0) return Array.Empty<BattleInfoPlayerData>();

        var result = new BattleInfoPlayerData[summaries.Length];
        for (int i = 0; i < summaries.Length; i++)
        {
            var p = summaries[i];
            var s = p.stats;
            int score = s.pointsScored;
            if (modeKind == MatchModeKind.ElectrodeVolleyball && score == 0 && s.volleyballPointsScored > 0)
            {
                score = s.volleyballPointsScored;
            }

            int placement = ResolvePlacement(p, modeKind);
            result[i] = new BattleInfoPlayerData
            {
                playerId = p.playerId ?? string.Empty,
                playerName = string.IsNullOrEmpty(p.playerName) ? (p.pokemonName ?? "Player") : p.playerName,
                isLocalPlayer = !string.IsNullOrEmpty(localId) && string.Equals(p.playerId, localId, StringComparison.Ordinal),
                isBot = p.isBot,
                team = p.team,
                pokemonId = p.pokemonId,
                pokemonName = p.pokemonName ?? string.Empty,
                score = score,
                kills = s.kills,
                deaths = s.deaths,
                assists = s.assists,
                battleScore = p.battleScore,
                damageDealt = s.damageDealtToPlayers,
                damageTaken = s.damageTakenFromPlayers,
                healingDone = s.healingDone,
                moveA = p.moveA,
                moveB = p.moveB,
                uniteMove = p.uniteMove,
                placement = placement,
                isMvp = p.isMvp,
                outcome = p.outcome,
                raceFinishTimeMs = s.raceFinishTimeMs,
                raceLapsCompleted = s.raceLapsCompleted,
                raceItemBoxesCollected = s.raceItemBoxesCollected,
                raceEnergyPickups = s.raceEnergyPickups,
                raceDashPadsUsed = s.raceDashPadsUsed,
                distanceTraveledMeters = s.distanceTraveledMeters,
                hindrancesInflicted = s.hindrancesInflicted,
                hindrancesSuffered = s.hindrancesSuffered
            };
        }

        return result;
    }

    private static int ResolvePlacement(in PlayerMatchSummary summary, MatchModeKind modeKind)
    {
        if (summary.placement > 0) return summary.placement;
        if (modeKind == MatchModeKind.PsyduckRacing && summary.stats.racePlacement > 0) return summary.stats.racePlacement;
        if (modeKind == MatchModeKind.UniteRoyale && summary.stats.royalePlacement > 0) return summary.stats.royalePlacement;
        return 0;
    }

    public static string FormatOrdinal(int number)
    {
        if (number <= 0) return "-";
        switch (number % 100)
        {
            case 11:
            case 12:
            case 13:
                return number + "th";
        }
        switch (number % 10)
        {
            case 1: return number + "st";
            case 2: return number + "nd";
            case 3: return number + "rd";
            default: return number + "th";
        }
    }

    public static string FormatRaceTime(int finishTimeMs)
    {
        if (finishTimeMs <= 0) return "DNF";
        int totalCentiseconds = Mathf.RoundToInt(finishTimeMs / 10f);
        int minutes = totalCentiseconds / 6000;
        int seconds = (totalCentiseconds / 100) % 60;
        int centis = totalCentiseconds % 100;
        return $"{minutes:00}:{seconds:00}.{centis:00}";
    }

    public static string FormatTimeDelta(int finishTimeMs, int leaderTimeMs)
    {
        if (finishTimeMs <= 0) return "DNF";
        if (leaderTimeMs <= 0 || finishTimeMs <= leaderTimeMs) return "WINNER";
        float deltaSec = (finishTimeMs - leaderTimeMs) / 1000f;
        return string.Format(CultureInfo.InvariantCulture, "+{0:0.00}s", deltaSec);
    }
}
