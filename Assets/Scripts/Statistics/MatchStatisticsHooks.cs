using System;

namespace Unite.Statistics
{
    /// <summary>
    /// Internal runtime interface implemented by the active match statistics coordinator (GameManager).
    /// Allows gameplay systems to report events without coupling to scene singletons or breaking tests.
    /// </summary>
    public interface IMatchStatisticsSink
    {
        void RecordDamage(Pokemon attacker, Pokemon victim, DamageInfo damage, int resolvedDamage, int healthDamage, int shieldAbsorbed);
        void RecordHealing(Pokemon healer, Pokemon recipient, int actualHealAmount);
        void RecordShieldGranted(ulong sourceId, Pokemon recipient, int shieldAmount);
        void RecordHindrance(ulong sourceId, bool hasSource, Pokemon victim, StatusEffect effect);
        void RecordKnockout(KnockoutResult knockout);
        void RecordBuffClaimed(PlayerManager player, bool isRedBuff);
        void RecordExperience(Pokemon pokemon, int amount, int newDisplayLevel);
        void RecordEvolution(Pokemon pokemon);
        void RecordGoalScored(PlayerManager scorer, int points);
        void RecordGoalZoneImpact(ulong scorerNetId, int overcapPoints, bool destroyedGoalZone);
        void RecordScoringInterrupted(ulong interrupterNetId);
        void RecordEnergyCollected(PlayerManager player, int amount);
        void RecordEnergyDropped(PlayerManager player, int amount);
        void RecordBerryEaten(PlayerManager player, BerryType berryType);
        void RecordJumpPadUsed(PlayerManager player, bool isBigJumpPad);
        void RecordServerActionStat(ulong playerNetId, StatKey key, int amount = 1, string contextTag = null);
        void ReportOwnerActionStat(PlayerManager player, StatKey key, int amount = 1);
        void RecordRaceFinished(PlayerManager player, int placement, float finishTimeSeconds);
    }

    /// <summary>
    /// Thin static hook dispatch used by gameplay classes. Safe no-op when no match sink is active.
    /// </summary>
    public static class MatchStatisticsHooks
    {
        private static IMatchStatisticsSink activeSink;

        public static IMatchStatisticsSink ActiveSink => activeSink;

        public static void Bind(IMatchStatisticsSink sink)
        {
            activeSink = sink;
        }

        public static void Unbind(IMatchStatisticsSink sink)
        {
            if (ReferenceEquals(activeSink, sink))
            {
                activeSink = null;
            }
        }

        public static void RecordDamage(Pokemon attacker, Pokemon victim, DamageInfo damage, int resolvedDamage, int healthDamage, int shieldAbsorbed)
            => activeSink?.RecordDamage(attacker, victim, damage, resolvedDamage, healthDamage, shieldAbsorbed);

        public static void RecordHealing(Pokemon healer, Pokemon recipient, int actualHealAmount)
            => activeSink?.RecordHealing(healer, recipient, actualHealAmount);

        public static void RecordShieldGranted(ulong sourceId, Pokemon recipient, int shieldAmount)
            => activeSink?.RecordShieldGranted(sourceId, recipient, shieldAmount);

        public static void RecordHindrance(ulong sourceId, bool hasSource, Pokemon victim, StatusEffect effect)
            => activeSink?.RecordHindrance(sourceId, hasSource, victim, effect);

        public static void RecordKnockout(KnockoutResult knockout)
            => activeSink?.RecordKnockout(knockout);

        public static void RecordBuffClaimed(PlayerManager player, bool isRedBuff)
            => activeSink?.RecordBuffClaimed(player, isRedBuff);

        public static void RecordExperience(Pokemon pokemon, int amount, int newDisplayLevel)
            => activeSink?.RecordExperience(pokemon, amount, newDisplayLevel);

        public static void RecordEvolution(Pokemon pokemon)
            => activeSink?.RecordEvolution(pokemon);

        public static void RecordGoalScored(PlayerManager scorer, int points)
            => activeSink?.RecordGoalScored(scorer, points);

        public static void RecordGoalZoneImpact(ulong scorerNetId, int overcapPoints, bool destroyedGoalZone)
            => activeSink?.RecordGoalZoneImpact(scorerNetId, overcapPoints, destroyedGoalZone);

        public static void RecordScoringInterrupted(ulong interrupterNetId)
            => activeSink?.RecordScoringInterrupted(interrupterNetId);

        public static void RecordEnergyCollected(PlayerManager player, int amount)
            => activeSink?.RecordEnergyCollected(player, amount);

        public static void RecordEnergyDropped(PlayerManager player, int amount)
            => activeSink?.RecordEnergyDropped(player, amount);

        public static void RecordBerryEaten(PlayerManager player, BerryType berryType)
            => activeSink?.RecordBerryEaten(player, berryType);

        public static void RecordJumpPadUsed(PlayerManager player, bool isBigJumpPad)
            => activeSink?.RecordJumpPadUsed(player, isBigJumpPad);

        public static void RecordServerActionStat(ulong playerNetId, StatKey key, int amount = 1, string contextTag = null)
            => activeSink?.RecordServerActionStat(playerNetId, key, amount, contextTag);

        public static void ReportOwnerActionStat(PlayerManager player, StatKey key, int amount = 1)
            => activeSink?.ReportOwnerActionStat(player, key, amount);

        public static void RecordRaceFinished(PlayerManager player, int placement, float finishTimeSeconds)
            => activeSink?.RecordRaceFinished(player, placement, finishTimeSeconds);
    }
}
