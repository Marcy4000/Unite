using JSAM;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Unity.Collections;
using Unity.Netcode;
using Player = Unite.Multiplayer.GameSessionPlayer;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.ResourceManagement.AsyncOperations;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Unite.UI.ControllerNavigation;

public enum DraftPhase : byte { Banning, Picking, Preparation, Starting, Waiting }

public partial class DraftSelectController : NetworkBehaviour
{
    public static DraftSelectController Instance { get; private set; }

    [SerializeField] private int maxBansPerTeam = 2;
    [SerializeField] private DraftPlayerHolder draftPlayerHolderBlue;
    [SerializeField] private DraftPlayerHolder draftPlayerHolderOrange;
    [SerializeField] private DraftTimerUI draftTimerUI;
    [SerializeField] private DraftCharacterSelector draftCharacterSelector;
    [SerializeField] private DraftBansShowcase draftBansShowcase;
    [SerializeField] private DraftPicksShowcaser pickShowcaserBlue, pickShowcaserOrange;
    [SerializeField] private DraftSwitchController switchController;
    [SerializeField] private Button confirmButton, switchButton, battlePrepButton, banRequestButton;
    [SerializeField] private GameObject background;
    [SerializeField] private Transform pokemonSpawnPoint;
    [SerializeField] private TrainerModel trainerModel;
    [SerializeField] private PkmnListSideInfo pkmnListSideInfo;

    [Space]
    [SerializeField] private Transform allyBanHolder, enemyBanHolder;
    [SerializeField] private GameObject banIconPrefab;

    private GameObject currentPokemon;
    private AsyncOperationHandle<GameObject> characterSelectModelHandle;

    private int currentAllyBanIndex = 0;
    private int currentEnemyBanIndex = 0;

    private List<Player> blueTeamPlayers;
    private List<Player> orangeTeamPlayers;

    private List<Player> AllyTeamPlayers => LobbyController.Instance.GetLocalPlayerTeam() == Team.Orange ? orangeTeamPlayers : blueTeamPlayers;
    private List<Player> EnemyTeamPlayers => LobbyController.Instance.GetLocalPlayerTeam() == Team.Orange ? blueTeamPlayers : orangeTeamPlayers;

    // Network-synced variables
    private NetworkVariable<DraftPhase> currentDraftPhase = new NetworkVariable<DraftPhase>(DraftPhase.Waiting);
    private NetworkVariable<int> currentTurnIndex = new NetworkVariable<int>(0);
    private NetworkVariable<float> draftTimer = new NetworkVariable<float>(0f);

    private NetworkList<FixedString32Bytes> playerIDs;
    private NetworkList<byte> playerStates;
    private NetworkList<short> bannedCharacters;


    public NetworkList<short> BannedCharacters => bannedCharacters;

    public event Action<DraftPhase> OnPhaseChanged;
    public event Action<string, int> OnPlayerConfirmed;

    private void Awake()
    {
        playerIDs = new NetworkList<FixedString32Bytes>();
        playerStates = new NetworkList<byte>();
        bannedCharacters = new NetworkList<short>();

        Instance = this;
    }

    public override void OnNetworkSpawn()
    {
        if (IsServer) LobbyController.Instance.BotRoster?.BeginBotDraft();
        blueTeamPlayers = LobbyController.Instance.GetTeamPlayers(Team.Blue).ToList();
        orangeTeamPlayers = LobbyController.Instance.GetTeamPlayers(Team.Orange).ToList();

        InitializeUI();
        ConfigureControllerScope();

        // Listen for network value changes
        currentDraftPhase.OnValueChanged += OnDraftPhaseChanged;
        currentTurnIndex.OnValueChanged += OnTurnIndexChanged;
        draftTimer.OnValueChanged += UpdateTimerUI;
        playerStates.OnListChanged += OnPlayerStatesChanged;
        bannedCharacters.OnListChanged += (listEvent) => { draftCharacterSelector.UpdateUnavailablePokemons(); };
        LobbyController.Instance.onPlayerDataChanged += OnSessionPlayerDataChanged;

        if (IsServer)
        {
            InitializePlayerStates();
        }

        if (IsClient && !LobbyController.Instance.IsLocalSpectator)
        {
            LobbyController.Instance.ChangePlayerCharacter(-1);
            trainerModel.InitializeClothes(PlayerClothesInfo.Deserialize(LobbyController.Instance.Player.Data["ClothingInfo"].Value));
        }

        if (!LobbyController.Instance.IsLocalSpectator)
        {
            switchController.Initialize(draftPlayerHolderBlue.PlayerIcons);
            switchController.OnCharacterChanged += (characterID) =>
            {
                SpawnPokemon(CharactersList.Instance.GetCharacterFromID(characterID));
                UpdateHoveredSelectedCharacterRPC(LobbyController.Instance.Player.Id, characterID);
            };
        }
        else SpectatorSelectionOverlay.Show(this);

        AudioManager.StopAllMusic();
        AudioManager.PlayMusic(DefaultAudioMusic.ChoosePokemon);

        LoadingScreen.Instance.HideGameBeginScreen();
    }

    private void OnEnable()
    {
        NetworkManager.Singleton.SceneManager.OnLoadEventCompleted += HandleSceneLoaded;
    }

    private void OnDisable()
    {
        ClearPokemonPreview();
        if (NetworkManager.Singleton != null && NetworkManager.Singleton.SceneManager != null)
            NetworkManager.Singleton.SceneManager.OnLoadEventCompleted -= HandleSceneLoaded;
        if (LobbyController.Instance != null)
            LobbyController.Instance.onPlayerDataChanged -= OnSessionPlayerDataChanged;
    }

    private readonly Dictionary<string, short> selectedCharacters = new Dictionary<string, short>();
    private readonly Dictionary<string, short> spectatorCharacters = new();
    private readonly Dictionary<string, short> spectatorBanCandidates = new();
    private readonly Dictionary<Team, List<short>> spectatorBans = new();
    public float SpectatorTimeRemaining => draftTimer.Value;
    public int SpectatorMaxBans => maxBansPerTeam;
    public bool SpectatorIsBanning => currentDraftPhase.Value == DraftPhase.Banning;
    public Team SpectatorActiveTeam => currentDraftPhase.Value == DraftPhase.Banning || currentDraftPhase.Value == DraftPhase.Picking
        ? (Unite.Multiplayer.DraftTurnRules.IsBlueTurn(currentTurnIndex.Value) ? Team.Blue : Team.Orange) : Team.Neutral;
    public string SpectatorPhaseMessage => currentDraftPhase.Value switch
    {
        DraftPhase.Banning => SpectatorActiveTeam + " team banning",
        DraftPhase.Picking => SpectatorActiveTeam + " team picking",
        DraftPhase.Preparation => "Final preparations",
        DraftPhase.Starting => "Starting match",
        _ => "Waiting for players"
    };
    public IEnumerable<short> GetSpectatorBans(Team team) => spectatorBans.TryGetValue(team, out var list) ? list : Enumerable.Empty<short>();
    public short GetSpectatorCharacter(string id)
    {
        var choices = SpectatorIsBanning ? spectatorBanCandidates : spectatorCharacters;
        return choices.TryGetValue(id, out var character) ? character : (short)-1;
    }
    public bool IsSpectatorActivePlayer(string id) => (currentDraftPhase.Value == DraftPhase.Banning || currentDraftPhase.Value == DraftPhase.Picking) &&
        blueTeamPlayers != null && orangeTeamPlayers != null && IsCurrentPlayerTurn(id);

    public override void OnNetworkDespawn()
    {
        if (LobbyController.Instance != null)
            LobbyController.Instance.onPlayerDataChanged -= OnSessionPlayerDataChanged;
        selectedCharacters.Clear();
        committedDraftPicks.Clear();
        botBanRequests.Clear();
        botTurn = -1;
    }

    private void OnSessionPlayerDataChanged(Player player)
    {
        if (!IsSpawned || !player.Data.TryGetValue("SelectedCharacter", out var property)) return;
        var character = NumberEncoder.FromBase64<short>(property.Value);
        if (selectedCharacters.TryGetValue(player.Id, out var previous) && previous == character) return;
        selectedCharacters[player.Id] = character;
        if (currentDraftPhase.Value == DraftPhase.Preparation && !player.IsSpectator) spectatorCharacters[player.Id] = character;
        draftCharacterSelector.UpdateUnavailablePokemons();
        UpdatePlayerSelectedCharacter(player.Id, character);
    }

    private void HandleSceneLoaded(string sceneName, LoadSceneMode loadSceneMode, List<ulong> clientsCompleted, List<ulong> clientsTimedOut)
    {
        if (sceneName == "DraftSelect")
        {
            if (IsServer)
            {
                StartPhase(DraftPhase.Banning);
            }
            OnTurnIndexChanged(0, 0);
            LoadingScreen.Instance.HideGameBeginScreen();
        }
    }

    private void OnPlayerStatesChanged(NetworkListEvent<byte> listEvent)
    {
        if (listEvent.Type == NetworkListEvent<byte>.EventType.Value)
        {
            UpdateUIForCurrentTurn();
        }
    }

    private void InitializePlayerStates()
    {
        foreach (Player player in AllyTeamPlayers)
        {
            playerIDs.Add(player.Id);
            playerStates.Add((byte)DraftPlayerState.Idle);
        }
        foreach (Player player in EnemyTeamPlayers)
        {
            playerIDs.Add(player.Id);
            playerStates.Add((byte)DraftPlayerState.Idle);
        }
    }

    private void InitializeUI()
    {
        draftCharacterSelector.InitializeUI();
        draftCharacterSelector.OnCharacterSelected += OnCharacterSelected;
        draftCharacterSelector.OnSelectedToggleChanged += UpdateHoveredCharacter;

        draftPlayerHolderBlue.Initialize(AllyTeamPlayers);
        draftPlayerHolderOrange.Initialize(EnemyTeamPlayers);

        switchButton.onClick.AddListener(OnSwitchButtonClicked);
        banRequestButton.onClick.AddListener(OnBanRequestButtonClicked);
        battlePrepButton.gameObject.SetActive(false);
        pkmnListSideInfo.gameObject.SetActive(false);

        for (int i = 0; i < maxBansPerTeam; i++)
        {
            GameObject banIconBlue = Instantiate(banIconPrefab, allyBanHolder);
            GameObject banIconOrange = Instantiate(banIconPrefab, enemyBanHolder);
        }
    }

    private void StartPhase(DraftPhase phase)
    {
        if (!IsServer)
        {
            return;
        }

        // Set the current draft phase
        currentDraftPhase.Value = phase;

        // Reset the turn index to 0 (start with the first player)
        currentTurnIndex.Value = 0;

        // Set the draft timer based on the phase
        draftTimer.Value = GetPhaseTimeLimit(phase);

        // Reset player states based on the phase
        for (int i = 0; i < playerStates.Count; i++)
        {
            playerStates[i] = (byte)DraftPlayerState.Idle;
        }

        string[] selectedPlayers = GetCurrentPlayerIDs().ToArray();

        switch (currentDraftPhase.Value)
        {
            case DraftPhase.Banning:
                List<string> banningPlayerIDs = new List<string>();

                for (int i = 0; i < maxBansPerTeam; i++)
                {
                    if (blueTeamPlayers.Count - 1 - i >= 0 && blueTeamPlayers.Count - 1 - i < blueTeamPlayers.Count)
                        banningPlayerIDs.Add(blueTeamPlayers[blueTeamPlayers.Count - 1 - i].Id);

                    if (orangeTeamPlayers.Count - 1 - i >= 0 && orangeTeamPlayers.Count - 1 - i < orangeTeamPlayers.Count)
                        banningPlayerIDs.Add(orangeTeamPlayers[orangeTeamPlayers.Count - 1 - i].Id);
                }

                foreach (string playerID in banningPlayerIDs)
                {
                    int index = GetPlayerIndex(playerID);
                    if (index != -1)
                    {
                        playerStates[index] = (byte)DraftPlayerState.BanningIdle;
                    }
                }

                foreach (string playerID in selectedPlayers)
                {
                    int index = GetPlayerIndex(playerID);
                    if (index != -1)
                    {
                        playerStates[index] = (byte)DraftPlayerState.Banning;
                    }
                }
                break;
            case DraftPhase.Picking:
                foreach (string playerID in selectedPlayers)
                {
                    int index = GetPlayerIndex(playerID);
                    if (index != -1)
                    {
                        playerStates[index] = (byte)DraftPlayerState.Picking;
                    }
                }
                break;
            case DraftPhase.Preparation:
                for (int i = 0; i < playerStates.Count; i++)
                {
                    playerStates[i] = (byte)DraftPlayerState.Confirmed;
                }
                break;
        }
    }

    // Handle phase changes
    private void OnDraftPhaseChanged(DraftPhase previous, DraftPhase current)
    {
        Debug.Log($"Draft phase changed to {current}");

        if (current == DraftPhase.Picking)
        {
            StartCoroutine(ShowBansWhenUpdated());
        }
        else if (current == DraftPhase.Preparation)
        {
            switchController.SetPrepPhaseSwitch(true);
        }

        UpdateUIForCurrentTurn();
        OnPhaseChanged?.Invoke(current);
    }

    private IEnumerator ShowBansWhenUpdated()
    {
        int totalBansRequired = Mathf.Min(blueTeamPlayers.Count, maxBansPerTeam) +
                                Mathf.Min(orangeTeamPlayers.Count, maxBansPerTeam);

        while (bannedCharacters.Count < totalBansRequired)
        {
            yield return null;
        }

        List<CharacterInfo> bannedCharactersInfo = new List<CharacterInfo>();
        foreach (short bannedCharacter in bannedCharacters)
        {
            bannedCharactersInfo.Add(CharactersList.Instance.GetCharacterFromID(bannedCharacter));
        }

        draftBansShowcase.ShowBans(bannedCharactersInfo);
    }

    private void OnTurnIndexChanged(int previous, int current)
    {
        UpdateUIForCurrentTurn();

        switchButton.interactable = true;

        switch (currentDraftPhase.Value)
        {
            case DraftPhase.Banning:

                if ((current % 2 == 0) == (LobbyController.Instance.GetLocalPlayerTeam() == Team.Blue))
                {
                    draftTimerUI.DoFadeIn(0);
                    draftTimerUI.UpdateMessage("Your team is banning");
                }
                else
                {
                    draftTimerUI.DoFadeIn(1);
                    draftTimerUI.UpdateMessage("The opponent team is banning");
                }
                break;
            case DraftPhase.Picking:
                if ((current % 2 == 0) == (LobbyController.Instance.GetLocalPlayerTeam() == Team.Blue))
                {
                    draftTimerUI.DoFadeIn(0);
                    draftTimerUI.UpdateMessage("Your team is picking pokemon");
                }
                else
                {
                    draftTimerUI.DoFadeIn(1);
                    draftTimerUI.UpdateMessage("The opponent team is picking pokemon");
                }
                break;
            case DraftPhase.Preparation:
                draftTimerUI.DoFadeIn(2);
                draftTimerUI.UpdateMessage("Final Preparations");
                break;
        }
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    private void ConfirmSelectionRPC(string playerID, int selectedCharacter, RpcParams rpcParams = default)
    {
        if (rpcParams.Receive.SenderClientId != Unity.Netcode.NetworkManager.ServerClientId)
        {
            var sender = LobbyController.Instance.PlayerNetworkManagers.Find(manager => manager != null && manager.OwnerClientId == rpcParams.Receive.SenderClientId);
            if (sender?.LocalPlayer?.Id != playerID) return;
        }
        int index = GetPlayerIndex(playerID);
        if (index == -1)
        {
            Debug.LogWarning($"PlayerID {playerID} not found in player list.");
            return;
        }

        string[] currentPlayers = GetCurrentPlayerIDs().ToArray();
        if (!currentPlayers.Contains(playerID))
        {
            Debug.LogWarning($"PlayerID {playerID} is not in the current player list.");
            return;
        }
        if (playerStates[index] == (byte)DraftPlayerState.Confirmed || playerStates[index] == (byte)DraftPlayerState.BanningConfirmed) return;
        if (currentDraftPhase.Value != DraftPhase.Banning && currentDraftPhase.Value != DraftPhase.Picking) return;
        if (selectedCharacter >= CharactersList.Instance.Characters.Length || selectedCharacter < -1 ||
            (selectedCharacter >= 0 && (CharactersList.Instance.GetCharacterFromID((short)selectedCharacter).Hidden || UnavailableDraftPicks().Contains((short)selectedCharacter)))) return;

        if (currentDraftPhase.Value == DraftPhase.Banning)
        {
            playerStates[index] = (byte)DraftPlayerState.BanningConfirmed; // Update state after banning
            bannedCharacters.Add((short)selectedCharacter);
        }
        else if (currentDraftPhase.Value == DraftPhase.Picking)
        {
            if (selectedCharacter < 0) return;
            committedDraftPicks[playerID] = (short)selectedCharacter;
            if (LobbyController.Instance.BotRoster?.HasBots == true) LobbyController.Instance.BotRoster.CommitDraftPick(playerID, (short)selectedCharacter);
            playerStates[index] = (byte)DraftPlayerState.Confirmed; // Update state after picking
        }

        HandlePlayerConfirmationRPC(playerID, selectedCharacter, currentDraftPhase.Value == DraftPhase.Banning);

        ProgressTurn();
    }

    [Rpc(SendTo.Everyone)]
    private void HandlePlayerConfirmationRPC(string playerID, int selectedCharacter, bool isBan)
    {
        if (isBan)
        {
            spectatorBanCandidates[playerID] = (short)selectedCharacter;
            var player = LobbyController.Instance.GetPlayerByID(playerID);
            if (player != null)
            {
                var team = TeamMember.GetTeamFromString(player.Data["PlayerTeam"].Value);
                if (!spectatorBans.TryGetValue(team, out var list)) spectatorBans[team] = list = new List<short>();
                list.Add((short)selectedCharacter);
            }
        }
        else spectatorCharacters[playerID] = (short)selectedCharacter;
        if (!isBan) UpdatePlayerSelectedCharacter(playerID, (short)selectedCharacter);
        // Notify clients and progress
        OnPlayerConfirmed?.Invoke(playerID, selectedCharacter);

        if (IsClient)
        {
            if (LobbyController.Instance.Player.Id == playerID && !isBan)
            {
                CharacterInfo selectedCharacterInfo = CharactersList.Instance.Characters[selectedCharacter];
                LobbyController.Instance.ChangePlayerCharacter((short)selectedCharacter);
                SpawnPokemon(selectedCharacterInfo);
                draftCharacterSelector.gameObject.SetActive(false);
                confirmButton.gameObject.SetActive(false);
                switchButton.gameObject.SetActive(false);
                banRequestButton.gameObject.SetActive(false);
                battlePrepButton.gameObject.SetActive(true);
                pkmnListSideInfo.gameObject.SetActive(true);
                pkmnListSideInfo.SetPokemonInfo(selectedCharacterInfo);
            }
            else if (isBan)
            {
                bool isAllyBan = AllyTeamPlayers.Any(player => player.Id == playerID);

                if (isAllyBan)
                {
                    Transform banHolder = allyBanHolder.GetChild(currentAllyBanIndex);
                    banHolder.GetComponent<DraftBanHolder>().SetBanIcon(CharactersList.Instance.GetCharacterFromID((short)selectedCharacter));
                    currentAllyBanIndex++;
                }
                else
                {
                    Transform banHolder = enemyBanHolder.GetChild(currentEnemyBanIndex);
                    banHolder.GetComponent<DraftBanHolder>().SetBanIcon(CharactersList.Instance.GetCharacterFromID((short)selectedCharacter));
                    currentEnemyBanIndex++;
                }
            }

            if (!isBan)
            {
                if (IsPlayerOnYourTeam(playerID))
                {
                    pickShowcaserBlue.AddPickToShow(CharactersList.Instance.GetCharacterFromID((short)selectedCharacter));
                }
                else
                {
                    pickShowcaserOrange.AddPickToShow(CharactersList.Instance.GetCharacterFromID((short)selectedCharacter));
                }
            }
        }
    }

    private void ProgressTurn()
    {
        if (!IsServer)
        {
            return;
        }

        List<string> currentTurnPlayers = GetCurrentPlayerIDs();
        foreach (string playerID in currentTurnPlayers)
        {
            int index = GetPlayerIndex(playerID);
            if (index != -1 && playerStates[index] != (byte)DraftPlayerState.Confirmed && playerStates[index] != (byte)DraftPlayerState.BanningConfirmed)
            {
                return; // Wait for both players to confirm their picks
            }
        }

        // Progress the turn once both players have confirmed
        currentTurnIndex.Value += 1;

        draftTimer.Value = GetPhaseTimeLimit(currentDraftPhase.Value);

        if (currentDraftPhase.Value == DraftPhase.Picking)
        {
            ShowTeamPicksRPC((currentTurnIndex.Value - 1) % 2 != 0, currentTurnPlayers.Count);
        }

        if (IsPhaseComplete())
        {
            if (currentDraftPhase.Value == DraftPhase.Banning)
            {
                StartPhase(DraftPhase.Picking);
            }
            else if (currentDraftPhase.Value == DraftPhase.Picking)
            {
                StartPhase(DraftPhase.Preparation);
            }
            else
            {
                StartMatch();
            }
        }
        else
        {
            UpdatePlayerStates();
        }
    }

    private void UpdatePlayerStates()
    {
        if (!IsServer)
        {
            return;
        }

        string[] selectedPlayers = GetCurrentPlayerIDs().ToArray();

        switch (currentDraftPhase.Value)
        {
            case DraftPhase.Banning:
                foreach (string playerID in selectedPlayers)
                {
                    int index = GetPlayerIndex(playerID);
                    if (index != -1)
                    {
                        playerStates[index] = (byte)DraftPlayerState.Banning;
                    }
                }
                break;
            case DraftPhase.Picking:
                foreach (string playerID in selectedPlayers)
                {
                    int index = GetPlayerIndex(playerID);
                    if (index != -1)
                    {
                        playerStates[index] = (byte)DraftPlayerState.Picking;
                    }
                }
                break;
        }
    }

    private bool IsPhaseComplete()
    {
        int totalTurns;

        if (currentDraftPhase.Value == DraftPhase.Banning)
        {
            // Calculate total bans based on actual team sizes
            int blueTeamBans = Mathf.Min(blueTeamPlayers.Count, maxBansPerTeam);
            int orangeTeamBans = Mathf.Min(orangeTeamPlayers.Count, maxBansPerTeam);

            // Total turns is the sum of bans from both teams
            totalTurns = blueTeamBans + orangeTeamBans;
        }
        else
        {
            // Picking phase logic: total turns is the sum of both team sizes
            totalTurns = Unite.Multiplayer.DraftTurnRules.PickTurns(blueTeamPlayers.Count, orangeTeamPlayers.Count);
        }

        // Check if the current turn index has reached or exceeded the total turns
        return currentTurnIndex.Value >= totalTurns;
    }

    private bool IsPhaseComplete(int currentTurn)
    {
        int totalTurns;

        if (currentDraftPhase.Value == DraftPhase.Banning)
        {
            // Calculate total bans based on actual team sizes
            int blueTeamBans = Mathf.Min(blueTeamPlayers.Count, maxBansPerTeam);
            int orangeTeamBans = Mathf.Min(orangeTeamPlayers.Count, maxBansPerTeam);

            // Total turns is the sum of bans from both teams
            totalTurns = blueTeamBans + orangeTeamBans;
        }
        else
        {
            // Picking phase logic: total turns is the sum of both team sizes
            totalTurns = Unite.Multiplayer.DraftTurnRules.PickTurns(blueTeamPlayers.Count, orangeTeamPlayers.Count);
        }

        // Check if the current turn index has reached or exceeded the total turns
        return currentTurn >= totalTurns;
    }

    private bool IsCurrentPlayerTurn(string playerID)
    {
        return GetCurrentPlayerIDs().Contains(playerID);
    }

    private int GetPlayerIndex(string playerID)
    {
        return playerIDs.IndexOf(playerID);
    }

    private List<string> GetCurrentPlayerIDs()
    {
        if (currentDraftPhase.Value == DraftPhase.Banning)
        {
            return new List<string> { GetBanTurnPlayer() };
        }
        else if (currentDraftPhase.Value == DraftPhase.Picking)
        {
            return GetPickTurnPlayers();
        }

        return new List<string>();
    }

    private void UpdateUIForCurrentTurn()
    {
        // Update the client UI for the current player's turn
        UpdatePlayerIcons();
        if (LobbyController.Instance.IsLocalSpectator) return;

        bool isCurrentPlayer = IsCurrentPlayerTurn(LobbyController.Instance.Player.Id);
        int localPlayerIndex = GetPlayerIndex(LobbyController.Instance.Player.Id);
        DraftPlayerState currentPlayerState = localPlayerIndex >= 0 && localPlayerIndex < playerStates.Count
            ? (DraftPlayerState)playerStates[localPlayerIndex] : DraftPlayerState.Idle;
        bool isSelecting = currentDraftPhase.Value == DraftPhase.Banning || currentDraftPhase.Value == DraftPhase.Picking;
        bool hasPicked = currentDraftPhase.Value == DraftPhase.Preparation ||
            (currentDraftPhase.Value == DraftPhase.Picking && currentPlayerState == DraftPlayerState.Confirmed);
        draftCharacterSelector.gameObject.SetActive(isSelecting && !hasPicked);
        battlePrepButton.gameObject.SetActive(hasPicked);
        pkmnListSideInfo.gameObject.SetActive(hasPicked);
        confirmButton.gameObject.SetActive(isCurrentPlayer && currentDraftPhase.Value != DraftPhase.Preparation && (currentPlayerState == DraftPlayerState.Banning || currentPlayerState == DraftPlayerState.Picking));
        switchButton.gameObject.SetActive(!isCurrentPlayer && currentDraftPhase.Value == DraftPhase.Picking && !hasPicked && IsLocalTeamTurn());
        banRequestButton.gameObject.SetActive(!isCurrentPlayer && currentDraftPhase.Value == DraftPhase.Banning && IsLocalTeamTurn());
    }

    private float GetPhaseTimeLimit(DraftPhase phase)
    {
        return phase switch
        {
            DraftPhase.Banning => 20f,
            DraftPhase.Picking => 25f,
            DraftPhase.Preparation => 30f,
            _ => 0f,
        };
    }

    private void UpdateTimerUI(float previousValue, float newValue)
    {
        if (!LobbyController.Instance.IsLocalSpectator) draftTimerUI.UpdateTimer(newValue);
    }

    private void UpdatePlayerIcons()
    {
        for (int i = 0; i < playerIDs.Count; i++)
        {
            string playerID = playerIDs[i].ToString();
            DraftPlayerState state = (DraftPlayerState)playerStates[i];

            foreach (var playerIcon in draftPlayerHolderBlue.PlayerIcons)
            {
                if (playerIcon.AssignedPlayer.Id == playerID)
                {
                    playerIcon.UpdateIconState(state);
                    break;
                }
            }

            foreach (var playerIcon in draftPlayerHolderOrange.PlayerIcons)
            {
                if (playerIcon.AssignedPlayer.Id == playerID)
                {
                    playerIcon.UpdateIconState(state);
                    break;
                }
            }
        }
    }

    private void StartMatch()
    {
        if (LobbyController.Instance.BotRoster?.HasBots == true &&
            (committedDraftPicks.Count != LobbyController.Instance.Combatants.Count() ||
             committedDraftPicks.Values.Distinct().Count() != committedDraftPicks.Count))
        {
            AbortExhaustedBotDraft(); return;
        }
        Debug.Log("Draft phase complete! Starting match...");
        GetComponent<LaneSelectionNetwork>()?.StopSelection();
        ShowLoadingScreenRpc();
        LobbyController.Instance.LoadGameMap();
    }

    [Rpc(SendTo.ClientsAndHost)]
    private void ShowLoadingScreenRpc()
    {
        GetComponent<LaneSelectionNetwork>()?.StopSelection();
        AudioManager.StopMusic(DefaultAudioMusic.ChoosePokemon);
        AudioManager.PlayMusic(DefaultAudioMusic.LoadingTheme, true);
        AudioManager.PlaySound(DefaultAudioSounds.Play_Load17051302578487348);
        LoadingScreen.Instance.ShowMatchLoadingScreen();

        ClearPokemonPreview();
    }

    private void Update()
    {
        if (IsServer && currentDraftPhase.Value == DraftPhase.Picking)
        {
            int turn = currentTurnIndex.Value;
            int size = Unite.Multiplayer.DraftTurnRules.IsBlueTurn(turn) ? blueTeamPlayers.Count : orangeTeamPlayers.Count;
            if (Unite.Multiplayer.DraftTurnRules.PickCount(size, turn) == 0) { ProgressTurn(); return; }
        }
        TickDraftBots();
        if (IsServer && draftTimer.Value > 0)
        {
            draftTimer.Value = Mathf.Max(0f, draftTimer.Value - Time.unscaledDeltaTime);
        }

        if (draftTimer.Value <= 0 && IsServer)
        {
            if (currentDraftPhase.Value == DraftPhase.Banning || currentDraftPhase.Value == DraftPhase.Picking)
            {
                HandleTimeout();
            }
            else if (currentDraftPhase.Value == DraftPhase.Preparation)
            {
                currentDraftPhase.Value = DraftPhase.Starting;
                StartMatch();
            }
        }
    }

    private void HandleTimeout()
    {
        // Get the current player IDs (since there can be two players picking)
        List<string> currentPlayerIDs = GetCurrentPlayerIDs();

        foreach (string playerID in currentPlayerIDs)
        {
            int playerIndex = GetPlayerIndex(playerID);

            // If the player hasn't confirmed, auto-confirm the selection
            if (playerIndex != -1 && playerStates[playerIndex] != (byte)DraftPlayerState.Confirmed && playerStates[playerIndex] != (byte)DraftPlayerState.BanningConfirmed)
            {
                if (LobbyController.Instance.GetPlayerByID(playerID)?.IsBot == true)
                {
                    short choice = currentDraftPhase.Value == DraftPhase.Banning ? (short)-1 : LobbyController.Instance.BotRoster.ChooseDraftCharacter(UnavailableDraftPicks());
                    if (currentDraftPhase.Value == DraftPhase.Picking && choice < 0) { AbortExhaustedBotDraft(); return; }
                    ConfirmSelectionRPC(playerID, choice);
                    continue;
                }
                // Auto-confirm the current selection or perform other timeout actions
                bool isPlayerOrangeTeam = !IsPlayerOnYourTeam(playerID);

                DraftPlayerIcon playerIcon = isPlayerOrangeTeam
                    ? draftPlayerHolderOrange.PlayerIcons.First(icon => icon.AssignedPlayer.Id == playerID)
                    : draftPlayerHolderBlue.PlayerIcons.First(icon => icon.AssignedPlayer.Id == playerID);

                CharacterInfo selectedCharacter = currentDraftPhase.Value == DraftPhase.Banning ? playerIcon.BannedCharacter : playerIcon.SelectedCharacter;
                short selectedCharacterID = selectedCharacter != null ? CharactersList.Instance.GetCharacterID(selectedCharacter) : (short)-1;
                if (selectedCharacterID >= 0 && UnavailableDraftPicks().Contains(selectedCharacterID)) selectedCharacterID = -1;
                if (currentDraftPhase.Value == DraftPhase.Picking && selectedCharacterID < 0)
                {
                    selectedCharacterID = CharactersList.Instance.GetCharacterID(GetRandomValidCharacter());
                    if (selectedCharacterID < 0) { AbortExhaustedBotDraft(); return; }
                }
                ConfirmSelectionRPC(playerID, selectedCharacterID);
            }
        }
    }

    private CharacterInfo GetRandomValidCharacter()
    {
        var unavailable = UnavailableDraftPicks();
        var fallbackPool = LobbyController.Instance.BotRoster?.HasBots == true ? LobbyController.Instance.BotRoster.SupportedBotCharacters() : null;
        var available = CharactersList.Instance.Characters.Where(character => character != null && !character.Hidden &&
            !unavailable.Contains(CharactersList.Instance.GetCharacterID(character)) &&
            (fallbackPool == null || fallbackPool.Contains(CharactersList.Instance.GetCharacterID(character)))).ToArray();
        return available.Length == 0 ? null : available[UnityEngine.Random.Range(0, available.Length)];
    }

    private List<string> GetPickTurnPlayers()
    {
        var players = new List<string>();
        int turn = currentTurnIndex.Value;
        var team = Unite.Multiplayer.DraftTurnRules.IsBlueTurn(turn) ? blueTeamPlayers : orangeTeamPlayers;
        int start = Unite.Multiplayer.DraftTurnRules.PickStart(turn);
        int count = Unite.Multiplayer.DraftTurnRules.PickCount(team.Count, turn);
        for (int i = 0; i < count; i++) players.Add(team[start + i].Id);
        return players;
    }

    private string GetBanTurnPlayer()
    {
        int playerIndex = (maxBansPerTeam * 2) - 1 - currentTurnIndex.Value;
        if (playerIndex % 2 == 0)
        {
            return orangeTeamPlayers[orangeTeamPlayers.Count - 1 - playerIndex / 2].Id;
        }
        else
        {
            return blueTeamPlayers[blueTeamPlayers.Count - 1 - playerIndex / 2].Id;
        }
    }

    private void OnCharacterSelected(CharacterInfo info)
    {
        if (LobbyController.Instance.IsLocalSpectator) return;
        string playerID = LobbyController.Instance.Player.Id;
        int selectedCharacter = CharactersList.Instance.GetCharacterID(info);

        if (IsCurrentPlayerTurn(playerID))
        {
            // Send selection to the server for validation and progression
            ConfirmSelectionRPC(playerID, selectedCharacter);
        }
    }

    private void OnSwitchButtonClicked()
    {
        if (IsLocalTeamTurn() && !IsCurrentPlayerTurn(LobbyController.Instance.Player.Id))
        {
            ShowRequestRPC(LobbyController.Instance.Player.Id, CharactersList.Instance.GetCharacterID(draftCharacterSelector.HoveredCharacter), false);
            switchButton.interactable = false;
        }
    }

    private void OnBanRequestButtonClicked()
    {
        if (IsLocalTeamTurn() && !IsCurrentPlayerTurn(LobbyController.Instance.Player.Id))
        {
            SubmitBanRequestRpc(CharactersList.Instance.GetCharacterID(draftCharacterSelector.HoveredCharacter));
            StartCoroutine(BanRequestCooldown());
        }
    }

    private void UpdateHoveredCharacter()
    {
        if (LobbyController.Instance.IsLocalSpectator) return;
        if (currentDraftPhase.Value == DraftPhase.Banning)
        {
            if (!IsCurrentPlayerTurn(LobbyController.Instance.Player.Id))
            {
                return;
            }

            UpdateHoveredBanCharacterRPC(LobbyController.Instance.Player.Id, CharactersList.Instance.GetCharacterID(draftCharacterSelector.HoveredCharacter));
        }
        else if (currentDraftPhase.Value == DraftPhase.Picking)
        {
            if (playerStates[GetPlayerIndex(LobbyController.Instance.Player.Id)] == (byte)DraftPlayerState.Confirmed)
            {
                return;
            }

            UpdateHoveredSelectedCharacterRPC(LobbyController.Instance.Player.Id, CharactersList.Instance.GetCharacterID(draftCharacterSelector.HoveredCharacter));
        }
    }

    [Rpc(SendTo.Everyone)]
    private void UpdateHoveredBanCharacterRPC(string playerID, short selectedCharacter, RpcParams rpcParams = default)
    {
        if (!ValidDraftPresentationSender(playerID, rpcParams.Receive.SenderClientId)) return;
        spectatorBanCandidates[playerID] = selectedCharacter;
        foreach (var playerIcon in draftPlayerHolderBlue.PlayerIcons)
        {
            if (playerIcon.AssignedPlayer.Id == playerID)
            {
                playerIcon.UpdateBannedCharacter(CharactersList.Instance.GetCharacterFromID(selectedCharacter));
                break;
            }
        }

        foreach (var playerIcon in draftPlayerHolderOrange.PlayerIcons)
        {
            if (playerIcon.AssignedPlayer.Id == playerID)
            {
                playerIcon.UpdateBannedCharacter(CharactersList.Instance.GetCharacterFromID(selectedCharacter));
                break;
            }
        }
    }

    [Rpc(SendTo.Everyone)]
    private void UpdateHoveredSelectedCharacterRPC(string playerID, short selectedCharacter, RpcParams rpcParams = default)
    {
        if (!ValidDraftPresentationSender(playerID, rpcParams.Receive.SenderClientId)) return;
        spectatorCharacters[playerID] = selectedCharacter;
        foreach (var playerIcon in draftPlayerHolderBlue.PlayerIcons)
        {
            if (playerIcon.AssignedPlayer.Id == playerID)
            {
                playerIcon.UpdateSelectedCharacter(CharactersList.Instance.GetCharacterFromID(selectedCharacter));
                break;
            }
        }

        if (!IsPlayerOnYourTeam(playerID) && playerStates[GetPlayerIndex(playerID)] == (byte)DraftPlayerState.Picking)
        {
            foreach (var playerIcon in draftPlayerHolderOrange.PlayerIcons)
            {
                if (playerIcon.AssignedPlayer.Id == playerID)
                {
                    playerIcon.UpdateSelectedCharacter(CharactersList.Instance.GetCharacterFromID(selectedCharacter));
                    break;
                }
            }
        }
    }

    [Rpc(SendTo.ClientsAndHost)]
    private void ShowTeamPicksRPC(bool orangeTeam, int expectedPicks)
    {
        bool isLocalTeamTurn = (LobbyController.Instance.GetLocalPlayerTeam() == Team.Orange) == orangeTeam;

        if (isLocalTeamTurn)
        {
            StartCoroutine(ShowTeamPicks(pickShowcaserBlue, expectedPicks));
        }
        else
        {
            StartCoroutine(ShowTeamPicks(pickShowcaserOrange, expectedPicks));
        }
    }

    private IEnumerator ShowTeamPicks(DraftPicksShowcaser pickShowcaser, int expectedPicks)
    {
        while (pickShowcaser.PicksToShowCount < expectedPicks)
        {
            yield return null;
        }

        pickShowcaser.ShowPicks();
    }

    private void UpdatePlayerSelectedCharacter(string playerID, short selectedCharacter)
    {
        foreach (var playerIcon in draftPlayerHolderBlue.PlayerIcons)
        {
            if (playerIcon.AssignedPlayer.Id == playerID)
            {
                playerIcon.UpdateSelectedCharacter(CharactersList.Instance.GetCharacterFromID(selectedCharacter));
                break;
            }
        }

        foreach (var playerIcon in draftPlayerHolderOrange.PlayerIcons)
        {
            if (playerIcon.AssignedPlayer.Id == playerID)
            {
                playerIcon.UpdateSelectedCharacter(CharactersList.Instance.GetCharacterFromID(selectedCharacter));
                break;
            }
        }
    }

    private bool IsPlayerOnYourTeam(string playerID)
    {
        return AllyTeamPlayers.Any(player => player.Id == playerID);
    }

    private bool IsLocalTeamTurn()
    {
        return currentTurnIndex.Value % 2 == 0 == (LobbyController.Instance.GetLocalPlayerTeam() == Team.Blue);
    }

    private bool IsLocalTeamTurn(int currentTurn)
    {
        return currentTurn % 2 == 0 == (LobbyController.Instance.GetLocalPlayerTeam() == Team.Blue);
    }

    private void SpawnPokemon(CharacterInfo character)
    {
        if (character == null)
        {
            return;
        }

        ClearPokemonPreview();

        background.SetActive(true);

        characterSelectModelHandle = Addressables.LoadAssetAsync<GameObject>(character.model);
        characterSelectModelHandle.Completed += OnCharacterSelectModelLoaded;
    }

    private bool ValidDraftPresentationSender(string playerID, ulong senderID)
    {
        if (LobbyController.Instance.GetPlayerByID(playerID)?.IsSpectator != false) return false;
        if (senderID == Unity.Netcode.NetworkManager.ServerClientId) return true;
        var sender = LobbyController.Instance.PlayerNetworkManagers.Find(manager => manager != null && manager.IsSpawned && manager.OwnerClientId == senderID);
        return sender != null && !sender.IsSpectator && sender.LocalPlayer?.Id == playerID;
    }

    private void ClearPokemonPreview()
    {
        if (currentPokemon != null)
        {
            Destroy(currentPokemon);
            currentPokemon = null;
        }

        // Releasing a pending load does not cancel its completion callback.
        if (characterSelectModelHandle.IsValid())
        {
            var handle = characterSelectModelHandle;
            characterSelectModelHandle = default;
            handle.Completed -= OnCharacterSelectModelLoaded;
            Addressables.Release(handle);
        }
    }

    private void OnCharacterSelectModelLoaded(AsyncOperationHandle<GameObject> obj)
    {
        if (!characterSelectModelHandle.IsValid() || !obj.IsValid() || !obj.Equals(characterSelectModelHandle))
        {
            return;
        }

        if (obj.Status == AsyncOperationStatus.Succeeded)
        {
            currentPokemon = Instantiate(obj.Result, pokemonSpawnPoint);
            background.SetActive(false);
        }
        else
        {
            Debug.LogError("Failed to load asset.");
        }
    }

    [Rpc(SendTo.ClientsAndHost)]
    private void ShowRequestRPC(string playerID, short selectedCharacter, bool banRequest)
    {
        if (AllyTeamPlayers.Any(player => player.Id == playerID))
        {
            foreach (var playerIcon in draftPlayerHolderBlue.PlayerIcons)
            {
                if (playerIcon.AssignedPlayer.Id == playerID)
                {
                    CharacterInfo character = CharactersList.Instance.GetCharacterFromID(selectedCharacter);
                    playerIcon.ShowRequest(character, banRequest);
                    break;
                }
            }
        }
    }

    private IEnumerator BanRequestCooldown()
    {
        banRequestButton.interactable = false;

        yield return new WaitForSeconds(10f);

        banRequestButton.interactable = true;
    }

    private void ConfigureControllerScope()
    {
        var host = background != null ? background : gameObject;
        var scope = host.GetComponent<ControllerMenuScope>();
        if (scope == null)
        {
            scope = host.AddComponent<ControllerMenuScope>();
            scope.Configure(name: "DraftSelect", scopePriority: 0, showCancel: false, handleCancel: false);
        }

        if (scope.ShouldUseCodeFallbackActions())
        {
            scope.SetRuntimeButtonAction(ControllerPromptButton.Plus, "Confirm", confirmButton, promptOrder: 15);
            scope.SetRuntimeButtonAction(ControllerPromptButton.ActionX, "Battle Prep", battlePrepButton, promptOrder: 30);
            scope.SetRuntimeButtonAction(ControllerPromptButton.ActionY, "Switch", switchButton, promptOrder: 40);
            scope.SetRuntimeButtonAction(ControllerPromptButton.RightBumper, "Recommend Ban", banRequestButton, promptOrder: 45);
        }

        var lanePicker = FindFirstObjectByType<LanePickerUI>(FindObjectsInactive.Include);
        if (lanePicker != null)
        {
            if (scope.ShouldUseCodeFallbackActions())
            {
                scope.SetRuntimeAction(ControllerPromptButton.Minus, "Choose Path", () => lanePicker.Open(),
                    () => lanePicker.CanOpenPicker, promptOrder: 50);
            }
            lanePicker.RegisterOpenButtonsAsControllerOnly(scope);
        }
    }
}