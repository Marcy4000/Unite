using System.Collections.Generic;
using UnityEngine;

public class BattleInfoMenuUI : MonoBehaviour
{
    [SerializeField] private GameObject playerPrefab;

    [SerializeField] private Transform blueTeamList, orangeTeamList;

    [SerializeField] private PlayerInfoType playerInfoType;

    [SerializeField] public bool relativeMode = false;

    private readonly List<PlayerInfoUI> spawnedRows = new List<PlayerInfoUI>();

    public void InitializeMenu()
    {
        if (LobbyController.Instance == null) return;
        var matchData = BattleInfoMatchData.FromLiveLobby(LobbyController.Instance.GameResults, relativeMode);
        InitializeMenu(matchData);
    }

    public void InitializeMenu(BattleInfoMatchData matchData)
    {
        ClearSpawnedRows();
        if (matchData == null || matchData.players == null || playerPrefab == null) return;

        relativeMode = matchData.relativeMode;
        Team perspectiveTeam = matchData.perspectiveTeam != Team.Neutral ? matchData.perspectiveTeam : Team.Blue;

        var leftSide = new List<BattleInfoPlayerData>();
        var rightSide = new List<BattleInfoPlayerData>();

        for (int i = 0; i < matchData.players.Length; i++)
        {
            var p = matchData.players[i];
            if (relativeMode)
            {
                if (p.team == perspectiveTeam) leftSide.Add(p);
                else rightSide.Add(p);
            }
            else
            {
                if (p.team == Team.Blue) leftSide.Add(p);
                else if (p.team == Team.Orange) rightSide.Add(p);
            }
        }

        if (relativeMode)
        {
            rightSide.Sort((a, b) =>
            {
                int aPlace = a.placement > 0 ? a.placement : int.MaxValue;
                int bPlace = b.placement > 0 ? b.placement : int.MaxValue;
                int cmp = aPlace.CompareTo(bPlace);
                if (cmp != 0) return cmp;
                return b.kills.CompareTo(a.kills);
            });
        }

        // In relative free-for-all modes (e.g., Unite Royale), compute percentages across all match participants
        // so each player's bar reflects their share of the match instead of always showing 100% of a 1-player team.
        if (relativeMode)
        {
            ComputeTotals(matchData.players, out float matchDmg, out float matchTaken, out float matchHeal);
            SpawnSide(leftSide, blueTeamList, perspectiveTeam, matchDmg, matchTaken, matchHeal);
            SpawnSide(rightSide, orangeTeamList, perspectiveTeam, matchDmg, matchTaken, matchHeal);
        }
        else
        {
            ComputeTotals(leftSide, out float blueDmg, out float blueTaken, out float blueHeal);
            ComputeTotals(rightSide, out float orangeDmg, out float orangeTaken, out float orangeHeal);
            SpawnSide(leftSide, blueTeamList, perspectiveTeam, blueDmg, blueTaken, blueHeal);
            SpawnSide(rightSide, orangeTeamList, perspectiveTeam, orangeDmg, orangeTaken, orangeHeal);
        }
    }

    private void SpawnSide(
        List<BattleInfoPlayerData> players,
        Transform parentList,
        Team perspectiveTeam,
        float totalDmg,
        float totalTaken,
        float totalHeal)
    {
        if (parentList == null) return;

        for (int i = 0; i < players.Count; i++)
        {
            GameObject rowObj = Instantiate(playerPrefab, parentList);
            if (rowObj.TryGetComponent(out PlayerInfoUI info))
            {
                info.SetPlayerInfo(players[i], playerInfoType, relativeMode, perspectiveTeam, totalDmg, totalTaken, totalHeal);
                spawnedRows.Add(info);
            }
        }
    }

    private static void ComputeTotals(IReadOnlyList<BattleInfoPlayerData> players, out float totalDmg, out float totalTaken, out float totalHeal)
    {
        totalDmg = 0f;
        totalTaken = 0f;
        totalHeal = 0f;
        if (players == null) return;

        for (int i = 0; i < players.Count; i++)
        {
            totalDmg += Mathf.Max(0, players[i].damageDealt);
            totalTaken += Mathf.Max(0, players[i].damageTaken);
            totalHeal += Mathf.Max(0, players[i].healingDone);
        }
    }

    public void ClearSpawnedRows()
    {
        for (int i = 0; i < spawnedRows.Count; i++)
        {
            if (spawnedRows[i] != null)
            {
                Destroy(spawnedRows[i].gameObject);
            }
        }
        spawnedRows.Clear();

        DestroyAllChildren(blueTeamList);
        DestroyAllChildren(orangeTeamList);
    }

    private static void DestroyAllChildren(Transform parent)
    {
        if (parent == null) return;
        for (int i = parent.childCount - 1; i >= 0; i--)
        {
            var child = parent.GetChild(i);
            if (Application.isPlaying)
                Destroy(child.gameObject);
            else
                DestroyImmediate(child.gameObject);
        }
    }
}
