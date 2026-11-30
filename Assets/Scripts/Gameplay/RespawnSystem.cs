using System.Collections.Generic;
using UnityEngine;

public static class RespawnSystem
{
    public static float CalculateRespawnTime(int level, int killsSinceLastDeath, int pointsSinceLastDeath, float timeRemaining)
    {
        var currentMap = CharactersList.Instance?.GetCurrentLobbyMap();
        if (currentMap == null)
            return 0f;

        return CalculateRespawnTimeForMap(currentMap, level, killsSinceLastDeath, pointsSinceLastDeath, timeRemaining, IsFinalStretchActive());
    }

    public static float CalculateRespawnTimeForMap(MapInfo map, int level, int killsSinceLastDeath, int pointsSinceLastDeath, float timeRemaining, bool isFinalStretch)
    {
        if (map == null)
            return 0f;

        int L = GetLevelDuration(level, map);
        float K = Mathf.Clamp(
            killsSinceLastDeath / map.killsDivisor,
            map.killsClampMin,
            map.killsClampMax
        );
        float P = Mathf.Clamp(
            pointsSinceLastDeath / map.pointsDivisor,
            map.pointsClampMin,
            map.pointsClampMax
        );
        int T = GetTimeBasedDuration(timeRemaining, map);
        int F = isFinalStretch ? map.finalStretchRespawnTimeOffset : 0;

        int result = Mathf.RoundToInt(L + K + P + T + F);

        return Mathf.Clamp(result, map.timeClampMin, map.timeClampMax);
    }

    private static bool IsFinalStretchActive()
    {
        if (VolleyballManager.Instance != null && VolleyballManager.Instance.IsFinalStretch)
            return true;

        return GameManager.Instance != null && GameManager.Instance.FinalStretch;
    }

    private static int GetLevelDuration(int level, MapInfo map)
    {
        // level parte da 0, respawnLevelDurations ha 15 elementi (0-14)
        if (map.respawnLevelDurations != null && level >= 0 && level < map.respawnLevelDurations.Length)
        {
            return map.respawnLevelDurations[level];
        }
        return 4;
    }

    private static int GetTimeBasedDuration(float timeRemaining, MapInfo map)
    {
        if (map.respawnTimeThresholds != null && map.respawnTimeThresholds.Length > 0)
        {
            foreach (var threshold in map.respawnTimeThresholds)
            {
                if (timeRemaining >= threshold.minTime && timeRemaining < threshold.maxTime)
                {
                    return threshold.value;
                }
            }
        }
        // Se nessuna soglia corrisponde, ritorna 0 come default
        return 0;
    }
}
