using Unity.Netcode;
using UnityEngine;
using System.Collections.Generic;
using System.Collections;

public class WildPokemonSpawner : NetworkBehaviour
{
    public enum RespawnType { NoRespawn, TimedRespawn, SpecificTimesRespawn }
    public enum BuffToGive { None, RedBuff, BlueBuff }

    [SerializeField] private GameObject pokemonPrefab;
    [SerializeField] private AvailableWildPokemons wildPokemonID;
    [SerializeField] private AvailableWildPokemons[] availableWildPokemonIDs;
    [SerializeField] private bool usesTimeRemaining = true;
    [SerializeField] private float firstSpawnTime = 600f;
    [SerializeField] private float respawnCooldown;
    [SerializeField] private RespawnType respawnType;
    [SerializeField] private List<float> specificRespawnTimes;
    [SerializeField] private float despawnTime;
    [SerializeField] private bool isObjective;
    [SerializeField] private bool showMinimapIcon = true;
    [SerializeField] private int soldierLaneID;
    [SerializeField] private BuffToGive buffToGive;
    [SerializeField] private WildPokemonAISettings aiSettings;

    // A new generation also reaches clients when a KO and a spawn share a network tick.
    private NetworkVariable<uint> activeSpawn = new NetworkVariable<uint>(
        0,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server);

    private NetworkVariable<Vector3> campOffset = new NetworkVariable<Vector3>();
    private bool isCampMember;
    private Vector3 authoredPosition;

    private uint spawnGeneration;
    private float timer;
    private bool spawnedFirstTime = false;

    private WildPokemon wildPokemon;
    private Vision vision;

    public WildPokemon WildPokemon => wildPokemon;
    public bool IsObjective => isObjective;
    public bool HasLivingPokemon => activeSpawn.Value != 0;
    internal Vector3 CampOffset => campOffset.Value;
    public bool HasSpawnedOnce => spawnedFirstTime;
    public float RespawnCooldown => respawnCooldown;
    public RespawnType PokemonRespawnType => respawnType;

    private StatusEffect redBuff = new StatusEffect(StatusType.RedBuff, 0f, false, 1);
    private StatusEffect blueBuff = new StatusEffect(StatusType.BlueBuff, 0f, false, 1);

    public event System.Action OnShouldDestroyIcon;

    private void Awake()
    {
        authoredPosition = transform.localPosition;
        WildPokemonCamp camp = GetComponentInParent<WildPokemonCamp>();
        isCampMember = camp != null && camp.Contains(this);
    }

    public override void OnNetworkSpawn()
    {
        base.OnNetworkSpawn();

        vision = GetComponent<Vision>();
        if (vision == null)
        {
            Debug.LogError($"Vision component missing on {gameObject.name}", this);
            return;
        }

        vision.IsVisiblyEligible = true;
        vision.OnVisibilityChanged += HandleVisibilityChanged;
        activeSpawn.OnValueChanged += HandleSpawnStateChanged;

        if (isCampMember)
        {
            campOffset.OnValueChanged += ApplyCampOffset;
            ApplyCampOffset(Vector3.zero, campOffset.Value);
        }

        HandleSpawnStateChanged(activeSpawn.Value, activeSpawn.Value);

        StartCoroutine(FixVisionBug());


        if (IsServer)
        {
            // --- Server-side Time Calculation ---
            if (!isCampMember && usesTimeRemaining)
            {
                StartCoroutine(InitializeTimers());
            }
            else if (!isCampMember)
            {
                if (firstSpawnTime < 0) firstSpawnTime = Mathf.Infinity;
                if (despawnTime < 0) despawnTime = Mathf.Infinity;
            }


            if (aiSettings.homePosition == Vector2.zero)
            {
                Vector3 home = transform.position - campOffset.Value;
                aiSettings.homePosition = new Vector2(home.x, home.z);
            }
        }
    }

    private IEnumerator InitializeTimers()
    {
        yield return null;

        if (firstSpawnTime > 0)
        {
            firstSpawnTime = GameManager.Instance.MAX_GAME_TIME - firstSpawnTime;
        }
        else
        {
            firstSpawnTime = Mathf.Infinity; // Indicates never spawn automatically initially
        }

        if (despawnTime > 0f)
        {
            despawnTime = GameManager.Instance.MAX_GAME_TIME - despawnTime;
        }
        else
        {
            despawnTime = Mathf.Infinity; // Indicates never despawn automatically
        }

        for (int i = 0; i < specificRespawnTimes.Count; i++)
        {
            specificRespawnTimes[i] = GameManager.Instance.MAX_GAME_TIME - specificRespawnTimes[i];
        }
        specificRespawnTimes.Sort(); // Important for HandleSpecificTimesRespawn
    }

    public override void OnNetworkDespawn()
    {
        // Unsubscribe from events to prevent errors
        if (vision != null)
        {
            vision.OnVisibilityChanged -= HandleVisibilityChanged;
        }
        activeSpawn.OnValueChanged -= HandleSpawnStateChanged;
        campOffset.OnValueChanged -= ApplyCampOffset;

        // Clean up potential icon if object is destroyed
        OnShouldDestroyIcon?.Invoke();

        base.OnNetworkDespawn();
    }

    private IEnumerator FixVisionBug()
    {
        yield return new WaitForSeconds(0.01f);
        vision.enabled = false;
        yield return new WaitForSeconds(0.01f);
        vision.enabled = true;
    }

    private void HandleSpawnStateChanged(uint previousValue, uint newValue)
    {
        if (!IsServer || IsHost)
        {
            if (newValue != 0)
            {
                if (showMinimapIcon && !isCampMember && !isObjective && MinimapManager.Instance != null)
                {
                    MinimapManager.Instance.CreateWildPokemonIcon(this);
                }
            }
            else
            {
                if (vision != null && vision.IsRendered)
                {
                    OnShouldDestroyIcon?.Invoke();
                }
            }
        }
    }

    private void HandleVisibilityChanged(bool visible)
    {
        if ((!IsServer || IsHost) && visible)
        {
            if (!HasLivingPokemon)
            {
                OnShouldDestroyIcon?.Invoke();
            }
        }
    }

    private void Update()
    {
        if (isCampMember || !IsServer || GameManager.Instance == null || GameManager.Instance.GameState != GameState.Playing)
        {
            return;
        }

        // --- Despawning ---
        if ((despawnTime != Mathf.Infinity || despawnTime < 0) && GameManager.Instance.GameTime >= despawnTime)
        {
            if (wildPokemon != null)
            {
                DespawnPokemon(false);
            }
            despawnTime = Mathf.Infinity;
            firstSpawnTime = Mathf.Infinity;
            respawnType = RespawnType.NoRespawn;
            return;
        }

        // --- Initial Spawning ---
        if (!spawnedFirstTime && firstSpawnTime != Mathf.Infinity && GameManager.Instance.GameTime >= firstSpawnTime)
        {
            SpawnPokemon();
            spawnedFirstTime = true;
            firstSpawnTime = Mathf.Infinity;
        }

        // --- Respawning ---
        if (spawnedFirstTime)
        {
            switch (respawnType)
            {
                case RespawnType.NoRespawn:
                    // Do nothing
                    break;

                case RespawnType.TimedRespawn:
                    HandleTimedRespawn();
                    break;

                case RespawnType.SpecificTimesRespawn:
                    HandleSpecificTimesRespawn();
                    break;
            }
        }
    }

    private void HandleTimedRespawn()
    {
        if (timer <= 0 || wildPokemon != null) return;

        timer -= Time.deltaTime;
        if (timer <= 0)
        {
            SpawnPokemon();
        }
    }

    private void HandleSpecificTimesRespawn()
    {
        if (specificRespawnTimes.Count > 0)
        {
            float nextRespawnTime = specificRespawnTimes[0];
            if (GameManager.Instance.GameTime >= nextRespawnTime)
            {
                SpawnPokemon();
                specificRespawnTimes.RemoveAt(0);
            }
        }
        else
        {
            respawnType = RespawnType.NoRespawn;
        }
    }

    public void EnableSpawner()
    {
        if (!IsServer || isCampMember) return;
        firstSpawnTime = Mathf.Max(GameManager.Instance.GameTime, usesTimeRemaining ? GameManager.Instance.MAX_GAME_TIME - firstSpawnTime : firstSpawnTime);
        spawnedFirstTime = false;

        if (respawnType == RespawnType.TimedRespawn)
        {
            timer = 0;
        }
    }

    public void SpawnPokemon()
    {
        if (!isCampMember) SpawnPokemonInternal();
    }

    internal void SpawnCampMember(Vector3 offset)
    {
        campOffset.Value = offset;
        SpawnPokemonInternal();
        spawnedFirstTime |= HasLivingPokemon;
    }

    internal void DespawnCampMember()
    {
        if (wildPokemon == null) return;

        WildPokemon member = wildPokemon;
        ClearSpawnedPokemon();
        member.NetworkObject.Despawn();
    }

    private void ApplyCampOffset(Vector3 previous, Vector3 offset)
    {
        transform.localPosition = authoredPosition;
        transform.position += offset;
    }

    private void SpawnPokemonInternal()
    {
        if (wildPokemon != null || !IsServer)
        {
            return;
        }

        // Determine the ID to use for spawning
        short idToUse;
        if (availableWildPokemonIDs != null && availableWildPokemonIDs.Length > 0)
        {
            idToUse = (short)availableWildPokemonIDs[Random.Range(0, availableWildPokemonIDs.Length)];
        }
        else
        {
            idToUse = (short)wildPokemonID;
        }

        GameObject pokemonInstance = Instantiate(pokemonPrefab, transform.position, transform.rotation, transform);
        wildPokemon = pokemonInstance.GetComponent<WildPokemon>();
        if (wildPokemon == null)
        {
            Debug.LogError($"Prefab {pokemonPrefab.name} is missing WildPokemon component!", this);
            Destroy(pokemonInstance);
            return;
        }

        NetworkObject instanceNetworkObject = wildPokemon.GetComponent<NetworkObject>();
        if (instanceNetworkObject == null)
        {
            Debug.LogError($"Prefab {pokemonPrefab.name} is missing NetworkObject component!", this);
            Destroy(pokemonInstance);
            wildPokemon = null;
            return;
        }
        instanceNetworkObject.Spawn();

        wildPokemon.SetWildPokemonInfoRPC(idToUse, isObjective);
        wildPokemon.SoldierLaneID = soldierLaneID;
        wildPokemon.Pokemon.OnDeath += HandlePokemonDeath;
        wildPokemon.Pokemon.OnPokemonInitialized += InitializeAISettings;

        if (buffToGive != BuffToGive.None)
        {
            wildPokemon.Pokemon.AddStatusEffect(buffToGive == BuffToGive.RedBuff ? redBuff : blueBuff);
        }

        activeSpawn.Value = ++spawnGeneration;
    }

    private void InitializeAISettings()
    {
        if (wildPokemon == null || !IsServer) return;

        if (wildPokemon.TryGetComponent(out WildPokemonAI wildPokemonAI))
        {
            WildPokemonAISettings settings = aiSettings;
            Vector2 offset = new Vector2(campOffset.Value.x, campOffset.Value.z);
            settings.homePosition += offset;
            settings.positionToMoveTo += offset;
            wildPokemonAI.Initialize(settings);
        }
        wildPokemon.Pokemon.OnPokemonInitialized -= InitializeAISettings;
    }

    public void DespawnPokemon(bool canRespawn)
    {
        if (!IsServer)
        {
            return;
        }

        if (!canRespawn)
        {
            firstSpawnTime = Mathf.Infinity;
            timer = 0f;
            respawnType = RespawnType.NoRespawn;
            specificRespawnTimes.Clear();
        }

        if (wildPokemon == null) return;

        wildPokemon.Pokemon.TakeDamageRPC(new DamageInfo(wildPokemon.NetworkObjectId, 999f, 999, 9999, DamageType.True));
    }

    private void HandlePokemonDeath(DamageInfo info)
    {
        if (!IsServer) return;

        ClearSpawnedPokemon();

        if (!isCampMember && respawnType == RespawnType.TimedRespawn)
        {
            timer = respawnCooldown;
        }

        if (!isCampMember) ConfirmPokemonDeathClientRpc();
    }

    private void ClearSpawnedPokemon()
    {
        if (wildPokemon != null)
        {
            wildPokemon.Pokemon.OnDeath -= HandlePokemonDeath;
            wildPokemon.Pokemon.OnPokemonInitialized -= InitializeAISettings;
            wildPokemon = null;
        }

        activeSpawn.Value = 0;
    }

    [Rpc(SendTo.ClientsAndHost)]
    private void ConfirmPokemonDeathClientRpc()
    {
        if (vision != null && vision.IsRendered)
        {
            OnShouldDestroyIcon?.Invoke();
        }
    }
}
