using System;
using UnityEngine;

[DisallowMultipleComponent]
public sealed class WildPokemonCamp : MonoBehaviour
{
    [Serializable]
    private struct GoalSpawnRule
    {
        public int moreGoalsLost;
        public int fewerGoalsLost;
        public float secondsEarlier;
    }

    [SerializeField] private WildPokemonSpawner[] members = Array.Empty<WildPokemonSpawner>();
    [Tooltip("Seconds remaining at each spawn opportunity, in descending order.")]
    [SerializeField] private float[] spawnTimesRemaining = Array.Empty<float>();
    [Tooltip("Seconds after the full camp is cleared. Used after the last scheduled spawn.")]
    [SerializeField, Min(0)] private float respawnCooldown;
    [Tooltip("Seconds remaining at which the camp is removed. Zero disables the cutoff.")]
    [SerializeField, Min(0)] private float despawnTimeRemaining;
    [SerializeField] private GoalZone[] firstSideGoals = Array.Empty<GoalZone>();
    [SerializeField] private GoalZone[] secondSideGoals = Array.Empty<GoalZone>();
    [SerializeField] private GoalSpawnRule[] goalSpawnRules = Array.Empty<GoalSpawnRule>();

    private int nextSpawnIndex;
    private bool hasSpawned;
    private bool hasPendingSpawn;
    private float pendingSpawnTime;
    private Vector3 pendingOffset;
    private MapWildPokemon minimapIcon;

    internal bool Contains(WildPokemonSpawner member) => Array.IndexOf(members, member) >= 0;

    private void Update()
    {
        GameManager match = GameManager.Instance;
        if (match == null || match.GameState != GameState.Playing || members.Length == 0
            || !members[0].IsServer)
        {
            return;
        }

        bool hasLivingMember = false;
        foreach (WildPokemonSpawner member in members)
        {
            if (!member.IsSpawned) return;
            hasLivingMember |= member.HasLivingPokemon;
        }

        float now = match.GameTime;
        if (despawnTimeRemaining > 0 && now >= match.MAX_GAME_TIME - despawnTimeRemaining)
        {
            foreach (WildPokemonSpawner member in members) member.DespawnCampMember();
            enabled = false;
            return;
        }

        if (IsSpawnDue(now, match.MAX_GAME_TIME, hasLivingMember))
        {
            foreach (WildPokemonSpawner member in members) member.SpawnCampMember(pendingOffset);
        }
    }

    private void LateUpdate()
    {
        MinimapManager minimap = MinimapManager.Instance;
        if (minimap != null)
        {
            foreach (WildPokemonSpawner member in members)
            {
                if (member == null || !member.IsClient || !member.IsSpawned || !member.HasLivingPokemon)
                    continue;

                if (minimapIcon == null) minimapIcon = minimap.CreateWildPokemonCampIcon();
                minimapIcon.MinimapIcon.UpdateIconPosition(transform.position + member.CampOffset);
                return;
            }
        }

        RemoveMinimapIcon();
    }

    private void OnDisable() => RemoveMinimapIcon();

    private void RemoveMinimapIcon()
    {
        if (minimapIcon == null) return;

        Destroy(minimapIcon.gameObject);
        minimapIcon = null;
    }

    private bool IsSpawnDue(float now, float matchDuration, bool hasLivingMember)
    {
        if (!hasPendingSpawn)
        {
            GetSpawnAdjustment(out float secondsEarlier, out pendingOffset);
            if (hasLivingMember)
            {
                // A missed wave is consumed even if the camp is cleared before the next wave.
                while (nextSpawnIndex < spawnTimesRemaining.Length
                    && now >= matchDuration - spawnTimesRemaining[nextSpawnIndex] - secondsEarlier)
                {
                    nextSpawnIndex++;
                }
                return false;
            }

            if (nextSpawnIndex < spawnTimesRemaining.Length)
            {
                pendingSpawnTime = matchDuration - spawnTimesRemaining[nextSpawnIndex] - secondsEarlier;
                if (!hasSpawned && now < pendingSpawnTime) return false;
                nextSpawnIndex++;
            }
            else if (hasSpawned && respawnCooldown > 0)
            {
                pendingSpawnTime = now + respawnCooldown;
            }
            else
            {
                return false;
            }

            // Goal changes after this point affect subsequent waves only.
            hasPendingSpawn = true;
        }

        if (now < pendingSpawnTime) return false;

        hasSpawned = true;
        hasPendingSpawn = false;
        return true;
    }

    private void GetSpawnAdjustment(out float secondsEarlier, out Vector3 offset)
    {
        int firstLost = CountLostGoals(firstSideGoals, out GoalZone firstAnchor);
        int secondLost = CountLostGoals(secondSideGoals, out GoalZone secondAnchor);
        foreach (GoalSpawnRule rule in goalSpawnRules)
        {
            if (rule.moreGoalsLost == Mathf.Max(firstLost, secondLost)
                && rule.fewerGoalsLost == Mathf.Min(firstLost, secondLost))
            {
                secondsEarlier = rule.secondsEarlier;
                GoalZone anchor = firstLost > secondLost ? firstAnchor : secondAnchor;
                offset = firstLost == secondLost ? Vector3.zero : anchor.transform.position - transform.position;
                offset.y = 0;
                return;
            }
        }

        secondsEarlier = 0;
        offset = Vector3.zero;
    }

    private static int CountLostGoals(GoalZone[] goals, out GoalZone deepestLostGoal)
    {
        deepestLostGoal = null;
        int lost = 0;
        foreach (GoalZone goal in goals)
        {
            if (goal == null || goal.GoalStatus != GoalStatus.Destroyed) continue;

            lost++;
            if (deepestLostGoal == null || goal.GoalTier < deepestLostGoal.GoalTier)
            {
                deepestLostGoal = goal;
            }
        }
        return lost;
    }
}
