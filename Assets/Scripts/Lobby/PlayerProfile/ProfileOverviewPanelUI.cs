using System;
using JSAM;
using TMPro;
using Unite.Statistics;
using UnityEngine;
using UnityEngine.UI;

namespace Unite.UI.PlayerProfile
{
    public class ProfileOverviewPanelUI : MonoBehaviour
    {
        [Header("Trainer Card")]
        [SerializeField] private TrainerCardUI trainerCard;
        [SerializeField] private TMP_Text playerNameText;
        [SerializeField] private TMP_Text playerSubtitleText;
        [SerializeField] private Image cardRankBadgeIcon;

        [Header("Current Rank Banner")]
        [SerializeField] private Image rankIconImage;
        [SerializeField] private TMP_Text rankTitleText;
        [SerializeField] private TMP_Text rankDetailText;

        [Header("Career Stat Cards")]
        [SerializeField] private TMP_Text totalBattlesValueText;
        [SerializeField] private TMP_Text winRateValueText;
        [SerializeField] private TMP_Text avgScoreValueText;
        [SerializeField] private TMP_Text mvpCountValueText;
        [SerializeField] private TMP_Text bestWinStreakValueText;
        [SerializeField] private TMP_Text totalKOsValueText;

        [Header("Actions")]
        [SerializeField] private Button editCardButton;

        private Action onEditCardRequested;

        public void BindEditAction(Action onEditCard)
        {
            onEditCardRequested = onEditCard;
            if (editCardButton != null)
            {
                editCardButton.onClick.RemoveListener(HandleEditCardClicked);
                editCardButton.onClick.AddListener(HandleEditCardClicked);
            }
        }

        private void HandleEditCardClicked()
        {
            if (AudioManager.Instance != null)
            {
                AudioManager.PlaySound(DefaultAudioSounds.Play_Home_UI_Commom_02);
            }
            onEditCardRequested?.Invoke();
        }

        public void Refresh()
        {
            RefreshTrainerIdentity();
            RefreshRankDisplay();
            RefreshCareerStats();
        }

        private void RefreshTrainerIdentity()
        {
            string displayName = "Trainer";
            string subtitle = string.Empty;

            var lobby = LobbyController.Instance;
            var player = lobby != null ? lobby.Player : null;

            if (player != null && player.Data != null)
            {
                if (player.Data.TryGetValue("PlayerName", out var nameProp) && !string.IsNullOrWhiteSpace(nameProp.Value))
                {
                    displayName = nameProp.Value;
                }

                if (trainerCard != null &&
                    player.Data.TryGetValue("ClothingInfo", out var clothProp) &&
                    !string.IsNullOrEmpty(clothProp.Value))
                {
                    trainerCard.Initialize(PlayerClothesInfo.Deserialize(clothProp.Value));
                }

                if (!string.IsNullOrEmpty(player.Id))
                {
                    subtitle = player.Id.Length > 8 ? player.Id.Substring(0, 8).ToUpperInvariant() : player.Id.ToUpperInvariant();
                }
            }

            if (playerNameText != null)
            {
                playerNameText.text = displayName;
            }

            if (playerSubtitleText != null)
            {
                playerSubtitleText.text = subtitle;
                playerSubtitleText.gameObject.SetActive(!string.IsNullOrEmpty(subtitle));
            }
        }

        private void RefreshRankDisplay()
        {
            var ranked = RankedManager.Instance;
            var config = RankedSystemConfig.Instance;

            if (ranked == null || config == null)
            {
                if (rankTitleText != null) rankTitleText.text = "Unranked";
                if (rankDetailText != null) rankDetailText.text = "0W - 0L";
                if (rankIconImage != null) rankIconImage.enabled = false;
                if (cardRankBadgeIcon != null) cardRankBadgeIcon.enabled = false;
                return;
            }

            var rankData = ranked.GetPlayerRankData();
            var rankInfo = config.GetRankConfig(rankData.currentRankIndex);

            if (rankTitleText != null)
            {
                rankTitleText.text = rankInfo.isSpecialRank
                    ? rankInfo.rankName
                    : $"{rankInfo.rankName} Class {rankData.currentClass}";
            }

            if (rankDetailText != null)
            {
                string diamondInfo = rankInfo.isSpecialRank
                    ? $"{rankData.currentDiamonds} Diamonds"
                    : $"{rankData.currentDiamonds}/{rankInfo.diamondsToPromote} Diamonds";
                rankDetailText.text = $"{diamondInfo}  ·  {rankData.totalWins}W - {rankData.totalLosses}L";
            }

            bool hasIcon = rankInfo.rankIcon != null;
            if (rankIconImage != null)
            {
                rankIconImage.sprite = rankInfo.rankIcon;
                rankIconImage.enabled = hasIcon;
            }

            if (cardRankBadgeIcon != null)
            {
                cardRankBadgeIcon.sprite = rankInfo.rankIcon;
                cardRankBadgeIcon.enabled = hasIcon;
            }
        }

        private void RefreshCareerStats()
        {
            var statsService = PlayerStatisticsService.Instance;
            var career = statsService.CareerData;
            var overall = statsService.Query(StatQueryFilter.All);

            if (totalBattlesValueText != null)
                totalBattlesValueText.text = ProfileCharacterLookup.FormatCount(overall.matchesPlayed);

            if (winRateValueText != null)
                winRateValueText.text = ProfileCharacterLookup.FormatWinRateDetailed(overall);

            if (avgScoreValueText != null)
                avgScoreValueText.text = ProfileCharacterLookup.FormatAverageScore(overall);

            if (mvpCountValueText != null)
                mvpCountValueText.text = ProfileCharacterLookup.FormatCount(overall.mvpCount);

            if (bestWinStreakValueText != null)
                bestWinStreakValueText.text = ProfileCharacterLookup.FormatCount(career != null ? career.bestWinStreak : 0);

            if (totalKOsValueText != null)
                totalKOsValueText.text = ProfileCharacterLookup.FormatCount(overall.kills);
        }
    }
}
