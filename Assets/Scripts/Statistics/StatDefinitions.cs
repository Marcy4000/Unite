using System;
using System.Collections.Generic;

namespace Unite.Statistics
{
    public sealed class StatDefinition
    {
        public StatKey Key { get; }
        public string Id { get; }
        public string DisplayName { get; }
        public StatCategory Category { get; }
        public StatAggregation Aggregation { get; }
        public StatUnit Unit { get; }

        /// <summary>
        /// True when increments represent discrete gameplay events pushed immediately as live events
        /// rather than continuous accumulators synced in throttled batches.
        /// </summary>
        public bool IsDiscreteLiveEvent { get; }

        /// <summary>
        /// Optional mode restriction when a stat only applies to a specific game mode.
        /// </summary>
        public MatchModeKind? ModeRestriction { get; }

        public StatDefinition(
            StatKey key,
            string id,
            string displayName,
            StatCategory category,
            StatAggregation aggregation,
            StatUnit unit,
            bool isDiscreteLiveEvent,
            MatchModeKind? modeRestriction = null)
        {
            Key = key;
            Id = id;
            DisplayName = displayName;
            Category = category;
            Aggregation = aggregation;
            Unit = unit;
            IsDiscreteLiveEvent = isDiscreteLiveEvent;
            ModeRestriction = modeRestriction;
        }
    }

    /// <summary>
    /// Central metadata registry for all tracked statistics.
    /// Designed for future mission/achievement configs and stat menu rendering.
    /// </summary>
    public static class StatDefinitions
    {
        private static readonly StatDefinition[] allDefinitions =
        {
            // Core
            new StatDefinition(StatKey.Kills, "kills", "KOs", StatCategory.Core, StatAggregation.Sum, StatUnit.Count, true),
            new StatDefinition(StatKey.Deaths, "deaths", "Deaths", StatCategory.Core, StatAggregation.Sum, StatUnit.Count, true),
            new StatDefinition(StatKey.Assists, "assists", "Assists", StatCategory.Core, StatAggregation.Sum, StatUnit.Count, true),
            new StatDefinition(StatKey.PointsScored, "points_scored", "Points Scored", StatCategory.Core, StatAggregation.Sum, StatUnit.Points, true),
            new StatDefinition(StatKey.DamageDealtToPlayers, "damage_dealt_players", "Damage Dealt (Players)", StatCategory.Core, StatAggregation.Sum, StatUnit.Damage, false),
            new StatDefinition(StatKey.DamageTakenFromPlayers, "damage_taken_players", "Damage Taken (Players)", StatCategory.Core, StatAggregation.Sum, StatUnit.Damage, false),
            new StatDefinition(StatKey.HealingDone, "healing_done", "Healing Done", StatCategory.Core, StatAggregation.Sum, StatUnit.Healing, false),

            // Expanded Combat
            new StatDefinition(StatKey.DamageDealtToWilds, "damage_dealt_wilds", "Damage Dealt (Wild)", StatCategory.Combat, StatAggregation.Sum, StatUnit.Damage, false),
            new StatDefinition(StatKey.DamageDealtToObjectives, "damage_dealt_objectives", "Damage Dealt (Objectives)", StatCategory.Combat, StatAggregation.Sum, StatUnit.Damage, false),
            new StatDefinition(StatKey.DamageDealtTotal, "damage_dealt_total", "Total Damage Dealt", StatCategory.Combat, StatAggregation.Sum, StatUnit.Damage, false),
            new StatDefinition(StatKey.DamageTakenTotal, "damage_taken_total", "Total Damage Taken", StatCategory.Combat, StatAggregation.Sum, StatUnit.Damage, false),
            new StatDefinition(StatKey.HealthDamageDealtToPlayers, "health_damage_dealt_players", "HP Damage Dealt (Players)", StatCategory.Combat, StatAggregation.Sum, StatUnit.Damage, false),
            new StatDefinition(StatKey.ShieldDamageDealtToPlayers, "shield_damage_dealt_players", "Shield Damage Dealt (Players)", StatCategory.Combat, StatAggregation.Sum, StatUnit.Damage, false),
            new StatDefinition(StatKey.CriticalHitsDealt, "critical_hits_dealt", "Critical Hits", StatCategory.Combat, StatAggregation.Sum, StatUnit.Count, false),
            new StatDefinition(StatKey.CriticalHitsToPlayers, "critical_hits_players", "Critical Hits (Players)", StatCategory.Combat, StatAggregation.Sum, StatUnit.Count, false),
            new StatDefinition(StatKey.HealingDoneToSelf, "healing_done_self", "Self Healing", StatCategory.Combat, StatAggregation.Sum, StatUnit.Healing, false),
            new StatDefinition(StatKey.HealingDoneToAllies, "healing_done_allies", "Ally Healing", StatCategory.Combat, StatAggregation.Sum, StatUnit.Healing, false),
            new StatDefinition(StatKey.HealingReceivedFromAllies, "healing_received_allies", "Healing Received (Allies)", StatCategory.Combat, StatAggregation.Sum, StatUnit.Healing, false),
            new StatDefinition(StatKey.HealingReceivedFromEnvironment, "healing_received_environment", "Healing Received (Map)", StatCategory.Combat, StatAggregation.Sum, StatUnit.Healing, false),
            new StatDefinition(StatKey.ShieldsGrantedToSelf, "shields_granted_self", "Self Shields Granted", StatCategory.Combat, StatAggregation.Sum, StatUnit.Shield, false),
            new StatDefinition(StatKey.ShieldsGrantedToAllies, "shields_granted_allies", "Ally Shields Granted", StatCategory.Combat, StatAggregation.Sum, StatUnit.Shield, false),
            new StatDefinition(StatKey.ShieldDamageAbsorbed, "shield_damage_absorbed", "Damage Absorbed by Shields", StatCategory.Combat, StatAggregation.Sum, StatUnit.Shield, false),
            new StatDefinition(StatKey.HindrancesInflicted, "hindrances_inflicted", "Hindrances Inflicted", StatCategory.Combat, StatAggregation.Sum, StatUnit.Count, false),
            new StatDefinition(StatKey.HindranceDurationInflictedMs, "hindrance_duration_inflicted_ms", "Hindrance Duration Inflicted", StatCategory.Combat, StatAggregation.Sum, StatUnit.Milliseconds, false),
            new StatDefinition(StatKey.HindrancesSuffered, "hindrances_suffered", "Hindrances Suffered", StatCategory.Combat, StatAggregation.Sum, StatUnit.Count, false),
            new StatDefinition(StatKey.FirstBlood, "first_blood", "First Blood", StatCategory.Combat, StatAggregation.Sum, StatUnit.Count, true),
            new StatDefinition(StatKey.HighestKillSpree, "highest_kill_spree", "Highest KO Spree", StatCategory.Combat, StatAggregation.Max, StatUnit.Count, true),
            new StatDefinition(StatKey.MaxMultiKill, "max_multi_kill", "Best Multi-KO", StatCategory.Combat, StatAggregation.Max, StatUnit.Count, true),
            new StatDefinition(StatKey.DoubleKills, "double_kills", "Double KOs", StatCategory.Combat, StatAggregation.Sum, StatUnit.Count, true),
            new StatDefinition(StatKey.TripleKills, "triple_kills", "Triple KOs", StatCategory.Combat, StatAggregation.Sum, StatUnit.Count, true),
            new StatDefinition(StatKey.QuadraKills, "quadra_kills", "Quadra KOs", StatCategory.Combat, StatAggregation.Sum, StatUnit.Count, true),
            new StatDefinition(StatKey.PentaKills, "penta_kills", "Penta KOs", StatCategory.Combat, StatAggregation.Sum, StatUnit.Count, true),
            new StatDefinition(StatKey.SoloKills, "solo_kills", "Solo KOs", StatCategory.Combat, StatAggregation.Sum, StatUnit.Count, true),
            new StatDefinition(StatKey.ShutdownKills, "shutdown_kills", "Shutdown KOs", StatCategory.Combat, StatAggregation.Sum, StatUnit.Count, true),
            new StatDefinition(StatKey.TimeSpentDeadSeconds, "time_spent_dead_seconds", "Time Spent KO'd", StatCategory.Combat, StatAggregation.Sum, StatUnit.Seconds, false),
            new StatDefinition(StatKey.TimeInCombatSeconds, "time_in_combat_seconds", "Time in Combat", StatCategory.Combat, StatAggregation.Sum, StatUnit.Seconds, false),

            // Wilds & Objectives
            new StatDefinition(StatKey.WildPokemonKills, "wild_pokemon_kills", "Wild Pokémon KOs", StatCategory.Objectives, StatAggregation.Sum, StatUnit.Count, true),
            new StatDefinition(StatKey.ObjectivesSecured, "objectives_secured", "Objectives Secured", StatCategory.Objectives, StatAggregation.Sum, StatUnit.Count, true),
            new StatDefinition(StatKey.ObjectiveAssists, "objective_assists", "Objective Assists", StatCategory.Objectives, StatAggregation.Sum, StatUnit.Count, true),
            new StatDefinition(StatKey.ZapdosSecured, "zapdos_secured", "Zapdos Secured", StatCategory.Objectives, StatAggregation.Sum, StatUnit.Count, true),
            new StatDefinition(StatKey.RayquazaSecured, "rayquaza_secured", "Rayquaza Secured", StatCategory.Objectives, StatAggregation.Sum, StatUnit.Count, true),
            new StatDefinition(StatKey.DrednawSecured, "drednaw_secured", "Drednaw Secured", StatCategory.Objectives, StatAggregation.Sum, StatUnit.Count, true),
            new StatDefinition(StatKey.RotomSecured, "rotom_secured", "Rotom/Regieleki Secured", StatCategory.Objectives, StatAggregation.Sum, StatUnit.Count, true),
            new StatDefinition(StatKey.RegisteelSecured, "registeel_secured", "Registeel Secured", StatCategory.Objectives, StatAggregation.Sum, StatUnit.Count, true),
            new StatDefinition(StatKey.RegiceSecured, "regice_secured", "Regice Secured", StatCategory.Objectives, StatAggregation.Sum, StatUnit.Count, true),
            new StatDefinition(StatKey.RegirockSecured, "regirock_secured", "Regirock Secured", StatCategory.Objectives, StatAggregation.Sum, StatUnit.Count, true),
            new StatDefinition(StatKey.RedBuffsClaimed, "red_buffs_claimed", "Red Buffs Claimed", StatCategory.Objectives, StatAggregation.Sum, StatUnit.Count, true),
            new StatDefinition(StatKey.BlueBuffsClaimed, "blue_buffs_claimed", "Blue Buffs Claimed", StatCategory.Objectives, StatAggregation.Sum, StatUnit.Count, true),

            // Progression
            new StatDefinition(StatKey.FinalLevel, "final_level", "Final Level", StatCategory.Progression, StatAggregation.Max, StatUnit.Level, true),
            new StatDefinition(StatKey.TotalExpEarned, "total_exp_earned", "Total EXP Earned", StatCategory.Progression, StatAggregation.Sum, StatUnit.Experience, false),
            new StatDefinition(StatKey.EvolutionsCompleted, "evolutions_completed", "Evolutions Completed", StatCategory.Progression, StatAggregation.Sum, StatUnit.Count, true),

            // Scoring & Map Interaction
            new StatDefinition(StatKey.GoalsScoredCount, "goals_scored_count", "Goals Scored", StatCategory.ScoringAndMap, StatAggregation.Sum, StatUnit.Count, true),
            new StatDefinition(StatKey.LargestSingleScore, "largest_single_score", "Largest Single Goal", StatCategory.ScoringAndMap, StatAggregation.Max, StatUnit.Points, true),
            new StatDefinition(StatKey.FinalStretchPointsScored, "final_stretch_points_scored", "Final Stretch Points", StatCategory.ScoringAndMap, StatAggregation.Sum, StatUnit.Points, true),
            new StatDefinition(StatKey.OvercapPointsScored, "overcap_points_scored", "Overcap Points", StatCategory.ScoringAndMap, StatAggregation.Sum, StatUnit.Points, true),
            new StatDefinition(StatKey.GoalZonesDestroyed, "goal_zones_destroyed", "Goal Zones Destroyed", StatCategory.ScoringAndMap, StatAggregation.Sum, StatUnit.Count, true),
            new StatDefinition(StatKey.ScoringAttemptsInterrupted, "scoring_attempts_interrupted", "Scoring Interrupted", StatCategory.ScoringAndMap, StatAggregation.Sum, StatUnit.Count, true),
            new StatDefinition(StatKey.AeosEnergyCollected, "aeos_energy_collected", "Aeos Energy Collected", StatCategory.ScoringAndMap, StatAggregation.Sum, StatUnit.Count, false),
            new StatDefinition(StatKey.AeosEnergyDroppedOnDeath, "aeos_energy_dropped_on_death", "Aeos Energy Dropped", StatCategory.ScoringAndMap, StatAggregation.Sum, StatUnit.Count, true),
            new StatDefinition(StatKey.HealBerriesEaten, "heal_berries_eaten", "Sitrus Berries Eaten", StatCategory.ScoringAndMap, StatAggregation.Sum, StatUnit.Count, true),
            new StatDefinition(StatKey.SpeedBerriesEaten, "speed_berries_eaten", "Salac Berries Eaten", StatCategory.ScoringAndMap, StatAggregation.Sum, StatUnit.Count, true),
            new StatDefinition(StatKey.BigJumpPadUses, "big_jump_pad_uses", "Super Jump Pad Uses", StatCategory.ScoringAndMap, StatAggregation.Sum, StatUnit.Count, true),
            new StatDefinition(StatKey.SmallJumpPadUses, "small_jump_pad_uses", "Jump Pad Uses", StatCategory.ScoringAndMap, StatAggregation.Sum, StatUnit.Count, true),
            new StatDefinition(StatKey.RecallsCompleted, "recalls_completed", "Recalls Completed", StatCategory.ScoringAndMap, StatAggregation.Sum, StatUnit.Count, true),
            new StatDefinition(StatKey.QuickChatsSent, "quick_chats_sent", "Quick Chats Sent", StatCategory.ScoringAndMap, StatAggregation.Sum, StatUnit.Count, true),
            new StatDefinition(StatKey.DistanceTraveledMeters, "distance_traveled_meters", "Distance Traveled", StatCategory.ScoringAndMap, StatAggregation.Sum, StatUnit.Meters, false),

            // Actions & Abilities
            new StatDefinition(StatKey.BasicAttacksPerformed, "basic_attacks_performed", "Basic Attacks", StatCategory.Actions, StatAggregation.Sum, StatUnit.Count, false),
            new StatDefinition(StatKey.MoveAUses, "move_a_uses", "Move 1 Uses", StatCategory.Actions, StatAggregation.Sum, StatUnit.Count, false),
            new StatDefinition(StatKey.MoveBUses, "move_b_uses", "Move 2 Uses", StatCategory.Actions, StatAggregation.Sum, StatUnit.Count, false),
            new StatDefinition(StatKey.UniteMoveUses, "unite_move_uses", "Unite Move Uses", StatCategory.Actions, StatAggregation.Sum, StatUnit.Count, true),
            new StatDefinition(StatKey.BattleItemUses, "battle_item_uses", "Battle Item Uses", StatCategory.Actions, StatAggregation.Sum, StatUnit.Count, true),

            // Electrode Volleyball
            new StatDefinition(StatKey.VolleyballHits, "volleyball_hits", "Electrode Hits", StatCategory.Volleyball, StatAggregation.Sum, StatUnit.Count, true, MatchModeKind.ElectrodeVolleyball),
            new StatDefinition(StatKey.VolleyballReturns, "volleyball_returns", "Electrode Returns", StatCategory.Volleyball, StatAggregation.Sum, StatUnit.Count, true, MatchModeKind.ElectrodeVolleyball),
            new StatDefinition(StatKey.VolleyballPointsScored, "volleyball_points_scored", "Volleyball Points Scored", StatCategory.Volleyball, StatAggregation.Sum, StatUnit.Points, true, MatchModeKind.ElectrodeVolleyball),

            // Psyduck Racing
            new StatDefinition(StatKey.RaceLapsCompleted, "race_laps_completed", "Race Laps Completed", StatCategory.Racing, StatAggregation.Sum, StatUnit.Count, true, MatchModeKind.PsyduckRacing),
            new StatDefinition(StatKey.RaceItemBoxesCollected, "race_item_boxes_collected", "Race Item Boxes Collected", StatCategory.Racing, StatAggregation.Sum, StatUnit.Count, true, MatchModeKind.PsyduckRacing),
            new StatDefinition(StatKey.RaceEnergyPickups, "race_energy_pickups", "Race Energy Pickups", StatCategory.Racing, StatAggregation.Sum, StatUnit.Count, true, MatchModeKind.PsyduckRacing),
            new StatDefinition(StatKey.RaceDashPadsUsed, "race_dash_pads_used", "Race Dash Pads Used", StatCategory.Racing, StatAggregation.Sum, StatUnit.Count, true, MatchModeKind.PsyduckRacing),
            new StatDefinition(StatKey.RaceFinishTimeMs, "race_finish_time_ms", "Race Finish Time", StatCategory.Racing, StatAggregation.MinNonZero, StatUnit.Milliseconds, true, MatchModeKind.PsyduckRacing),
            new StatDefinition(StatKey.RacePlacement, "race_placement", "Race Placement", StatCategory.Racing, StatAggregation.MinNonZero, StatUnit.Placement, true, MatchModeKind.PsyduckRacing),

            // Unite Royale
            new StatDefinition(StatKey.RoyalePlacement, "royale_placement", "Royale Placement", StatCategory.Royale, StatAggregation.MinNonZero, StatUnit.Placement, true, MatchModeKind.UniteRoyale)
        };

        private static readonly Dictionary<StatKey, StatDefinition> byKey;
        private static readonly Dictionary<string, StatDefinition> byId;
        private static readonly Dictionary<StatCategory, StatDefinition[]> byCategory;

        public static IReadOnlyList<StatDefinition> All => allDefinitions;

        static StatDefinitions()
        {
            byKey = new Dictionary<StatKey, StatDefinition>(allDefinitions.Length);
            byId = new Dictionary<string, StatDefinition>(allDefinitions.Length, StringComparer.OrdinalIgnoreCase);
            var categoryBuckets = new Dictionary<StatCategory, List<StatDefinition>>();

            foreach (var definition in allDefinitions)
            {
                byKey[definition.Key] = definition;
                byId[definition.Id] = definition;
                if (!categoryBuckets.TryGetValue(definition.Category, out var bucket))
                {
                    bucket = new List<StatDefinition>();
                    categoryBuckets[definition.Category] = bucket;
                }
                bucket.Add(definition);
            }

            byCategory = new Dictionary<StatCategory, StatDefinition[]>(categoryBuckets.Count);
            foreach (var pair in categoryBuckets)
            {
                byCategory[pair.Key] = pair.Value.ToArray();
            }
        }

        public static bool TryGet(StatKey key, out StatDefinition definition) => byKey.TryGetValue(key, out definition);

        public static bool TryGetById(string id, out StatDefinition definition)
        {
            if (string.IsNullOrWhiteSpace(id))
            {
                definition = null;
                return false;
            }
            return byId.TryGetValue(id.Trim(), out definition);
        }

        public static StatDefinition Get(StatKey key)
        {
            if (byKey.TryGetValue(key, out var definition)) return definition;
            throw new KeyNotFoundException($"No StatDefinition registered for {key}.");
        }

        public static IReadOnlyList<StatDefinition> GetByCategory(StatCategory category)
        {
            return byCategory.TryGetValue(category, out var list) ? list : Array.Empty<StatDefinition>();
        }

        public static bool IsDiscreteLiveEvent(StatKey key) => byKey.TryGetValue(key, out var definition) && definition.IsDiscreteLiveEvent;

        public static StatKey ObjectiveKey(ObjectiveType objectiveType)
        {
            switch (objectiveType)
            {
                case ObjectiveType.Zapdos: return StatKey.ZapdosSecured;
                case ObjectiveType.Rayquaza: return StatKey.RayquazaSecured;
                case ObjectiveType.Drednaw: return StatKey.DrednawSecured;
                case ObjectiveType.Rotom: return StatKey.RotomSecured;
                case ObjectiveType.Registeel: return StatKey.RegisteelSecured;
                case ObjectiveType.Regice: return StatKey.RegiceSecured;
                case ObjectiveType.Regirock: return StatKey.RegirockSecured;
                default: return StatKey.None;
            }
        }
    }
}
