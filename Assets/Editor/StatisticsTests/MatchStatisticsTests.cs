using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using Unite.Statistics;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

namespace Unite.Statistics.Tests
{
    public class MatchStatisticsTests
    {
        private string tempDir;

        [SetUp]
        public void SetUp()
        {
            tempDir = Path.Combine(Path.GetTempPath(), "UniteStatsTests_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tempDir);
        }

        [TearDown]
        public void TearDown()
        {
            if (!string.IsNullOrEmpty(tempDir) && Directory.Exists(tempDir))
            {
                Directory.Delete(tempDir, true);
            }
        }

        [Test]
        public void EveryStatKeyHasDefinitionAndRoundTripsThroughExtendedStats()
        {
            var keys = Enum.GetValues(typeof(StatKey)).Cast<StatKey>().Where(k => k != StatKey.None).ToArray();
            Assert.That(keys.Length, Is.GreaterThan(50));

            var stats = new ExtendedPlayerMatchStats();
            var seenIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            for (int i = 0; i < keys.Length; i++)
            {
                StatKey key = keys[i];
                Assert.That(StatDefinitions.TryGet(key, out var def), Is.True, $"Missing StatDefinition for {key}");
                Assert.That(seenIds.Add(def.Id), Is.True, $"Duplicate StatDefinition Id '{def.Id}'");
                Assert.That(StatDefinitions.TryGetById(def.Id, out var byId), Is.True);
                Assert.That(byId.Key, Is.EqualTo(key));

                int expected = (i + 1) * 7;
                stats.SetValue(key, expected);
                Assert.That(stats.GetValue(key), Is.EqualTo(expected), $"ExtendedPlayerMatchStats mismatch for {key}");
            }
        }

        [Test]
        public void CollectorTracksCombatDamageHealingShieldsHindrancesAndKnockouts()
        {
            var collector = new MatchStatisticsCollector("match_combat_01");
            collector.RegisterParticipant(new ParticipantRegistration
            {
                networkObjectId = 10,
                ownerClientId = 0,
                playerId = "p_blue_1",
                playerName = "Alice",
                team = Team.Blue,
                pokemonId = 1,
                pokemonName = "Lucario",
                pokemonClass = PokemonClass.AllRounder,
                heldItems = new[] { AvailableHeldItems.MuscleBand, AvailableHeldItems.ScopeLens }
            });
            collector.RegisterParticipant(new ParticipantRegistration
            {
                networkObjectId = 11,
                ownerClientId = 1,
                playerId = "p_blue_2",
                playerName = "Bob",
                team = Team.Blue,
                pokemonId = 2,
                pokemonName = "Cresselia",
                pokemonClass = PokemonClass.Supporter
            });
            collector.RegisterParticipant(new ParticipantRegistration
            {
                networkObjectId = 20,
                ownerClientId = 2,
                playerId = "p_orange_1",
                playerName = "Eve",
                team = Team.Orange,
                pokemonId = 3,
                pokemonName = "Absol",
                pokemonClass = PokemonClass.Speedster,
                isBot = true
            });

            // Damage to enemy player (with crit and shield absorption) + damage to wild & objective
            collector.RecordDamage(10, PokemonType.Player, 20, PokemonType.Player, 1000, 700, 300, true, 30f);
            collector.RecordDamage(10, PokemonType.Player, 99, PokemonType.Wild, 500, 500, 0, false, 35f);
            collector.RecordDamage(10, PokemonType.Player, 100, PokemonType.Objective, 2000, 2000, 0, true, 120f);

            // Healing: self, ally, environment
            collector.RecordHealing(10, true, 10, 400, 40f);
            collector.RecordHealing(11, true, 10, 650, 42f);
            collector.RecordHealing(0, false, 10, 1500, 45f);

            // Shields & hindrances
            collector.RecordShieldGranted(11, 10, 800, 46f);
            collector.RecordShieldGranted(11, 11, 300, 46f);
            collector.RecordHindrance(10, true, 20, 1.5f, true, 47f);

            // First blood solo KO, then 2 rapid KOs for Double & Triple, then enemy shuts down Alice
            collector.RecordPlayerKnockout(10, true, 20, Array.Empty<ulong>(), 50f, "Absol");
            collector.RecordPlayerKnockout(10, true, 20, new ulong[] { 11 }, 53f, "Absol");
            collector.RecordPlayerKnockout(10, true, 20, new ulong[] { 11 }, 55f, "Absol");
            collector.RecordPlayerKnockout(20, true, 10, Array.Empty<ulong>(), 70f, "Lucario");

            // Wilds, Objectives, Buffs
            collector.RecordWildKnockout(10, 80f, "Indeedee");
            collector.RecordObjectiveKnockout(10, ObjectiveType.Rayquaza, new ulong[] { 11 }, 485f);
            collector.RecordBuffClaimed(10, true, 90f);
            collector.RecordBuffClaimed(11, false, 95f);

            // Scoring, Goal Break, Overcap, Interrupt, Berries, Energy, Jump Pads, Actions
            collector.RecordGoalScored(10, 40, false, 110f);
            collector.RecordGoalZoneImpact(10, 12, true, 110f);
            collector.RecordGoalScored(10, 100, true, 500f);
            collector.RecordScoringInterrupted(11, 200f);
            collector.RecordEnergyCollected(10, 35, 105f);
            collector.RecordEnergyDropped(10, 15, 70f);
            collector.RecordBerryEaten(10, BerryType.HealBerry, 115f);
            collector.RecordBerryEaten(10, BerryType.SpeedBerry, 116f);
            collector.RecordJumpPadUsed(10, true, 250f);
            collector.RecordJumpPadUsed(10, false, 260f);
            collector.RecordActionStat(10, StatKey.BasicAttacksPerformed, 12, 270f);
            collector.RecordActionStat(10, StatKey.MoveAUses, 4, 270f);
            collector.RecordActionStat(10, StatKey.MoveBUses, 3, 270f);
            collector.RecordActionStat(10, StatKey.UniteMoveUses, 2, 270f);
            collector.RecordActionStat(10, StatKey.BattleItemUses, 3, 270f);
            collector.RecordActionStat(10, StatKey.RecallsCompleted, 2, 270f);
            collector.RecordActionStat(10, StatKey.QuickChatsSent, 5, 270f);

            // Movement, dead time, combat time ticks (including teleport rejection)
            collector.SamplePlayerTick(10, new Vector3(0, 0, 0), true, true, 0.5f, 300f);
            collector.SamplePlayerTick(10, new Vector3(5, 0, 0), true, true, 0.5f, 300.5f);
            collector.SamplePlayerTick(10, new Vector3(100, 0, 0), true, false, 0.5f, 301f); // teleport ignored (>12m)
            collector.SamplePlayerTick(10, new Vector3(100, 0, 0), false, false, 2.5f, 303.5f);

            var report = collector.FinalizeReport(new MatchContext
            {
                mapName = "Theia Sky Ruins",
                mapSceneName = "GameScene",
                modeKind = MatchModeKind.StandardTimed,
                lobbyKind = MatchLobbyKind.Matchmaking,
                matchDurationSeconds = 600f,
                winningTeam = Team.Blue,
                blueTeamScore = 300,
                orangeTeamScore = 150
            });

            Assert.That(report.IsValid, Is.True);
            Assert.That(report.context.hasBots, Is.True);
            Assert.That(report.context.botCount, Is.EqualTo(1));
            Assert.That(report.context.humanCount, Is.EqualTo(2));

            Assert.That(report.TryGetPlayer("p_blue_1", out var alice), Is.True);
            Assert.That(alice.outcome, Is.EqualTo(MatchOutcome.Win));
            Assert.That(alice.isMvp, Is.True);
            Assert.That(alice.stats.kills, Is.EqualTo(3));
            Assert.That(alice.stats.deaths, Is.EqualTo(1));
            Assert.That(alice.stats.firstBlood, Is.EqualTo(1));
            Assert.That(alice.stats.soloKills, Is.EqualTo(1));
            Assert.That(alice.stats.highestKillSpree, Is.EqualTo(3));
            Assert.That(alice.stats.maxMultiKill, Is.EqualTo(3));
            Assert.That(alice.stats.doubleKills, Is.EqualTo(1));
            Assert.That(alice.stats.tripleKills, Is.EqualTo(1));
            Assert.That(alice.stats.damageDealtToPlayers, Is.EqualTo(1000));
            Assert.That(alice.stats.healthDamageDealtToPlayers, Is.EqualTo(700));
            Assert.That(alice.stats.shieldDamageDealtToPlayers, Is.EqualTo(300));
            Assert.That(alice.stats.damageDealtToWilds, Is.EqualTo(500));
            Assert.That(alice.stats.damageDealtToObjectives, Is.EqualTo(2000));
            Assert.That(alice.stats.damageDealtTotal, Is.EqualTo(3500));
            Assert.That(alice.stats.criticalHitsDealt, Is.EqualTo(2));
            Assert.That(alice.stats.criticalHitsToPlayers, Is.EqualTo(1));
            Assert.That(alice.stats.healingDone, Is.EqualTo(400));
            Assert.That(alice.stats.healingDoneToSelf, Is.EqualTo(400));
            Assert.That(alice.stats.healingReceivedFromAllies, Is.EqualTo(650));
            Assert.That(alice.stats.healingReceivedFromEnvironment, Is.EqualTo(1500));
            Assert.That(alice.stats.hindrancesInflicted, Is.EqualTo(1));
            Assert.That(alice.stats.hindranceDurationInflictedMs, Is.EqualTo(1500));
            Assert.That(alice.stats.wildPokemonKills, Is.EqualTo(1));
            Assert.That(alice.stats.objectivesSecured, Is.EqualTo(1));
            Assert.That(alice.stats.rayquazaSecured, Is.EqualTo(1));
            Assert.That(alice.stats.redBuffsClaimed, Is.EqualTo(1));
            Assert.That(alice.stats.pointsScored, Is.EqualTo(140));
            Assert.That(alice.stats.goalsScoredCount, Is.EqualTo(2));
            Assert.That(alice.stats.largestSingleScore, Is.EqualTo(100));
            Assert.That(alice.stats.finalStretchPointsScored, Is.EqualTo(100));
            Assert.That(alice.stats.overcapPointsScored, Is.EqualTo(12));
            Assert.That(alice.stats.goalZonesDestroyed, Is.EqualTo(1));
            Assert.That(alice.stats.aeosEnergyCollected, Is.EqualTo(35));
            Assert.That(alice.stats.aeosEnergyDroppedOnDeath, Is.EqualTo(15));
            Assert.That(alice.stats.healBerriesEaten, Is.EqualTo(1));
            Assert.That(alice.stats.speedBerriesEaten, Is.EqualTo(1));
            Assert.That(alice.stats.bigJumpPadUses, Is.EqualTo(1));
            Assert.That(alice.stats.smallJumpPadUses, Is.EqualTo(1));
            Assert.That(alice.stats.distanceTraveledMeters, Is.EqualTo(5));
            Assert.That(alice.stats.timeInCombatSeconds, Is.EqualTo(1));
            Assert.That(alice.stats.timeSpentDeadSeconds, Is.EqualTo(2));
            Assert.That(alice.stats.uniteMoveUses, Is.EqualTo(2));

            Assert.That(report.TryGetPlayer("p_blue_2", out var bob), Is.True);
            Assert.That(bob.stats.assists, Is.EqualTo(3)); // 2 player assists + 1 objective assist
            Assert.That(bob.stats.objectiveAssists, Is.EqualTo(1));
            Assert.That(bob.stats.healingDoneToAllies, Is.EqualTo(650));
            Assert.That(bob.stats.shieldsGrantedToAllies, Is.EqualTo(800));
            Assert.That(bob.stats.shieldsGrantedToSelf, Is.EqualTo(300));
            Assert.That(bob.stats.scoringAttemptsInterrupted, Is.EqualTo(1));
            Assert.That(bob.stats.blueBuffsClaimed, Is.EqualTo(1));

            Assert.That(report.TryGetPlayer("p_orange_1", out var eve), Is.True);
            Assert.That(eve.outcome, Is.EqualTo(MatchOutcome.Loss));
            Assert.That(eve.stats.shutdownKills, Is.EqualTo(1));
            Assert.That(eve.stats.shieldDamageAbsorbed, Is.EqualTo(300));
            Assert.That(eve.stats.hindrancesSuffered, Is.EqualTo(1));
        }

        [Test]
        public void CollectorResolvesSpecialModeOutcomesAndStats()
        {
            // Psyduck Racing
            var raceCollector = new MatchStatisticsCollector("race_01");
            raceCollector.RegisterParticipant(new ParticipantRegistration { networkObjectId = 1, playerId = "r1", pokemonName = "Psyduck" });
            raceCollector.RegisterParticipant(new ParticipantRegistration { networkObjectId = 2, playerId = "r2", pokemonName = "Psyduck" });
            raceCollector.RecordActionStat(1, StatKey.RaceLapsCompleted, 3, 90f);
            raceCollector.RecordActionStat(1, StatKey.RaceItemBoxesCollected, 7, 90f);
            raceCollector.RecordActionStat(1, StatKey.RaceEnergyPickups, 4, 90f);
            raceCollector.RecordActionStat(1, StatKey.RaceDashPadsUsed, 9, 90f);
            raceCollector.RecordRaceFinished(1, 1, 92.345f, 92.345f);

            var raceReport = raceCollector.FinalizeReport(
                new MatchContext { mapName = "Psyduck Circuit", modeKind = MatchModeKind.PsyduckRacing, lobbyKind = MatchLobbyKind.Custom },
                id => id == "r1"
                    ? new PlayerFinalizationOverlay { hasPlacement = true, placement = 1, hasRaceFinishTime = true, raceFinishTimeMs = 92345 }
                    : new PlayerFinalizationOverlay { hasPlacement = true, placement = 4, hasRaceFinishTime = true, raceFinishTimeMs = 110000 });

            Assert.That(raceReport.TryGetPlayer("r1", out var r1), Is.True);
            Assert.That(r1.outcome, Is.EqualTo(MatchOutcome.Win));
            Assert.That(r1.isMvp, Is.True);
            Assert.That(r1.stats.raceLapsCompleted, Is.EqualTo(3));
            Assert.That(r1.stats.raceItemBoxesCollected, Is.EqualTo(7));
            Assert.That(r1.stats.raceEnergyPickups, Is.EqualTo(4));
            Assert.That(r1.stats.raceDashPadsUsed, Is.EqualTo(9));
            Assert.That(r1.stats.raceFinishTimeMs, Is.EqualTo(92345));
            Assert.That(r1.stats.racePlacement, Is.EqualTo(1));

            Assert.That(raceReport.TryGetPlayer("r2", out var r2), Is.True);
            Assert.That(r2.outcome, Is.EqualTo(MatchOutcome.Loss));
            Assert.That(r2.isMvp, Is.False);

            // Electrode Volleyball
            var volleyCollector = new MatchStatisticsCollector("volley_01");
            volleyCollector.RegisterParticipant(new ParticipantRegistration { networkObjectId = 1, playerId = "v1", team = Team.Blue, pokemonName = "Cinderace" });
            volleyCollector.RecordActionStat(1, StatKey.VolleyballHits, 6, 40f);
            volleyCollector.RecordActionStat(1, StatKey.VolleyballReturns, 4, 40f);
            volleyCollector.RecordActionStat(1, StatKey.VolleyballPointsScored, 2, 40f);
            var volleyReport = volleyCollector.FinalizeReport(new MatchContext
            {
                mapName = "Electrode Court",
                modeKind = MatchModeKind.ElectrodeVolleyball,
                winningTeam = Team.Blue
            });
            Assert.That(volleyReport.TryGetPlayer("v1", out var v1), Is.True);
            Assert.That(v1.stats.volleyballHits, Is.EqualTo(6));
            Assert.That(v1.stats.volleyballReturns, Is.EqualTo(4));
            Assert.That(v1.stats.volleyballPointsScored, Is.EqualTo(2));

            // Unite Royale
            var royaleCollector = new MatchStatisticsCollector("royale_01");
            royaleCollector.RegisterParticipant(new ParticipantRegistration { networkObjectId = 1, playerId = "u1", pokemonName = "Absol" });
            royaleCollector.RegisterParticipant(new ParticipantRegistration { networkObjectId = 2, playerId = "u2", pokemonName = "Zoroark" });
            var royaleReport = royaleCollector.FinalizeReport(
                new MatchContext { mapName = "Unite Royale", modeKind = MatchModeKind.UniteRoyale },
                id => id == "u1"
                    ? new PlayerFinalizationOverlay { hasPlacement = true, placement = 2 }
                    : new PlayerFinalizationOverlay { hasPlacement = true, placement = 3 });
            Assert.That(royaleReport.TryGetPlayer("u1", out var u1), Is.True);
            Assert.That(u1.outcome, Is.EqualTo(MatchOutcome.Win));
            Assert.That(u1.stats.royalePlacement, Is.EqualTo(2));
            Assert.That(royaleReport.TryGetPlayer("u2", out var u2), Is.True);
            Assert.That(u2.outcome, Is.EqualTo(MatchOutcome.Loss));
        }

        [Test]
        public void MatchStatisticsReportRoundTripsThroughNetworkSerialization()
        {
            var collector = new MatchStatisticsCollector("net_roundtrip_01");
            collector.RegisterParticipant(new ParticipantRegistration
            {
                networkObjectId = 5,
                playerId = "player_alpha",
                playerName = "Alpha",
                team = Team.Blue,
                pokemonId = 7,
                pokemonName = "Gardevoir",
                pokemonClass = PokemonClass.Attacker,
                battleItem = AvailableBattleItems.Eject,
                heldItems = new[] { AvailableHeldItems.WiseGlasses, AvailableHeldItems.SlickSpoon }
            });
            collector.RecordDamage(5, PokemonType.Player, 9, PokemonType.Objective, 4567, 4567, 0, true, 240f);
            collector.RecordObjectiveKnockout(5, ObjectiveType.Zapdos, Array.Empty<ulong>(), 480f);
            collector.RecordGoalScored(5, 80, true, 500f);

            var original = collector.FinalizeReport(new MatchContext
            {
                timestampUtcSeconds = 1796000000,
                mapName = "Remoat Stadium",
                mapSceneName = "GameScene",
                modeKind = MatchModeKind.StandardTimed,
                lobbyKind = MatchLobbyKind.Matchmaking,
                matchDurationSeconds = 600f,
                winningTeam = Team.Blue,
                blueTeamScore = 450,
                orangeTeamScore = 200
            });

            using var writer = new FastBufferWriter(8192, Allocator.Temp);
            writer.WriteValueSafe(original);

            using var reader = new FastBufferReader(writer, Allocator.Temp);
            reader.ReadValueSafe(out MatchStatisticsReport deserialized);

            Assert.That(deserialized.context.matchId, Is.EqualTo("net_roundtrip_01"));
            Assert.That(deserialized.context.mapName, Is.EqualTo("Remoat Stadium"));
            Assert.That(deserialized.context.lobbyKind, Is.EqualTo(MatchLobbyKind.Matchmaking));
            Assert.That(deserialized.players.Length, Is.EqualTo(1));
            Assert.That(deserialized.players[0].playerName, Is.EqualTo("Alpha"));
            Assert.That(deserialized.players[0].pokemonName, Is.EqualTo("Gardevoir"));
            Assert.That(deserialized.players[0].heldItems, Is.EqualTo(new[] { AvailableHeldItems.WiseGlasses, AvailableHeldItems.SlickSpoon }));
            Assert.That(deserialized.players[0].stats.zapdosSecured, Is.EqualTo(1));
            Assert.That(deserialized.players[0].stats.damageDealtToObjectives, Is.EqualTo(4567));
            Assert.That(deserialized.players[0].stats.finalStretchPointsScored, Is.EqualTo(80));
        }

        [Test]
        public void ServicePersistsFiltersDeduplicatesAndIgnoresSpectators()
        {
            var storage = new InMemoryPlayerStatisticsStorage();
            var service = new PlayerStatisticsService(storage, maxRecentMatches: 2);

            var completedEvents = new List<MatchCompletedEventArgs>();
            var liveEvents = new List<StatIncrementEvent>();
            service.OnMatchCompleted += evt => completedEvents.Add(evt);
            service.OnLiveStatChanged += evt => liveEvents.Add(evt);

            service.NotifyMatchStarted(new MatchContext { matchId = "m1", lobbyKind = MatchLobbyKind.Matchmaking });
            service.PublishLiveStat(new StatIncrementEvent
            {
                matchId = "m1",
                playerId = "local_p",
                isLocalPlayer = true,
                statKey = StatKey.RayquazaSecured,
                delta = 1,
                newMatchTotal = 1
            });
            Assert.That(liveEvents.Count, Is.EqualTo(1));
            Assert.That(service.LiveLocalMatchStats.rayquazaSecured, Is.EqualTo(1));

            // Match 1: Matchmaking, Human-only, Lucario, Win
            var m1 = BuildSimpleReport("m1", "local_p", "Lucario", PokemonClass.AllRounder, "Theia Sky Ruins",
                MatchLobbyKind.Matchmaking, MatchModeKind.StandardTimed, hasBots: false, won: true, kills: 8, rayquaza: 1, timestamp: 1000);
            Assert.That(service.RecordCompletedMatch(m1, "local_p", isLocalSpectator: false), Is.True);

            // Duplicate Match 1 must be ignored
            Assert.That(service.RecordCompletedMatch(m1, "local_p", isLocalSpectator: false), Is.False);

            // Match 2: Custom with bots, Lucario, Win
            var m2 = BuildSimpleReport("m2", "local_p", "Lucario", PokemonClass.AllRounder, "Remoat Stadium",
                MatchLobbyKind.Custom, MatchModeKind.StandardTimed, hasBots: true, won: true, kills: 15, rayquaza: 0, timestamp: 2000);
            Assert.That(service.RecordCompletedMatch(m2, "local_p", isLocalSpectator: false), Is.True);

            // Match 3: Matchmaking, Human-only, Absol, Loss (evicts m1 from 2-item recent history, NOT from lifetime slices!)
            var m3 = BuildSimpleReport("m3", "local_p", "Absol", PokemonClass.Speedster, "Theia Sky Ruins",
                MatchLobbyKind.Matchmaking, MatchModeKind.StandardTimed, hasBots: false, won: false, kills: 4, rayquaza: 0, timestamp: 3000);
            Assert.That(service.RecordCompletedMatch(m3, "local_p", isLocalSpectator: false), Is.True);

            // Match 4: Spectated match must not persist to local career
            var m4 = BuildSimpleReport("m4", "local_p", "Absol", PokemonClass.Speedster, "Theia Sky Ruins",
                MatchLobbyKind.Custom, MatchModeKind.StandardTimed, hasBots: false, won: true, kills: 20, rayquaza: 2, timestamp: 4000);
            Assert.That(service.RecordCompletedMatch(m4, "local_p", isLocalSpectator: true), Is.False);

            // Overall lifetime totals across m1 + m2 + m3
            var overall = service.Query(StatQueryFilter.All);
            Assert.That(overall.matchesPlayed, Is.EqualTo(3));
            Assert.That(overall.wins, Is.EqualTo(2));
            Assert.That(overall.losses, Is.EqualTo(1));
            Assert.That(overall.kills, Is.EqualTo(27));
            Assert.That(overall.bestKills, Is.EqualTo(15));
            Assert.That(overall.rayquazaSecured, Is.EqualTo(1));

            // Matchmaking-only filter
            var matchmaking = service.Query(StatQueryFilter.MatchmakingOnly);
            Assert.That(matchmaking.matchesPlayed, Is.EqualTo(2));
            Assert.That(matchmaking.wins, Is.EqualTo(1));
            Assert.That(matchmaking.kills, Is.EqualTo(12));
            Assert.That(matchmaking.bestKills, Is.EqualTo(8));

            // Multi-dimensional filter: Lucario + Matchmaking + No Bots (still exact even after m1 evicted from recentMatches!)
            var lucarioRanked = service.Query(new StatQueryFilter
            {
                PokemonName = "Lucario",
                LobbyKind = MatchLobbyKind.Matchmaking,
                HasBots = false
            });
            Assert.That(lucarioRanked.matchesPlayed, Is.EqualTo(1));
            Assert.That(lucarioRanked.kills, Is.EqualTo(8));
            Assert.That(lucarioRanked.rayquazaSecured, Is.EqualTo(1));

            // Breakdowns
            var byPokemon = service.GetBreakdownByPokemon();
            Assert.That(byPokemon.Count, Is.EqualTo(2));
            Assert.That(byPokemon[0].Key, Is.EqualTo("Lucario"));
            Assert.That(byPokemon[0].Stats.matchesPlayed, Is.EqualTo(2));

            // Recent history cap (newest first)
            var recent = service.GetRecentMatches();
            Assert.That(recent.Count, Is.EqualTo(2));
            Assert.That(recent[0].context.matchId, Is.EqualTo("m3"));
            Assert.That(recent[1].context.matchId, Is.EqualTo("m2"));

            // Reload from storage into fresh service
            var reloaded = new PlayerStatisticsService(storage);
            Assert.That(reloaded.Query().matchesPlayed, Is.EqualTo(3));
            Assert.That(reloaded.CareerData.bestWinStreak, Is.EqualTo(2));
            Assert.That(reloaded.CareerData.currentWinStreak, Is.EqualTo(0));
            Assert.That(reloaded.CareerData.matchmakingBestWinStreak, Is.EqualTo(1));
        }

        [Test]
        public void JsonFileStorageWritesAtomicallyAndRecoversFromBackup()
        {
            string filePath = Path.Combine(tempDir, "career_stats.json");
            var storage = new JsonFilePlayerStatisticsStorage(filePath);

            var data = new CareerStatisticsData();
            var m1 = BuildSimpleReport("disk_1", "p1", "Cinderace", PokemonClass.Attacker, "Theia Sky Ruins",
                MatchLobbyKind.Matchmaking, MatchModeKind.StandardTimed, false, true, 9, 1, 100);
            data.RecordMatch(m1, m1.players[0]);
            storage.Save(data);
            Assert.That(File.Exists(filePath), Is.True);

            // Second save creates .bak containing m1, primary contains m1 + m2
            var m2 = BuildSimpleReport("disk_2", "p1", "Cinderace", PokemonClass.Attacker, "Theia Sky Ruins",
                MatchLobbyKind.Matchmaking, MatchModeKind.StandardTimed, false, true, 11, 0, 200);
            data.RecordMatch(m2, m2.players[0]);
            storage.Save(data);
            Assert.That(File.Exists(storage.BackupPath), Is.True);

            var loaded = storage.Load();
            Assert.That(loaded.Query().matchesPlayed, Is.EqualTo(2));
            Assert.That(loaded.Query().kills, Is.EqualTo(20));

            // Corrupt primary file -> storage should recover gracefully from .bak
            File.WriteAllText(filePath, "{ invalid json");
            var recovered = storage.Load();
            Assert.That(recovered.Query().matchesPlayed, Is.EqualTo(1));
            Assert.That(recovered.Query().kills, Is.EqualTo(9));
        }

        [Test]
        public void CollectorEmitsDiscreteEventsImmediatelyAndBatchesContinuousDeltas()
        {
            var collector = new MatchStatisticsCollector("live_events_01");
            collector.RegisterParticipant(new ParticipantRegistration
            {
                networkObjectId = 1,
                ownerClientId = 42,
                playerId = "human_1",
                isBot = false,
                team = Team.Blue
            });
            collector.RegisterParticipant(new ParticipantRegistration
            {
                networkObjectId = 2,
                ownerClientId = 0,
                playerId = "bot_1",
                isBot = true,
                team = Team.Orange
            });

            var immediateEvents = new List<(ulong clientId, StatIncrementEvent evt)>();
            collector.OnStatIncremented += (clientId, evt) => immediateEvents.Add((clientId, evt));

            // Continuous stat (damage) should NOT fire immediate discrete event, but SHOULD batch on flush
            collector.RecordDamage(1, PokemonType.Player, 2, PokemonType.Player, 500, 500, 0, false, 10f);
            collector.RecordDamage(1, PokemonType.Player, 2, PokemonType.Player, 300, 300, 0, false, 11f);
            Assert.That(immediateEvents, Is.Empty);

            // Discrete stat (goal scored) fires immediately
            collector.RecordGoalScored(1, 30, false, 12f);
            Assert.That(immediateEvents.Any(e => e.clientId == 42 && e.evt.statKey == StatKey.PointsScored && e.evt.delta == 30), Is.True);
            Assert.That(immediateEvents.Any(e => e.clientId == 42 && e.evt.statKey == StatKey.GoalsScoredCount && e.evt.delta == 1), Is.True);

            // Flushing continuous stats emits summed delta once, and second flush emits nothing
            var batched = new List<(ulong clientId, StatIncrementEvent evt)>();
            collector.FlushDirtyContinuousEvents(12f, (clientId, evt) => batched.Add((clientId, evt)));
            Assert.That(batched.Any(e => e.clientId == 42 && e.evt.statKey == StatKey.DamageDealtToPlayers && e.evt.delta == 800 && e.evt.newMatchTotal == 800), Is.True);
            Assert.That(batched.All(e => !e.evt.isBot), Is.True);

            batched.Clear();
            collector.FlushDirtyContinuousEvents(14f, (clientId, evt) => batched.Add((clientId, evt)));
            Assert.That(batched, Is.Empty);
        }

        [Test]
        public void HooksBindUnbindSafelyAndOnlyUnbindMatchingSink()
        {
            var previous = MatchStatisticsHooks.ActiveSink;
            try
            {
                MatchStatisticsHooks.Bind(null);
                Assert.DoesNotThrow(() => MatchStatisticsHooks.RecordServerActionStat(1, StatKey.QuickChatsSent));

                var sinkA = new DummySink();
                var sinkB = new DummySink();
                MatchStatisticsHooks.Bind(sinkA);
                MatchStatisticsHooks.RecordServerActionStat(1, StatKey.QuickChatsSent, 2);
                Assert.That(sinkA.ActionCalls, Is.EqualTo(1));

                // Unbinding a different sink must not clear sinkA
                MatchStatisticsHooks.Unbind(sinkB);
                Assert.That(MatchStatisticsHooks.ActiveSink, Is.SameAs(sinkA));

                MatchStatisticsHooks.Unbind(sinkA);
                Assert.That(MatchStatisticsHooks.ActiveSink, Is.Null);
            }
            finally
            {
                MatchStatisticsHooks.Bind(previous);
            }
        }

        private sealed class DummySink : IMatchStatisticsSink
        {
            public int ActionCalls { get; private set; }
            public void RecordDamage(Pokemon attacker, Pokemon victim, DamageInfo damage, int resolvedDamage, int healthDamage, int shieldAbsorbed) { }
            public void RecordHealing(Pokemon healer, Pokemon recipient, int actualHealAmount) { }
            public void RecordShieldGranted(ulong sourceId, Pokemon recipient, int shieldAmount) { }
            public void RecordHindrance(ulong sourceId, bool hasSource, Pokemon victim, StatusEffect effect) { }
            public void RecordKnockout(KnockoutResult knockout) { }
            public void RecordBuffClaimed(PlayerManager player, bool isRedBuff) { }
            public void RecordExperience(Pokemon pokemon, int amount, int newDisplayLevel) { }
            public void RecordEvolution(Pokemon pokemon) { }
            public void RecordGoalScored(PlayerManager scorer, int points) { }
            public void RecordGoalZoneImpact(ulong scorerNetId, int overcapPoints, bool destroyedGoalZone) { }
            public void RecordScoringInterrupted(ulong interrupterNetId) { }
            public void RecordEnergyCollected(PlayerManager player, int amount) { }
            public void RecordEnergyDropped(PlayerManager player, int amount) { }
            public void RecordBerryEaten(PlayerManager player, BerryType berryType) { }
            public void RecordJumpPadUsed(PlayerManager player, bool isBigJumpPad) { }
            public void RecordServerActionStat(ulong playerNetId, StatKey key, int amount = 1, string contextTag = null) => ActionCalls++;
            public void ReportOwnerActionStat(PlayerManager player, StatKey key, int amount = 1) { }
            public void RecordRaceFinished(PlayerManager player, int placement, float finishTimeSeconds) { }
        }

        private static MatchStatisticsReport BuildSimpleReport(
            string matchId,
            string playerId,
            string pokemonName,
            PokemonClass pokemonClass,
            string mapName,
            MatchLobbyKind lobbyKind,
            MatchModeKind modeKind,
            bool hasBots,
            bool won,
            int kills,
            int rayquaza,
            long timestamp)
        {
            return new MatchStatisticsReport
            {
                context = new MatchContext
                {
                    matchId = matchId,
                    timestampUtcSeconds = timestamp,
                    mapName = mapName,
                    mapSceneName = "GameScene",
                    modeKind = modeKind,
                    lobbyKind = lobbyKind,
                    hasBots = hasBots,
                    botCount = hasBots ? 1 : 0,
                    humanCount = 1,
                    matchDurationSeconds = 600f,
                    winningTeam = won ? Team.Blue : Team.Orange,
                    blueTeamScore = won ? 200 : 100,
                    orangeTeamScore = won ? 100 : 200
                },
                players = new[]
                {
                    new PlayerMatchSummary
                    {
                        playerId = playerId,
                        playerName = "Tester",
                        isBot = false,
                        team = Team.Blue,
                        pokemonId = 1,
                        pokemonName = pokemonName,
                        pokemonClass = pokemonClass,
                        outcome = won ? MatchOutcome.Win : MatchOutcome.Loss,
                        isMvp = won,
                        battleScore = won ? 85 : 55,
                        stats = new ExtendedPlayerMatchStats
                        {
                            kills = kills,
                            rayquazaSecured = rayquaza,
                            objectivesSecured = rayquaza,
                            finalLevel = 15
                        }
                    }
                }
            };
        }
    }
}
