using System;

namespace Unite.Statistics
{
    /// <summary>
    /// Composable filter for querying career statistics, breakdowns, and match history.
    /// Null fields act as wildcards so consumers (missions, achievements, stat menus) can filter freely.
    /// </summary>
    public struct StatQueryFilter
    {
        public MatchLobbyKind? LobbyKind;
        public MatchModeKind? ModeKind;
        public bool? HasBots;
        public string MapName;
        public string PokemonName;
        public PokemonClass? PokemonClass;
        public MatchOutcome? Outcome;
        public long? SinceUtcSeconds;
        public long? UntilUtcSeconds;

        public static StatQueryFilter All => default;

        public static StatQueryFilter MatchmakingOnly => new StatQueryFilter
        {
            LobbyKind = MatchLobbyKind.Matchmaking
        };

        public static StatQueryFilter CustomOnly => new StatQueryFilter
        {
            LobbyKind = MatchLobbyKind.Custom
        };

        public static StatQueryFilter HumanMatchesOnly => new StatQueryFilter
        {
            HasBots = false
        };

        public static StatQueryFilter ForPokemon(string pokemonName, MatchLobbyKind? lobbyKind = null) => new StatQueryFilter
        {
            PokemonName = pokemonName,
            LobbyKind = lobbyKind
        };

        public static StatQueryFilter ForMode(MatchModeKind modeKind, MatchLobbyKind? lobbyKind = null) => new StatQueryFilter
        {
            ModeKind = modeKind,
            LobbyKind = lobbyKind
        };

        public static StatQueryFilter ForMap(string mapName, MatchLobbyKind? lobbyKind = null) => new StatQueryFilter
        {
            MapName = mapName,
            LobbyKind = lobbyKind
        };

        public bool MatchesDimensions(
            MatchLobbyKind lobbyKind,
            MatchModeKind modeKind,
            bool hasBots,
            string mapName,
            string pokemonName,
            PokemonClass pokemonClass)
        {
            if (LobbyKind.HasValue && LobbyKind.Value != lobbyKind) return false;
            if (ModeKind.HasValue && ModeKind.Value != modeKind) return false;
            if (HasBots.HasValue && HasBots.Value != hasBots) return false;
            if (PokemonClass.HasValue && PokemonClass.Value != pokemonClass) return false;
            if (!string.IsNullOrEmpty(MapName) && !string.Equals(MapName, mapName, StringComparison.OrdinalIgnoreCase)) return false;
            if (!string.IsNullOrEmpty(PokemonName) && !string.Equals(PokemonName, pokemonName, StringComparison.OrdinalIgnoreCase)) return false;
            return true;
        }
    }
}
