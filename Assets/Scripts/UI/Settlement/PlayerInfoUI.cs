using System;
using System.Linq;
using TMPro;
using Unite.UI.PlayerProfile;
using UnityEngine;
using UnityEngine.UI;
using Player = Unite.Multiplayer.GameSessionPlayer;

public enum PlayerInfoType { Normal, Stats, Moves }

public class PlayerInfoUI : MonoBehaviour
{
    [SerializeField] private TMP_Text playerNameText;
    [SerializeField] private TMP_Text playerScoreText;
    [SerializeField] private TMP_Text playerKillsText;
    [SerializeField] private TMP_Text playerAssistsText;
    [SerializeField] private TMP_Text playerBattleScoreText;

    [Space]

    [SerializeField] private StatHolderUI playerDamageHolder;
    [SerializeField] private StatHolderUI playerDamageTakenHolder;
    [SerializeField] private StatHolderUI playerHealingHolder;

    [SerializeField] private Image playerAvatarImage;
    [SerializeField] private Image playerBGImage;

    [SerializeField] private Image moveAIcon, moveBIcon, uniteMoveIcon;

    [SerializeField] private Sprite blueBG, orangeBG;

    public bool relativeMode = false;

    private PlayerInfoType playerInfoType;

    public void SetPlayerInfo(
        in BattleInfoPlayerData data,
        PlayerInfoType type,
        bool relativeMode,
        Team perspectiveTeam,
        float totalDamage,
        float totalDamageTaken,
        float totalHealing)
    {
        this.relativeMode = relativeMode;
        playerInfoType = type;

        ApplyCommonVisuals(data, relativeMode, perspectiveTeam);

        switch (playerInfoType)
        {
            case PlayerInfoType.Normal:
                if (playerScoreText != null) playerScoreText.text = data.score.ToString();
                if (playerKillsText != null) playerKillsText.text = data.kills.ToString();
                if (playerAssistsText != null) playerAssistsText.text = data.assists.ToString();
                if (playerBattleScoreText != null) playerBattleScoreText.text = data.battleScore.ToString();
                break;

            case PlayerInfoType.Stats:
                float dmgPct = totalDamage > 0f ? data.damageDealt / totalDamage : 0f;
                float takenPct = totalDamageTaken > 0f ? data.damageTaken / totalDamageTaken : 0f;
                float healPct = totalHealing > 0f ? data.healingDone / totalHealing : 0f;

                if (playerDamageHolder != null) playerDamageHolder.SetStatInfo(data.damageDealt, dmgPct);
                if (playerDamageTakenHolder != null) playerDamageTakenHolder.SetStatInfo(data.damageTaken, takenPct);
                if (playerHealingHolder != null) playerHealingHolder.SetStatInfo(data.healingDone, healPct);
                break;

            case PlayerInfoType.Moves:
                ApplyMoveIcon(moveAIcon, data.moveA);
                ApplyMoveIcon(moveBIcon, data.moveB);
                ApplyMoveIcon(uniteMoveIcon, data.uniteMove);
                break;
        }
    }

    private void ApplyCommonVisuals(in BattleInfoPlayerData data, bool useRelative, Team perspectiveTeam)
    {
        if (playerNameText != null)
        {
            playerNameText.text = string.IsNullOrEmpty(data.playerName) ? "Player" : data.playerName;
            playerNameText.color = data.isLocalPlayer ? Color.yellow : Color.white;
        }

        if (playerAvatarImage != null)
        {
            CharacterInfo charInfo = ProfileCharacterLookup.ResolveCharacter(data.pokemonId, data.pokemonName);
            Sprite avatarSprite = charInfo != null ? (charInfo.icon != null ? charInfo.icon : charInfo.portrait) : null;
            playerAvatarImage.sprite = avatarSprite;
            playerAvatarImage.enabled = avatarSprite != null;
        }

        if (playerBGImage != null)
        {
            bool useBlueSide = useRelative
                ? data.team == perspectiveTeam
                : data.team == Team.Blue;
            playerBGImage.sprite = useBlueSide ? blueBG : orangeBG;
        }
    }

    private static void ApplyMoveIcon(Image iconImage, AvailableMoves move)
    {
        if (iconImage == null) return;

        Sprite icon = null;
        if (CharactersList.Instance != null && CharactersList.Instance.HasMoveAsset(move))
        {
            var moveAsset = CharactersList.Instance.GetMoveAsset(move);
            if (moveAsset != null) icon = moveAsset.icon;
        }
        else if (CharactersList.Instance != null && move == AvailableMoves.LockedMove)
        {
            var lockedAsset = CharactersList.Instance.GetMoveAsset(AvailableMoves.LockedMove);
            if (lockedAsset != null) icon = lockedAsset.icon;
        }

        iconImage.sprite = icon;
        iconImage.enabled = icon != null;
    }

    // Legacy live-lobby entry points preserved for GameInfoUI and existing callers
    public void SetPlayerInfo(Player player, PlayerInfoType type, bool relativeMode)
    {
        this.relativeMode = relativeMode;
        playerInfoType = type;

        switch (playerInfoType)
        {
            case PlayerInfoType.Normal:
                SetPlayerInfoNormal(player);
                break;
            case PlayerInfoType.Stats:
                SetPlayerInfoStats(player);
                break;
            case PlayerInfoType.Moves:
                SetPlayerInfoMoves(player);
                break;
        }
    }

    public void SetPlayerInfoStats(Player player)
    {
        PlayerStats playerStats = LobbyController.Instance.GameResults.PlayerStats.FirstOrDefault(stats => stats.playerId == player.Id);

        playerNameText.text = player.Data["PlayerName"].Value;

        float dmgPercentage, dmgTakenPercentage, healingPercentage;

        CalculateDamagePercentage(playerStats, TeamMember.GetTeamFromString(player.Data["PlayerTeam"].Value), out dmgPercentage, out dmgTakenPercentage, out healingPercentage);

        playerDamageHolder.SetStatInfo(playerStats.damageDealt, dmgPercentage);
        playerDamageTakenHolder.SetStatInfo(playerStats.damageTaken, dmgTakenPercentage);
        playerHealingHolder.SetStatInfo(playerStats.healingDone, healingPercentage);

        playerAvatarImage.sprite = CharactersList.Instance.GetCharacterFromID(NumberEncoder.FromBase64<short>(player.Data["SelectedCharacter"].Value)).icon;

        Team playerTeam = TeamMember.GetTeamFromString(player.Data["PlayerTeam"].Value);
        Team localTeam = LobbyController.Instance.ResultsPerspectiveTeam;
        if (relativeMode)
        {
            playerBGImage.sprite = playerTeam == localTeam ? blueBG : orangeBG;
        }
        else
        {
            playerBGImage.sprite = playerTeam == Team.Blue ? blueBG : orangeBG;
        }

        playerNameText.color = player.Id == LobbyController.Instance.Player.Id ? Color.yellow : Color.white;
    }

    private void CalculateDamagePercentage(PlayerStats playerStats, Team team, out float dmgPercentage, out float dmgTakenPercentage, out float healingPercentage)
    {
        Player[] teamPlayers = LobbyController.Instance.GetTeamPlayers(team);
        PlayerStats[] teamStats = LobbyController.Instance.GameResults.PlayerStats.Where(stats => teamPlayers.Any(player => player.Id == stats.playerId)).ToArray();

        float totalDamage = teamStats.Sum(stats => stats.damageDealt);
        float totalDamageTaken = teamStats.Sum(stats => stats.damageTaken);
        float totalHealing = teamStats.Sum(stats => stats.healingDone);

        dmgPercentage = totalDamage > 0 ? playerStats.damageDealt / totalDamage : 0f;
        dmgTakenPercentage = totalDamageTaken > 0 ? playerStats.damageTaken / totalDamageTaken : 0f;
        healingPercentage = totalHealing > 0 ? playerStats.healingDone / totalHealing : 0f;
    }

    public void SetPlayerInfoNormal(Player player)
    {
        PlayerStats playerStats = LobbyController.Instance.GameResults.PlayerStats.FirstOrDefault(stats => stats.playerId == player.Id);

        playerNameText.text = player.Data["PlayerName"].Value;
        playerScoreText.text = playerStats.score.ToString();
        playerKillsText.text = playerStats.kills.ToString();
        playerAssistsText.text = playerStats.assists.ToString();
        playerBattleScoreText.text = playerStats.CalculateBattleScore().ToString();
        playerAvatarImage.sprite = CharactersList.Instance.GetCharacterFromID(NumberEncoder.FromBase64<short>(player.Data["SelectedCharacter"].Value)).icon;

        Team playerTeam = TeamMember.GetTeamFromString(player.Data["PlayerTeam"].Value);
        Team localTeam = LobbyController.Instance.ResultsPerspectiveTeam;
        if (relativeMode)
        {
            playerBGImage.sprite = playerTeam == localTeam ? blueBG : orangeBG;
        }
        else
        {
            playerBGImage.sprite = playerTeam == Team.Blue ? blueBG : orangeBG;
        }

        playerNameText.color = player.Id == LobbyController.Instance.Player.Id ? Color.yellow : Color.white;
    }

    public void SetPlayerInfoMoves(Player player)
    {
        PlayerStats playerStats = LobbyController.Instance.GameResults.PlayerStats.FirstOrDefault(stats => stats.playerId == player.Id);

        playerNameText.text = player.Data["PlayerName"].Value;

        ApplyMoveIcon(moveAIcon, playerStats.moveA);
        ApplyMoveIcon(moveBIcon, playerStats.moveB);
        ApplyMoveIcon(uniteMoveIcon, playerStats.uniteMove);
        playerAvatarImage.sprite = CharactersList.Instance.GetCharacterFromID(NumberEncoder.FromBase64<short>(player.Data["SelectedCharacter"].Value)).icon;

        Team playerTeam = TeamMember.GetTeamFromString(player.Data["PlayerTeam"].Value);
        Team localTeam = LobbyController.Instance.ResultsPerspectiveTeam;
        if (relativeMode)
        {
            playerBGImage.sprite = playerTeam == localTeam ? blueBG : orangeBG;
        }
        else
        {
            playerBGImage.sprite = playerTeam == Team.Blue ? blueBG : orangeBG;
        }

        playerNameText.color = player.Id == LobbyController.Instance.Player.Id ? Color.yellow : Color.white;
    }
}
