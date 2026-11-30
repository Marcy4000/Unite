using System;
using Unity.Netcode;

namespace Unite.Statistics
{
    /// <summary>
    /// Expanded per-match statistics for a single player (human or bot).
    /// Network-serializable for end-of-match authoritative delivery and JSON-serializable for match history.
    /// </summary>
    [Serializable]
    public struct ExtendedPlayerMatchStats : INetworkSerializable
    {
        // Core
        public int kills;
        public int deaths;
        public int assists;
        public int pointsScored;
        public int damageDealtToPlayers;
        public int damageTakenFromPlayers;
        public int healingDone;

        // Expanded Combat
        public int damageDealtToWilds;
        public int damageDealtToObjectives;
        public int damageDealtTotal;
        public int damageTakenTotal;
        public int healthDamageDealtToPlayers;
        public int shieldDamageDealtToPlayers;
        public int criticalHitsDealt;
        public int criticalHitsToPlayers;
        public int healingDoneToSelf;
        public int healingDoneToAllies;
        public int healingReceivedFromAllies;
        public int healingReceivedFromEnvironment;
        public int shieldsGrantedToSelf;
        public int shieldsGrantedToAllies;
        public int shieldDamageAbsorbed;
        public int hindrancesInflicted;
        public int hindranceDurationInflictedMs;
        public int hindrancesSuffered;
        public int firstBlood;
        public int highestKillSpree;
        public int maxMultiKill;
        public int doubleKills;
        public int tripleKills;
        public int quadraKills;
        public int pentaKills;
        public int soloKills;
        public int shutdownKills;
        public int timeSpentDeadSeconds;
        public int timeInCombatSeconds;

        // Wilds & Objectives
        public int wildPokemonKills;
        public int objectivesSecured;
        public int objectiveAssists;
        public int zapdosSecured;
        public int rayquazaSecured;
        public int drednawSecured;
        public int rotomSecured;
        public int registeelSecured;
        public int regiceSecured;
        public int regirockSecured;
        public int redBuffsClaimed;
        public int blueBuffsClaimed;

        // Progression
        public int finalLevel;
        public int totalExpEarned;
        public int evolutionsCompleted;

        // Scoring & Map Interaction
        public int goalsScoredCount;
        public int largestSingleScore;
        public int finalStretchPointsScored;
        public int overcapPointsScored;
        public int goalZonesDestroyed;
        public int scoringAttemptsInterrupted;
        public int aeosEnergyCollected;
        public int aeosEnergyDroppedOnDeath;
        public int healBerriesEaten;
        public int speedBerriesEaten;
        public int bigJumpPadUses;
        public int smallJumpPadUses;
        public int recallsCompleted;
        public int quickChatsSent;
        public int distanceTraveledMeters;

        // Actions & Abilities
        public int basicAttacksPerformed;
        public int moveAUses;
        public int moveBUses;
        public int uniteMoveUses;
        public int battleItemUses;

        // Electrode Volleyball
        public int volleyballHits;
        public int volleyballReturns;
        public int volleyballPointsScored;

        // Psyduck Racing
        public int raceLapsCompleted;
        public int raceItemBoxesCollected;
        public int raceEnergyPickups;
        public int raceDashPadsUsed;
        public int raceFinishTimeMs;
        public int racePlacement;

        // Unite Royale
        public int royalePlacement;

        public long GetValue(StatKey key)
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
                case StatKey.FirstBlood: return firstBlood;
                case StatKey.HighestKillSpree: return highestKillSpree;
                case StatKey.MaxMultiKill: return maxMultiKill;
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

                case StatKey.FinalLevel: return finalLevel;
                case StatKey.TotalExpEarned: return totalExpEarned;
                case StatKey.EvolutionsCompleted: return evolutionsCompleted;

                case StatKey.GoalsScoredCount: return goalsScoredCount;
                case StatKey.LargestSingleScore: return largestSingleScore;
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
                case StatKey.RaceFinishTimeMs: return raceFinishTimeMs;
                case StatKey.RacePlacement: return racePlacement;

                case StatKey.RoyalePlacement: return royalePlacement;
                default: return 0;
            }
        }

        public void SetValue(StatKey key, long value)
        {
            int clamped = ClampInt(value);
            switch (key)
            {
                case StatKey.Kills: kills = clamped; break;
                case StatKey.Deaths: deaths = clamped; break;
                case StatKey.Assists: assists = clamped; break;
                case StatKey.PointsScored: pointsScored = clamped; break;
                case StatKey.DamageDealtToPlayers: damageDealtToPlayers = clamped; break;
                case StatKey.DamageTakenFromPlayers: damageTakenFromPlayers = clamped; break;
                case StatKey.HealingDone: healingDone = clamped; break;

                case StatKey.DamageDealtToWilds: damageDealtToWilds = clamped; break;
                case StatKey.DamageDealtToObjectives: damageDealtToObjectives = clamped; break;
                case StatKey.DamageDealtTotal: damageDealtTotal = clamped; break;
                case StatKey.DamageTakenTotal: damageTakenTotal = clamped; break;
                case StatKey.HealthDamageDealtToPlayers: healthDamageDealtToPlayers = clamped; break;
                case StatKey.ShieldDamageDealtToPlayers: shieldDamageDealtToPlayers = clamped; break;
                case StatKey.CriticalHitsDealt: criticalHitsDealt = clamped; break;
                case StatKey.CriticalHitsToPlayers: criticalHitsToPlayers = clamped; break;
                case StatKey.HealingDoneToSelf: healingDoneToSelf = clamped; break;
                case StatKey.HealingDoneToAllies: healingDoneToAllies = clamped; break;
                case StatKey.HealingReceivedFromAllies: healingReceivedFromAllies = clamped; break;
                case StatKey.HealingReceivedFromEnvironment: healingReceivedFromEnvironment = clamped; break;
                case StatKey.ShieldsGrantedToSelf: shieldsGrantedToSelf = clamped; break;
                case StatKey.ShieldsGrantedToAllies: shieldsGrantedToAllies = clamped; break;
                case StatKey.ShieldDamageAbsorbed: shieldDamageAbsorbed = clamped; break;
                case StatKey.HindrancesInflicted: hindrancesInflicted = clamped; break;
                case StatKey.HindranceDurationInflictedMs: hindranceDurationInflictedMs = clamped; break;
                case StatKey.HindrancesSuffered: hindrancesSuffered = clamped; break;
                case StatKey.FirstBlood: firstBlood = clamped; break;
                case StatKey.HighestKillSpree: highestKillSpree = clamped; break;
                case StatKey.MaxMultiKill: maxMultiKill = clamped; break;
                case StatKey.DoubleKills: doubleKills = clamped; break;
                case StatKey.TripleKills: tripleKills = clamped; break;
                case StatKey.QuadraKills: quadraKills = clamped; break;
                case StatKey.PentaKills: pentaKills = clamped; break;
                case StatKey.SoloKills: soloKills = clamped; break;
                case StatKey.ShutdownKills: shutdownKills = clamped; break;
                case StatKey.TimeSpentDeadSeconds: timeSpentDeadSeconds = clamped; break;
                case StatKey.TimeInCombatSeconds: timeInCombatSeconds = clamped; break;

                case StatKey.WildPokemonKills: wildPokemonKills = clamped; break;
                case StatKey.ObjectivesSecured: objectivesSecured = clamped; break;
                case StatKey.ObjectiveAssists: objectiveAssists = clamped; break;
                case StatKey.ZapdosSecured: zapdosSecured = clamped; break;
                case StatKey.RayquazaSecured: rayquazaSecured = clamped; break;
                case StatKey.DrednawSecured: drednawSecured = clamped; break;
                case StatKey.RotomSecured: rotomSecured = clamped; break;
                case StatKey.RegisteelSecured: registeelSecured = clamped; break;
                case StatKey.RegiceSecured: regiceSecured = clamped; break;
                case StatKey.RegirockSecured: regirockSecured = clamped; break;
                case StatKey.RedBuffsClaimed: redBuffsClaimed = clamped; break;
                case StatKey.BlueBuffsClaimed: blueBuffsClaimed = clamped; break;

                case StatKey.FinalLevel: finalLevel = clamped; break;
                case StatKey.TotalExpEarned: totalExpEarned = clamped; break;
                case StatKey.EvolutionsCompleted: evolutionsCompleted = clamped; break;

                case StatKey.GoalsScoredCount: goalsScoredCount = clamped; break;
                case StatKey.LargestSingleScore: largestSingleScore = clamped; break;
                case StatKey.FinalStretchPointsScored: finalStretchPointsScored = clamped; break;
                case StatKey.OvercapPointsScored: overcapPointsScored = clamped; break;
                case StatKey.GoalZonesDestroyed: goalZonesDestroyed = clamped; break;
                case StatKey.ScoringAttemptsInterrupted: scoringAttemptsInterrupted = clamped; break;
                case StatKey.AeosEnergyCollected: aeosEnergyCollected = clamped; break;
                case StatKey.AeosEnergyDroppedOnDeath: aeosEnergyDroppedOnDeath = clamped; break;
                case StatKey.HealBerriesEaten: healBerriesEaten = clamped; break;
                case StatKey.SpeedBerriesEaten: speedBerriesEaten = clamped; break;
                case StatKey.BigJumpPadUses: bigJumpPadUses = clamped; break;
                case StatKey.SmallJumpPadUses: smallJumpPadUses = clamped; break;
                case StatKey.RecallsCompleted: recallsCompleted = clamped; break;
                case StatKey.QuickChatsSent: quickChatsSent = clamped; break;
                case StatKey.DistanceTraveledMeters: distanceTraveledMeters = clamped; break;

                case StatKey.BasicAttacksPerformed: basicAttacksPerformed = clamped; break;
                case StatKey.MoveAUses: moveAUses = clamped; break;
                case StatKey.MoveBUses: moveBUses = clamped; break;
                case StatKey.UniteMoveUses: uniteMoveUses = clamped; break;
                case StatKey.BattleItemUses: battleItemUses = clamped; break;

                case StatKey.VolleyballHits: volleyballHits = clamped; break;
                case StatKey.VolleyballReturns: volleyballReturns = clamped; break;
                case StatKey.VolleyballPointsScored: volleyballPointsScored = clamped; break;

                case StatKey.RaceLapsCompleted: raceLapsCompleted = clamped; break;
                case StatKey.RaceItemBoxesCollected: raceItemBoxesCollected = clamped; break;
                case StatKey.RaceEnergyPickups: raceEnergyPickups = clamped; break;
                case StatKey.RaceDashPadsUsed: raceDashPadsUsed = clamped; break;
                case StatKey.RaceFinishTimeMs: raceFinishTimeMs = clamped; break;
                case StatKey.RacePlacement: racePlacement = clamped; break;

                case StatKey.RoyalePlacement: royalePlacement = clamped; break;
            }
        }

        public long AddValue(StatKey key, long delta)
        {
            if (delta <= 0) return GetValue(key);
            long updated = GetValue(key) + delta;
            SetValue(key, updated);
            return GetValue(key);
        }

        public bool ApplyMax(StatKey key, long candidate, out long updated)
        {
            long current = GetValue(key);
            if (candidate > current)
            {
                SetValue(key, candidate);
                updated = GetValue(key);
                return true;
            }
            updated = current;
            return false;
        }

        public bool ApplyMinNonZero(StatKey key, long candidate, out long updated)
        {
            long current = GetValue(key);
            if (candidate > 0 && (current <= 0 || candidate < current))
            {
                SetValue(key, candidate);
                updated = GetValue(key);
                return true;
            }
            updated = current;
            return false;
        }

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref kills);
            serializer.SerializeValue(ref deaths);
            serializer.SerializeValue(ref assists);
            serializer.SerializeValue(ref pointsScored);
            serializer.SerializeValue(ref damageDealtToPlayers);
            serializer.SerializeValue(ref damageTakenFromPlayers);
            serializer.SerializeValue(ref healingDone);

            serializer.SerializeValue(ref damageDealtToWilds);
            serializer.SerializeValue(ref damageDealtToObjectives);
            serializer.SerializeValue(ref damageDealtTotal);
            serializer.SerializeValue(ref damageTakenTotal);
            serializer.SerializeValue(ref healthDamageDealtToPlayers);
            serializer.SerializeValue(ref shieldDamageDealtToPlayers);
            serializer.SerializeValue(ref criticalHitsDealt);
            serializer.SerializeValue(ref criticalHitsToPlayers);
            serializer.SerializeValue(ref healingDoneToSelf);
            serializer.SerializeValue(ref healingDoneToAllies);
            serializer.SerializeValue(ref healingReceivedFromAllies);
            serializer.SerializeValue(ref healingReceivedFromEnvironment);
            serializer.SerializeValue(ref shieldsGrantedToSelf);
            serializer.SerializeValue(ref shieldsGrantedToAllies);
            serializer.SerializeValue(ref shieldDamageAbsorbed);
            serializer.SerializeValue(ref hindrancesInflicted);
            serializer.SerializeValue(ref hindranceDurationInflictedMs);
            serializer.SerializeValue(ref hindrancesSuffered);
            serializer.SerializeValue(ref firstBlood);
            serializer.SerializeValue(ref highestKillSpree);
            serializer.SerializeValue(ref maxMultiKill);
            serializer.SerializeValue(ref doubleKills);
            serializer.SerializeValue(ref tripleKills);
            serializer.SerializeValue(ref quadraKills);
            serializer.SerializeValue(ref pentaKills);
            serializer.SerializeValue(ref soloKills);
            serializer.SerializeValue(ref shutdownKills);
            serializer.SerializeValue(ref timeSpentDeadSeconds);
            serializer.SerializeValue(ref timeInCombatSeconds);

            serializer.SerializeValue(ref wildPokemonKills);
            serializer.SerializeValue(ref objectivesSecured);
            serializer.SerializeValue(ref objectiveAssists);
            serializer.SerializeValue(ref zapdosSecured);
            serializer.SerializeValue(ref rayquazaSecured);
            serializer.SerializeValue(ref drednawSecured);
            serializer.SerializeValue(ref rotomSecured);
            serializer.SerializeValue(ref registeelSecured);
            serializer.SerializeValue(ref regiceSecured);
            serializer.SerializeValue(ref regirockSecured);
            serializer.SerializeValue(ref redBuffsClaimed);
            serializer.SerializeValue(ref blueBuffsClaimed);

            serializer.SerializeValue(ref finalLevel);
            serializer.SerializeValue(ref totalExpEarned);
            serializer.SerializeValue(ref evolutionsCompleted);

            serializer.SerializeValue(ref goalsScoredCount);
            serializer.SerializeValue(ref largestSingleScore);
            serializer.SerializeValue(ref finalStretchPointsScored);
            serializer.SerializeValue(ref overcapPointsScored);
            serializer.SerializeValue(ref goalZonesDestroyed);
            serializer.SerializeValue(ref scoringAttemptsInterrupted);
            serializer.SerializeValue(ref aeosEnergyCollected);
            serializer.SerializeValue(ref aeosEnergyDroppedOnDeath);
            serializer.SerializeValue(ref healBerriesEaten);
            serializer.SerializeValue(ref speedBerriesEaten);
            serializer.SerializeValue(ref bigJumpPadUses);
            serializer.SerializeValue(ref smallJumpPadUses);
            serializer.SerializeValue(ref recallsCompleted);
            serializer.SerializeValue(ref quickChatsSent);
            serializer.SerializeValue(ref distanceTraveledMeters);

            serializer.SerializeValue(ref basicAttacksPerformed);
            serializer.SerializeValue(ref moveAUses);
            serializer.SerializeValue(ref moveBUses);
            serializer.SerializeValue(ref uniteMoveUses);
            serializer.SerializeValue(ref battleItemUses);

            serializer.SerializeValue(ref volleyballHits);
            serializer.SerializeValue(ref volleyballReturns);
            serializer.SerializeValue(ref volleyballPointsScored);

            serializer.SerializeValue(ref raceLapsCompleted);
            serializer.SerializeValue(ref raceItemBoxesCollected);
            serializer.SerializeValue(ref raceEnergyPickups);
            serializer.SerializeValue(ref raceDashPadsUsed);
            serializer.SerializeValue(ref raceFinishTimeMs);
            serializer.SerializeValue(ref racePlacement);

            serializer.SerializeValue(ref royalePlacement);
        }

        private static int ClampInt(long value)
        {
            if (value <= 0) return 0;
            if (value >= int.MaxValue) return int.MaxValue;
            return (int)value;
        }
    }
}
