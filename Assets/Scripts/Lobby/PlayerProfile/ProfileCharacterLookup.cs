using System;
using System.Collections.Generic;
using System.Globalization;
using Unite.Statistics;

namespace Unite.UI.PlayerProfile
{
    public enum BattleDataFilterKind
    {
        All = 0,
        Matchmaking = 1,
        Custom = 2,
        Standard = 3,
        Volleyball = 4,
        UniteRoyale = 5,
        PsyduckRacing = 6
    }

    public static class ProfileCharacterLookup
    {
        public static CharacterInfo ResolveCharacter(short pokemonId, string pokemonName)
        {
            var list = CharactersList.Instance;
            if (list == null || list.Characters == null) return null;

            if (pokemonId >= 0)
            {
                var byId = list.GetCharacterFromID(pokemonId);
                if (byId != null && (string.IsNullOrEmpty(pokemonName) ||
                    string.Equals(byId.pokemonName, pokemonName, StringComparison.OrdinalIgnoreCase)))
                {
                    return byId;
                }
            }

            return ResolveCharacterByName(pokemonName);
        }

        public static CharacterInfo ResolveCharacterByName(string pokemonName)
        {
            var list = CharactersList.Instance;
            if (list == null || list.Characters == null || string.IsNullOrEmpty(pokemonName)) return null;

            var chars = list.Characters;
            for (int i = 0; i < chars.Length; i++)
            {
                var info = chars[i];
                if (info != null && string.Equals(info.pokemonName, pokemonName, StringComparison.OrdinalIgnoreCase))
                {
                    return info;
                }
            }

            return null;
        }

        public static string GetFilterDisplayName(BattleDataFilterKind filter)
        {
            switch (filter)
            {
                case BattleDataFilterKind.Matchmaking: return "Matchmaking";
                case BattleDataFilterKind.Custom: return "Custom";
                case BattleDataFilterKind.Standard: return "Standard";
                case BattleDataFilterKind.Volleyball: return "Volleyball";
                case BattleDataFilterKind.UniteRoyale: return "Unite Royale";
                case BattleDataFilterKind.PsyduckRacing: return "Psyduck Racing";
                default: return "All";
            }
        }

        public static string FormatModeDisplay(in MatchContext context)
        {
            string lobby = context.lobbyKind == MatchLobbyKind.Matchmaking ? "Matchmaking" : "Custom";
            string mode = FormatModeKind(context.modeKind);
            return $"{lobby} · {mode}";
        }

        public static string FormatModeKind(MatchModeKind modeKind)
        {
            switch (modeKind)
            {
                case MatchModeKind.StandardTimed:
                case MatchModeKind.StandardTimeless:
                    return "Standard";
                case MatchModeKind.ElectrodeVolleyball:
                    return "Volleyball";
                case MatchModeKind.UniteRoyale:
                    return "Unite Royale";
                case MatchModeKind.PsyduckRacing:
                    return "Psyduck Racing";
                default:
                    return modeKind.ToString();
            }
        }

        public static string FormatTimestamp(long timestampUtcSeconds)
        {
            if (timestampUtcSeconds <= 0) return "--/-- --:--";
            try
            {
                var local = DateTimeOffset.FromUnixTimeSeconds(timestampUtcSeconds).ToLocalTime();
                return local.ToString("dd/MM HH:mm", CultureInfo.InvariantCulture);
            }
            catch
            {
                return "--/-- --:--";
            }
        }

        public static string FormatCount(long value)
        {
            return value.ToString("N0", CultureInfo.InvariantCulture);
        }

        public static string FormatAverageScore(StatBucket bucket)
        {
            if (bucket == null || bucket.matchesPlayed <= 0) return "0.0";
            return bucket.GetAveragePerMatch(StatKey.PointsScored).ToString("0.0", CultureInfo.InvariantCulture);
        }

        public static string FormatWinRateDetailed(StatBucket bucket)
        {
            if (bucket == null || bucket.matchesPlayed <= 0) return "0.0%";
            return (bucket.WinRate * 100f).ToString("0.0", CultureInfo.InvariantCulture) + "%";
        }

        public static string FormatWinRateWhole(StatBucket bucket)
        {
            if (bucket == null || bucket.matchesPlayed <= 0) return "0%";
            return UnityEngine.Mathf.RoundToInt(bucket.WinRate * 100f).ToString(CultureInfo.InvariantCulture) + "%";
        }

        public static StatBucket QueryFilteredStats(CareerStatisticsData data, BattleDataFilterKind filter)
        {
            if (data == null) return new StatBucket();

            switch (filter)
            {
                case BattleDataFilterKind.Matchmaking:
                    return data.Query(StatQueryFilter.MatchmakingOnly);
                case BattleDataFilterKind.Custom:
                    return data.Query(StatQueryFilter.CustomOnly);
                case BattleDataFilterKind.Standard:
                {
                    var combined = data.Query(StatQueryFilter.ForMode(MatchModeKind.StandardTimed));
                    combined.MergeFrom(data.Query(StatQueryFilter.ForMode(MatchModeKind.StandardTimeless)));
                    return combined;
                }
                case BattleDataFilterKind.Volleyball:
                    return data.Query(StatQueryFilter.ForMode(MatchModeKind.ElectrodeVolleyball));
                case BattleDataFilterKind.UniteRoyale:
                    return data.Query(StatQueryFilter.ForMode(MatchModeKind.UniteRoyale));
                case BattleDataFilterKind.PsyduckRacing:
                    return data.Query(StatQueryFilter.ForMode(MatchModeKind.PsyduckRacing));
                default:
                    return data.Query(StatQueryFilter.All);
            }
        }

        public static List<KeyedBucketSummary> GetFilteredPokemonBreakdown(CareerStatisticsData data, BattleDataFilterKind filter)
        {
            if (data == null) return new List<KeyedBucketSummary>();

            List<KeyedBucketSummary> list;
            switch (filter)
            {
                case BattleDataFilterKind.Matchmaking:
                    list = data.GetBreakdownByPokemon(StatQueryFilter.MatchmakingOnly);
                    break;
                case BattleDataFilterKind.Custom:
                    list = data.GetBreakdownByPokemon(StatQueryFilter.CustomOnly);
                    break;
                case BattleDataFilterKind.Standard:
                {
                    var timed = data.GetBreakdownByPokemon(StatQueryFilter.ForMode(MatchModeKind.StandardTimed));
                    var timeless = data.GetBreakdownByPokemon(StatQueryFilter.ForMode(MatchModeKind.StandardTimeless));
                    list = MergeBreakdowns(timed, timeless);
                    break;
                }
                case BattleDataFilterKind.Volleyball:
                    list = data.GetBreakdownByPokemon(StatQueryFilter.ForMode(MatchModeKind.ElectrodeVolleyball));
                    break;
                case BattleDataFilterKind.UniteRoyale:
                    list = data.GetBreakdownByPokemon(StatQueryFilter.ForMode(MatchModeKind.UniteRoyale));
                    break;
                case BattleDataFilterKind.PsyduckRacing:
                    list = data.GetBreakdownByPokemon(StatQueryFilter.ForMode(MatchModeKind.PsyduckRacing));
                    break;
                default:
                    list = data.GetBreakdownByPokemon(StatQueryFilter.All);
                    break;
            }

            return SortAndPrunePokemonBreakdown(list);
        }

        public static List<MatchHistoryEntry> GetFilteredRecentMatches(CareerStatisticsData data, BattleDataFilterKind filter, int maxCount = CareerStatisticsData.DefaultMaxRecentMatches)
        {
            if (data == null) return new List<MatchHistoryEntry>();

            switch (filter)
            {
                case BattleDataFilterKind.Matchmaking:
                    return data.QueryRecentMatches(StatQueryFilter.MatchmakingOnly, maxCount);
                case BattleDataFilterKind.Custom:
                    return data.QueryRecentMatches(StatQueryFilter.CustomOnly, maxCount);
                case BattleDataFilterKind.Standard:
                {
                    var all = data.QueryRecentMatches(StatQueryFilter.All, int.MaxValue);
                    var results = new List<MatchHistoryEntry>();
                    for (int i = 0; i < all.Count && results.Count < maxCount; i++)
                    {
                        var mode = all[i].context.modeKind;
                        if (mode == MatchModeKind.StandardTimed || mode == MatchModeKind.StandardTimeless)
                        {
                            results.Add(all[i]);
                        }
                    }
                    return results;
                }
                case BattleDataFilterKind.Volleyball:
                    return data.QueryRecentMatches(StatQueryFilter.ForMode(MatchModeKind.ElectrodeVolleyball), maxCount);
                case BattleDataFilterKind.UniteRoyale:
                    return data.QueryRecentMatches(StatQueryFilter.ForMode(MatchModeKind.UniteRoyale), maxCount);
                case BattleDataFilterKind.PsyduckRacing:
                    return data.QueryRecentMatches(StatQueryFilter.ForMode(MatchModeKind.PsyduckRacing), maxCount);
                default:
                    return data.QueryRecentMatches(StatQueryFilter.All, maxCount);
            }
        }

        private static List<KeyedBucketSummary> MergeBreakdowns(List<KeyedBucketSummary> first, List<KeyedBucketSummary> second)
        {
            var merged = new Dictionary<string, StatBucket>(StringComparer.OrdinalIgnoreCase);

            void AddAll(List<KeyedBucketSummary> source)
            {
                if (source == null) return;
                for (int i = 0; i < source.Count; i++)
                {
                    string key = source[i].Key ?? string.Empty;
                    if (!merged.TryGetValue(key, out var bucket))
                    {
                        bucket = new StatBucket();
                        merged[key] = bucket;
                    }
                    bucket.MergeFrom(source[i].Stats);
                }
            }

            AddAll(first);
            AddAll(second);

            var list = new List<KeyedBucketSummary>(merged.Count);
            foreach (var pair in merged)
            {
                list.Add(new KeyedBucketSummary(pair.Key, pair.Value));
            }
            return list;
        }

        private static List<KeyedBucketSummary> SortAndPrunePokemonBreakdown(List<KeyedBucketSummary> source)
        {
            var result = new List<KeyedBucketSummary>();
            if (source == null) return result;

            for (int i = 0; i < source.Count; i++)
            {
                var item = source[i];
                if (string.IsNullOrEmpty(item.Key) || item.Stats == null || item.Stats.matchesPlayed <= 0)
                    continue;
                result.Add(item);
            }

            result.Sort((a, b) =>
            {
                int cmp = b.Stats.matchesPlayed.CompareTo(a.Stats.matchesPlayed);
                if (cmp != 0) return cmp;
                cmp = b.Stats.WinRate.CompareTo(a.Stats.WinRate);
                if (cmp != 0) return cmp;
                return string.Compare(a.Key, b.Key, StringComparison.OrdinalIgnoreCase);
            });

            return result;
        }
    }
}
