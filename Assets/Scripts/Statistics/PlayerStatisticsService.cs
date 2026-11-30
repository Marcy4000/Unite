using System;
using System.Collections.Generic;
using UnityEngine;

namespace Unite.Statistics
{
    /// <summary>
    /// Central client-side facade for match statistics, live in-match events, career persistence,
    /// and filtered stat queries. Designed as the integration point for future missions, achievements, and stat menus.
    /// </summary>
    public sealed class PlayerStatisticsService
    {
        private static PlayerStatisticsService instance;

        public static PlayerStatisticsService Instance => instance ??= new PlayerStatisticsService(new JsonFilePlayerStatisticsStorage());

        private readonly IPlayerStatisticsStorage storage;
        private readonly int maxRecentMatches;
        private CareerStatisticsData careerData;
        private bool loaded;

        private MatchContext? activeMatchContext;
        private ExtendedPlayerMatchStats liveLocalMatchStats;
        private MatchStatisticsReport? lastMatchReport;

        public CareerStatisticsData CareerData
        {
            get
            {
                EnsureLoaded();
                return careerData;
            }
        }

        public MatchContext? ActiveMatchContext => activeMatchContext;
        public ExtendedPlayerMatchStats LiveLocalMatchStats => liveLocalMatchStats;
        public MatchStatisticsReport? LastMatchReport => lastMatchReport;

        /// <summary>Fired when a match enters active play and tracking begins.</summary>
        public event Action<MatchContext> OnMatchTrackingStarted;

        /// <summary>Fired live during a match when one of the local player's stats changes.</summary>
        public event Action<StatIncrementEvent> OnLiveStatChanged;

        /// <summary>Fired live during a match for any tracked stat update visible to this peer.</summary>
        public event Action<StatIncrementEvent> OnAnyPlayerLiveStatChanged;

        /// <summary>Fired once per completed match after career statistics have been updated and saved.</summary>
        public event Action<MatchCompletedEventArgs> OnMatchCompleted;

        /// <summary>Fired whenever career statistics change (match recorded or reset).</summary>
        public event Action<CareerStatisticsData> OnCareerStatsUpdated;

        public PlayerStatisticsService(IPlayerStatisticsStorage storage, int maxRecentMatches = CareerStatisticsData.DefaultMaxRecentMatches)
        {
            this.storage = storage ?? throw new ArgumentNullException(nameof(storage));
            this.maxRecentMatches = Math.Max(0, maxRecentMatches);
        }

        internal static void SetInstanceForTests(PlayerStatisticsService testInstance)
        {
            instance = testInstance;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            instance = null;
        }

        public void EnsureLoaded()
        {
            if (loaded) return;
            loaded = true;
            careerData = storage.Load() ?? new CareerStatisticsData();
            careerData.EnsureInitialized();
        }

        public void NotifyMatchStarted(MatchContext context)
        {
            EnsureLoaded();
            activeMatchContext = context;
            liveLocalMatchStats = new ExtendedPlayerMatchStats { finalLevel = 1 };
            OnMatchTrackingStarted?.Invoke(context);
        }

        public void PublishLiveStat(StatIncrementEvent statEvent)
        {
            if (statEvent.isLocalPlayer)
            {
                if (StatDefinitions.TryGet(statEvent.statKey, out var def))
                {
                    switch (def.Aggregation)
                    {
                        case StatAggregation.Max:
                            liveLocalMatchStats.ApplyMax(statEvent.statKey, statEvent.newMatchTotal, out _);
                            break;
                        case StatAggregation.MinNonZero:
                            liveLocalMatchStats.ApplyMinNonZero(statEvent.statKey, statEvent.newMatchTotal, out _);
                            break;
                        default:
                            liveLocalMatchStats.SetValue(statEvent.statKey, statEvent.newMatchTotal);
                            break;
                    }
                }
                else
                {
                    liveLocalMatchStats.SetValue(statEvent.statKey, statEvent.newMatchTotal);
                }

                OnLiveStatChanged?.Invoke(statEvent);
            }

            OnAnyPlayerLiveStatChanged?.Invoke(statEvent);
        }

        public bool RecordCompletedMatch(MatchStatisticsReport report, string localPlayerId, bool isLocalSpectator)
        {
            EnsureLoaded();
            if (!report.IsValid) return false;

            lastMatchReport = report;
            activeMatchContext = null;

            PlayerMatchSummary localSummary = default;
            bool hasLocal = !isLocalSpectator && report.TryGetPlayer(localPlayerId, out localSummary) && !localSummary.isBot;
            bool persisted = false;

            if (hasLocal)
            {
                liveLocalMatchStats = localSummary.stats;
                persisted = careerData.RecordMatch(report, localSummary, maxRecentMatches);
                if (persisted)
                {
                    storage.Save(careerData);
                    OnCareerStatsUpdated?.Invoke(careerData);
                }
            }

            OnMatchCompleted?.Invoke(new MatchCompletedEventArgs(report, hasLocal, localSummary, persisted));
            return persisted;
        }

        public StatBucket Query(StatQueryFilter filter = default) => CareerData.Query(filter);

        public long GetLifetimeTotal(StatKey key, StatQueryFilter filter = default) => CareerData.Query(filter).GetStatValue(key);

        public long GetLifetimeBest(StatKey key, StatQueryFilter filter = default) => CareerData.Query(filter).GetPersonalBest(key);

        public List<KeyedBucketSummary> GetBreakdownByPokemon(StatQueryFilter filter = default) => CareerData.GetBreakdownByPokemon(filter);

        public List<KeyedBucketSummary> GetBreakdownByMap(StatQueryFilter filter = default) => CareerData.GetBreakdownByMap(filter);

        public List<KeyedBucketSummary> GetBreakdownByMode(StatQueryFilter filter = default) => CareerData.GetBreakdownByMode(filter);

        public List<KeyedBucketSummary> GetBreakdownByLobbyKind(StatQueryFilter filter = default) => CareerData.GetBreakdownByLobbyKind(filter);

        public List<MatchHistoryEntry> GetRecentMatches(StatQueryFilter filter = default, int maxCount = CareerStatisticsData.DefaultMaxRecentMatches)
            => CareerData.QueryRecentMatches(filter, maxCount);

        public void ClearLastMatchReport()
        {
            lastMatchReport = null;
            activeMatchContext = null;
        }

        public void ResetCareerData()
        {
            EnsureLoaded();
            careerData = new CareerStatisticsData();
            storage.Clear();
            storage.Save(careerData);
            OnCareerStatsUpdated?.Invoke(careerData);
        }
    }
}
