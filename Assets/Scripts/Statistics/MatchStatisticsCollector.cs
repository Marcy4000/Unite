using System;
using System.Collections.Generic;
using UnityEngine;

namespace Unite.Statistics
{
    /// <summary>
    /// Identity and loadout metadata registered for each participant in a match.
    /// </summary>
    public struct ParticipantRegistration
    {
        public ulong networkObjectId;
        public ulong ownerClientId;
        public string playerId;
        public string playerName;
        public bool isBot;
        public Team team;
        public short pokemonId;
        public string pokemonName;
        public PokemonClass pokemonClass;
        public AvailableBattleItems battleItem;
        public AvailableHeldItems[] heldItems;
    }

    /// <summary>
    /// Optional end-of-match overlay data supplied during finalization (e.g., race/royale placements, final moves).
    /// </summary>
    public struct PlayerFinalizationOverlay
    {
        public bool hasPlacement;
        public int placement;
        public bool hasRaceFinishTime;
        public int raceFinishTimeMs;
        public bool hasLoadoutSnapshot;
        public AvailableMoves moveA;
        public AvailableMoves moveB;
        public AvailableMoves uniteMove;
        public bool moveAUpgraded;
        public bool moveBUpgraded;
        public bool uniteMoveUpgraded;
        public AvailableBattleItems battleItem;
        public bool hasFinalLevel;
        public int finalLevel;
    }

    /// <summary>
    /// Pure C# server-authoritative collector for a single match.
    /// Retains participants across disconnects and computes streaks, multi-kills, outcomes, and MVPs.
    /// </summary>
    public sealed class MatchStatisticsCollector
    {
        public const float MultiKillWindowSeconds = 5f;
        public const int ShutdownSpreeThreshold = 3;
        public const float MaxWalkSampleDistanceMeters = 12f;

        private sealed class ParticipantState
        {
            public ParticipantRegistration Registration;
            public ExtendedPlayerMatchStats Stats;
            public AvailableMoves MoveA = AvailableMoves.LockedMove;
            public AvailableMoves MoveB = AvailableMoves.LockedMove;
            public AvailableMoves UniteMove = AvailableMoves.LockedMove;
            public bool MoveAUpgraded;
            public bool MoveBUpgraded;
            public bool UniteMoveUpgraded;

            public int CurrentKillSpree;
            public int CurrentMultiKill;
            public float LastPlayerKillTime = -999f;

            public float DeadSecondsFraction;
            public float InCombatSecondsFraction;
            public float DistanceMetersFraction;
            public bool HasLastPosition;
            public Vector3 LastPosition;

            public bool HasDirtyContinuousStats;
            public ExtendedPlayerMatchStats LastSyncedStats;
        }

        private readonly Dictionary<string, ParticipantState> byPlayerId = new Dictionary<string, ParticipantState>(StringComparer.Ordinal);
        private readonly Dictionary<ulong, ParticipantState> byNetworkId = new Dictionary<ulong, ParticipantState>();
        private readonly List<ParticipantState> orderedParticipants = new List<ParticipantState>();

        private string matchId;
        private bool firstBloodAwarded;
        private bool finalized;

        public string MatchId => matchId;
        public bool IsFinalized => finalized;
        public int ParticipantCount => orderedParticipants.Count;

        public event Action<ulong, StatIncrementEvent> OnStatIncremented;

        public MatchStatisticsCollector(string matchId = null)
        {
            Reset(matchId);
        }

        public void Reset(string newMatchId = null)
        {
            byPlayerId.Clear();
            byNetworkId.Clear();
            orderedParticipants.Clear();
            matchId = string.IsNullOrWhiteSpace(newMatchId) ? Guid.NewGuid().ToString("N") : newMatchId;
            firstBloodAwarded = false;
            finalized = false;
        }

        public void RegisterParticipant(ParticipantRegistration registration)
        {
            string resolvedId = ResolvePlayerId(registration.playerId, registration.networkObjectId);
            registration.playerId = resolvedId;
            registration.playerName ??= string.Empty;
            registration.pokemonName ??= string.Empty;
            registration.heldItems ??= Array.Empty<AvailableHeldItems>();

            if (byPlayerId.TryGetValue(resolvedId, out var existing))
            {
                if (existing.Registration.networkObjectId != 0 && existing.Registration.networkObjectId != registration.networkObjectId)
                {
                    byNetworkId.Remove(existing.Registration.networkObjectId);
                }

                existing.Registration = MergeRegistration(existing.Registration, registration);
                if (registration.networkObjectId != 0)
                {
                    byNetworkId[registration.networkObjectId] = existing;
                }
                return;
            }

            var state = new ParticipantState
            {
                Registration = registration,
                Stats = new ExtendedPlayerMatchStats { finalLevel = 1 }
            };

            byPlayerId[resolvedId] = state;
            if (registration.networkObjectId != 0)
            {
                byNetworkId[registration.networkObjectId] = state;
            }
            orderedParticipants.Add(state);
        }

        public void UpdateParticipantLoadout(
            ulong networkObjectId,
            AvailableMoves moveA,
            AvailableMoves moveB,
            AvailableMoves uniteMove,
            bool moveAUpgraded,
            bool moveBUpgraded,
            bool uniteMoveUpgraded,
            AvailableBattleItems battleItem = AvailableBattleItems.None)
        {
            if (!TryGetState(networkObjectId, out var state)) return;
            if (moveA != AvailableMoves.LockedMove) { state.MoveA = moveA; state.MoveAUpgraded = moveAUpgraded; }
            if (moveB != AvailableMoves.LockedMove) { state.MoveB = moveB; state.MoveBUpgraded = moveBUpgraded; }
            if (uniteMove != AvailableMoves.LockedMove) { state.UniteMove = uniteMove; state.UniteMoveUpgraded = uniteMoveUpgraded; }
            if (battleItem != AvailableBattleItems.None) state.Registration.battleItem = battleItem;
        }

        public void UpdateParticipantPokemon(ulong networkObjectId, short pokemonId, string pokemonName, PokemonClass pokemonClass)
        {
            if (!TryGetState(networkObjectId, out var state)) return;
            if (pokemonId >= 0) state.Registration.pokemonId = pokemonId;
            if (!string.IsNullOrEmpty(pokemonName)) state.Registration.pokemonName = pokemonName;
            state.Registration.pokemonClass = pokemonClass;
        }

        public bool TryGetStats(string playerId, out ExtendedPlayerMatchStats stats)
        {
            if (!string.IsNullOrEmpty(playerId) && byPlayerId.TryGetValue(playerId, out var state))
            {
                stats = state.Stats;
                return true;
            }
            stats = default;
            return false;
        }

        public bool TryGetStatsByNetworkId(ulong networkObjectId, out ExtendedPlayerMatchStats stats)
        {
            if (byNetworkId.TryGetValue(networkObjectId, out var state))
            {
                stats = state.Stats;
                return true;
            }
            stats = default;
            return false;
        }

        public void RecordDamage(
            ulong attackerNetId,
            PokemonType attackerType,
            ulong victimNetId,
            PokemonType victimType,
            int totalResolvedDamage,
            int healthDamage,
            int shieldAbsorbed,
            bool wasCriticalHit,
            float matchTime)
        {
            if (finalized || totalResolvedDamage <= 0) return;

            if (attackerType == PokemonType.Player && attackerNetId != victimNetId && TryGetState(attackerNetId, out var attacker))
            {
                AddStat(attacker, StatKey.DamageDealtTotal, totalResolvedDamage, matchTime);
                if (wasCriticalHit) AddStat(attacker, StatKey.CriticalHitsDealt, 1, matchTime);

                switch (victimType)
                {
                    case PokemonType.Player:
                        AddStat(attacker, StatKey.DamageDealtToPlayers, totalResolvedDamage, matchTime);
                        if (healthDamage > 0) AddStat(attacker, StatKey.HealthDamageDealtToPlayers, healthDamage, matchTime);
                        if (shieldAbsorbed > 0) AddStat(attacker, StatKey.ShieldDamageDealtToPlayers, shieldAbsorbed, matchTime);
                        if (wasCriticalHit) AddStat(attacker, StatKey.CriticalHitsToPlayers, 1, matchTime);
                        break;
                    case PokemonType.Wild:
                        AddStat(attacker, StatKey.DamageDealtToWilds, totalResolvedDamage, matchTime);
                        break;
                    case PokemonType.Objective:
                        AddStat(attacker, StatKey.DamageDealtToObjectives, totalResolvedDamage, matchTime);
                        break;
                }
            }

            if (victimType == PokemonType.Player && TryGetState(victimNetId, out var victim))
            {
                AddStat(victim, StatKey.DamageTakenTotal, totalResolvedDamage, matchTime);
                if (attackerType == PokemonType.Player && attackerNetId != victimNetId)
                {
                    AddStat(victim, StatKey.DamageTakenFromPlayers, totalResolvedDamage, matchTime);
                }
                if (shieldAbsorbed > 0)
                {
                    AddStat(victim, StatKey.ShieldDamageAbsorbed, shieldAbsorbed, matchTime);
                }
            }
        }

        public void RecordHealing(ulong healerNetId, bool hasPlayerHealer, ulong recipientNetId, int actualHealAmount, float matchTime)
        {
            if (finalized || actualHealAmount <= 0) return;

            bool hasRecipient = TryGetState(recipientNetId, out var recipient);
            if (!hasPlayerHealer)
            {
                if (hasRecipient)
                {
                    AddStat(recipient, StatKey.HealingReceivedFromEnvironment, actualHealAmount, matchTime);
                }
                return;
            }

            if (TryGetState(healerNetId, out var healer))
            {
                AddStat(healer, StatKey.HealingDone, actualHealAmount, matchTime);
                if (healerNetId == recipientNetId)
                {
                    AddStat(healer, StatKey.HealingDoneToSelf, actualHealAmount, matchTime);
                }
                else
                {
                    AddStat(healer, StatKey.HealingDoneToAllies, actualHealAmount, matchTime);
                    if (hasRecipient)
                    {
                        AddStat(recipient, StatKey.HealingReceivedFromAllies, actualHealAmount, matchTime);
                    }
                }
            }
        }

        public void RecordShieldGranted(ulong sourceNetId, ulong recipientNetId, int shieldAmount, float matchTime)
        {
            if (finalized || shieldAmount <= 0) return;
            if (!TryGetState(sourceNetId, out var source)) return;

            if (sourceNetId == recipientNetId)
            {
                AddStat(source, StatKey.ShieldsGrantedToSelf, shieldAmount, matchTime);
            }
            else
            {
                AddStat(source, StatKey.ShieldsGrantedToAllies, shieldAmount, matchTime);
            }
        }

        public void RecordHindrance(ulong sourceNetId, bool hasPlayerSource, ulong victimNetId, float durationSeconds, bool isTimed, float matchTime)
        {
            if (finalized) return;

            if (TryGetState(victimNetId, out var victim))
            {
                AddStat(victim, StatKey.HindrancesSuffered, 1, matchTime);
            }

            if (hasPlayerSource && sourceNetId != victimNetId && TryGetState(sourceNetId, out var source))
            {
                AddStat(source, StatKey.HindrancesInflicted, 1, matchTime);
                if (isTimed && float.IsFinite(durationSeconds) && durationSeconds > 0f)
                {
                    int durationMs = Mathf.RoundToInt(durationSeconds * 1000f);
                    if (durationMs > 0)
                    {
                        AddStat(source, StatKey.HindranceDurationInflictedMs, durationMs, matchTime);
                    }
                }
            }
        }

        public void RecordPlayerKnockout(ulong killerNetId, bool hasPlayerKiller, ulong victimNetId, IReadOnlyList<ulong> assistantNetIds, float matchTime, string victimPokemonName = null)
        {
            if (finalized) return;

            int victimSpreeBeforeDeath = 0;
            if (TryGetState(victimNetId, out var victim))
            {
                victimSpreeBeforeDeath = victim.CurrentKillSpree;
                victim.CurrentKillSpree = 0;
                victim.CurrentMultiKill = 0;
                AddStat(victim, StatKey.Deaths, 1, matchTime, victimPokemonName);
            }

            if (!hasPlayerKiller || killerNetId == victimNetId || !TryGetState(killerNetId, out var killer))
            {
                return;
            }

            AddStat(killer, StatKey.Kills, 1, matchTime, victimPokemonName);

            if (!firstBloodAwarded)
            {
                firstBloodAwarded = true;
                AddStat(killer, StatKey.FirstBlood, 1, matchTime, victimPokemonName);
            }

            killer.CurrentKillSpree++;
            ApplyMaxStat(killer, StatKey.HighestKillSpree, killer.CurrentKillSpree, matchTime, victimPokemonName);

            if (matchTime - killer.LastPlayerKillTime <= MultiKillWindowSeconds && killer.LastPlayerKillTime >= 0f)
            {
                killer.CurrentMultiKill++;
            }
            else
            {
                killer.CurrentMultiKill = 1;
            }
            killer.LastPlayerKillTime = matchTime;

            ApplyMaxStat(killer, StatKey.MaxMultiKill, killer.CurrentMultiKill, matchTime, victimPokemonName);
            if (killer.CurrentMultiKill == 2) AddStat(killer, StatKey.DoubleKills, 1, matchTime, victimPokemonName);
            else if (killer.CurrentMultiKill == 3) AddStat(killer, StatKey.TripleKills, 1, matchTime, victimPokemonName);
            else if (killer.CurrentMultiKill == 4) AddStat(killer, StatKey.QuadraKills, 1, matchTime, victimPokemonName);
            else if (killer.CurrentMultiKill >= 5) AddStat(killer, StatKey.PentaKills, 1, matchTime, victimPokemonName);

            int assistantCount = assistantNetIds != null ? assistantNetIds.Count : 0;
            if (assistantCount == 0)
            {
                AddStat(killer, StatKey.SoloKills, 1, matchTime, victimPokemonName);
            }

            if (victimSpreeBeforeDeath >= ShutdownSpreeThreshold)
            {
                AddStat(killer, StatKey.ShutdownKills, 1, matchTime, victimPokemonName);
            }

            if (assistantNetIds != null)
            {
                for (int i = 0; i < assistantNetIds.Count; i++)
                {
                    ulong assistantId = assistantNetIds[i];
                    if (assistantId == killerNetId || assistantId == victimNetId) continue;
                    if (TryGetState(assistantId, out var assistant))
                    {
                        AddStat(assistant, StatKey.Assists, 1, matchTime, victimPokemonName);
                    }
                }
            }
        }

        public void RecordWildKnockout(ulong killerNetId, float matchTime, string wildName = null)
        {
            if (finalized) return;
            if (TryGetState(killerNetId, out var killer))
            {
                AddStat(killer, StatKey.WildPokemonKills, 1, matchTime, wildName);
            }
        }

        public void RecordObjectiveKnockout(ulong killerNetId, ObjectiveType objectiveType, IReadOnlyList<ulong> assistantNetIds, float matchTime)
        {
            if (finalized) return;
            string tag = objectiveType.ToString();

            if (TryGetState(killerNetId, out var killer))
            {
                AddStat(killer, StatKey.ObjectivesSecured, 1, matchTime, tag);
                StatKey specificKey = StatDefinitions.ObjectiveKey(objectiveType);
                if (specificKey != StatKey.None)
                {
                    AddStat(killer, specificKey, 1, matchTime, tag);
                }
            }

            if (assistantNetIds != null)
            {
                for (int i = 0; i < assistantNetIds.Count; i++)
                {
                    ulong assistantId = assistantNetIds[i];
                    if (assistantId == killerNetId) continue;
                    if (TryGetState(assistantId, out var assistant))
                    {
                        AddStat(assistant, StatKey.Assists, 1, matchTime, tag);
                        AddStat(assistant, StatKey.ObjectiveAssists, 1, matchTime, tag);
                    }
                }
            }
        }

        public void RecordBuffClaimed(ulong playerNetId, bool isRedBuff, float matchTime)
        {
            if (finalized || !TryGetState(playerNetId, out var state)) return;
            AddStat(state, isRedBuff ? StatKey.RedBuffsClaimed : StatKey.BlueBuffsClaimed, 1, matchTime, isRedBuff ? "RedBuff" : "BlueBuff");
        }

        public void RecordExperience(ulong playerNetId, int amount, int newDisplayLevel, float matchTime)
        {
            if (finalized || !TryGetState(playerNetId, out var state)) return;
            if (amount > 0) AddStat(state, StatKey.TotalExpEarned, amount, matchTime);
            if (newDisplayLevel > 0) ApplyMaxStat(state, StatKey.FinalLevel, newDisplayLevel, matchTime);
        }

        public void RecordEvolution(ulong playerNetId, float matchTime)
        {
            if (finalized || !TryGetState(playerNetId, out var state)) return;
            AddStat(state, StatKey.EvolutionsCompleted, 1, matchTime);
        }

        public void RecordGoalScored(ulong scorerNetId, int points, bool isFinalStretch, float matchTime)
        {
            if (finalized || points <= 0 || !TryGetState(scorerNetId, out var state)) return;
            AddStat(state, StatKey.PointsScored, points, matchTime);
            AddStat(state, StatKey.GoalsScoredCount, 1, matchTime);
            ApplyMaxStat(state, StatKey.LargestSingleScore, points, matchTime);
            if (isFinalStretch)
            {
                AddStat(state, StatKey.FinalStretchPointsScored, points, matchTime);
            }
        }

        public void RecordGoalZoneImpact(ulong scorerNetId, int overcapPoints, bool destroyedGoalZone, float matchTime)
        {
            if (finalized || !TryGetState(scorerNetId, out var state)) return;
            if (overcapPoints > 0) AddStat(state, StatKey.OvercapPointsScored, overcapPoints, matchTime);
            if (destroyedGoalZone) AddStat(state, StatKey.GoalZonesDestroyed, 1, matchTime);
        }

        public void RecordScoringInterrupted(ulong interrupterNetId, float matchTime)
        {
            if (finalized || !TryGetState(interrupterNetId, out var state)) return;
            AddStat(state, StatKey.ScoringAttemptsInterrupted, 1, matchTime);
        }

        public void RecordEnergyCollected(ulong playerNetId, int amount, float matchTime)
        {
            if (finalized || amount <= 0 || !TryGetState(playerNetId, out var state)) return;
            AddStat(state, StatKey.AeosEnergyCollected, amount, matchTime);
        }

        public void RecordEnergyDropped(ulong playerNetId, int amount, float matchTime)
        {
            if (finalized || amount <= 0 || !TryGetState(playerNetId, out var state)) return;
            AddStat(state, StatKey.AeosEnergyDroppedOnDeath, amount, matchTime);
        }

        public void RecordBerryEaten(ulong playerNetId, BerryType berryType, float matchTime)
        {
            if (finalized || !TryGetState(playerNetId, out var state)) return;
            AddStat(state, berryType == BerryType.HealBerry ? StatKey.HealBerriesEaten : StatKey.SpeedBerriesEaten, 1, matchTime, berryType.ToString());
        }

        public void RecordJumpPadUsed(ulong playerNetId, bool isBigJumpPad, float matchTime)
        {
            if (finalized || !TryGetState(playerNetId, out var state)) return;
            AddStat(state, isBigJumpPad ? StatKey.BigJumpPadUses : StatKey.SmallJumpPadUses, 1, matchTime);
        }

        public void RecordActionStat(ulong playerNetId, StatKey key, int amount, float matchTime, string contextTag = null)
        {
            if (finalized || amount <= 0 || !TryGetState(playerNetId, out var state)) return;
            if (!IsSupportedDirectIncrement(key)) return;
            AddStat(state, key, amount, matchTime, contextTag);
        }

        public void RecordRaceFinished(ulong playerNetId, int placement, float finishTimeSeconds, float matchTime)
        {
            if (finalized || !TryGetState(playerNetId, out var state)) return;
            if (placement > 0)
            {
                ApplyMinNonZeroStat(state, StatKey.RacePlacement, placement, matchTime);
            }
            int finishMs = Mathf.Max(1, Mathf.RoundToInt(Mathf.Max(0f, finishTimeSeconds) * 1000f));
            ApplyMinNonZeroStat(state, StatKey.RaceFinishTimeMs, finishMs, matchTime);
        }

        public void SamplePlayerTick(ulong playerNetId, Vector3 worldPosition, bool isAlive, bool isInCombat, float deltaSeconds, float matchTime)
        {
            if (finalized || deltaSeconds <= 0f || !TryGetState(playerNetId, out var state)) return;

            if (!isAlive)
            {
                state.HasLastPosition = false;
                state.DeadSecondsFraction += deltaSeconds;
                int wholeDead = Mathf.FloorToInt(state.DeadSecondsFraction);
                if (wholeDead > 0)
                {
                    state.DeadSecondsFraction -= wholeDead;
                    AddStat(state, StatKey.TimeSpentDeadSeconds, wholeDead, matchTime);
                }
                return;
            }

            if (isInCombat)
            {
                state.InCombatSecondsFraction += deltaSeconds;
                int wholeCombat = Mathf.FloorToInt(state.InCombatSecondsFraction);
                if (wholeCombat > 0)
                {
                    state.InCombatSecondsFraction -= wholeCombat;
                    AddStat(state, StatKey.TimeInCombatSeconds, wholeCombat, matchTime);
                }
            }

            if (state.HasLastPosition)
            {
                Vector3 flatDelta = worldPosition - state.LastPosition;
                flatDelta.y = 0f;
                float distance = flatDelta.magnitude;
                if (distance > 0.05f && distance <= MaxWalkSampleDistanceMeters)
                {
                    state.DistanceMetersFraction += distance;
                    int wholeMeters = Mathf.FloorToInt(state.DistanceMetersFraction);
                    if (wholeMeters > 0)
                    {
                        state.DistanceMetersFraction -= wholeMeters;
                        AddStat(state, StatKey.DistanceTraveledMeters, wholeMeters, matchTime);
                    }
                }
            }

            state.LastPosition = worldPosition;
            state.HasLastPosition = true;
        }

        /// <summary>
        /// Produces batched live delta events for continuous stats for any human player whose continuous counters changed.
        /// Keeps network overhead minimal while still allowing live mid-match UI/missions on remote clients.
        /// </summary>
        public void FlushDirtyContinuousEvents(float matchTime, Action<ulong, StatIncrementEvent> onDelta)
        {
            if (onDelta == null) return;
            for (int i = 0; i < orderedParticipants.Count; i++)
            {
                var state = orderedParticipants[i];
                if (!state.HasDirtyContinuousStats || state.Registration.isBot) continue;

                state.HasDirtyContinuousStats = false;
                var all = StatDefinitions.All;
                for (int s = 0; s < all.Count; s++)
                {
                    var def = all[s];
                    if (def.IsDiscreteLiveEvent) continue;
                    long current = state.Stats.GetValue(def.Key);
                    long previous = state.LastSyncedStats.GetValue(def.Key);
                    long delta = current - previous;
                    if (delta <= 0) continue;

                    state.LastSyncedStats.SetValue(def.Key, current);
                    onDelta(state.Registration.ownerClientId, new StatIncrementEvent
                    {
                        matchId = matchId,
                        playerId = state.Registration.playerId,
                        isLocalPlayer = true,
                        isBot = false,
                        statKey = def.Key,
                        delta = delta,
                        newMatchTotal = current,
                        matchTimeSeconds = matchTime,
                        contextTag = string.Empty
                    });
                }
            }
        }

        public MatchStatisticsReport FinalizeReport(
            MatchContext context,
            Func<string, PlayerFinalizationOverlay> overlayResolver = null)
        {
            finalized = true;
            context.matchId = matchId;
            if (context.timestampUtcSeconds <= 0)
            {
                context.timestampUtcSeconds = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            }

            int botCount = 0;
            int humanCount = 0;
            var summaries = new PlayerMatchSummary[orderedParticipants.Count];

            for (int i = 0; i < orderedParticipants.Count; i++)
            {
                var state = orderedParticipants[i];
                if (state.Registration.isBot) botCount++;
                else humanCount++;

                var overlay = overlayResolver != null ? overlayResolver(state.Registration.playerId) : default;
                var stats = state.Stats;

                int placement = overlay.hasPlacement ? overlay.placement : 0;
                if (overlay.hasPlacement)
                {
                    if (context.modeKind == MatchModeKind.PsyduckRacing) stats.racePlacement = placement;
                    else if (context.modeKind == MatchModeKind.UniteRoyale) stats.royalePlacement = placement;
                }
                if (overlay.hasRaceFinishTime && overlay.raceFinishTimeMs > 0)
                {
                    stats.raceFinishTimeMs = overlay.raceFinishTimeMs;
                }
                if (overlay.hasFinalLevel && overlay.finalLevel > stats.finalLevel)
                {
                    stats.finalLevel = overlay.finalLevel;
                }

                AvailableMoves moveA = overlay.hasLoadoutSnapshot && overlay.moveA != AvailableMoves.LockedMove ? overlay.moveA : state.MoveA;
                AvailableMoves moveB = overlay.hasLoadoutSnapshot && overlay.moveB != AvailableMoves.LockedMove ? overlay.moveB : state.MoveB;
                AvailableMoves uniteMove = overlay.hasLoadoutSnapshot && overlay.uniteMove != AvailableMoves.LockedMove ? overlay.uniteMove : state.UniteMove;
                bool moveAUp = overlay.hasLoadoutSnapshot ? overlay.moveAUpgraded : state.MoveAUpgraded;
                bool moveBUp = overlay.hasLoadoutSnapshot ? overlay.moveBUpgraded : state.MoveBUpgraded;
                bool uniteUp = overlay.hasLoadoutSnapshot ? overlay.uniteMoveUpgraded : state.UniteMoveUpgraded;
                AvailableBattleItems battleItem = overlay.hasLoadoutSnapshot && overlay.battleItem != AvailableBattleItems.None
                    ? overlay.battleItem
                    : state.Registration.battleItem;

                int battleScore = CalculateBattleScore(stats);
                MatchOutcome outcome = ResolveOutcome(context, state.Registration.team, placement);

                summaries[i] = new PlayerMatchSummary
                {
                    playerId = state.Registration.playerId,
                    playerName = state.Registration.playerName ?? string.Empty,
                    isBot = state.Registration.isBot,
                    team = state.Registration.team,
                    pokemonId = state.Registration.pokemonId,
                    pokemonName = state.Registration.pokemonName ?? string.Empty,
                    pokemonClass = state.Registration.pokemonClass,
                    moveA = moveA,
                    moveB = moveB,
                    uniteMove = uniteMove,
                    moveAUpgraded = moveAUp,
                    moveBUpgraded = moveBUp,
                    uniteMoveUpgraded = uniteUp,
                    battleItem = battleItem,
                    heldItems = state.Registration.heldItems ?? Array.Empty<AvailableHeldItems>(),
                    outcome = outcome,
                    placement = placement,
                    isMvp = false,
                    battleScore = battleScore,
                    stats = stats
                };
            }

            AssignMvps(context, summaries);

            context.botCount = botCount;
            context.humanCount = humanCount;
            context.hasBots = botCount > 0;

            return new MatchStatisticsReport
            {
                context = context,
                players = summaries
            };
        }

        private static MatchOutcome ResolveOutcome(MatchContext context, Team playerTeam, int placement)
        {
            if (context.modeKind == MatchModeKind.PsyduckRacing)
            {
                if (placement <= 0) return MatchOutcome.Unknown;
                return placement <= 3 ? MatchOutcome.Win : MatchOutcome.Loss;
            }
            if (context.modeKind == MatchModeKind.UniteRoyale)
            {
                if (placement <= 0) return MatchOutcome.Unknown;
                return placement <= 2 ? MatchOutcome.Win : MatchOutcome.Loss;
            }

            if (context.winningTeam == Team.Neutral)
            {
                return MatchOutcome.Draw;
            }
            return playerTeam == context.winningTeam ? MatchOutcome.Win : MatchOutcome.Loss;
        }

        private static void AssignMvps(MatchContext context, PlayerMatchSummary[] summaries)
        {
            if (summaries.Length == 0) return;

            if (context.modeKind == MatchModeKind.PsyduckRacing || context.modeKind == MatchModeKind.UniteRoyale)
            {
                for (int i = 0; i < summaries.Length; i++)
                {
                    if (summaries[i].placement == 1)
                    {
                        summaries[i].isMvp = true;
                    }
                }
                return;
            }

            AssignTeamMvp(summaries, Team.Blue);
            AssignTeamMvp(summaries, Team.Orange);
        }

        private static void AssignTeamMvp(PlayerMatchSummary[] summaries, Team team)
        {
            int bestIndex = -1;
            int bestBattleScore = int.MinValue;
            int bestPoints = int.MinValue;
            int bestKills = int.MinValue;

            for (int i = 0; i < summaries.Length; i++)
            {
                if (summaries[i].team != team) continue;
                int bs = summaries[i].battleScore;
                int pts = summaries[i].stats.pointsScored;
                int kills = summaries[i].stats.kills;
                if (bestIndex < 0 || bs > bestBattleScore ||
                    (bs == bestBattleScore && pts > bestPoints) ||
                    (bs == bestBattleScore && pts == bestPoints && kills > bestKills))
                {
                    bestIndex = i;
                    bestBattleScore = bs;
                    bestPoints = pts;
                    bestKills = kills;
                }
            }

            if (bestIndex >= 0)
            {
                summaries[bestIndex].isMvp = true;
            }
        }

        private static int CalculateBattleScore(ExtendedPlayerMatchStats stats)
        {
            var legacy = new PlayerStats(
                string.Empty,
                (ushort)Mathf.Clamp(stats.kills, 0, ushort.MaxValue),
                (ushort)Mathf.Clamp(stats.deaths, 0, ushort.MaxValue),
                (ushort)Mathf.Clamp(stats.assists, 0, ushort.MaxValue),
                (ushort)Mathf.Clamp(stats.pointsScored, 0, ushort.MaxValue),
                (uint)Mathf.Max(0, stats.damageDealtToPlayers),
                (uint)Mathf.Max(0, stats.damageTakenFromPlayers),
                (uint)Mathf.Max(0, stats.healingDone));
            return legacy.CalculateBattleScore();
        }

        private static bool IsSupportedDirectIncrement(StatKey key)
        {
            switch (key)
            {
                case StatKey.BasicAttacksPerformed:
                case StatKey.MoveAUses:
                case StatKey.MoveBUses:
                case StatKey.UniteMoveUses:
                case StatKey.BattleItemUses:
                case StatKey.RecallsCompleted:
                case StatKey.QuickChatsSent:
                case StatKey.VolleyballHits:
                case StatKey.VolleyballReturns:
                case StatKey.VolleyballPointsScored:
                case StatKey.RaceLapsCompleted:
                case StatKey.RaceItemBoxesCollected:
                case StatKey.RaceEnergyPickups:
                case StatKey.RaceDashPadsUsed:
                    return true;
                default:
                    return false;
            }
        }

        private bool TryGetState(ulong networkObjectId, out ParticipantState state)
        {
            if (networkObjectId == 0)
            {
                state = null;
                return false;
            }
            return byNetworkId.TryGetValue(networkObjectId, out state);
        }

        private void AddStat(ParticipantState state, StatKey key, long delta, float matchTime, string contextTag = null)
        {
            if (delta <= 0) return;
            long updated = state.Stats.AddValue(key, delta);
            EmitOrMarkDirty(state, key, delta, updated, matchTime, contextTag);
        }

        private void ApplyMaxStat(ParticipantState state, StatKey key, long candidate, float matchTime, string contextTag = null)
        {
            long previous = state.Stats.GetValue(key);
            if (!state.Stats.ApplyMax(key, candidate, out long updated)) return;
            EmitOrMarkDirty(state, key, updated - previous, updated, matchTime, contextTag);
        }

        private void ApplyMinNonZeroStat(ParticipantState state, StatKey key, long candidate, float matchTime, string contextTag = null)
        {
            if (!state.Stats.ApplyMinNonZero(key, candidate, out long updated)) return;
            EmitOrMarkDirty(state, key, updated, updated, matchTime, contextTag);
        }

        private void EmitOrMarkDirty(ParticipantState state, StatKey key, long delta, long updated, float matchTime, string contextTag)
        {
            if (StatDefinitions.IsDiscreteLiveEvent(key))
            {
                OnStatIncremented?.Invoke(state.Registration.ownerClientId, new StatIncrementEvent
                {
                    matchId = matchId,
                    playerId = state.Registration.playerId,
                    isLocalPlayer = false,
                    isBot = state.Registration.isBot,
                    statKey = key,
                    delta = delta,
                    newMatchTotal = updated,
                    matchTimeSeconds = matchTime,
                    contextTag = contextTag ?? string.Empty
                });
            }
            else
            {
                state.HasDirtyContinuousStats = true;
            }
        }

        private static string ResolvePlayerId(string playerId, ulong networkObjectId)
        {
            return !string.IsNullOrWhiteSpace(playerId) ? playerId : $"net_{networkObjectId}";
        }

        private static ParticipantRegistration MergeRegistration(ParticipantRegistration previous, ParticipantRegistration incoming)
        {
            if (incoming.networkObjectId != 0) previous.networkObjectId = incoming.networkObjectId;
            if (incoming.ownerClientId != 0 || previous.ownerClientId == 0) previous.ownerClientId = incoming.ownerClientId;
            if (!string.IsNullOrEmpty(incoming.playerName)) previous.playerName = incoming.playerName;
            previous.isBot = incoming.isBot;
            if (incoming.team != Team.Neutral || previous.team == Team.Neutral) previous.team = incoming.team;
            if (incoming.pokemonId >= 0) previous.pokemonId = incoming.pokemonId;
            if (!string.IsNullOrEmpty(incoming.pokemonName)) previous.pokemonName = incoming.pokemonName;
            previous.pokemonClass = incoming.pokemonClass;
            if (incoming.battleItem != AvailableBattleItems.None) previous.battleItem = incoming.battleItem;
            if (incoming.heldItems != null && incoming.heldItems.Length > 0) previous.heldItems = incoming.heldItems;
            return previous;
        }
    }
}
