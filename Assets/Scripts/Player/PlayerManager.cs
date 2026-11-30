using System;
using System.Collections;
using System.Collections.Generic;
using Unity.Collections;
using Unity.Netcode;
using Player = Unite.Multiplayer.GameSessionPlayer;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.InputSystem;
using UnityEngine.ResourceManagement.AsyncOperations;

public enum PlayerState : byte
{
    Alive,
    Dead,
    Scoring
}

public partial class PlayerManager : NetworkBehaviour
{
    // TODO: reorganize these variable declarations

    private Pokemon pokemon;
    private MovesController movesController;
    private PlayerMovement playerMovement;
    private Aim aim;
    private PlayerControls playerControls;
    private AnimationManager animationManager;
    private Vision vision;
    private PassiveController passiveController;
    private HeldItemManager heldItemManager;
    [SerializeField] private VisionController visionController;
    [SerializeField] private HPBar hpBar;
    [SerializeField] private RedBlueBuffAura redBlueBuffAura;

    [SerializeField] private PokemonBase selectedPokemon;

    //private bool orangeTeam = false;
    private NetworkVariable<PlayerState> playerState = new NetworkVariable<PlayerState>(PlayerState.Alive);
    private ushort maxEnergyCarry;
    private NetworkVariable<ushort> currentEnergy = new NetworkVariable<ushort>();

    private BattleActionStatus scoreStatus = new BattleActionStatus(0);
    private BattleActionStatus recallStatus = new BattleActionStatus(0);
    private NetworkVariable<float> scoreGuageValue = new NetworkVariable<float>(writePerm:NetworkVariableWritePermission.Owner);
    private bool isScoring = false;
    private bool serverIsScoring = false;

    public bool IsServerScoring => serverIsScoring;

    internal void SetServerScoringState(bool active)
    {
        if (IsServer) serverIsScoring = active;
    }

    internal void NotifyScoringInterruptedByServer(ulong interrupterNetId)
    {
        if (!IsServer || !serverIsScoring) return;
        serverIsScoring = false;
        Unite.Statistics.MatchStatisticsHooks.RecordScoringInterrupted(interrupterNetId);
    }

    private bool isRecalling;
    private float recallTime;

    private PlayerStats playerStats;

    [Header("Aeos Energy Drop")]
    [SerializeField] private string aeosEnergyResourcePath = "Assets/Prefabs/Objects/Objects/AeosEnergy.prefab";
    [SerializeField] private float aeosEnergyScatterRadius = 1f;
    [SerializeField] private int aeosEnergyBigValue = 5;

    private NetworkVariable<FixedString32Bytes> lobbyPlayerId = new NetworkVariable<FixedString32Bytes>(writePerm:NetworkVariableWritePermission.Owner);

    private Dictionary<StatusType, Action> statusAddedActions;
    private Dictionary<StatusType, Action> statusRemovedActions;
    private readonly Dictionary<StatusType, int> activeStatusCounts = new Dictionary<StatusType, int>();
    private int activeStuns;
    private readonly List<IDisposable> stunRestrictions = new List<IDisposable>();

    private NetworkList<ScoreBoost> goalBuffs;
    private List<float> goalBuffsTimers = new List<float>();

    private GoalZone goalZone;
    private Team tempTeam;

    public Pokemon Pokemon { get => pokemon; }
    public MovesController MovesController { get => movesController; }
    public Aim Aim { get => aim; }
    public PlayerMovement PlayerMovement { get => playerMovement; }
    public AnimationManager AnimationManager { get => animationManager; }
    public VisionController VisionController { get => visionController; }
    public Vision Vision { get => vision; }
    public HPBar HPBar { get => hpBar; }
    public PassiveController PassiveController { get => passiveController; }
    public HeldItemManager HeldItemManager { get => heldItemManager; }
    public PlayerControls PlayerControls { get => playerControls; }
    public bool IsScoring { get => isScoring; }
    public bool IsRecalling => isRecalling;

    public PlayerState PlayerState { get => playerState.Value; }

    public TeamMember CurrentTeam { get => pokemon.TeamMember; }
    public ushort MaxEnergyCarry { get => maxEnergyCarry; set => maxEnergyCarry = value; }
    public ushort CurrentEnergy { get => currentEnergy.Value; }
    public BattleActionStatus ScoreStatus { get => scoreStatus; }
    public BattleActionStatus RecallStatus { get => recallStatus; }
    public float ScoreGuageValue { get => scoreGuageValue.Value; }

    public GoalZone GoalZone { get => goalZone; set => goalZone = value; }

    public PlayerStats PlayerStats
    {
        get => playerStats;
        set { playerStats = value; OnPlayerStatsChanged?.Invoke(value); }
    }

    public event Action<PlayerStats> OnPlayerStatsChanged;
    private PlayerNetworkManager humanTimerSource;
    private GameManager registeredGameManager;
    private bool initialized;
    private bool wasAliveForVision;

    public float DeathTimer
    {
        get
        {
            if (IsBot)
                return PlayerState == PlayerState.Dead && NetworkManager != null
                    ? Mathf.Max(0, (float)(botRespawnAt.Value - NetworkManager.ServerTime.Time)) : 0;
            if (humanTimerSource == null && LobbyController.Instance != null)
                humanTimerSource = LobbyController.Instance.PlayerNetworkManagers.Find(manager => manager != null && manager.Player == this);
            return humanTimerSource != null ? Mathf.Max(0, humanTimerSource.DeathTimer) : 0;
        }
    }

    public Player LobbyPlayer { get => LobbyController.Instance.GetPlayerByID(lobbyPlayerId.Value.ToString()); }

    private float maxScoreTime;

    public event Action<int> onGoalScored;
    public event Action OnRespawn;

    private Vector3 deathPosition = new Vector3(0, -50, -50);
    private Coroutine stopMovementCoroutine;

    private AsyncOperationHandle<PokemonBase> pokemonLoadHandle;


    private void Awake()
    {
        pokemon = GetComponent<Pokemon>();
        gameObject.AddComponent<RayquazaShieldVisual>();
        movesController = GetComponent<MovesController>();
        aim = GetComponent<Aim>();
        playerMovement = GetComponent<PlayerMovement>();
        animationManager = GetComponent<AnimationManager>();
        vision = GetComponent<Vision>();
        passiveController = GetComponent<PassiveController>();
        heldItemManager = GetComponent<HeldItemManager>();

        maxEnergyCarry = 30;
        scoreStatus.AddStatus(ActionStatusType.Disabled);
        if (IsServer)
        {
            currentEnergy.Value = 0;
        }

        pokemon.OnPokemonInitialized += OnPokemonInitialized;

        goalBuffs = new NetworkList<ScoreBoost>();

        InitializeStatusActions();
    }

    public override void OnNetworkSpawn()
    {
        lobbyPlayerId.OnValueChanged -= HandleLobbyPlayerIdChanged;
        lobbyPlayerId.OnValueChanged += HandleLobbyPlayerIdChanged;
        if (IsBot)
        {
            StartCoroutine(InitializeBotAvatar());
            return;
        }
        if (IsOwner)
        {
            lobbyPlayerId.Value = LobbyController.Instance.Player.Id;
            ChangeSelectedPokemonRpc(NumberEncoder.FromBase64<short>(LobbyController.Instance.Player.Data["SelectedCharacter"].Value));
        }
    }

    public void Initialize()
    {
        if (initialized) return;
        initialized = true;
        registeredGameManager = GameManager.Instance;
        pokemon.OnHpChange += UpdateLifeVisibility;
        Team currentPlayerTeam = LobbyController.Instance.GetLocalPlayerTeam();

        aim.TeamToIgnore = tempTeam;
        visionController.CurrentTeam = tempTeam;
        vision.CurrentTeam = tempTeam;
        vision.HasATeam = true;
        vision.IsVisiblyEligible = true;

        hpBar.InitializeEnergyUI(PokemonType.Player, tempTeam, IsLocalHuman);
        hpBar.UpdateHpBarColor(tempTeam != (SpectatorUIAssets.IsSpectating ? Team.Blue : currentPlayerTeam), IsLocalHuman);

        if (IsOwner)
        {
            if (IsLocalHuman)
            {
                CameraController cameraController = FindFirstObjectByType<CameraController>();
                cameraController.Initialize(transform);
                playerControls = InputManager.Instance.Controls;
            }

            pokemon.OnLevelChange += OnPokemonLevelUp;
            pokemon.OnDeath += OnPokemonDeath;
            pokemon.OnDamageTaken += OnPokemonDamage;
            pokemon.OnStatusChange += OnPokemonStatusChange;
            pokemon.OnBattleItemStatusChange += SynchronizeBattleItemStasis;
            SynchronizeBattleItemStasis();
            pokemon.OnOtherPokemonKilled += OnOtherPokemonKilled;
            playerState.OnValueChanged += OnPlayerStateChange;

            movesController.onBasicAttackPerformed += () => { CancelRecall(); Unite.Statistics.MatchStatisticsHooks.ReportOwnerActionStat(this, Unite.Statistics.StatKey.BasicAttacksPerformed); };
            movesController.onMovePerformed += (MoveBase move) => { CancelRecall(); ReportPerformedMoveStat(move); };
            movesController.onBattleItemUsed += () => { CancelRecall(); Unite.Statistics.MatchStatisticsHooks.ReportOwnerActionStat(this, Unite.Statistics.StatKey.BattleItemUses); };
            recallStatus.OnStatusChange += () =>
            {
                if (!recallStatus.HasStatus(ActionStatusType.None))
                {
                    CancelRecall();
                }
            };

            pokemon.OnKnockback += (direction, force) =>
            {
                if (!IsRayquazaScoringProtected) playerMovement.Knockback(direction, force);
            };
            pokemon.OnKnockup += (force, duration) =>
            {
                if (!IsRayquazaScoringProtected) playerMovement.Knockup(force, duration);
            };

            scoreStatus.OnStatusChange += () =>
            {
                bool showLock = scoreStatus.HasStatus(ActionStatusType.Busy) || scoreStatus.HasStatus(ActionStatusType.Stunned);
                if (scoreStatus.HasStatus(ActionStatusType.Busy) || scoreStatus.HasStatus(ActionStatusType.Disabled)
                    || (scoreStatus.HasStatus(ActionStatusType.Stunned) && !IsRayquazaScoringProtected))
                {
                    EndScoring();
                }
                if (IsLocalHuman) BattleUIManager.instance.SetEnergyBallLock(showLock);
            };

            visionController.IsEnabled = true;
        }
        else
        {
            visionController.IsEnabled = IsServer || tempTeam == currentPlayerTeam;
        }

        hpBar.AssignVision(vision);

        vision.OnBushChanged += (bush) =>
        {
            visionController.CurrentBush = bush;
        };

        pokemon.OnEvolution += HandleEvolution;
        currentEnergy.OnValueChanged += OnEnergyAmountChange;

        if (!string.IsNullOrEmpty(lobbyPlayerId.Value.ToString()))
        {
            hpBar.UpdatePlayerName(LobbyController.Instance.GetPlayerByID(lobbyPlayerId.Value.ToString()).Data["PlayerName"].Value);
        }

        UpdateEnergyGraphic();
        if (IsServer && IsOwner)
            foreach (var spawn in FindObjectsByType<SpawnArea>(FindObjectsSortMode.None)) spawn.AllowControlledPlayerTraversal(this);
    }

    private void InitializeStatusActions()
    {
        statusAddedActions = new Dictionary<StatusType, Action>
        {
            { StatusType.Immobilized, () =>
                {
                    playerMovement.AddMovementRestriction();
                    animationManager.SetBool("Walking", false);
                }
            },
            { StatusType.Frozen, ApplyStun },
            { StatusType.Incapacitated, ApplyStun },
            { StatusType.Asleep, ApplyStun },
            { StatusType.Bound, ApplyStun },
            { StatusType.VisionObscuring, () => VisionController.IsBlinded = true },
            { StatusType.Invisible, () => SetPlayerVisibilityRPC(false) }
            // Add other statuses
        };

        statusRemovedActions = new Dictionary<StatusType, Action>
        {
            { StatusType.Immobilized, () => playerMovement.RemoveMovementRestriction() },
            { StatusType.Frozen, RemoveStun },
            { StatusType.Incapacitated, RemoveStun },
            { StatusType.Asleep, RemoveStun },
            { StatusType.Bound, RemoveStun },
            { StatusType.VisionObscuring, () => VisionController.IsBlinded = false },
            { StatusType.Invisible, () => SetPlayerVisibilityRPC(true) }
            // Add other statuses
        };
    }

    private void OnEnergyAmountChange(ushort prev, ushort curr)
    {
        hpBar.UpdateEnergyAmount(curr);
        UpdateEnergyGraphic();
    }

    private void OnPokemonInitialized()
    {
        Team currentTeam = LobbyController.Instance.GetLocalPlayerTeam();
        AssignVisionObjects();
        vision.SetVisibility(tempTeam == currentTeam);

        if (IsOwner)
        {
            passiveController.LearnPassive();
        }
        heldItemManager.Initialize(this);
    }

    public void StopMovementForTime(float time, bool setTrigger=true)
    {
        if (stopMovementCoroutine != null)
        {
            StopCoroutine(stopMovementCoroutine);
            playerMovement.RemoveMovementRestriction();
        }
        stopMovementCoroutine = StartCoroutine(StopMovementForTimeCoroutine(time, setTrigger));
    }

    private IEnumerator StopMovementForTimeCoroutine(float time, bool setTrigger=true)
    {
        playerMovement.AddMovementRestriction();
        yield return new WaitForSeconds(time);
        playerMovement.RemoveMovementRestriction();

        if (setTrigger)
        {
            animationManager.SetTrigger("Transition");
        }
    }

    private void HandleEvolution()
    {
        if (pokemon.ActiveModel == null) return;
        if (!TryGetComponent<FakeMeshShadow>(out var fakeShadow))
            fakeShadow = gameObject.AddComponent<FakeMeshShadow>();
        fakeShadow.SetSource(pokemon.ActiveModel.transform);
        pokemon.ActiveModel.GetComponentInChildren<Animator>().keepAnimatorStateOnDisable = true;
        animationManager.AssignAnimator(pokemon.ActiveModel.GetComponentInChildren<Animator>());
        AssignVisionObjects();
    }

    private void AssignVisionObjects()
    {
        vision.ResetObjects();
        vision.AddObject(pokemon.ActiveModel);
        vision.AddObject(hpBar.gameObject);
        vision.AddObject(redBlueBuffAura.AuraHolder.gameObject);
    }

    private void OnOtherPokemonKilled(ulong killedID)
    {
        Pokemon other = NetworkManager.SpawnManager.SpawnedObjects[killedID].GetComponent<Pokemon>();

        if (other.Type == PokemonType.Wild)
        {
            StartCoroutine(WildPokemonHeal());
            movesController.IncrementUniteCharge(5000);
        }
    }

    private IEnumerator WildPokemonHeal()
    {
        if (pokemon.CurrentHp < pokemon.GetMaxHp())
            pokemon.HealEnvironmentRPC(Mathf.FloorToInt(pokemon.GetMaxHp() * 0.03f));

        yield return new WaitForSeconds(1f);

        if (pokemon.CurrentHp < pokemon.GetMaxHp())
            pokemon.HealEnvironmentRPC(Mathf.FloorToInt(pokemon.GetMaxHp() * 0.03f));
    }

    [Rpc(SendTo.Everyone)]
    public void ChangeSelectedPokemonRpc(short pokemonId)
    {
        LoadSelectedPokemon(pokemonId);
    }

    private void HandleLobbyPlayerIdChanged(FixedString32Bytes previous, FixedString32Bytes current)
    {
        var player = LobbyController.Instance != null ? LobbyController.Instance.GetPlayerByID(current.ToString()) : null;
        if (hpBar != null && player != null) hpBar.UpdatePlayerName(player.Data["PlayerName"].Value);
    }

    private void UpdateLifeVisibility()
    {
        bool alive = pokemon != null && pokemon.CurrentHp > 0;
        bool lifeChanged = alive != wasAliveForVision;
        if (lifeChanged)
        {
            vision.ClearTransientState();
            visionController.ClearTrackedVisions();
        }
        wasAliveForVision = alive;
        vision.IsVisiblyEligible = alive && !pokemon.HasStatusEffect(StatusType.Invisible);
        if (alive && lifeChanged) vision.RefreshBushOverlaps();
    }

    public override void OnNetworkDespawn()
    {
        if (pokemon != null) pokemon.OnBattleItemStatusChange -= SynchronizeBattleItemStasis;
        RemoveBattleItemStasis();
        if (registeredGameManager != null) registeredGameManager.RemovePlayer(this);
        if (MinimapManager.Instance != null) MinimapManager.Instance.RemovePlayerIcon(this);
        if (pokemon != null) pokemon.OnHpChange -= UpdateLifeVisibility;
        if (visionController != null) visionController.ClearTrackedVisions();
        base.OnNetworkDespawn();
    }

    private void LoadSelectedPokemon(short pokemonId)
    {
        pokemonLoadHandle = Addressables.LoadAssetAsync<PokemonBase>(CharactersList.Instance.GetCharacterFromID(pokemonId).pokemon);
        pokemonLoadHandle.Completed += (handle) =>
        {
            if (this == null || !IsSpawned) return;
            if (handle.Status == AsyncOperationStatus.Succeeded)
            {
                PokemonBase newPokemon = handle.Result;
                selectedPokemon = newPokemon;
                pokemon.SetNewPokemon(selectedPokemon);
                hpBar.SetPokemon(pokemon);
                HandleEvolution();
                if (IsOwner)
                {
                    movesController.LearnBasicAttack(BasicAttacksDatabase.GetBasicAttack(pokemon.BaseStats.PokemonName));
                }
            }
            else
            {
                Debug.LogError($"Failed to load addressable: {handle.OperationException}");
            }
        };
    }

    [Rpc(SendTo.Owner)]
    public void UpdatePosAndRotRPC(Vector3 pos, Quaternion rot, bool parkedForSpectators = false)
    {
        // Notify observers before moving the owner-driven transform. All peers
        // retain a parked player's follow lock without chasing off-map storage.
        NotifySpectatorTeleportRpc(pos, parkedForSpectators);
        playerMovement.Teleport(pos, rot, !parkedForSpectators && pos != deathPosition);
    }

    private void OnPlayerStateChange(PlayerState prev, PlayerState curr)
    {
        if (curr == PlayerState.Dead) playerMovement.CanMove = false;
        else if (prev == PlayerState.Dead && curr == PlayerState.Alive) playerMovement.CanMove = true;
    }

    private Transform GetSpawnPoint()
    {
        short pos = NumberEncoder.FromBase64<short>(LobbyPlayer.Data["PlayerPos"].Value);
        Transform spawnpoint = SpawnpointManager.Instance.GetSpawnpoint(CurrentTeam.Team, pos);
        return spawnpoint;
    }

    private void OnPokemonDamage(DamageInfo info)
    {
        CancelRecall();
        if (isScoring && !pokemon.LastDamageProtectedScoring)
        {
            EndScoring();
        }
    }

    private void OnPokemonDeath(DamageInfo info)
    {
        CancelRecall();
        EndScoring();
        SpawnEnergyOnDeathRPC(currentEnergy.Value);
        ResetEnergyRPC();
        pokemon.GiveExpRpc(info.attackerId, transform.position, GetBaseExp());

        movesController.CancelAllMoves();
        movesController.ResetAllMoves();
        playerMovement.CanMove = false;
        playerMovement.IsFlying = false;

        pokemon.RemoveAllStatChangesRPC();
        pokemon.RemoveAllStatusEffectsRPC();

        if (IsLocalHuman) CameraController.Instance.ForcePan(true);

        UpdatePosAndRotRPC(deathPosition, Quaternion.identity, true);
        ChangeCurrentState(PlayerState.Dead);
    }

    public void ChangeCurrentTeam(Team team)
    {
        if (IsOwner || IsServer)
        {
            pokemon.UpdateTeamRPC(team);
        }
        tempTeam = team;
    }

    public void Respawn()
    {
        if (!IsOwner && !IsServer) return;
        if (IsLocalHuman) CameraController.Instance.ForcePan(false);
        // Never infer a respawn teleport from an exact parking-position height.
        // Knockups, collision resolution and late movement cleanup can perturb it.
        Transform spawnpoint = GetSpawnPoint();
        UpdatePosAndRotRPC(spawnpoint.position, spawnpoint.rotation);
        pokemon.RestoreHealthOnRespawnRPC();
        ChangeCurrentState(PlayerState.Alive);
        if (IsBot && IsServer) botRespawnAt.Value = 0;
        movesController.UnlockEveryAction();
        scoreStatus.RemoveStatus(ActionStatusType.Busy);
        playerMovement.CanMove = true;
        NotifyRespawnRPC();
    }

    [Rpc(SendTo.Everyone)]
    private void NotifyRespawnRPC()
    {
        OnRespawn?.Invoke();
    }

    [Rpc(SendTo.Server)]
    private void ChangeCurrentStateRpc(PlayerState newState)
    {
        playerState.Value = newState;
    }

    public void ChangeCurrentState(PlayerState newState)
    {
        if (IsServer)
        {
            playerState.Value = newState;
        }
        else
        {
            ChangeCurrentStateRpc(newState);
        }
    }

    private void Update()
    {
        if (IsServer)
        {
            for (int i = goalBuffs.Count; i > 0; i--)
            {
                int index = i - 1;
                ScoreBoost change = goalBuffs[index];
                if (change.IsTimed)
                {
                    goalBuffsTimers[index] -= Time.deltaTime;
                    if (goalBuffsTimers[index] <= 0)
                    {
                        goalBuffs.RemoveAt(index);
                        goalBuffsTimers.RemoveAt(index);
                    }
                }
            }
        }

        if (!IsLocalHuman)
        {
            if (IsBot && IsServer && PlayerState == PlayerState.Alive) TickRecall();
            return;
        }

        if (playerState.Value != PlayerState.Alive)
        {
            return;
        }

        //HandlePokemonStatuses();

        if (playerControls.Movement.Score.WasPressedThisFrame())
        {
            StartScoring();
        }

        if (playerControls.Movement.Score.IsPressed())
        {
            HandleScoring();
        }

        if (playerControls.Movement.Score.WasReleasedThisFrame())
        {
            EndScoring();
        }

        if (playerControls.Movement.Recall.WasReleasedThisFrame())
        {
            StartRecalling();
        }

        TickRecall();

#if DEVELOPMENT_BUILD || UNITY_EDITOR
        if (Keyboard.current.nKey.wasPressedThisFrame)
        {
            GainEnergyRPC(5);
        }
        if (Keyboard.current.mKey.wasPressedThisFrame)
        {
            LoseEnergyRPC(5);
        }
#endif
    }

    private void CancelRecall()
    {
        isRecalling = false;
        if (IsLocalHuman) BattleUIManager.instance?.SetRecallBarActive(false);
    }

    private void TickRecall()
    {
        if (!isRecalling) return;
        if (playerMovement.IsMoving || pokemon.CurrentHp <= 0 || !recallStatus.HasStatus(ActionStatusType.None))
        {
            CancelRecall();
            return;
        }
        recallTime -= Time.deltaTime;
        if (IsLocalHuman) BattleUIManager.instance.UpdateRecallBar(1f - recallTime / 3f);
        if (recallTime > 0) return;
        Transform spawnpoint = GetSpawnPoint();
        UpdatePosAndRotRPC(spawnpoint.position, spawnpoint.rotation);
        Unite.Statistics.MatchStatisticsHooks.ReportOwnerActionStat(this, Unite.Statistics.StatKey.RecallsCompleted);
        CancelRecall();
    }

    private void ReportPerformedMoveStat(MoveBase move)
    {
        if (move == null || movesController == null) return;
        MoveType slot = movesController.GetMoveSlot(move);
        Unite.Statistics.StatKey key = slot switch
        {
            MoveType.MoveA => Unite.Statistics.StatKey.MoveAUses,
            MoveType.MoveB => Unite.Statistics.StatKey.MoveBUses,
            MoveType.UniteMove => Unite.Statistics.StatKey.UniteMoveUses,
            _ => Unite.Statistics.StatKey.None
        };
        if (key != Unite.Statistics.StatKey.None)
        {
            Unite.Statistics.MatchStatisticsHooks.ReportOwnerActionStat(this, key);
        }
    }

    private void StartRecalling()
    {
        if (movesController.HasZoroarkDisguise) movesController.BreakZoroarkIllusionRPC();
        if (!recallStatus.HasStatus(ActionStatusType.None) || isRecalling)
        {
            return;
        }

        isRecalling = true;
        recallTime = 3f;
        if (IsLocalHuman) BattleUIManager.instance.SetRecallBarActive(true);
    }

    private bool IsRayquazaScoringProtected => isScoring && (pokemon.HasRayquazaShield || pokemon.HasShieldWithID(HeldItemRules.ScoreShieldId));

    private void StartScoring()
    {
        if (movesController.HasZoroarkDisguise) movesController.BreakZoroarkIllusionRPC();
        if (!scoreStatus.HasStatus(ActionStatusType.None) || currentEnergy.Value == 0 || goalZone == null ||
            !goalZone.IsActive || goalZone.GoalStatus == GoalStatus.Destroyed || goalZone.Team == CurrentTeam.Team)
        {
            return;
        }

        goalZone.GetAlliesInGoal(CurrentTeam.Team, out int alliesInGoal, out int enemiesInGoal);

        isScoring = true;
        heldItemManager.SetScoringRPC(true);
        
        maxScoreTime = ScoringSystem.CalculateTrueScoreTime(alliesInGoal, GetScoreBuffs(), currentEnergy.Value);

        if (goalZone.GoalStatus == GoalStatus.Weakened)
        {
            maxScoreTime = 0.01f;
        }

        playerMovement.CanMove = false;
        scoreStatus.Cooldown = 0;
        if (IsLocalHuman) BattleUIManager.instance.SetEnergyBallState(true);
    }

    private void HandleScoring()
    {
        if (!isScoring)
        {
            return;
        }

        // A hindrance may have started while protected and outlived the shield.
        if (goalZone == null || !goalZone.IsActive || goalZone.GoalStatus == GoalStatus.Destroyed)
        {
            EndScoring();
            return;
        }
        if (scoreStatus.HasStatus(ActionStatusType.Stunned) && !IsRayquazaScoringProtected)
        {
            EndScoring();
            return;
        }

        // Releasing a hindrance's movement restriction must not release the
        // scoring movement lock if Rayquaza allowed the channel to continue.
        if (playerMovement.CanMove) playerMovement.CanMove = false;

        goalZone.GetAlliesInGoal(CurrentTeam.Team, out int alliesInGoal, out int enemiesInGoal);
        maxScoreTime = ScoringSystem.CalculateTrueScoreTime(alliesInGoal, GetScoreBuffs(), currentEnergy.Value);
        if (goalZone.GoalStatus == GoalStatus.Weakened)
        {
            maxScoreTime = 0.01f;
        }

        scoreStatus.Cooldown += Time.deltaTime;
        if (IsLocalHuman) BattleUIManager.instance.UpdateScoreGauge(scoreStatus.Cooldown, maxScoreTime);
        scoreGuageValue.Value = scoreStatus.Cooldown / maxScoreTime;

        if (scoreStatus.Cooldown >= maxScoreTime)
        {
            ScorePoints();
        }
    }

    private void EndScoring()
    {
        if (!isScoring)
        {
            return;
        }

        isScoring = false;
        heldItemManager.SetScoringRPC(false);
        scoreStatus.Cooldown = 0;
        playerMovement.CanMove = true;
        if (IsLocalHuman) BattleUIManager.instance.UpdateScoreGauge(scoreStatus.Cooldown, maxScoreTime);
        scoreGuageValue.Value = scoreStatus.Cooldown / maxScoreTime;
        if (IsLocalHuman) BattleUIManager.instance.SetEnergyBallState(false);
    }

    private void ScorePoints()
    {
        int originalPoints = currentEnergy.Value;
        int scoredPoints = goalZone.ScorePoints(currentEnergy.Value, NetworkObjectId);

        onGoalScored?.Invoke(scoredPoints);
        GivePokemonExperience(scoredPoints);
        movesController.IncrementUniteCharge(12000);
        ResetEnergyRPC();

        int remainingPoints = originalPoints - scoredPoints;

        if (remainingPoints < 0)
        {
            remainingPoints = 0;
        }

        if (remainingPoints > originalPoints)
        {
            Debug.LogError("Remaining points exceed original points. This is an unexpected case.");

            remainingPoints = originalPoints;
        }

        GainEnergyRPC((ushort)remainingPoints);

        EndScoring();
    }


    private void GivePokemonExperience(int scoredPoints)
    {
        if (scoredPoints == 2)
        {
            pokemon.GainExperienceRPC(50);
        }
        else if (scoredPoints > 2)
        {
            pokemon.GainExperienceRPC(10 * scoredPoints + 40);
        }
    }

    private void OnPokemonLevelUp()
    {
        if (pokemon.CurrentLevel >= 11)
        {
            ChangeMaxEnergyRPC(50);
        }
        else if (pokemon.CurrentLevel >= 8)
        {
            ChangeMaxEnergyRPC(40);
        }
    }

    private void HandlePokemonStatuses()
    {
        if (pokemon.StatusEffects.Count == 0)
        {
            return;
        }

        foreach (StatusEffect effect in pokemon.StatusEffects)
        {
            switch (effect.Type)
            {
                case StatusType.Immobilized:
                    break;
                case StatusType.Incapacitated:
                    break;
                case StatusType.Asleep:
                    break;
                case StatusType.Frozen:
                    break;
                case StatusType.Bound:
                    break;
                case StatusType.Unstoppable:
                    break;
                case StatusType.Invincible:
                    break;
                case StatusType.Untargetable:
                    break;
                case StatusType.HindranceResistance:
                    break;
                case StatusType.Invisible:
                    break;
                case StatusType.VisionObscuring:
                    break;
            }
        }
    }

    private void ApplyStun()
    {
        if (++activeStuns != 1) return;
        playerMovement.AddMovementRestriction();
        if (!animationManager.IsAnimatorNull()) animationManager.SetTrigger("Stun");
        movesController.CancelAllMoves();
        if (!IsRayquazaScoringProtected) EndScoring();
        CancelRecall();
        stunRestrictions.Add(movesController.AcquireMoveStatus(0, ActionStatusType.Stunned));
        stunRestrictions.Add(movesController.AcquireMoveStatus(1, ActionStatusType.Stunned));
        stunRestrictions.Add(movesController.AcquireMoveStatus(2, ActionStatusType.Stunned));
        stunRestrictions.Add(movesController.BasicAttackStatus.AcquireStatus(ActionStatusType.Stunned));
        stunRestrictions.Add(scoreStatus.AcquireStatus(ActionStatusType.Stunned));
    }

    private void RemoveStun()
    {
        if (activeStuns == 0 || --activeStuns != 0) return;
        playerMovement.RemoveMovementRestriction();
        if (!animationManager.IsAnimatorNull()) animationManager.SetTrigger("Transition");
        var restrictions = stunRestrictions.ToArray();
        stunRestrictions.Clear();
        foreach (var restriction in restrictions) restriction.Dispose();
    }

    private void OnPokemonStatusChange(StatusEffect effect, bool added)
    {
        // Different sources/durations may supply the same status type. Apply
        // its restriction on the first instance and release it on the last.
        activeStatusCounts.TryGetValue(effect.Type, out int count);
        if (added)
        {
            activeStatusCounts[effect.Type] = count + 1;
            if (count > 0) return;
        }
        else
        {
            if (count == 0) return;
            if (count > 1) { activeStatusCounts[effect.Type] = count - 1; return; }
            activeStatusCounts.Remove(effect.Type);
        }
        if (added && statusAddedActions.TryGetValue(effect.Type, out Action addAction))
        {
            addAction.Invoke();
        }
        else if (!added && statusRemovedActions.TryGetValue(effect.Type, out Action removeAction))
        {
            removeAction.Invoke();
        }
    }

    [Rpc(SendTo.Server)]
    public void GainEnergyRPC(ushort amount=1)
    {
        currentEnergy.Value = (ushort)Mathf.Clamp(currentEnergy.Value + amount, 0, maxEnergyCarry);
    }

    [Rpc(SendTo.Server)]
    public void LoseEnergyRPC(short amount=1)
    {
        currentEnergy.Value = (ushort)Mathf.Clamp(currentEnergy.Value - amount, 0, maxEnergyCarry);
    }

    [Rpc(SendTo.Server)]
    public void ResetEnergyRPC()
    {
        currentEnergy.Value = 0;
    }

    [Rpc(SendTo.Everyone)]
    public void ChangeMaxEnergyRPC(ushort amount)
    {
        maxEnergyCarry = amount;
        if (IsOwner)
        {
            UpdateEnergyGraphic();
        }
    }

    public bool IsEnergyFull()
    {
        return currentEnergy.Value == maxEnergyCarry;
    }

    public ushort AvailableEnergy()
    {
        return (ushort)(maxEnergyCarry - currentEnergy.Value);
    }

    public void UpdateEnergyGraphic()
    {
        if (IsLocalHuman)
        {
            BattleUIManager.instance.UpdateEnergyUI(currentEnergy.Value, maxEnergyCarry);
        }
    }

    private AeosEnergyDropSettings GetAeosEnergyDropSettings()
    {
        return new AeosEnergyDropSettings
        {
            ResourcePath = aeosEnergyResourcePath,
            ScatterRadius = aeosEnergyScatterRadius,
            BigEnergyValue = aeosEnergyBigValue
        };
    }

    [Rpc(SendTo.Server)]
    private void SpawnEnergyOnDeathRPC(ushort amount)
    {
        serverIsScoring = false;
        if (amount > 0) Unite.Statistics.MatchStatisticsHooks.RecordEnergyDropped(this, amount);
        AeosEnergyDropper.SpawnDrops(transform.position, amount, GetAeosEnergyDropSettings());
    }

    [Rpc(SendTo.Server)]
    public void AddScoreBoostRPC(ScoreBoost change)
    {
        goalBuffs.Add(change);
        if (change.IsTimed)
        {
            goalBuffsTimers.Add(change.Duration);
        }
        else
        {
            goalBuffsTimers.Add(-1);
        }
    }

    [Rpc(SendTo.Server)]
    public void RemoveScoreBoostWithIDRPC(ushort id)
    {
        for (int i = 0; i < goalBuffs.Count; i++)
        {
            if (goalBuffs[i].ID == id)
            {
                goalBuffs.RemoveAt(i);
                goalBuffsTimers.RemoveAt(i);
                return;
            }
        }
    }

    public List<ScoreBoost> GetScoreBuffs()
    {
        List<ScoreBoost> buffs = new List<ScoreBoost>();
        foreach (ScoreBoost boost in goalBuffs)
        {
            buffs.Add(boost);
        }
        if (pokemon.HasRayquazaShield)
        {
            buffs.Add(new ScoreBoost(RayquazaBuff.ShieldId, ScoreSpeedFactor.Rayquaza, 0, false));
        }
        return buffs;
    }

    [Rpc(SendTo.Everyone)]
    public void SetPlayerVisibilityRPC(bool isVisible)
    {
        vision.IsVisiblyEligible = isVisible;
    }


    private float GetBaseExp()
    {
        switch (pokemon.CurrentLevel)
        {
            case 0:
                return 20;
            case 1:
                return 60;
            case 2:
                return 100;
            case 3:
                return 140;
            case 4:
                return 180;
            case 5:
                return 220;
            case 6:
                return 260;
            case 7:
                return 300;
            case 8:
                return 360;
            case 9:
                return 420;
            case 10:
                return 480;
            case 11:
                return 540;
            case 12:
                return 600;
            case 13:
                return 700;
            case 14:
                return 800;
            default:
                return 0;
        }
    }

    public override void OnDestroy()
    {
        if (pokemonLoadHandle.IsValid())
        {
            Addressables.Release(pokemonLoadHandle);
        }
        base.OnDestroy();
    }
}
