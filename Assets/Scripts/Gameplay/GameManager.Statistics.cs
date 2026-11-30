using System;
using System.Collections.Generic;
using Unite.Statistics;
using Unity.Netcode;
using UnityEngine;

public partial class GameManager : IMatchStatisticsSink
{
    private const float MatchStatsSampleIntervalSeconds = 0.5f;
    private const float MatchStatsLiveFlushIntervalSeconds = 2f;

    private MatchStatisticsCollector matchStatsCollector;
    private readonly Dictionary<ulong, Action> statsPokemonInitializedHandlers = new Dictionary<ulong, Action>();
    private float matchStatsSampleTimer;
    private float matchStatsLiveFlushTimer;
    private bool matchStatsFinalized;
    private bool matchStatsStartedNotified;

    public MatchStatisticsCollector MatchStatistics => matchStatsCollector;

    private void InitializeMatchStatistics()
    {
        CleanupMatchStatistics();
        matchStatsFinalized = false;
        matchStatsStartedNotified = false;
        matchStatsSampleTimer = 0f;
        matchStatsLiveFlushTimer = 0f;

        MatchStatisticsHooks.Bind(this);

        if (!IsServer) return;

        matchStatsCollector = new MatchStatisticsCollector();
        matchStatsCollector.OnStatIncremented += HandleCollectorStatIncremented;

        for (int i = 0; i < players.Count; i++)
        {
            RegisterStatisticsParticipant(players[i]);
        }
    }

    private void CleanupMatchStatistics()
    {
        if (matchStatsCollector != null)
        {
            matchStatsCollector.OnStatIncremented -= HandleCollectorStatIncremented;
        }
        MatchStatisticsHooks.Unbind(this);

        if (statsPokemonInitializedHandlers.Count > 0)
        {
            for (int i = 0; i < players.Count; i++)
            {
                var player = players[i];
                if (player != null && player.Pokemon != null && statsPokemonInitializedHandlers.TryGetValue(player.NetworkObjectId, out var handler))
                {
                    player.Pokemon.OnPokemonInitialized -= handler;
                }
            }
            statsPokemonInitializedHandlers.Clear();
        }
    }

    private void OnMatchStatisticsStateChanged(GameState state)
    {
        if (!IsServer || matchStatsCollector == null) return;

        if (state == GameState.Playing && !matchStatsStartedNotified)
        {
            matchStatsStartedNotified = true;
            for (int i = 0; i < players.Count; i++)
            {
                RegisterStatisticsParticipant(players[i]);
            }
            NotifyMatchStatisticsStartedRpc(BuildCurrentMatchContext(Team.Neutral, false));
        }
    }

    private void TickMatchStatistics(float deltaTime)
    {
        if (!IsServer || matchStatsCollector == null || matchStatsFinalized) return;

        matchStatsSampleTimer += deltaTime;
        if (matchStatsSampleTimer >= MatchStatsSampleIntervalSeconds)
        {
            float sampleDelta = matchStatsSampleTimer;
            matchStatsSampleTimer = 0f;

            for (int i = 0; i < players.Count; i++)
            {
                var player = players[i];
                if (player == null || !player.IsSpawned || player.Pokemon == null) continue;
                bool isAlive = player.PlayerState != PlayerState.Dead && player.Pokemon.CurrentHp > 0;
                bool isInCombat = isAlive && !player.Pokemon.IsOutOfCombat;
                matchStatsCollector.SamplePlayerTick(
                    player.NetworkObjectId,
                    player.transform.position,
                    isAlive,
                    isInCombat,
                    sampleDelta,
                    gameTime.Value);
            }
        }

        matchStatsLiveFlushTimer += deltaTime;
        if (matchStatsLiveFlushTimer >= MatchStatsLiveFlushIntervalSeconds)
        {
            matchStatsLiveFlushTimer = 0f;
            matchStatsCollector.FlushDirtyContinuousEvents(gameTime.Value, DispatchLiveStatToOwner);
        }
    }

    private void RegisterStatisticsParticipant(PlayerManager player)
    {
        if (!IsServer || matchStatsCollector == null || player == null || !player.IsSpawned) return;

        var registration = BuildParticipantRegistration(player);
        matchStatsCollector.RegisterParticipant(registration);

        if (player.Pokemon != null && player.Pokemon.BaseStats == null && !statsPokemonInitializedHandlers.ContainsKey(player.NetworkObjectId))
        {
            ulong capturedNetId = player.NetworkObjectId;
            Action handler = null;
            handler = () =>
            {
                if (player != null && player.Pokemon != null)
                {
                    player.Pokemon.OnPokemonInitialized -= handler;
                    statsPokemonInitializedHandlers.Remove(capturedNetId);
                    RefreshParticipantMetadata(player);
                }
            };
            statsPokemonInitializedHandlers[capturedNetId] = handler;
            player.Pokemon.OnPokemonInitialized += handler;
        }
    }

    private void RefreshParticipantMetadata(PlayerManager player)
    {
        if (!IsServer || matchStatsCollector == null || player == null || !player.IsSpawned) return;
        matchStatsCollector.RegisterParticipant(BuildParticipantRegistration(player));
    }

    private static ParticipantRegistration BuildParticipantRegistration(PlayerManager player)
    {
        var lobbyPlayer = LobbyController.Instance != null ? player.LobbyPlayer : null;
        string playerId = lobbyPlayer != null && !string.IsNullOrEmpty(lobbyPlayer.Id)
            ? lobbyPlayer.Id
            : (!string.IsNullOrEmpty(player.PlayerStats.playerId.ToString())
                ? player.PlayerStats.playerId.ToString()
                : $"net_{player.NetworkObjectId}");

        string playerName = string.Empty;
        short pokemonId = -1;
        string pokemonName = string.Empty;
        PokemonClass pokemonClass = default;
        AvailableBattleItems battleItem = player.PlayerStats.battleItem;

        if (lobbyPlayer != null && lobbyPlayer.Data != null)
        {
            if (lobbyPlayer.Data.TryGetValue("PlayerName", out var nameProp) && nameProp != null)
            {
                playerName = nameProp.Value ?? string.Empty;
            }
            if (lobbyPlayer.Data.TryGetValue("SelectedCharacter", out var charProp) && charProp != null && !string.IsNullOrEmpty(charProp.Value))
            {
                try
                {
                    pokemonId = NumberEncoder.FromBase64<short>(charProp.Value);
                    if (CharactersList.Instance != null)
                    {
                        var charInfo = CharactersList.Instance.GetCharacterFromID(pokemonId);
                        if (charInfo != null)
                        {
                            pokemonName = charInfo.pokemonName ?? string.Empty;
                            pokemonClass = charInfo.pClass;
                        }
                    }
                }
                catch (Exception) { }
            }
            if (battleItem == AvailableBattleItems.None
                && lobbyPlayer.Data.TryGetValue("BattleItem", out var itemProp)
                && itemProp != null
                && int.TryParse(itemProp.Value, out int itemId)
                && CharactersList.Instance != null)
            {
                var asset = CharactersList.Instance.GetBattleItemByID(itemId);
                if (asset != null) battleItem = asset.battleItemType;
            }
        }

        if (string.IsNullOrEmpty(pokemonName) && player.Pokemon != null && player.Pokemon.BaseStats != null)
        {
            pokemonName = player.Pokemon.BaseStats.PokemonName ?? string.Empty;
        }

        AvailableHeldItems[] heldItems = player.HeldItemManager != null
            ? player.HeldItemManager.GetEquippedItems()
            : Array.Empty<AvailableHeldItems>();

        return new ParticipantRegistration
        {
            networkObjectId = player.NetworkObjectId,
            ownerClientId = player.OwnerClientId,
            playerId = playerId,
            playerName = playerName,
            isBot = player.IsBot,
            team = player.CurrentTeam.Team,
            pokemonId = pokemonId,
            pokemonName = pokemonName,
            pokemonClass = pokemonClass,
            battleItem = battleItem,
            heldItems = heldItems
        };
    }

    private MatchContext BuildCurrentMatchContext(Team winningTeam, bool surrendered)
    {
        var lobby = LobbyController.Instance;
        MatchModeKind modeKind = ResolveMatchModeKind();
        MatchLobbyKind lobbyKind = ResolveMatchLobbyKind(lobby);

        return new MatchContext
        {
            matchId = matchStatsCollector != null ? matchStatsCollector.MatchId : Guid.NewGuid().ToString("N"),
            timestampUtcSeconds = DateTimeOffset.UtcNow.ToUnixTimeSeconds(),
            mapName = currentMap != null ? (currentMap.mapName ?? string.Empty) : string.Empty,
            mapSceneName = currentMap != null ? (currentMap.sceneName ?? string.Empty) : string.Empty,
            modeKind = modeKind,
            lobbyKind = lobbyKind,
            matchDurationSeconds = gameTime.Value,
            surrendered = surrendered,
            winningTeam = winningTeam,
            blueTeamScore = blueTeamScore.Value,
            orangeTeamScore = orangeTeamScore.Value
        };
    }

    private MatchModeKind ResolveMatchModeKind()
    {
        if (RaceManager.Instance != null || (currentMap != null && currentMap.botBrain == Unite.Multiplayer.BotGameMode.Racing))
        {
            return MatchModeKind.PsyduckRacing;
        }
        if (UniteRoyaleManager.Instance != null || (currentMap != null && currentMap.botBrain == Unite.Multiplayer.BotGameMode.Royale))
        {
            return MatchModeKind.UniteRoyale;
        }
        if (VolleyballManager.Instance != null || (currentMap != null && currentMap.botBrain == Unite.Multiplayer.BotGameMode.Volleyball))
        {
            return MatchModeKind.ElectrodeVolleyball;
        }
        if (currentMap != null && currentMap.gameMode == GameMode.Timeless)
        {
            return MatchModeKind.StandardTimeless;
        }
        return MatchModeKind.StandardTimed;
    }

    public static MatchLobbyKind ResolveMatchLobbyKind(LobbyController lobby)
    {
        if (lobby == null) return MatchLobbyKind.Custom;
        if (lobby.Lobby != null && lobby.Lobby.Data != null
            && lobby.Lobby.Data.TryGetValue("IsMatchmakingLobby", out var prop)
            && prop != null && prop.Value == "true")
        {
            return MatchLobbyKind.Matchmaking;
        }
        return lobby.CurrentLobbyType == LobbyController.LobbyType.Standards
            ? MatchLobbyKind.Matchmaking
            : MatchLobbyKind.Custom;
    }

    private void FinalizeAndBroadcastStandardMatchStatistics(GameResults results)
    {
        if (!IsServer || matchStatsCollector == null || matchStatsFinalized) return;
        matchStatsFinalized = true;

        SyncFinalParticipantsBeforeReport();

        var legacyByPlayerId = new Dictionary<string, PlayerStats>(StringComparer.Ordinal);
        if (results.PlayerStats != null)
        {
            for (int i = 0; i < results.PlayerStats.Length; i++)
            {
                var ps = results.PlayerStats[i];
                string id = ps.playerId.ToString();
                if (!string.IsNullOrEmpty(id)) legacyByPlayerId[id] = ps;
            }
        }

        var context = BuildCurrentMatchContext(results.WinningTeam, results.Surrendered);
        context.matchDurationSeconds = results.TotalGameTime;
        context.blueTeamScore = results.BlueTeamScore;
        context.orangeTeamScore = results.OrangeTeamScore;

        var report = matchStatsCollector.FinalizeReport(context, playerId => BuildLoadoutOverlay(playerId, legacyByPlayerId));
        BroadcastMatchStatisticsReportRpc(report);
    }

    public void FinalizeAndBroadcastRoyaleMatchStatistics(UniteRoyaleGameResults results)
    {
        if (!IsServer || matchStatsCollector == null || matchStatsFinalized) return;
        matchStatsFinalized = true;

        SyncFinalParticipantsBeforeReport();

        var placements = new Dictionary<string, int>(StringComparer.Ordinal);
        var legacyByPlayerId = new Dictionary<string, PlayerStats>(StringComparer.Ordinal);
        if (results.PlayerStats != null)
        {
            for (int i = 0; i < results.PlayerStats.Length; i++)
            {
                var entry = results.PlayerStats[i];
                string id = entry.PlayerStats.playerId.ToString();
                if (!string.IsNullOrEmpty(id))
                {
                    placements[id] = entry.position;
                    legacyByPlayerId[id] = entry.PlayerStats;
                }
            }
        }

        var context = BuildCurrentMatchContext(Team.Neutral, false);
        context.modeKind = MatchModeKind.UniteRoyale;

        var report = matchStatsCollector.FinalizeReport(context, playerId =>
        {
            var overlay = BuildLoadoutOverlay(playerId, legacyByPlayerId);
            if (placements.TryGetValue(playerId, out int place))
            {
                overlay.hasPlacement = true;
                overlay.placement = place;
            }
            return overlay;
        });

        BroadcastMatchStatisticsReportRpc(report);
    }

    public void FinalizeAndBroadcastRaceMatchStatistics(RaceGameResults results)
    {
        if (!IsServer || matchStatsCollector == null || matchStatsFinalized) return;
        matchStatsFinalized = true;

        SyncFinalParticipantsBeforeReport();

        var raceByPlayerId = new Dictionary<string, RacePlayerResult>(StringComparer.Ordinal);
        if (results.PlayerResults != null)
        {
            for (int i = 0; i < results.PlayerResults.Length; i++)
            {
                var entry = results.PlayerResults[i];
                if (!string.IsNullOrEmpty(entry.PlayerID))
                {
                    raceByPlayerId[entry.PlayerID] = entry;
                }
            }
        }

        var context = BuildCurrentMatchContext(Team.Neutral, false);
        context.modeKind = MatchModeKind.PsyduckRacing;
        context.matchDurationSeconds = results.TotalRaceTime;

        var report = matchStatsCollector.FinalizeReport(context, playerId =>
        {
            var overlay = BuildLevelOnlyOverlay(playerId);
            if (raceByPlayerId.TryGetValue(playerId, out var racer))
            {
                overlay.hasPlacement = true;
                overlay.placement = racer.Position;
                overlay.hasRaceFinishTime = true;
                overlay.raceFinishTimeMs = Mathf.Max(1, Mathf.RoundToInt(Mathf.Max(0f, racer.FinishTime) * 1000f));
            }
            return overlay;
        });

        BroadcastMatchStatisticsReportRpc(report);
    }

    private void SyncFinalParticipantsBeforeReport()
    {
        for (int i = 0; i < players.Count; i++)
        {
            var player = players[i];
            if (player == null || !player.IsSpawned) continue;
            RefreshParticipantMetadata(player);
            if (player.Pokemon != null)
            {
                matchStatsCollector.RecordExperience(player.NetworkObjectId, 0, player.Pokemon.CurrentLevel + 1, gameTime.Value);
            }
        }
    }

    private PlayerFinalizationOverlay BuildLoadoutOverlay(string playerId, Dictionary<string, PlayerStats> legacyByPlayerId)
    {
        var overlay = BuildLevelOnlyOverlay(playerId);
        if (legacyByPlayerId.TryGetValue(playerId, out var ps))
        {
            overlay.hasLoadoutSnapshot = true;
            overlay.moveA = ps.moveA;
            overlay.moveB = ps.moveB;
            overlay.uniteMove = ps.uniteMove;
            overlay.moveAUpgraded = ps.moveAUpgraded;
            overlay.moveBUpgraded = ps.moveBUpgraded;
            overlay.uniteMoveUpgraded = ps.uniteMoveUpgraded;
            overlay.battleItem = ps.battleItem;
        }
        return overlay;
    }

    private PlayerFinalizationOverlay BuildLevelOnlyOverlay(string playerId)
    {
        var overlay = default(PlayerFinalizationOverlay);
        for (int i = 0; i < players.Count; i++)
        {
            var player = players[i];
            if (player == null || player.Pokemon == null) continue;
            string id = LobbyController.Instance != null && player.LobbyPlayer != null
                ? player.LobbyPlayer.Id
                : player.PlayerStats.playerId.ToString();
            if (string.Equals(id, playerId, StringComparison.Ordinal))
            {
                overlay.hasFinalLevel = true;
                overlay.finalLevel = player.Pokemon.CurrentLevel + 1;
                break;
            }
        }
        return overlay;
    }

    private void HandleCollectorStatIncremented(ulong ownerClientId, StatIncrementEvent statEvent)
    {
        if (!IsServer) return;

        string localId = LobbyController.Instance != null && LobbyController.Instance.Player != null
            ? LobbyController.Instance.Player.Id
            : string.Empty;
        bool isLocal = !statEvent.isBot && !string.IsNullOrEmpty(localId) && string.Equals(statEvent.playerId, localId, StringComparison.Ordinal);

        var serverViewEvent = statEvent;
        serverViewEvent.isLocalPlayer = isLocal;
        PlayerStatisticsService.Instance.PublishLiveStat(serverViewEvent);

        if (!statEvent.isBot && ownerClientId != NetworkManager.ServerClientId)
        {
            DispatchLiveStatToOwner(ownerClientId, statEvent);
        }
    }

    private void DispatchLiveStatToOwner(ulong ownerClientId, StatIncrementEvent statEvent)
    {
        if (!IsServer || !IsSpawned || statEvent.isBot) return;

        if (ownerClientId == NetworkManager.ServerClientId)
        {
            statEvent.isLocalPlayer = true;
            PlayerStatisticsService.Instance.PublishLiveStat(statEvent);
            return;
        }

        if (NetworkManager != null && NetworkManager.ConnectedClients.ContainsKey(ownerClientId))
        {
            statEvent.isLocalPlayer = true;
            NotifyLocalLiveStatRpc(statEvent, RpcTarget.Single(ownerClientId, RpcTargetUse.Temp));
        }
    }

    [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Server)]
    private void NotifyMatchStatisticsStartedRpc(MatchContext context)
    {
        PlayerStatisticsService.Instance.NotifyMatchStarted(context);
    }

    [Rpc(SendTo.SpecifiedInParams, InvokePermission = RpcInvokePermission.Server)]
    private void NotifyLocalLiveStatRpc(StatIncrementEvent statEvent, RpcParams rpcParams = default)
    {
        statEvent.isLocalPlayer = true;
        PlayerStatisticsService.Instance.PublishLiveStat(statEvent);
    }

    [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Server)]
    private void BroadcastMatchStatisticsReportRpc(MatchStatisticsReport report)
    {
        if (LobbyController.Instance != null)
        {
            LobbyController.Instance.LastMatchStatisticsReport = report;
        }

        string localPlayerId = LobbyController.Instance != null && LobbyController.Instance.Player != null
            ? LobbyController.Instance.Player.Id
            : string.Empty;
        bool isSpectator = LobbyController.Instance != null && LobbyController.Instance.IsLocalSpectator;

        PlayerStatisticsService.Instance.RecordCompletedMatch(report, localPlayerId, isSpectator);
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    private void ReportOwnerActionStatServerRpc(ulong playerNetworkObjectId, StatKey key, int amount, RpcParams rpcParams = default)
    {
        if (!IsServer || matchStatsCollector == null || gameState.Value != GameState.Playing || amount <= 0 || amount > 5) return;
        if (!IsAllowedOwnerActionStat(key)) return;
        if (NetworkManager == null || !NetworkManager.SpawnManager.SpawnedObjects.TryGetValue(playerNetworkObjectId, out var obj)) return;
        if (!obj.TryGetComponent(out PlayerManager player) || player.IsBot || player.OwnerClientId != rpcParams.Receive.SenderClientId) return;

        matchStatsCollector.RecordActionStat(playerNetworkObjectId, key, amount, gameTime.Value);
    }

    private static bool IsAllowedOwnerActionStat(StatKey key)
    {
        switch (key)
        {
            case StatKey.BasicAttacksPerformed:
            case StatKey.MoveAUses:
            case StatKey.MoveBUses:
            case StatKey.UniteMoveUses:
            case StatKey.BattleItemUses:
            case StatKey.RecallsCompleted:
            case StatKey.RaceDashPadsUsed:
                return true;
            default:
                return false;
        }
    }

    private bool CanTrackGameplayStats => IsServer && matchStatsCollector != null && !matchStatsFinalized && gameState.Value == GameState.Playing;

    // IMatchStatisticsSink implementation

    void IMatchStatisticsSink.RecordDamage(Pokemon attacker, Pokemon victim, DamageInfo damage, int resolvedDamage, int healthDamage, int shieldAbsorbed)
    {
        if (!CanTrackGameplayStats || attacker == null || victim == null || resolvedDamage <= 0) return;
        bool wasCrit = damage.proprieties.HasFlag(DamageProprieties.WasCriticalHit);
        matchStatsCollector.RecordDamage(
            attacker.NetworkObjectId,
            attacker.Type,
            victim.NetworkObjectId,
            victim.Type,
            resolvedDamage,
            healthDamage,
            shieldAbsorbed,
            wasCrit,
            gameTime.Value);
    }

    void IMatchStatisticsSink.RecordHealing(Pokemon healer, Pokemon recipient, int actualHealAmount)
    {
        if (!CanTrackGameplayStats || recipient == null || recipient.Type != PokemonType.Player || actualHealAmount <= 0) return;
        bool hasPlayerHealer = healer != null && healer.Type == PokemonType.Player;
        matchStatsCollector.RecordHealing(
            hasPlayerHealer ? healer.NetworkObjectId : 0UL,
            hasPlayerHealer,
            recipient.NetworkObjectId,
            actualHealAmount,
            gameTime.Value);
    }

    void IMatchStatisticsSink.RecordShieldGranted(ulong sourceId, Pokemon recipient, int shieldAmount)
    {
        if (!CanTrackGameplayStats || recipient == null || recipient.Type != PokemonType.Player || shieldAmount <= 0 || sourceId == 0) return;
        if (NetworkManager == null || !NetworkManager.SpawnManager.SpawnedObjects.TryGetValue(sourceId, out var obj)) return;
        if (!obj.TryGetComponent(out Pokemon source) || source.Type != PokemonType.Player) return;
        if (!source.TeamMember.IsOnSameTeam(recipient.TeamMember)) return;

        matchStatsCollector.RecordShieldGranted(sourceId, recipient.NetworkObjectId, shieldAmount, gameTime.Value);
    }

    void IMatchStatisticsSink.RecordHindrance(ulong sourceId, bool hasSource, Pokemon victim, StatusEffect effect)
    {
        if (!CanTrackGameplayStats || victim == null || victim.Type != PokemonType.Player || !effect.IsHindrance()) return;
        bool hasPlayerSource = false;
        if (hasSource && NetworkManager != null && NetworkManager.SpawnManager.SpawnedObjects.TryGetValue(sourceId, out var obj)
            && obj.TryGetComponent(out Pokemon source) && source.Type == PokemonType.Player
            && !source.TeamMember.IsOnSameTeam(victim.TeamMember))
        {
            hasPlayerSource = true;
        }

        matchStatsCollector.RecordHindrance(
            hasPlayerSource ? sourceId : 0UL,
            hasPlayerSource,
            victim.NetworkObjectId,
            effect.Duration,
            effect.IsTimed,
            gameTime.Value);
    }

    void IMatchStatisticsSink.RecordKnockout(KnockoutResult knockout)
    {
        if (!CanTrackGameplayStats || knockout == null || knockout.Victim == null) return;

        Pokemon killer = knockout.Killer;
        bool hasPlayerKiller = killer != null && killer.Type == PokemonType.Player;

        switch (knockout.VictimType)
        {
            case PokemonType.Player:
                string victimName = knockout.Victim.BaseStats != null ? knockout.Victim.BaseStats.PokemonName : string.Empty;
                matchStatsCollector.RecordPlayerKnockout(
                    hasPlayerKiller ? killer.NetworkObjectId : 0UL,
                    hasPlayerKiller,
                    knockout.Victim.NetworkObjectId,
                    knockout.AssistantIds,
                    gameTime.Value,
                    victimName);
                break;

            case PokemonType.Wild:
                if (hasPlayerKiller)
                {
                    string wildName = knockout.Victim.BaseStats != null ? knockout.Victim.BaseStats.PokemonName : string.Empty;
                    matchStatsCollector.RecordWildKnockout(killer.NetworkObjectId, gameTime.Value, wildName);
                }
                break;

            case PokemonType.Objective:
                if (hasPlayerKiller && knockout.Victim.TryGetComponent(out WildPokemon wildObj) && wildObj.WildPokemonInfo != null)
                {
                    matchStatsCollector.RecordObjectiveKnockout(
                        killer.NetworkObjectId,
                        wildObj.WildPokemonInfo.ObjectiveType,
                        knockout.AssistantIds,
                        gameTime.Value);
                }
                break;
        }
    }

    void IMatchStatisticsSink.RecordBuffClaimed(PlayerManager player, bool isRedBuff)
    {
        if (!CanTrackGameplayStats || player == null) return;
        matchStatsCollector.RecordBuffClaimed(player.NetworkObjectId, isRedBuff, gameTime.Value);
    }

    void IMatchStatisticsSink.RecordExperience(Pokemon pokemon, int amount, int newDisplayLevel)
    {
        if (!CanTrackGameplayStats || pokemon == null || pokemon.Type != PokemonType.Player) return;
        matchStatsCollector.RecordExperience(pokemon.NetworkObjectId, amount, newDisplayLevel, gameTime.Value);
    }

    void IMatchStatisticsSink.RecordEvolution(Pokemon pokemon)
    {
        if (!CanTrackGameplayStats || pokemon == null || pokemon.Type != PokemonType.Player) return;
        matchStatsCollector.RecordEvolution(pokemon.NetworkObjectId, gameTime.Value);
    }

    void IMatchStatisticsSink.RecordGoalScored(PlayerManager scorer, int points)
    {
        if (!CanTrackGameplayStats || scorer == null || points <= 0) return;

        if (ResolveMatchModeKind() == MatchModeKind.ElectrodeVolleyball)
        {
            matchStatsCollector.RecordActionStat(scorer.NetworkObjectId, StatKey.VolleyballPointsScored, points, gameTime.Value);
            return;
        }

        bool isFinalStretchScore = finalStretch.Value && currentMap != null && currentMap.gameMode == GameMode.Timed;
        matchStatsCollector.RecordGoalScored(scorer.NetworkObjectId, points, isFinalStretchScore, gameTime.Value);
    }

    void IMatchStatisticsSink.RecordGoalZoneImpact(ulong scorerNetId, int overcapPoints, bool destroyedGoalZone)
    {
        if (!CanTrackGameplayStats) return;
        matchStatsCollector.RecordGoalZoneImpact(scorerNetId, overcapPoints, destroyedGoalZone, gameTime.Value);
    }

    void IMatchStatisticsSink.RecordScoringInterrupted(ulong interrupterNetId)
    {
        if (!CanTrackGameplayStats) return;
        matchStatsCollector.RecordScoringInterrupted(interrupterNetId, gameTime.Value);
    }

    void IMatchStatisticsSink.RecordEnergyCollected(PlayerManager player, int amount)
    {
        if (!CanTrackGameplayStats || player == null || amount <= 0) return;
        matchStatsCollector.RecordEnergyCollected(player.NetworkObjectId, amount, gameTime.Value);
    }

    void IMatchStatisticsSink.RecordEnergyDropped(PlayerManager player, int amount)
    {
        if (!CanTrackGameplayStats || player == null || amount <= 0) return;
        matchStatsCollector.RecordEnergyDropped(player.NetworkObjectId, amount, gameTime.Value);
    }

    void IMatchStatisticsSink.RecordBerryEaten(PlayerManager player, BerryType berryType)
    {
        if (!CanTrackGameplayStats || player == null) return;
        matchStatsCollector.RecordBerryEaten(player.NetworkObjectId, berryType, gameTime.Value);
    }

    void IMatchStatisticsSink.RecordJumpPadUsed(PlayerManager player, bool isBigJumpPad)
    {
        if (!CanTrackGameplayStats || player == null) return;
        matchStatsCollector.RecordJumpPadUsed(player.NetworkObjectId, isBigJumpPad, gameTime.Value);
    }

    void IMatchStatisticsSink.RecordServerActionStat(ulong playerNetId, StatKey key, int amount, string contextTag)
    {
        if (!CanTrackGameplayStats || amount <= 0) return;
        matchStatsCollector.RecordActionStat(playerNetId, key, amount, gameTime.Value, contextTag);
    }

    void IMatchStatisticsSink.ReportOwnerActionStat(PlayerManager player, StatKey key, int amount)
    {
        if (player == null || !player.IsSpawned || amount <= 0 || gameState.Value != GameState.Playing) return;
        if (!IsAllowedOwnerActionStat(key)) return;

        if (IsServer)
        {
            if (matchStatsCollector != null && !matchStatsFinalized)
            {
                matchStatsCollector.RecordActionStat(player.NetworkObjectId, key, amount, gameTime.Value);
            }
            return;
        }

        if (player.IsLocalHuman)
        {
            ReportOwnerActionStatServerRpc(player.NetworkObjectId, key, amount);
        }
    }

    void IMatchStatisticsSink.RecordRaceFinished(PlayerManager player, int placement, float finishTimeSeconds)
    {
        if (!CanTrackGameplayStats || player == null) return;
        matchStatsCollector.RecordRaceFinished(player.NetworkObjectId, placement, finishTimeSeconds, gameTime.Value);
    }
}
