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

        public Button EditCardButton => editCardButton;
        public bool CanEditCard => editCardButton != null && editCardButton.gameObject.activeInHierarchy && editCardButton.IsInteractable();

        public void TriggerEditCard()
        {
            if (CanEditCard)
            {
                HandleEditCardClicked();
            }
        }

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
            Refresh(PlayerProfileViewData.ForLocalPlayer(onEditCardRequested != null));
        }

        public void Refresh(PlayerProfileViewData data)
        {
            data ??= PlayerProfileViewData.ForLocalPlayer(onEditCardRequested != null);

            if (editCardButton != null)
            {
                editCardButton.gameObject.SetActive(data.AllowEditCard && onEditCardRequested != null);
            }

            RefreshTrainerIdentity(data);
            RefreshRankDisplay(data);
            RefreshCareerStats(data.CareerData);
        }

        private void RefreshTrainerIdentity(PlayerProfileViewData data)
        {
            string displayName = data.PlayerName;
            string subtitle = string.Empty;

            if (trainerCard != null && !string.IsNullOrEmpty(data.ClothingSerialized))
            {
                try
                {
                    trainerCard.Initialize(PlayerClothesInfo.Deserialize(data.ClothingSerialized));
                }
                catch (Exception ex)
                {
                    Debug.LogWarning($"[PlayerProfile] Failed to apply trainer clothing: {ex.Message}", this);
                }
            }

            if (!string.IsNullOrEmpty(data.PlayerId))
            {
                subtitle = data.PlayerId.Length > 8
                    ? data.PlayerId.Substring(0, 8).ToUpperInvariant()
                    : data.PlayerId.ToUpperInvariant();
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

        private void RefreshRankDisplay(PlayerProfileViewData data)
        {
            var config = RankedSystemConfig.Instance;

            if (!data.HasRankData || config == null || config.GetTotalRanks() <= 0)
            {
                if (rankTitleText != null) rankTitleText.text = "Unranked";
                if (rankDetailText != null) rankDetailText.text = "0W - 0L";
                if (rankIconImage != null) rankIconImage.enabled = false;
                if (cardRankBadgeIcon != null) cardRankBadgeIcon.enabled = false;
                return;
            }

            var rankData = data.RankData;
            int clampedIndex = Mathf.Clamp(rankData.currentRankIndex, 0, config.GetTotalRanks() - 1);
            var rankInfo = config.GetRankConfig(clampedIndex);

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

        private void RefreshCareerStats(CareerStatisticsData career)
        {
            var overall = career != null ? career.Query(StatQueryFilter.All) : new StatBucket();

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
