using System;
using System.Collections.Generic;
using UnityEngine;

namespace Unite.Statistics
{
    /// <summary>
    /// Aggregated totals and single-match personal bests across any filtered slice of matches.
    /// Uses 64-bit integers for cumulative counters to prevent lifetime overflow.
    /// </summary>
    [Serializable]
    public sealed class StatBucket
    {
        public int matchesPlayed;
        public int wins;
        public int losses;
        public int draws;
        public int mvpCount;
        public int surrenderedMatches;
        public long totalMatchDurationSeconds;
        public long totalBattleScore;

        // Core totals
        public long kills;
        public long deaths;
        public long assists;
        public long pointsScored;
        public long damageDealtToPlayers;
        public long damageTakenFromPlayers;
        public long healingDone;

        // Expanded Combat totals
        public long damageDealtToWilds;
        public long damageDealtToObjectives;
        public long damageDealtTotal;
        public long damageTakenTotal;
        public long healthDamageDealtToPlayers;
        public long shieldDamageDealtToPlayers;
        public long criticalHitsDealt;
        public long criticalHitsToPlayers;
        public long healingDoneToSelf;
        public long healingDoneToAllies;
        public long healingReceivedFromAllies;
        public long healingReceivedFromEnvironment;
        public long shieldsGrantedToSelf;
        public long shieldsGrantedToAllies;
        public long shieldDamageAbsorbed;
        public long hindrancesInflicted;
        public long hindranceDurationInflictedMs;
        public long hindrancesSuffered;
        public long firstBloods;
        public long doubleKills;
        public long tripleKills;
        public long quadraKills;
        public long pentaKills;
        public long soloKills;
        public long shutdownKills;
        public long timeSpentDeadSeconds;
        public long timeInCombatSeconds;

        // Wilds & Objectives totals
        public long wildPokemonKills;
        public long objectivesSecured;
        public long objectiveAssists;
        public long zapdosSecured;
        public long rayquazaSecured;
        public long drednawSecured;
        public long rotomSecured;
        public long registeelSecured;
        public long regiceSecured;
        public long regirockSecured;
        public long redBuffsClaimed;
        public long blueBuffsClaimed;

        // Progression totals
        public long totalExpEarned;
        public long evolutionsCompleted;

        // Scoring & Map totals
        public long goalsScoredCount;
        public long finalStretchPointsScored;
        public long overcapPointsScored;
        public long goalZonesDestroyed;
        public long scoringAttemptsInterrupted;
        public long aeosEnergyCollected;
        public long aeosEnergyDroppedOnDeath;
        public long healBerriesEaten;
        public long speedBerriesEaten;
        public long bigJumpPadUses;
        public long smallJumpPadUses;
        public long recallsCompleted;
        public long quickChatsSent;
        public long distanceTraveledMeters;

        // Actions totals
        public long basicAttacksPerformed;
        public long moveAUses;
        public long moveBUses;
        public long uniteMoveUses;
        public long battleItemUses;

        // Mode-specific totals
        public long volleyballHits;
        public long volleyballReturns;
        public long volleyballPointsScored;
        public long raceLapsCompleted;
        public long raceItemBoxesCollected;
        public long raceEnergyPickups;
        public long raceDashPadsUsed;

        // Personal bests (single-match records)
        public int bestKills;
        public int bestAssists;
        public int bestPointsScored;
        public int bestDamageDealtToPlayers;
        public int bestDamageTakenFromPlayers;
        public int bestHealingDone;
        public int bestKillSpree;
        public int bestMultiKill;
        public int bestSingleScore;
        public int highestFinalLevel;
        public int highestBattleScore;
        public int fastestRaceFinishMs;
        public int bestRacePlacement;
        public int bestRoyalePlacement;

        public float WinRate => matchesPlayed > 0 ? (float)wins / matchesPlayed : 0f;
        public float AverageBattleScore => matchesPlayed > 0 ? (float)totalBattleScore / matchesPlayed : 0f;

        public void RecordMatch(in MatchContext context, in PlayerMatchSummary summary)
        {
            matchesPlayed++;
            if (summary.outcome == MatchOutcome.Win) wins++;
            else if (summary.outcome == MatchOutcome.Loss) losses++;
            else if (summary.outcome == MatchOutcome.Draw) draws++;

            if (summary.isMvp) mvpCount++;
            if (context.surrendered) surrenderedMatches++;
            totalMatchDurationSeconds += Mathf.Max(0, Mathf.RoundToInt(context.matchDurationSeconds));
            totalBattleScore += Mathf.Max(0, summary.battleScore);

            var s = summary.stats;
            kills += s.kills;
            deaths += s.deaths;
            assists += s.assists;
            pointsScored += s.pointsScored;
            damageDealtToPlayers += s.damageDealtToPlayers;
            damageTakenFromPlayers += s.damageTakenFromPlayers;
            healingDone += s.healingDone;

            damageDealtToWilds += s.damageDealtToWilds;
            damageDealtToObjectives += s.damageDealtToObjectives;
            damageDealtTotal += s.damageDealtTotal;
            damageTakenTotal += s.damageTakenTotal;
            healthDamageDealtToPlayers += s.healthDamageDealtToPlayers;
            shieldDamageDealtToPlayers += s.shieldDamageDealtToPlayers;
            criticalHitsDealt += s.criticalHitsDealt;
            criticalHitsToPlayers += s.criticalHitsToPlayers;
            healingDoneToSelf += s.healingDoneToSelf;
            healingDoneToAllies += s.healingDoneToAllies;
            healingReceivedFromAllies += s.healingReceivedFromAllies;
            healingReceivedFromEnvironment += s.healingReceivedFromEnvironment;
            shieldsGrantedToSelf += s.shieldsGrantedToSelf;
            shieldsGrantedToAllies += s.shieldsGrantedToAllies;
            shieldDamageAbsorbed += s.shieldDamageAbsorbed;
            hindrancesInflicted += s.hindrancesInflicted;
            hindranceDurationInflictedMs += s.hindranceDurationInflictedMs;
            hindrancesSuffered += s.hindrancesSuffered;
            firstBloods += s.firstBlood;
            doubleKills += s.doubleKills;
            tripleKills += s.tripleKills;
            quadraKills += s.quadraKills;
            pentaKills += s.pentaKills;
            soloKills += s.soloKills;
            shutdownKills += s.shutdownKills;
            timeSpentDeadSeconds += s.timeSpentDeadSeconds;
            timeInCombatSeconds += s.timeInCombatSeconds;

            wildPokemonKills += s.wildPokemonKills;
            objectivesSecured += s.objectivesSecured;
            objectiveAssists += s.objectiveAssists;
            zapdosSecured += s.zapdosSecured;
            rayquazaSecured += s.rayquazaSecured;
            drednawSecured += s.drednawSecured;
            rotomSecured += s.rotomSecured;
            registeelSecured += s.registeelSecured;
            regiceSecured += s.regiceSecured;
            regirockSecured += s.regirockSecured;
            redBuffsClaimed += s.redBuffsClaimed;
            blueBuffsClaimed += s.blueBuffsClaimed;

            totalExpEarned += s.totalExpEarned;
            evolutionsCompleted += s.evolutionsCompleted;

            goalsScoredCount += s.goalsScoredCount;
            finalStretchPointsScored += s.finalStretchPointsScored;
            overcapPointsScored += s.overcapPointsScored;
            goalZonesDestroyed += s.goalZonesDestroyed;
            scoringAttemptsInterrupted += s.scoringAttemptsInterrupted;
            aeosEnergyCollected += s.aeosEnergyCollected;
            aeosEnergyDroppedOnDeath += s.aeosEnergyDroppedOnDeath;
            healBerriesEaten += s.healBerriesEaten;
            speedBerriesEaten += s.speedBerriesEaten;
            bigJumpPadUses += s.bigJumpPadUses;
            smallJumpPadUses += s.smallJumpPadUses;
            recallsCompleted += s.recallsCompleted;
            quickChatsSent += s.quickChatsSent;
            distanceTraveledMeters += s.distanceTraveledMeters;

            basicAttacksPerformed += s.basicAttacksPerformed;
            moveAUses += s.moveAUses;
            moveBUses += s.moveBUses;
            uniteMoveUses += s.uniteMoveUses;
            battleItemUses += s.battleItemUses;

            volleyballHits += s.volleyballHits;
            volleyballReturns += s.volleyballReturns;
            volleyballPointsScored += s.volleyballPointsScored;
            raceLapsCompleted += s.raceLapsCompleted;
            raceItemBoxesCollected += s.raceItemBoxesCollected;
            raceEnergyPickups += s.raceEnergyPickups;
            raceDashPadsUsed += s.raceDashPadsUsed;

            bestKills = Math.Max(bestKills, s.kills);
            bestAssists = Math.Max(bestAssists, s.assists);
            bestPointsScored = Math.Max(bestPointsScored, s.pointsScored);
            bestDamageDealtToPlayers = Math.Max(bestDamageDealtToPlayers, s.damageDealtToPlayers);
            bestDamageTakenFromPlayers = Math.Max(bestDamageTakenFromPlayers, s.damageTakenFromPlayers);
            bestHealingDone = Math.Max(bestHealingDone, s.healingDone);
            bestKillSpree = Math.Max(bestKillSpree, s.highestKillSpree);
            bestMultiKill = Math.Max(bestMultiKill, s.maxMultiKill);
            bestSingleScore = Math.Max(bestSingleScore, s.largestSingleScore);
            highestFinalLevel = Math.Max(highestFinalLevel, s.finalLevel);
            highestBattleScore = Math.Max(highestBattleScore, summary.battleScore);
            fastestRaceFinishMs = MinNonZero(fastestRaceFinishMs, s.raceFinishTimeMs);
            bestRacePlacement = MinNonZero(bestRacePlacement, s.racePlacement);
            bestRoyalePlacement = MinNonZero(bestRoyalePlacement, s.royalePlacement);
        }

        public void MergeFrom(StatBucket other)
        {
            if (other == null) return;

            matchesPlayed += other.matchesPlayed;
            wins += other.wins;
            losses += other.losses;
            draws += other.draws;
            mvpCount += other.mvpCount;
            surrenderedMatches += other.surrenderedMatches;
            totalMatchDurationSeconds += other.totalMatchDurationSeconds;
            totalBattleScore += other.totalBattleScore;

            kills += other.kills;
            deaths += other.deaths;
            assists += other.assists;
            pointsScored += other.pointsScored;
            damageDealtToPlayers += other.damageDealtToPlayers;
            damageTakenFromPlayers += other.damageTakenFromPlayers;
            healingDone += other.healingDone;

            damageDealtToWilds += other.damageDealtToWilds;
            damageDealtToObjectives += other.damageDealtToObjectives;
            damageDealtTotal += other.damageDealtTotal;
            damageTakenTotal += other.damageTakenTotal;
            healthDamageDealtToPlayers += other.healthDamageDealtToPlayers;
            shieldDamageDealtToPlayers += other.shieldDamageDealtToPlayers;
            criticalHitsDealt += other.criticalHitsDealt;
            criticalHitsToPlayers += other.criticalHitsToPlayers;
            healingDoneToSelf += other.healingDoneToSelf;
            healingDoneToAllies += other.healingDoneToAllies;
            healingReceivedFromAllies += other.healingReceivedFromAllies;
            healingReceivedFromEnvironment += other.healingReceivedFromEnvironment;
            shieldsGrantedToSelf += other.shieldsGrantedToSelf;
            shieldsGrantedToAllies += other.shieldsGrantedToAllies;
            shieldDamageAbsorbed += other.shieldDamageAbsorbed;
            hindrancesInflicted += other.hindrancesInflicted;
            hindranceDurationInflictedMs += other.hindranceDurationInflictedMs;
            hindrancesSuffered += other.hindrancesSuffered;
            firstBloods += other.firstBloods;
            doubleKills += other.doubleKills;
            tripleKills += other.tripleKills;
            quadraKills += other.quadraKills;
            pentaKills += other.pentaKills;
            soloKills += other.soloKills;
            shutdownKills += other.shutdownKills;
            timeSpentDeadSeconds += other.timeSpentDeadSeconds;
            timeInCombatSeconds += other.timeInCombatSeconds;

            wildPokemonKills += other.wildPokemonKills;
            objectivesSecured += other.objectivesSecured;
            objectiveAssists += other.objectiveAssists;
            zapdosSecured += other.zapdosSecured;
            rayquazaSecured += other.rayquazaSecured;
            drednawSecured += other.drednawSecured;
            rotomSecured += other.rotomSecured;
            registeelSecured += other.registeelSecured;
            regiceSecured += other.regiceSecured;
            regirockSecured += other.regirockSecured;
            redBuffsClaimed += other.redBuffsClaimed;
            blueBuffsClaimed += other.blueBuffsClaimed;

            totalExpEarned += other.totalExpEarned;
            evolutionsCompleted += other.evolutionsCompleted;

            goalsScoredCount += other.goalsScoredCount;
            finalStretchPointsScored += other.finalStretchPointsScored;
            overcapPointsScored += other.overcapPointsScored;
            goalZonesDestroyed += other.goalZonesDestroyed;
            scoringAttemptsInterrupted += other.scoringAttemptsInterrupted;
            aeosEnergyCollected += other.aeosEnergyCollected;
            aeosEnergyDroppedOnDeath += other.aeosEnergyDroppedOnDeath;
            healBerriesEaten += other.healBerriesEaten;
            speedBerriesEaten += other.speedBerriesEaten;
            bigJumpPadUses += other.bigJumpPadUses;
            smallJumpPadUses += other.smallJumpPadUses;
            recallsCompleted += other.recallsCompleted;
            quickChatsSent += other.quickChatsSent;
            distanceTraveledMeters += other.distanceTraveledMeters;

            basicAttacksPerformed += other.basicAttacksPerformed;
            moveAUses += other.moveAUses;
            moveBUses += other.moveBUses;
            uniteMoveUses += other.uniteMoveUses;
            battleItemUses += other.battleItemUses;

            volleyballHits += other.volleyballHits;
            volleyballReturns += other.volleyballReturns;
            volleyballPointsScored += other.volleyballPointsScored;
            raceLapsCompleted += other.raceLapsCompleted;
            raceItemBoxesCollected += other.raceItemBoxesCollected;
            raceEnergyPickups += other.raceEnergyPickups;
            raceDashPadsUsed += other.raceDashPadsUsed;

            bestKills = Math.Max(bestKills, other.bestKills);
            bestAssists = Math.Max(bestAssists, other.bestAssists);
            bestPointsScored = Math.Max(bestPointsScored, other.bestPointsScored);
            bestDamageDealtToPlayers = Math.Max(bestDamageDealtToPlayers, other.bestDamageDealtToPlayers);
            bestDamageTakenFromPlayers = Math.Max(bestDamageTakenFromPlayers, other.bestDamageTakenFromPlayers);
            bestHealingDone = Math.Max(bestHealingDone, other.bestHealingDone);
            bestKillSpree = Math.Max(bestKillSpree, other.bestKillSpree);
            bestMultiKill = Math.Max(bestMultiKill, other.bestMultiKill);
            bestSingleScore = Math.Max(bestSingleScore, other.bestSingleScore);
            highestFinalLevel = Math.Max(highestFinalLevel, other.highestFinalLevel);
            highestBattleScore = Math.Max(highestBattleScore, other.highestBattleScore);
            fastestRaceFinishMs = MinNonZero(fastestRaceFinishMs, other.fastestRaceFinishMs);
            bestRacePlacement = MinNonZero(bestRacePlacement, other.bestRacePlacement);
            bestRoyalePlacement = MinNonZero(bestRoyalePlacement, other.bestRoyalePlacement);
        }

        public long GetStatValue(StatKey key)
        {
            switch (key)
            {
                case StatKey.Kills: return kills;
                case StatKey.Deaths: return deaths;
                case StatKey.Assists: return assists;
                case StatKey.PointsScored: return pointsScored;
                case StatKey.DamageDealtToPlayers: return damageDealtToPlayers;
                case StatKey.DamageTakenFromPlayers: return damageTakenFromPlayers;
                case StatKey.HealingDone: return healingDone;

                case StatKey.DamageDealtToWilds: return damageDealtToWilds;
                case StatKey.DamageDealtToObjectives: return damageDealtToObjectives;
                case StatKey.DamageDealtTotal: return damageDealtTotal;
                case StatKey.DamageTakenTotal: return damageTakenTotal;
                case StatKey.HealthDamageDealtToPlayers: return healthDamageDealtToPlayers;
                case StatKey.ShieldDamageDealtToPlayers: return shieldDamageDealtToPlayers;
                case StatKey.CriticalHitsDealt: return criticalHitsDealt;
                case StatKey.CriticalHitsToPlayers: return criticalHitsToPlayers;
                case StatKey.HealingDoneToSelf: return healingDoneToSelf;
                case StatKey.HealingDoneToAllies: return healingDoneToAllies;
                case StatKey.HealingReceivedFromAllies: return healingReceivedFromAllies;
                case StatKey.HealingReceivedFromEnvironment: return healingReceivedFromEnvironment;
                case StatKey.ShieldsGrantedToSelf: return shieldsGrantedToSelf;
                case StatKey.ShieldsGrantedToAllies: return shieldsGrantedToAllies;
                case StatKey.ShieldDamageAbsorbed: return shieldDamageAbsorbed;
                case StatKey.HindrancesInflicted: return hindrancesInflicted;
                case StatKey.HindranceDurationInflictedMs: return hindranceDurationInflictedMs;
                case StatKey.HindrancesSuffered: return hindrancesSuffered;
                case StatKey.FirstBlood: return firstBloods;
                case StatKey.HighestKillSpree: return bestKillSpree;
                case StatKey.MaxMultiKill: return bestMultiKill;
                case StatKey.DoubleKills: return doubleKills;
                case StatKey.TripleKills: return tripleKills;
                case StatKey.QuadraKills: return quadraKills;
                case StatKey.PentaKills: return pentaKills;
                case StatKey.SoloKills: return soloKills;
                case StatKey.ShutdownKills: return shutdownKills;
                case StatKey.TimeSpentDeadSeconds: return timeSpentDeadSeconds;
                case StatKey.TimeInCombatSeconds: return timeInCombatSeconds;

                case StatKey.WildPokemonKills: return wildPokemonKills;
                case StatKey.ObjectivesSecured: return objectivesSecured;
                case StatKey.ObjectiveAssists: return objectiveAssists;
                case StatKey.ZapdosSecured: return zapdosSecured;
                case StatKey.RayquazaSecured: return rayquazaSecured;
                case StatKey.DrednawSecured: return drednawSecured;
                case StatKey.RotomSecured: return rotomSecured;
                case StatKey.RegisteelSecured: return registeelSecured;
                case StatKey.RegiceSecured: return regiceSecured;
                case StatKey.RegirockSecured: return regirockSecured;
                case StatKey.RedBuffsClaimed: return redBuffsClaimed;
                case StatKey.BlueBuffsClaimed: return blueBuffsClaimed;

                case StatKey.FinalLevel: return highestFinalLevel;
                case StatKey.TotalExpEarned: return totalExpEarned;
                case StatKey.EvolutionsCompleted: return evolutionsCompleted;

                case StatKey.GoalsScoredCount: return goalsScoredCount;
                case StatKey.LargestSingleScore: return bestSingleScore;
                case StatKey.FinalStretchPointsScored: return finalStretchPointsScored;
                case StatKey.OvercapPointsScored: return overcapPointsScored;
                case StatKey.GoalZonesDestroyed: return goalZonesDestroyed;
                case StatKey.ScoringAttemptsInterrupted: return scoringAttemptsInterrupted;
                case StatKey.AeosEnergyCollected: return aeosEnergyCollected;
                case StatKey.AeosEnergyDroppedOnDeath: return aeosEnergyDroppedOnDeath;
                case StatKey.HealBerriesEaten: return healBerriesEaten;
                case StatKey.SpeedBerriesEaten: return speedBerriesEaten;
                case StatKey.BigJumpPadUses: return bigJumpPadUses;
                case StatKey.SmallJumpPadUses: return smallJumpPadUses;
                case StatKey.RecallsCompleted: return recallsCompleted;
                case StatKey.QuickChatsSent: return quickChatsSent;
                case StatKey.DistanceTraveledMeters: return distanceTraveledMeters;

                case StatKey.BasicAttacksPerformed: return basicAttacksPerformed;
                case StatKey.MoveAUses: return moveAUses;
                case StatKey.MoveBUses: return moveBUses;
                case StatKey.UniteMoveUses: return uniteMoveUses;
                case StatKey.BattleItemUses: return battleItemUses;

                case StatKey.VolleyballHits: return volleyballHits;
                case StatKey.VolleyballReturns: return volleyballReturns;
                case StatKey.VolleyballPointsScored: return volleyballPointsScored;

                case StatKey.RaceLapsCompleted: return raceLapsCompleted;
                case StatKey.RaceItemBoxesCollected: return raceItemBoxesCollected;
                case StatKey.RaceEnergyPickups: return raceEnergyPickups;
                case StatKey.RaceDashPadsUsed: return raceDashPadsUsed;
                case StatKey.RaceFinishTimeMs: return fastestRaceFinishMs;
                case StatKey.RacePlacement: return bestRacePlacement;

                case StatKey.RoyalePlacement: return bestRoyalePlacement;
                default: return 0;
            }
        }

        public long GetPersonalBest(StatKey key)
        {
            switch (key)
            {
                case StatKey.Kills: return bestKills;
                case StatKey.Assists: return bestAssists;
                case StatKey.PointsScored: return bestPointsScored;
                case StatKey.DamageDealtToPlayers: return bestDamageDealtToPlayers;
                case StatKey.DamageTakenFromPlayers: return bestDamageTakenFromPlayers;
                case StatKey.HealingDone: return bestHealingDone;
                case StatKey.HighestKillSpree: return bestKillSpree;
                case StatKey.MaxMultiKill: return bestMultiKill;
                case StatKey.LargestSingleScore: return bestSingleScore;
                case StatKey.FinalLevel: return highestFinalLevel;
                case StatKey.RaceFinishTimeMs: return fastestRaceFinishMs;
                case StatKey.RacePlacement: return bestRacePlacement;
                case StatKey.RoyalePlacement: return bestRoyalePlacement;
                default: return GetStatValue(key);
            }
        }

        public float GetAveragePerMatch(StatKey key)
        {
            if (matchesPlayed <= 0) return 0f;
            return (float)GetStatValue(key) / matchesPlayed;
        }

        private static int MinNonZero(int current, int candidate)
        {
            if (candidate <= 0) return current;
            if (current <= 0) return candidate;
            return Math.Min(current, candidate);
        }
    }

    /// <summary>
    /// Dimensional slice storing lifetime totals for a unique combination of match tags.
    /// Avoids duplicate storage while enabling exact arbitrary multi-dimensional queries.
    /// </summary>
    [Serializable]
    public sealed class CareerStatSlice
    {
        public MatchLobbyKind lobbyKind;
        public MatchModeKind modeKind;
        public bool hasBots;
        public string mapName;
        public string pokemonName;
        public PokemonClass pokemonClass;
        public StatBucket stats = new StatBucket();

        public bool MatchesKey(MatchLobbyKind lobby, MatchModeKind mode, bool bots, string map, string pokemon)
        {
            return lobbyKind == lobby
                && modeKind == mode
                && hasBots == bots
                && string.Equals(mapName ?? string.Empty, map ?? string.Empty, StringComparison.OrdinalIgnoreCase)
                && string.Equals(pokemonName ?? string.Empty, pokemon ?? string.Empty, StringComparison.OrdinalIgnoreCase);
        }

        public bool Matches(in StatQueryFilter filter)
        {
            return filter.MatchesDimensions(lobbyKind, modeKind, hasBots, mapName, pokemonName, pokemonClass);
        }
    }

    /// <summary>
    /// Stored summary of one recent completed match for history views and retrospective inspection.
    /// </summary>
    [Serializable]
    public sealed class MatchHistoryEntry
    {
        public MatchContext context;
        public PlayerMatchSummary localPlayer;
        public PlayerMatchSummary[] participants;

        public bool Matches(in StatQueryFilter filter)
        {
            if (!filter.MatchesDimensions(
                context.lobbyKind,
                context.modeKind,
                context.hasBots,
                context.mapName,
                localPlayer.pokemonName,
                localPlayer.pokemonClass))
            {
                return false;
            }

            if (filter.Outcome.HasValue && localPlayer.outcome != filter.Outcome.Value) return false;
            if (filter.SinceUtcSeconds.HasValue && context.timestampUtcSeconds < filter.SinceUtcSeconds.Value) return false;
            if (filter.UntilUtcSeconds.HasValue && context.timestampUtcSeconds > filter.UntilUtcSeconds.Value) return false;
            return true;
        }
    }

    public readonly struct KeyedBucketSummary
    {
        public string Key { get; }
        public StatBucket Stats { get; }

        public KeyedBucketSummary(string key, StatBucket stats)
        {
            Key = key;
            Stats = stats;
        }
    }

    /// <summary>
    /// Root persisted career statistics document for the local player.
    /// </summary>
    [Serializable]
    public sealed class CareerStatisticsData
    {
        public const int CurrentSchemaVersion = 1;
        public const int DefaultMaxRecentMatches = 50;
        public const int MaxRecordedMatchIds = 250;

        public int schemaVersion = CurrentSchemaVersion;
        public string ownerPlayerId = string.Empty;
        public long lastUpdatedUtcSeconds;

        public int currentWinStreak;
        public int bestWinStreak;
        public int matchmakingCurrentWinStreak;
        public int matchmakingBestWinStreak;

        public List<string> recordedMatchIds = new List<string>();
        public List<CareerStatSlice> slices = new List<CareerStatSlice>();
        public List<MatchHistoryEntry> recentMatches = new List<MatchHistoryEntry>();

        public void EnsureInitialized()
        {
            ownerPlayerId ??= string.Empty;
            recordedMatchIds ??= new List<string>();
            slices ??= new List<CareerStatSlice>();
            recentMatches ??= new List<MatchHistoryEntry>();
            for (int i = 0; i < slices.Count; i++)
            {
                if (slices[i].stats == null) slices[i].stats = new StatBucket();
            }
        }

        public bool HasRecordedMatch(string matchId)
        {
            if (string.IsNullOrEmpty(matchId) || recordedMatchIds == null) return false;
            for (int i = 0; i < recordedMatchIds.Count; i++)
            {
                if (string.Equals(recordedMatchIds[i], matchId, StringComparison.Ordinal)) return true;
            }
            return false;
        }

        public bool RecordMatch(in MatchStatisticsReport report, in PlayerMatchSummary localPlayer, int maxRecentMatches = DefaultMaxRecentMatches)
        {
            EnsureInitialized();
            string matchId = report.context.matchId;
            if (string.IsNullOrEmpty(matchId) || HasRecordedMatch(matchId))
            {
                return false;
            }

            if (!string.IsNullOrEmpty(localPlayer.playerId))
            {
                ownerPlayerId = localPlayer.playerId;
            }

            lastUpdatedUtcSeconds = report.context.timestampUtcSeconds > 0
                ? report.context.timestampUtcSeconds
                : DateTimeOffset.UtcNow.ToUnixTimeSeconds();

            recordedMatchIds.Add(matchId);
            while (recordedMatchIds.Count > MaxRecordedMatchIds)
            {
                recordedMatchIds.RemoveAt(0);
            }

            UpdateStreaks(report.context.lobbyKind, localPlayer.outcome);

            CareerStatSlice targetSlice = FindOrCreateSlice(report.context, localPlayer);
            targetSlice.stats.RecordMatch(report.context, localPlayer);

            if (maxRecentMatches > 0)
            {
                recentMatches.Insert(0, new MatchHistoryEntry
                {
                    context = report.context,
                    localPlayer = localPlayer,
                    participants = report.players ?? Array.Empty<PlayerMatchSummary>()
                });

                while (recentMatches.Count > maxRecentMatches)
                {
                    recentMatches.RemoveAt(recentMatches.Count - 1);
                }
            }

            return true;
        }

        public StatBucket Query(StatQueryFilter filter = default)
        {
            EnsureInitialized();
            var aggregate = new StatBucket();

            if (filter.Outcome.HasValue || filter.SinceUtcSeconds.HasValue || filter.UntilUtcSeconds.HasValue)
            {
                for (int i = 0; i < recentMatches.Count; i++)
                {
                    var entry = recentMatches[i];
                    if (entry != null && entry.Matches(filter))
                    {
                        aggregate.RecordMatch(entry.context, entry.localPlayer);
                    }
                }
                return aggregate;
            }

            for (int i = 0; i < slices.Count; i++)
            {
                var slice = slices[i];
                if (slice != null && slice.Matches(filter))
                {
                    aggregate.MergeFrom(slice.stats);
                }
            }

            return aggregate;
        }

        public List<KeyedBucketSummary> GetBreakdownByPokemon(StatQueryFilter filter = default)
            => BuildBreakdown(filter, slice => slice.pokemonName ?? string.Empty);

        public List<KeyedBucketSummary> GetBreakdownByMap(StatQueryFilter filter = default)
            => BuildBreakdown(filter, slice => slice.mapName ?? string.Empty);

        public List<KeyedBucketSummary> GetBreakdownByMode(StatQueryFilter filter = default)
            => BuildBreakdown(filter, slice => slice.modeKind.ToString());

        public List<KeyedBucketSummary> GetBreakdownByLobbyKind(StatQueryFilter filter = default)
            => BuildBreakdown(filter, slice => slice.lobbyKind.ToString());

        public List<MatchHistoryEntry> QueryRecentMatches(StatQueryFilter filter = default, int maxCount = DefaultMaxRecentMatches)
        {
            EnsureInitialized();
            var results = new List<MatchHistoryEntry>();
            if (maxCount <= 0) return results;

            for (int i = 0; i < recentMatches.Count && results.Count < maxCount; i++)
            {
                var entry = recentMatches[i];
                if (entry != null && entry.Matches(filter))
                {
                    results.Add(entry);
                }
            }

            return results;
        }

        private List<KeyedBucketSummary> BuildBreakdown(StatQueryFilter filter, Func<CareerStatSlice, string> keySelector)
        {
            EnsureInitialized();
            var grouped = new Dictionary<string, StatBucket>(StringComparer.OrdinalIgnoreCase);

            for (int i = 0; i < slices.Count; i++)
            {
                var slice = slices[i];
                if (slice == null || !slice.Matches(filter)) continue;
                string key = keySelector(slice);
                if (!grouped.TryGetValue(key, out var bucket))
                {
                    bucket = new StatBucket();
                    grouped[key] = bucket;
                }
                bucket.MergeFrom(slice.stats);
            }

            var list = new List<KeyedBucketSummary>(grouped.Count);
            foreach (var pair in grouped)
            {
                list.Add(new KeyedBucketSummary(pair.Key, pair.Value));
            }
            list.Sort((a, b) => b.Stats.matchesPlayed.CompareTo(a.Stats.matchesPlayed));
            return list;
        }

        private CareerStatSlice FindOrCreateSlice(in MatchContext context, in PlayerMatchSummary localPlayer)
        {
            string map = context.mapName ?? string.Empty;
            string pokemon = localPlayer.pokemonName ?? string.Empty;

            for (int i = 0; i < slices.Count; i++)
            {
                var slice = slices[i];
                if (slice != null && slice.MatchesKey(context.lobbyKind, context.modeKind, context.hasBots, map, pokemon))
                {
                    return slice;
                }
            }

            var created = new CareerStatSlice
            {
                lobbyKind = context.lobbyKind,
                modeKind = context.modeKind,
                hasBots = context.hasBots,
                mapName = map,
                pokemonName = pokemon,
                pokemonClass = localPlayer.pokemonClass,
                stats = new StatBucket()
            };
            slices.Add(created);
            return created;
        }

        private void UpdateStreaks(MatchLobbyKind lobbyKind, MatchOutcome outcome)
        {
            if (outcome == MatchOutcome.Win)
            {
                currentWinStreak++;
                if (currentWinStreak > bestWinStreak) bestWinStreak = currentWinStreak;

                if (lobbyKind == MatchLobbyKind.Matchmaking)
                {
                    matchmakingCurrentWinStreak++;
                    if (matchmakingCurrentWinStreak > matchmakingBestWinStreak)
                    {
                        matchmakingBestWinStreak = matchmakingCurrentWinStreak;
                    }
                }
            }
            else if (outcome == MatchOutcome.Loss)
            {
                currentWinStreak = 0;
                if (lobbyKind == MatchLobbyKind.Matchmaking)
                {
                    matchmakingCurrentWinStreak = 0;
                }
            }
        }
    }
}
