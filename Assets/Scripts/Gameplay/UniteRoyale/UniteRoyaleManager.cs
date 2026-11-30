using JSAM;
using System.Collections.Generic;
using System.Linq;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

public struct UniteRoyalePlayerStats : INetworkSerializable, System.IEquatable<UniteRoyalePlayerStats>
{
    public FixedString32Bytes playerLobbyID;
    public ulong playerID;
    public int kills;
    public int deaths;

    public UniteRoyalePlayerStats(FixedString32Bytes playerLobbyID, ulong playerID)
    {
        this.playerLobbyID = playerLobbyID;
        this.playerID = playerID;
        kills = 0;
        deaths = 0;
    }

    public bool Equals(UniteRoyalePlayerStats other)
    {
        return kills == other.kills && deaths == other.deaths && playerLobbyID.Equals(other.playerLobbyID) && playerID == other.playerID;
    }

    public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
    {
        serializer.SerializeValue(ref playerLobbyID);
        serializer.SerializeValue(ref playerID);
        serializer.SerializeValue(ref kills);
        serializer.SerializeValue(ref deaths);
    }
}

public class UniteRoyaleManager : NetworkBehaviour
{
    public static UniteRoyaleManager Instance { get; private set; }

    [SerializeField] private GameObject trainerPrefab;

    private PlayerNetworkManager[] playersInGame;
    private Dictionary<ulong, UniteRoyaleTrainer> playerTrainers = new Dictionary<ulong, UniteRoyaleTrainer>();

    private NetworkList<UniteRoyalePlayerStats> playerStats;

    public event System.Action OnInitializedPlayers;
    public event System.Action OnPlayerStatsChanged;
    public List<UniteRoyalePlayerStats> PlayerStats { get; private set; }
    public PlayerNetworkManager[] PlayersInGame => playersInGame;
    public PlayerManager[] Participants { get; private set; } = System.Array.Empty<PlayerManager>();

    public int HighestKills
    {
        get
        {
            int highest = 0;
            foreach (var stats in playerStats)
            {
                if (stats.kills > highest)
                {
                    highest = stats.kills;
                }
            }
            return highest;
        }
    }

    private void Awake()
    {
        Instance = this;
        playerStats = new NetworkList<UniteRoyalePlayerStats>();
    }

    public override void OnNetworkSpawn()
    {
        GameManager.Instance.onGameStateChanged += OnGameStateChanged;
        playersInGame = FindObjectsByType<PlayerNetworkManager>(FindObjectsSortMode.None);

        playerStats.OnListChanged += (NetworkListEvent<UniteRoyalePlayerStats> changeEvent) =>
        {
            PlayerStats = GetSortedPlayerStats();
            OnPlayerStatsChanged?.Invoke();
        };
    }

    private void SpawnTrainers()
    {
        if (!IsServer || trainerPrefab == null)
        {
            Debug.LogWarning("Cannot spawn trainers: IsServer=" + IsServer + ", trainerPrefab=" + (trainerPrefab != null));
            return;
        }

        foreach (var player in Participants)
        {
            if (player == null || playerTrainers.ContainsKey(player.NetworkObjectId))
            {
                continue;
            }

            // Spawn trainer at player position
            Vector3 spawnPosition = player.transform.position - player.transform.forward * 2f;
            GameObject trainerObj = Instantiate(trainerPrefab, spawnPosition, Quaternion.Euler(0, player.transform.eulerAngles.y, 0));
            NetworkObject trainerNetObj = trainerObj.GetComponent<NetworkObject>();
            
            if (trainerNetObj != null)
            {
                // Spawn with client ownership
                trainerNetObj.SpawnWithOwnership(player.OwnerClientId, true);
                
                UniteRoyaleTrainer trainer = trainerObj.GetComponent<UniteRoyaleTrainer>();
                if (trainer != null)
                {
                    trainer.SetAssignedPlayer(player.NetworkObjectId);
                    playerTrainers[player.NetworkObjectId] = trainer;
                }
            }
        }
    }

    private void OnPlayerStatsChangedHandler(PlayerStats newStats)
    {
        if (!IsServer) return;

        for (int i = 0; i < playerStats.Count; i++)
        {
            if (playerStats[i].playerLobbyID == newStats.playerId)
            {
                UniteRoyalePlayerStats updatedStats = playerStats[i];
                updatedStats.kills = newStats.kills;
                updatedStats.deaths = newStats.deaths;
                playerStats[i] = updatedStats;
                break;
            }
        }
    }

    public override void OnDestroy()
    {
        if (GameManager.Instance != null) GameManager.Instance.onGameStateChanged -= OnGameStateChanged;
        foreach (var player in Participants)
        {
            if (player != null)
                player.OnPlayerStatsChanged -= OnPlayerStatsChangedHandler;
        }

        base.OnDestroy();
    }

    private void OnGameStateChanged(GameState state)
    {
        if (!IsServer) return;

        switch (state)
        {
            case GameState.Starting:
                Participants = GameManager.Instance.Players.ToArray();
                playerStats.Clear();
                foreach (var actor in Participants)
                {
                    playerStats.Add(new UniteRoyalePlayerStats(actor.LobbyPlayer.Id, actor.NetworkObjectId));
                    actor.OnPlayerStatsChanged += OnPlayerStatsChangedHandler;
                    OnPlayerStatsChangedHandler(actor.PlayerStats);
                }
                foreach (var player in GameManager.Instance.Players)
                {
                    player.Pokemon.GainExperienceRPC(100000);
                }
                SpawnTrainers();
                NotifyPlayersInitializedRPC();
                break;
            case GameState.Ended:
                UniteRoyaleGameResults gameResults = GenerateGameResults();
                GameManager.Instance?.FinalizeAndBroadcastRoyaleMatchStatistics(gameResults);

                EndGameRPC(gameResults);
                break;
            default:
                break;
        }
    }

    [Rpc(SendTo.Everyone)]
    void EndGameRPC(UniteRoyaleGameResults gameResults)
    {
        LobbyController.Instance.UniteRoyaleGameResults = gameResults;
        AudioManager.PlaySound(DefaultAudioSounds.AnnouncerTImeUp);

        StartCoroutine(GameManager.Instance.EndGameRoutine());
    }

    [Rpc(SendTo.ClientsAndHost)]
    private void NotifyPlayersInitializedRPC()
    {
        Participants = GameManager.Instance.Players.ToArray();
        PlayerStats = GetSortedPlayerStats();
        OnInitializedPlayers?.Invoke();
    }

    private UniteRoyaleGameResults GenerateGameResults()
    {
        List<UniteRoyalePlayerResult> finalStats = new List<UniteRoyalePlayerResult>();
        List<UniteRoyalePlayerStats> sortedStats = GetSortedPlayerStats();

        byte position = 1;
        int previousKills = -1;

        foreach (var stats in sortedStats)
        {
            if (stats.kills != previousKills)
            {
                if (previousKills != -1)
                {
                    position++;
                }
                previousKills = stats.kills;
            }

            var actor = System.Array.Find(Participants, p => p != null && p.NetworkObjectId == stats.playerID);
            if (actor == null) continue;
            PlayerStats playerStats = actor.PlayerStats;
            finalStats.Add(new UniteRoyalePlayerResult(playerStats, position));
        }

        return new UniteRoyaleGameResults(finalStats.ToArray());
    }

    public List<UniteRoyalePlayerStats> GetSortedPlayerStats()
    {
        List<UniteRoyalePlayerStats> sortedStats = new List<UniteRoyalePlayerStats>();
        foreach (var stats in playerStats)
        {
            sortedStats.Add(stats);
        }
        sortedStats.Sort((a, b) => b.kills.CompareTo(a.kills));
        return sortedStats;
    }
}
