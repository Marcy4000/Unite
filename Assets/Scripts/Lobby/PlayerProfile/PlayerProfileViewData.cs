using Unite.Statistics;

namespace Unite.UI.PlayerProfile
{
    /// <summary>
    /// Immutable view-model payload used to populate <see cref="PlayerProfileMenuUI"/>
    /// for either the local player or a remote trainer (e.g., in the Open World Lobby).
    /// </summary>
    public sealed class PlayerProfileViewData
    {
        public string PlayerId { get; }
        public string PlayerName { get; }
        public string ClothingSerialized { get; }
        public bool HasRankData { get; }
        public PlayerRankData RankData { get; }
        public CareerStatisticsData CareerData { get; }
        public bool IsLocalPlayer { get; }
        public bool AllowEditCard { get; }

        public PlayerProfileViewData(
            string playerId,
            string playerName,
            string clothingSerialized,
            bool hasRankData,
            PlayerRankData rankData,
            CareerStatisticsData careerData,
            bool isLocalPlayer,
            bool allowEditCard)
        {
            PlayerId = playerId ?? string.Empty;
            PlayerName = string.IsNullOrWhiteSpace(playerName) ? "Trainer" : playerName;
            ClothingSerialized = clothingSerialized ?? string.Empty;
            HasRankData = hasRankData;
            RankData = rankData;
            CareerData = careerData ?? new CareerStatisticsData();
            CareerData.EnsureInitialized();
            IsLocalPlayer = isLocalPlayer;
            AllowEditCard = allowEditCard;
        }

        public static PlayerProfileViewData ForLocalPlayer(bool allowEditCard = true)
        {
            string displayName = "Trainer";
            string playerId = string.Empty;
            string clothing = string.Empty;

            var lobby = LobbyController.Instance;
            var player = lobby != null ? lobby.Player : null;

            if (player != null)
            {
                playerId = player.Id ?? string.Empty;
                if (player.Data != null)
                {
                    if (player.Data.TryGetValue("PlayerName", out var nameProp) && !string.IsNullOrWhiteSpace(nameProp.Value))
                    {
                        displayName = nameProp.Value;
                    }

                    if (player.Data.TryGetValue("ClothingInfo", out var clothProp) && !string.IsNullOrEmpty(clothProp.Value))
                    {
                        clothing = clothProp.Value;
                    }
                }
            }

            var ranked = RankedManager.Instance;
            bool hasRank = ranked != null && RankedSystemConfig.Instance != null;
            PlayerRankData rankData = hasRank ? ranked.GetPlayerRankData() : default;

            var career = PlayerStatisticsService.Instance.CareerData;
            return new PlayerProfileViewData(
                playerId,
                displayName,
                clothing,
                hasRank,
                rankData,
                career,
                isLocalPlayer: true,
                allowEditCard: allowEditCard);
        }
    }
}
