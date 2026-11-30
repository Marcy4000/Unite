using System;
using Unity.Netcode;

namespace Unite.Statistics
{
    /// <summary>
    /// Live in-match notification emitted when a tracked player statistic changes.
    /// Consumed by future real-time mission trackers, achievement evaluators, or live stat overlays.
    /// </summary>
    [Serializable]
    public struct StatIncrementEvent : INetworkSerializable
    {
        public string matchId;
        public string playerId;
        public bool isLocalPlayer;
        public bool isBot;
        public StatKey statKey;
        public long delta;
        public long newMatchTotal;
        public float matchTimeSeconds;
        public string contextTag;

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            MatchContext.SerializeString(serializer, ref matchId);
            MatchContext.SerializeString(serializer, ref playerId);
            serializer.SerializeValue(ref isLocalPlayer);
            serializer.SerializeValue(ref isBot);
            serializer.SerializeValue(ref statKey);
            serializer.SerializeValue(ref delta);
            serializer.SerializeValue(ref newMatchTotal);
            serializer.SerializeValue(ref matchTimeSeconds);
            MatchContext.SerializeString(serializer, ref contextTag);
        }
    }

    /// <summary>
    /// Delivered once per completed match after the finalized report is received and (if applicable) persisted.
    /// </summary>
    public readonly struct MatchCompletedEventArgs
    {
        public MatchStatisticsReport Report { get; }
        public bool HasLocalPlayer { get; }
        public PlayerMatchSummary LocalPlayer { get; }
        public bool PersistedToCareer { get; }

        public MatchCompletedEventArgs(
            MatchStatisticsReport report,
            bool hasLocalPlayer,
            PlayerMatchSummary localPlayer,
            bool persistedToCareer)
        {
            Report = report;
            HasLocalPlayer = hasLocalPlayer;
            LocalPlayer = localPlayer;
            PersistedToCareer = persistedToCareer;
        }
    }
}
