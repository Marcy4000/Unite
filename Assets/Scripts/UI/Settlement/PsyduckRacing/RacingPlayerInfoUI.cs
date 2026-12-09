using System.Globalization;
using TMPro;
using Unite.UI.PlayerProfile;
using UnityEngine;
using UnityEngine.UI;

public enum RacingPlayerInfoType
{
    Results = 0,
    Stats = 1
}

public class RacingPlayerInfoUI : MonoBehaviour
{
    private static readonly Color FirstPlaceColor = new Color(1f, 0.82f, 0.20f, 1f);
    private static readonly Color SecondPlaceColor = new Color(0.82f, 0.88f, 0.96f, 1f);
    private static readonly Color ThirdPlaceColor = new Color(0.90f, 0.56f, 0.28f, 1f);
    private static readonly Color OtherPlaceColor = new Color(0.27f, 0.20f, 0.48f, 1f);
    private static readonly Color DarkRankTextColor = new Color(0.14f, 0.09f, 0.24f, 1f);

    private static readonly Color WinnerGapColor = new Color(1f, 0.86f, 0.25f, 1f);
    private static readonly Color NormalGapColor = new Color(0.90f, 0.92f, 1f, 0.92f);

    [Header("Common")]
    [SerializeField] private Image rowBackground;
    [SerializeField] private Sprite podiumBG;
    [SerializeField] private Sprite otherBG;
    [SerializeField] private GameObject localHighlightFrame;
    [SerializeField] private Image placementBadgeBg;
    [SerializeField] private TMP_Text placementText;
    [SerializeField] private GameObject firstPlaceCrown;
    [SerializeField] private Image pokemonAvatarImage;
    [SerializeField] private Sprite fallbackPokemonAvatar;
    [SerializeField] private TMP_Text playerNameText;

    [Header("Results Mode")]
    [SerializeField] private TMP_Text lapsText;
    [SerializeField] private TMP_Text finishTimeText;
    [SerializeField] private TMP_Text gapTimeText;

    [Header("Stats Mode")]
    [SerializeField] private StatHolderUI itemBoxesHolder;
    [SerializeField] private StatHolderUI energyPickupsHolder;
    [SerializeField] private StatHolderUI dashPadsHolder;
    [SerializeField] private TMP_Text distanceText;

    public void SetRacerResults(in BattleInfoPlayerData data, int displayPlacement, int leaderFinishTimeMs)
    {
        ApplyCommon(data, displayPlacement);

        if (lapsText != null)
        {
            int laps = data.raceLapsCompleted > 0
                ? data.raceLapsCompleted
                : (data.raceFinishTimeMs > 0 ? RaceManager.TOTAL_LAPS : 0);
            lapsText.text = $"{Mathf.Min(laps, RaceManager.TOTAL_LAPS)} / {RaceManager.TOTAL_LAPS}";
        }

        if (finishTimeText != null)
        {
            finishTimeText.text = BattleInfoMatchData.FormatRaceTime(data.raceFinishTimeMs);
        }

        if (gapTimeText != null)
        {
            bool isLeader = displayPlacement == 1 && data.raceFinishTimeMs > 0;
            gapTimeText.text = isLeader
                ? "WINNER"
                : BattleInfoMatchData.FormatTimeDelta(data.raceFinishTimeMs, leaderFinishTimeMs);
            gapTimeText.color = isLeader ? WinnerGapColor : NormalGapColor;
        }
    }

    public void SetRacerStats(
        in BattleInfoPlayerData data,
        int displayPlacement,
        float totalItemBoxes,
        float totalEnergyPickups,
        float totalDashPads)
    {
        ApplyCommon(data, displayPlacement);

        if (itemBoxesHolder != null)
        {
            float pct = totalItemBoxes > 0f ? data.raceItemBoxesCollected / totalItemBoxes : 0f;
            itemBoxesHolder.SetStatInfo(data.raceItemBoxesCollected, pct);
        }

        if (energyPickupsHolder != null)
        {
            float pct = totalEnergyPickups > 0f ? data.raceEnergyPickups / totalEnergyPickups : 0f;
            energyPickupsHolder.SetStatInfo(data.raceEnergyPickups, pct);
        }

        if (dashPadsHolder != null)
        {
            float pct = totalDashPads > 0f ? data.raceDashPadsUsed / totalDashPads : 0f;
            dashPadsHolder.SetStatInfo(data.raceDashPadsUsed, pct);
        }

        if (distanceText != null)
        {
            distanceText.text = data.distanceTraveledMeters > 0
                ? string.Format(CultureInfo.InvariantCulture, "{0:N0}m", data.distanceTraveledMeters)
                : "0m";
        }
    }

    private void ApplyCommon(in BattleInfoPlayerData data, int displayPlacement)
    {
        bool isPodium = displayPlacement > 0 && displayPlacement <= 3;

        if (rowBackground != null && podiumBG != null && otherBG != null)
        {
            rowBackground.sprite = isPodium ? podiumBG : otherBG;
        }

        if (localHighlightFrame != null)
        {
            localHighlightFrame.SetActive(data.isLocalPlayer);
        }

        if (placementText != null)
        {
            placementText.text = BattleInfoMatchData.FormatOrdinal(displayPlacement);
            placementText.color = isPodium ? DarkRankTextColor : Color.white;
        }

        if (placementBadgeBg != null)
        {
            switch (displayPlacement)
            {
                case 1: placementBadgeBg.color = FirstPlaceColor; break;
                case 2: placementBadgeBg.color = SecondPlaceColor; break;
                case 3: placementBadgeBg.color = ThirdPlaceColor; break;
                default: placementBadgeBg.color = OtherPlaceColor; break;
            }
        }

        if (firstPlaceCrown != null)
        {
            firstPlaceCrown.SetActive(displayPlacement == 1);
        }

        if (playerNameText != null)
        {
            playerNameText.text = string.IsNullOrEmpty(data.playerName) ? "Racer" : data.playerName;
            playerNameText.color = data.isLocalPlayer ? Color.yellow : Color.white;
        }

        if (pokemonAvatarImage != null)
        {
            string fallbackName = string.IsNullOrEmpty(data.pokemonName) ? "Psyduck" : data.pokemonName;
            CharacterInfo charInfo = ProfileCharacterLookup.ResolveCharacter(data.pokemonId, fallbackName);
            bool isPsyduck = string.Equals(fallbackName, "Psyduck", System.StringComparison.OrdinalIgnoreCase)
                || (charInfo != null && string.Equals(charInfo.pokemonName, "Psyduck", System.StringComparison.OrdinalIgnoreCase));

            Sprite avatar;
            bool useCircleFit = false;
            if (isPsyduck && fallbackPokemonAvatar != null)
            {
                avatar = fallbackPokemonAvatar;
                useCircleFit = true;
            }
            else
            {
                avatar = charInfo != null ? (charInfo.icon != null ? charInfo.icon : charInfo.portrait) : null;
                if (avatar == null && fallbackPokemonAvatar != null)
                {
                    avatar = fallbackPokemonAvatar;
                    useCircleFit = true;
                }
            }

            pokemonAvatarImage.sprite = avatar;
            pokemonAvatarImage.enabled = avatar != null;
            pokemonAvatarImage.rectTransform.sizeDelta = useCircleFit ? new Vector2(82f, 82f) : new Vector2(154f, 154f);
        }
    }
}
