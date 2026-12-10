using System.Collections.Generic;
using System.Linq;
using TMPro;
using Unity.Netcode;
using Player = Unite.Multiplayer.GameSessionPlayer;
using UnityEngine;
using UnityEngine.SceneManagement;
using JSAM;
using UnityEngine.ResourceManagement.AsyncOperations;
using UnityEngine.AddressableAssets;
using DG.Tweening;
using Unite.UI.ControllerNavigation;
using UnityEngine.UI;
using UnityEngine.TextCore.Text;

public enum CharacterSelectPhase : byte { Selection, Preview }

public class CharacterSelectController : NetworkBehaviour
{
#if DEVELOPMENT_BUILD || UNITY_EDITOR
    private const float SELECTION_TIME = 10f;
    private const float PREVIEW_TIME = 5f;
#else
    private const float SELECTION_TIME = 30f;
    private const float PREVIEW_TIME = 20f;
#endif
    private const bool ALLOW_DUPLICATE_CHARACTERS = false;

    [SerializeField] private GameObject playerIconPrefab;
    [SerializeField] private Transform playerIconsHolder;

    [SerializeField] CharacterSelectorUI characterSelectorUI;

    [SerializeField] private GameObject mainScreen;
    [SerializeField] private PreviewScreenUI previewScreenUI;
    [SerializeField] private PkmnListSideInfo pokemonInfo;

    [SerializeField] private Transform pokemonSpawnPoint;
    private GameObject currentPokemon;

    [SerializeField] private TMP_Text timerText;

    [SerializeField] private TrainerModel trainerModel;

    private NetworkVariable<float> selectionTimer = new NetworkVariable<float>(SELECTION_TIME);
    private NetworkVariable<CharacterSelectPhase> currentPhase = new NetworkVariable<CharacterSelectPhase>(CharacterSelectPhase.Selection);
    private bool isLoading = false;
    private bool startTimer = false;
    private bool hasSelectedCharacter = false;
    private bool skipPreviewPhase = false;

    private int lastValue = 0;
    private short displayedCharacter = -1;
    public float SpectatorTimeRemaining => selectionTimer.Value;
    public bool SpectatorIsPreparation => currentPhase.Value == CharacterSelectPhase.Preview;

    private AsyncOperationHandle<GameObject> characterSelectModelHandle;

    private void OnEnable()
    {
        NetworkManager.Singleton.SceneManager.OnLoadEventCompleted += HandleSceneLoaded;
    }

    private void OnDisable()
    {
        ClearPokemonPreview();
        if (NetworkManager.Singleton != null && NetworkManager.Singleton.SceneManager != null)
            NetworkManager.Singleton.SceneManager.OnLoadEventCompleted -= HandleSceneLoaded;
        if (LobbyController.Instance != null) LobbyController.Instance.onLobbyUpdate -= OnParticipantSelectionChanged;
    }

    private void HandleSceneLoaded(string sceneName, LoadSceneMode loadSceneMode, List<ulong> clientsCompleted, List<ulong> clientsTimedOut)
    {
        if (sceneName == "CharacterSelect")
        {
            if (IsServer)
            {
                selectionTimer.Value = SELECTION_TIME;
                startTimer = true;
                currentPhase.Value = CharacterSelectPhase.Selection;
            }
            LoadingScreen.Instance.HideGameBeginScreen();
        }
    }

    public override void OnNetworkSpawn()
    {
        if (IsServer) LobbyController.Instance.BotRoster?.BeginBotCharacterSelection();
        LobbyController.Instance.onLobbyUpdate += OnParticipantSelectionChanged;
        AudioManager.StopMusic(DefaultAudioMusic.LobbyTheme);
        AudioManager.PlayMusic(DefaultAudioMusic.ChoosePokemon, true);
        skipPreviewPhase = CharactersList.Instance.GetCurrentLobbyMap().customProperties.Find(x => x.HasProperty("skipPreparationPhaseBlind")) != null;

        if (LobbyController.Instance.IsLocalSpectator)
        {
            SpectatorSelectionOverlay.Show(this);
            LoadingScreen.Instance.HideGameBeginScreen();
            return;
        }

        if (IsClient)
        {
            LobbyController.Instance.ChangePlayerCharacter(-1);
        }

        Player[] localTeamPlayers = LobbyController.Instance.GetTeamPlayers(LobbyController.Instance.GetLocalPlayerTeam());
        foreach (var player in localTeamPlayers)
        {
            GameObject playerIcon = Instantiate(playerIconPrefab, playerIconsHolder);
            playerIcon.GetComponent<PlayerSelectionIcon>().Initialize(player);
            if (player.Id == LobbyController.Instance.Player.Id && NumberEncoder.FromBase64<short>(player.Data["SelectedCharacter"].Value) >= 0)
            {
                SpawnPokemon(CharactersList.Instance.GetCharacterFromID(NumberEncoder.FromBase64<short>(player.Data["SelectedCharacter"].Value)));
            }
        }

        List<CharacterSelectIcon> characterSelectIcons = characterSelectorUI.InitializeUI();

        foreach (var icon in characterSelectIcons)
        {
            icon.OnCharacterSelected += ChangeCharacter;
        }

        selectionTimer.OnValueChanged += UpdateTimerText;

        currentPhase.OnValueChanged += (previous, current) =>
        {
            if (current == CharacterSelectPhase.Preview)
            {
                GetComponent<LaneSelectionNetwork>()?.ShowPreparationLayout();
                mainScreen.SetActive(false);
                previewScreenUI.gameObject.SetActive(true);
                previewScreenUI.InitializeUI();
                AudioManager.PlaySound(DefaultAudioSounds.Home_ui_dressingroom);
            }
        };

        mainScreen.SetActive(true);
        previewScreenUI.gameObject.SetActive(false);
        pokemonInfo.gameObject.SetActive(false);

        ConfigureControllerScopes();

        trainerModel.InitializeClothes(PlayerClothesInfo.Deserialize(LobbyController.Instance.Player.Data["ClothingInfo"].Value));

        LoadingScreen.Instance.HideGameBeginScreen();
    }

    private void UpdateTimerText(float previous, float current)
    {
        int time = Mathf.FloorToInt(current);
        if (time < 0)
        {
            time = 0;
        }

        switch (currentPhase.Value)
        {
            case CharacterSelectPhase.Selection:
                timerText.text = time.ToString();

                if (time <= 15 && time != lastValue)
                {
                    timerText.color = new Color(255 / 255f, 111 / 255f, 6 / 255f, 1f);
                    AudioManager.PlaySound(DefaultAudioSounds.Play_UI_Countdown);
                    PlayShadowEffect();
                    PlayPopInAnimation();
                }
                else if (lastValue != time)
                {
                    timerText.color = Color.black;
                }
                break;
            case CharacterSelectPhase.Preview:
                previewScreenUI.UpdateTimerValue(time);
                break;
            default:
                break;
        }

        if (time != lastValue)
        {
            lastValue = time;
        }
    }

    void PlayPopInAnimation()
    {
        timerText.transform.localScale = Vector3.one;

        timerText.transform.DOScale(new Vector3(1.2f, 1.2f, 1.2f), 0.15f)
            .SetEase(Ease.OutBack)
            .OnComplete(() => timerText.transform.DOScale(Vector3.one, 0.1f));
    }

    void PlayShadowEffect()
    {
        TMP_Text shadowText = Instantiate(timerText, timerText.transform.parent);

        shadowText.color = timerText.color;
        shadowText.transform.localScale = timerText.transform.localScale;

        shadowText.transform.DOScale(new Vector3(1.9f, 1.9f, 1.9f), 0.6f);
        shadowText.DOFade(0, 0.6f).OnComplete(() => Destroy(shadowText.gameObject));
    }

    private void Update()
    {
        if (IsServer)
        {
            if (startTimer)
            {
                selectionTimer.Value -= Time.deltaTime;
                if (currentPhase.Value == CharacterSelectPhase.Selection && selectionTimer.Value <= 2f)
                    LobbyController.Instance.BotRoster?.ResolveBotCharacters(true);
                if (selectionTimer.Value <= 0 && !isLoading)
                {
                    switch (currentPhase.Value)
                    {
                        case CharacterSelectPhase.Selection:
                            LobbyController.Instance.BotRoster?.FreezeBotCharacters();
                            if (skipPreviewPhase)
                            {
                                GetComponent<LaneSelectionNetwork>()?.StopSelection();
                                ShowLoadingScreenRpc();
                                LobbyController.Instance.LoadGameMap();
                                isLoading = true;
                                break;
                            }
                            currentPhase.Value = CharacterSelectPhase.Preview;
                            selectionTimer.Value = PREVIEW_TIME;
                            break;
                        case CharacterSelectPhase.Preview:
                            if (!isLoading)
                            {
                                GetComponent<LaneSelectionNetwork>()?.StopSelection();
                                ShowLoadingScreenRpc();
                                LobbyController.Instance.LoadGameMap();
                                isLoading = true;
                            }
                            break;
                        default:
                            break;
                    }

                }
            }
        }

        if (!LobbyController.Instance.IsLocalSpectator && LobbyController.Instance.BotRoster?.UsesBotSelection != true && selectionTimer.Value <= 0.3f && !hasSelectedCharacter)
        {
            if (NumberEncoder.FromBase64<short>(LobbyController.Instance.Player.Data["SelectedCharacter"].Value) < 0)
            {
                ChangeCharacter(GetRandomCharacter());
            }
        }
    }

    [Rpc(SendTo.ClientsAndHost)]
    private void ShowLoadingScreenRpc()
    {
        GetComponent<LaneSelectionNetwork>()?.StopSelection();
        if (!LobbyController.Instance.IsLocalSpectator) LobbyController.Instance.PersistPlayerCharacter();
        AudioManager.StopMusic(DefaultAudioMusic.ChoosePokemon);
        AudioManager.PlayMusic(DefaultAudioMusic.LoadingTheme, true);
        AudioManager.PlaySound(DefaultAudioSounds.Play_Load17051302578487348);
        LoadingScreen.Instance.ShowMatchLoadingScreen();

        ClearPokemonPreview();
    }

    private void ChangeCharacter(CharacterInfo character)
    {
        if (character == null || currentPhase.Value != CharacterSelectPhase.Selection) return;
        if (!IsCharacterAvailable(CharactersList.Instance.GetCharacterID(character)) && !ALLOW_DUPLICATE_CHARACTERS)
        {
            return;
        }

        hasSelectedCharacter = true;
        LobbyController.Instance.ChangePlayerCharacter(CharactersList.Instance.GetCharacterID(character));
        if (LobbyController.Instance.BotRoster?.UsesBotSelection == true) return;
        pokemonInfo.gameObject.SetActive(true);
        pokemonInfo.SetPokemonInfo(character);
        SpawnPokemon(character);
    }

    private bool IsCharacterAvailable(short characterID)
    {
        Player[] localTeamPlayers = LobbyController.Instance.GetTeamPlayers(LobbyController.Instance.GetLocalPlayerTeam());
        foreach (var player in localTeamPlayers)
        {
            if (player.Id != LobbyController.Instance.Player.Id && !player.IsBot)
            {
                if (player.Data["SelectedCharacter"].Value == NumberEncoder.ToBase64(characterID))
                {
                    return false;
                }
            }
        }

        return true;
    }

    private CharacterInfo GetRandomCharacter()
    {
        var candidates = CharactersList.Instance.Characters.Where(character => !character.Hidden &&
            IsCharacterAvailable(CharactersList.Instance.GetCharacterID(character))).ToArray();
        return candidates.Length == 0 ? null : candidates[UnityEngine.Random.Range(0, candidates.Length)];
    }

    private void OnParticipantSelectionChanged(Unite.Multiplayer.GameSessionView lobby)
    {
        if (LobbyController.Instance.IsLocalSpectator) return;
        if (LobbyController.Instance.BotRoster?.UsesBotSelection != true) return;
        short selected = NumberEncoder.FromBase64<short>(LobbyController.Instance.Player.Data["SelectedCharacter"].Value);
        if (selected < 0 || selected == displayedCharacter) return;
        displayedCharacter = selected;
        hasSelectedCharacter = true;
        var character = CharactersList.Instance.GetCharacterFromID(selected);
        pokemonInfo.gameObject.SetActive(true);
        pokemonInfo.SetPokemonInfo(character);
        SpawnPokemon(character);
    }

    private void SpawnPokemon(CharacterInfo character)
    {
        if(character == null)
        {
            return;
        }

        ClearPokemonPreview();

        characterSelectModelHandle = Addressables.LoadAssetAsync<GameObject>(character.model);
        characterSelectModelHandle.Completed += OnCharacterSelectModelLoaded;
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
        }
        else
        {
            Debug.LogError("Failed to load asset.");
        }
    }

    private void ConfigureControllerScopes()
    {
        var battlePrep = FindFirstObjectByType<BattlePrepController>(FindObjectsInactive.Include);
        var lanePicker = FindFirstObjectByType<LanePickerUI>(FindObjectsInactive.Include);

        if (mainScreen != null)
        {
            var mainScope = mainScreen.GetComponent<ControllerMenuScope>();
            if (mainScope == null)
            {
                mainScope = mainScreen.AddComponent<ControllerMenuScope>();
                mainScope.Configure(name: "CharacterSelect", scopePriority: 0, showCancel: false, handleCancel: false);
            }

            if (battlePrep != null)
            {
                if (mainScope.ShouldUseCodeFallbackActions())
                {
                    mainScope.SetRuntimeAction(ControllerPromptButton.ActionX, "Battle Prep", () => battlePrep.ShowBattlePrep(),
                        () => !battlePrep.IsOpen, promptOrder: 30);
                }
                mainScope.RegisterControllerOnlySelectable(mainScreen.transform.Find("BattlePreparationsButton")?.GetComponent<Selectable>());
            }

            if (lanePicker != null)
            {
                if (mainScope.ShouldUseCodeFallbackActions())
                {
                    mainScope.SetRuntimeAction(ControllerPromptButton.ActionY, "Choose Path", () => lanePicker.Open(),
                        () => lanePicker.CanOpenPicker, promptOrder: 40);
                }
                lanePicker.RegisterOpenButtonsAsControllerOnly(mainScope);
            }
        }

        if (previewScreenUI != null)
        {
            var previewScope = previewScreenUI.GetComponent<ControllerMenuScope>();
            if (previewScope == null)
            {
                previewScope = previewScreenUI.gameObject.AddComponent<ControllerMenuScope>();
                previewScope.Configure(name: "CharacterSelectPreview", scopePriority: 0, showCancel: false, handleCancel: false);
            }

            if (battlePrep != null)
            {
                if (previewScope.ShouldUseCodeFallbackActions())
                {
                    previewScope.SetRuntimeAction(ControllerPromptButton.ActionX, "Battle Prep", () => battlePrep.ShowBattlePrep(),
                        () => !battlePrep.IsOpen, promptOrder: 30);
                }
                previewScope.RegisterControllerOnlySelectable(previewScreenUI.transform.Find("BattlePreparationsButton")?.GetComponent<Selectable>());
            }

            if (lanePicker != null)
            {
                if (previewScope.ShouldUseCodeFallbackActions())
                {
                    previewScope.SetRuntimeAction(ControllerPromptButton.ActionY, "Choose Path", () => lanePicker.Open(),
                        () => lanePicker.CanOpenPicker, promptOrder: 40);
                }
                lanePicker.RegisterOpenButtonsAsControllerOnly(previewScope);
            }
        }
    }
}