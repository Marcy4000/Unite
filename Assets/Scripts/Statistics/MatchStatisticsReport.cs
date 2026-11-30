using System;
using Unity.Netcode;

namespace Unite.Statistics
{
    /// <summary>
    /// Match-level tags and outcome context attached to every finalized match report and history record.
    /// Enables missions, achievements, and future stat menus to filter by lobby type, map, mode, and bots.
    /// </summary>
    [Serializable]
    public struct MatchContext : INetworkSerializable
    {
        public string matchId;
        public long timestampUtcSeconds;
        public string mapName;
        public string mapSceneName;
        public MatchModeKind modeKind;
        public MatchLobbyKind lobbyKind;
        public bool hasBots;
        public int botCount;
        public int humanCount;
        public float matchDurationSeconds;
        public bool surrendered;
        public Team winningTeam;
        public int blueTeamScore;
        public int orangeTeamScore;

        public bool IsMatchmaking => lobbyKind == MatchLobbyKind.Matchmaking;
        public bool IsCustom => lobbyKind == MatchLobbyKind.Custom;

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            SerializeString(serializer, ref matchId);
            serializer.SerializeValue(ref timestampUtcSeconds);
            SerializeString(serializer, ref mapName);
            SerializeString(serializer, ref mapSceneName);
            serializer.SerializeValue(ref modeKind);
            serializer.SerializeValue(ref lobbyKind);
            serializer.SerializeValue(ref hasBots);
            serializer.SerializeValue(ref botCount);
            serializer.SerializeValue(ref humanCount);
            serializer.SerializeValue(ref matchDurationSeconds);
            serializer.SerializeValue(ref surrendered);
            serializer.SerializeValue(ref winningTeam);
            serializer.SerializeValue(ref blueTeamScore);
            serializer.SerializeValue(ref orangeTeamScore);
        }

        internal static void SerializeString<T>(BufferSerializer<T> serializer, ref string value) where T : IReaderWriter
        {
            if (serializer.IsWriter && value == null) value = string.Empty;
            serializer.SerializeValue(ref value);
            if (value == null) value = string.Empty;
        }
    }

    /// <summary>
    /// Complete per-player match summary combining identity, loadout, outcome, and extended stats.
    /// </summary>
    [Serializable]
    public struct PlayerMatchSummary : INetworkSerializable
    {
        public string playerId;
        public string playerName;
        public bool isBot;
        public Team team;

        public short pokemonId;
        public string pokemonName;
        public PokemonClass pokemonClass;

        public AvailableMoves moveA;
        public AvailableMoves moveB;
        public AvailableMoves uniteMove;
        public bool moveAUpgraded;
        public bool moveBUpgraded;
        public bool uniteMoveUpgraded;
        public AvailableBattleItems battleItem;
        public AvailableHeldItems[] heldItems;

        public MatchOutcome outcome;
        public int placement;
        public bool isMvp;
        public int battleScore;

        public ExtendedPlayerMatchStats stats;

        public long GetStat(StatKey key) => stats.GetValue(key);

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            MatchContext.SerializeString(serializer, ref playerId);
            MatchContext.SerializeString(serializer, ref playerName);
            serializer.SerializeValue(ref isBot);
            serializer.SerializeValue(ref team);

            serializer.SerializeValue(ref pokemonId);
            MatchContext.SerializeString(serializer, ref pokemonName);
            serializer.SerializeValue(ref pokemonClass);

            serializer.SerializeValue(ref moveA);
            serializer.SerializeValue(ref moveB);
            serializer.SerializeValue(ref uniteMove);
            serializer.SerializeValue(ref moveAUpgraded);
            serializer.SerializeValue(ref moveBUpgraded);
            serializer.SerializeValue(ref uniteMoveUpgraded);
            serializer.SerializeValue(ref battleItem);

            int heldCount = serializer.IsWriter ? (heldItems?.Length ?? 0) : 0;
            serializer.SerializeValue(ref heldCount);
            if (serializer.IsReader)
            {
                heldItems = heldCount > 0 ? new AvailableHeldItems[heldCount] : Array.Empty<AvailableHeldItems>();
            }
            for (int i = 0; i < heldCount; i++)
            {
                var item = heldItems[i];
                serializer.SerializeValue(ref item);
                heldItems[i] = item;
            }

            serializer.SerializeValue(ref outcome);
            serializer.SerializeValue(ref placement);
            serializer.SerializeValue(ref isMvp);
            serializer.SerializeValue(ref battleScore);
            serializer.SerializeValue(ref stats);
        }
    }

    /// <summary>
    /// Authoritative finalized report broadcast once at match completion for all participants.
    /// </summary>
    [Serializable]
    public struct MatchStatisticsReport : INetworkSerializable
    {
        public MatchContext context;
        public PlayerMatchSummary[] players;

        public bool IsValid => !string.IsNullOrEmpty(context.matchId) && players != null;

        public bool TryGetPlayer(string playerId, out PlayerMatchSummary summary)
        {
            if (!string.IsNullOrEmpty(playerId) && players != null)
            {
                for (int i = 0; i < players.Length; i++)
                {
                    if (string.Equals(players[i].playerId, playerId, StringComparison.Ordinal))
                    {
                        summary = players[i];
                        return true;
                    }
                }
            }

            summary = default;
            return false;
        }

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref context);

            int count = serializer.IsWriter ? (players?.Length ?? 0) : 0;
            serializer.SerializeValue(ref count);
            if (serializer.IsReader)
            {
                players = count > 0 ? new PlayerMatchSummary[count] : Array.Empty<PlayerMatchSummary>();
            }
            for (int i = 0; i < count; i++)
            {
                var entry = players[i];
                serializer.SerializeValue(ref entry);
                players[i] = entry;
            }
        }
    }
}
