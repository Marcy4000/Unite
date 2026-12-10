using System.Collections;
using JSAM;
using TMPro;
using Unite.UI.ControllerNavigation;
using Unite.UI.LobbyNavigation;
using Lobby = Unite.Multiplayer.GameSessionView;
using UnityEngine;
using UnityEngine.UI;

public class MainMenuUI : MonoBehaviour
{
    [SerializeField] private Button startLobbyButton;
    [SerializeField] private Button exitLobbyButton;
    [SerializeField] private TMP_InputField lobbyIdField;

    [SerializeField] private GameObject sceneRoot;

    [SerializeField] private GameObject[] lobbyUIs;
    [SerializeField] private GameObject[] lobbyScenes;
    [SerializeField] private PartyScreenUI partyScreenUI;
    [SerializeField] private LobbyPlayerInfoIcons lobbyPlayerInfoIcons;

    [SerializeField] private TrainerModel trainerModel;
    [SerializeField] private MatchmakingBarUI matchmakingBarUI;

    [SerializeField] private Transform favouritePokemonSpawnPoint;
    [SerializeField] private LobbyMenuNavigator menuNavigator;
    private GameObject favouriteModel;
    private Coroutine favouriteLoading;
    private UnityEngine.ResourceManagement.AsyncOperations.AsyncOperationHandle<PokemonBase> favouriteHandle;
    private bool navigatorInitialized;
    private int lastTrainerModelUpdateFrame = -1;

    public LobbyMenuNavigator Navigator => EnsureNavigator();
    public LobbyMenuId CurrentMenuId => EnsureNavigator().CurrentMenuId;
    public bool CanNavigateBack => EnsureNavigator().CanGoBack;

    private void OnEnable()
    {
        if (CharactersList.Instance != null)
        {
            CharactersList.Instance.FavouritePokemonChanged += RefreshFavouriteModel;
            RefreshFavouriteModel();
        }
    }

    private void OnDisable()
    {
        if (CharactersList.Instance != null) CharactersList.Instance.FavouritePokemonChanged -= RefreshFavouriteModel;
        ClearFavouriteModel();
    }

    private void ClearFavouriteModel()
    {
        if (favouriteLoading != null) StopCoroutine(favouriteLoading);
        favouriteLoading = null;
        if (favouriteModel != null)
        {
            favouriteModel.SetActive(false);
            Destroy(favouriteModel);
        }
        favouriteModel = null;
        if (favouriteHandle.IsValid()) UnityEngine.AddressableAssets.Addressables.Release(favouriteHandle);
        favouriteHandle = default;
    }

    private void RefreshFavouriteModel()
    {
        ClearFavouriteModel();
        if (favouritePokemonSpawnPoint != null) favouriteLoading = StartCoroutine(LoadFavouriteModel());
    }

    private IEnumerator LoadFavouriteModel()
    {
        var roster = CharactersList.Instance;
        favouriteHandle = UnityEngine.AddressableAssets.Addressables.LoadAssetAsync<PokemonBase>(
            roster.Characters[roster.FavouritePokemonIndex].pokemon);
        yield return favouriteHandle;
        if (favouriteHandle.Status == UnityEngine.ResourceManagement.AsyncOperations.AsyncOperationStatus.Succeeded)
        {
            var evolutions = favouriteHandle.Result.Evolutions;
            var model = evolutions != null && evolutions.Length > 0 ? evolutions[evolutions.Length - 1]?.newModel : null;
            if (model != null) favouriteModel = Instantiate(model, favouritePokemonSpawnPoint, false);
        }
        else Debug.LogWarning("Could not load the favourite Pokemon model.", this);
        favouriteLoading = null;
    }

    private void Start()
    {
        if (!favouriteHandle.IsValid() && CharactersList.Instance != null)
        {
            CharactersList.Instance.FavouritePokemonChanged -= RefreshFavouriteModel;
            CharactersList.Instance.FavouritePokemonChanged += RefreshFavouriteModel;
            RefreshFavouriteModel();
        }
        startLobbyButton.onClick.AddListener(() =>
        {
            AudioManager.PlaySound(DefaultAudioSounds.Home_ui_start_04);
            LobbyController.Instance.CreateLobby(LobbyController.LobbyType.Custom);
        });

        lobbyIdField.onEndEdit.AddListener((string lobbyId) =>
        {
            if (string.IsNullOrWhiteSpace(lobbyId))
            {
                return;
            }
            LobbyController.Instance.TryLobbyJoin(lobbyId.ToUpper());
        });

        exitLobbyButton.onClick.AddListener(() =>
        {
            AudioManager.PlaySound(DefaultAudioSounds.Home_ui_back_01);
            LobbyController.Instance.LeaveLobby();
        });

        lobbyPlayerInfoIcons.Initialize(LobbyController.Instance.Player);

        AudioManager.StopAllMusic();
        AudioManager.PlayMusic(DefaultAudioMusic.LobbyTheme, true);

        ShowMainMenuUI();

        UpdateTrainerModel();
    }

    public void DisableLobbyScene()
    {
        sceneRoot.SetActive(false);
        AudioManager.StopMusic(DefaultAudioMusic.LobbyTheme);
    }

    public void EnableLobbyScene()
    {
        sceneRoot.SetActive(true);
        AudioManager.StopAllMusic();
        AudioManager.PlayMusic(DefaultAudioMusic.LobbyTheme, true);
    }

    private LobbyMenuNavigator EnsureNavigator()
    {
        if (menuNavigator == null)
        {
            menuNavigator = GetComponent<LobbyMenuNavigator>();
            if (menuNavigator == null)
            {
                menuNavigator = gameObject.AddComponent<LobbyMenuNavigator>();
            }
        }

        if (!navigatorInitialized)
        {
            navigatorInitialized = true;
            menuNavigator.Initialize(
                sceneRoot,
                OnMenuActivated,
                OnBeforeMenuBackExit,
                OnRootBackRequested);
            RegisterLobbyMenus();
        }

        return menuNavigator;
    }

    private void RegisterLobbyMenus()
    {
        RegisterMenuByIndex(LobbyMenuId.MainMenu, LobbyMenuPresentation.Root, GetSceneByIndex(0), startLobbyButton);
        RegisterMenuByIndex(LobbyMenuId.PartyLobby, LobbyMenuPresentation.Root, GetSceneByIndex(1));
        RegisterMenuByIndex(LobbyMenuId.PlayerMenu, LobbyMenuPresentation.Overlay);
        RegisterMenuByIndex(LobbyMenuId.Clothes, LobbyMenuPresentation.FullScreen);
        RegisterMenuByIndex(LobbyMenuId.Pokemon, LobbyMenuPresentation.FullScreen);
        RegisterMenuByIndex(LobbyMenuId.TrainerCardEditor, LobbyMenuPresentation.FullScreen);
        RegisterMenuByIndex(LobbyMenuId.FindLobby, LobbyMenuPresentation.FullScreen);
        RegisterMenuByIndex(LobbyMenuId.PlayerProfile, LobbyMenuPresentation.FullScreen);

        ConfigureMainMenuControllerShortcuts();
    }

    private void ConfigureMainMenuControllerShortcuts()
    {
        int mainIdx = (int)LobbyMenuId.MainMenu;
        if (lobbyUIs == null || mainIdx < 0 || mainIdx >= lobbyUIs.Length || lobbyUIs[mainIdx] == null) return;

        var mainRoot = lobbyUIs[mainIdx];
        var mainScope = mainRoot.GetComponent<ControllerMenuScope>();
        if (mainScope == null) return;

        var playerIconBtn = mainRoot.transform.Find("TopRightCornerIcons/PlayerIcon")?.GetComponent<Button>();
        var findLobbyBtn = mainRoot.transform.Find("BottomBar/FindLobbyIcon/LobbyFinderButton")?.GetComponent<Button>();

        if (mainScope.ShouldUseCodeFallbackActions())
        {
            mainScope.SetRuntimeAction(ControllerPromptButton.ActionX, "Trainer Menu", ShowPlayerMenuUI, promptOrder: 20);
            mainScope.SetRuntimeAction(ControllerPromptButton.ActionY, "Find Lobby", ShowFindLobbyMenu, promptOrder: 30);
            mainScope.SetRuntimeAction(ControllerPromptButton.LeftBumper, "Pokémon", ShowPokemonMenu, promptOrder: 40);
            mainScope.SetRuntimeAction(ControllerPromptButton.RightBumper, "Closet", ShowClothesMenu, promptOrder: 45);
            mainScope.SetRuntimeAction(ControllerPromptButton.Plus, "Settings", OpenSettingsMenu,
                () => SettingsManager.Instance != null && !SettingsManager.Instance.IsMenuOpen, promptOrder: 80);
        }

        // Exclude corner buttons that are triggered directly via X / Y so stick navigation stays on Start / QuickJoin / LobbyID.
        mainScope.RegisterControllerOnlySelectable(playerIconBtn);
        mainScope.RegisterControllerOnlySelectable(findLobbyBtn);

        // Exclude Back/Leave/Backdrop buttons on submenus that are handled by B (Cancel).
        RegisterBackButtonExclusion(LobbyMenuId.PartyLobby, "Topbar/LeaveLobbyButton");
        RegisterBackButtonExclusion(LobbyMenuId.FindLobby, "Topbar/LeaveLobbyButton");
        RegisterBackButtonExclusion(LobbyMenuId.PlayerMenu, "BlackBG");
        RegisterBackButtonExclusion(LobbyMenuId.Pokemon, "PokemonListMenu/BackButton");
        RegisterBackButtonExclusion(LobbyMenuId.TrainerCardEditor, "BackButton");
        RegisterBackButtonExclusion(LobbyMenuId.Clothes, "BackButton");
    }

    private void RegisterBackButtonExclusion(LobbyMenuId menuId, string relativePath)
    {
        int idx = (int)menuId;
        if (lobbyUIs == null || idx < 0 || idx >= lobbyUIs.Length || lobbyUIs[idx] == null) return;
        var scope = lobbyUIs[idx].GetComponent<ControllerMenuScope>();
        if (scope == null) return;

        var target = lobbyUIs[idx].transform.Find(relativePath)?.GetComponent<Selectable>();
        if (target != null)
        {
            scope.RegisterControllerOnlySelectable(target);
        }
    }

    private void RegisterMenuByIndex(
        LobbyMenuId menuId,
        LobbyMenuPresentation defaultPresentation,
        GameObject pairedScene = null,
        Selectable defaultSelected = null)
    {
        int index = (int)menuId;
        if (lobbyUIs == null || index < 0 || index >= lobbyUIs.Length || lobbyUIs[index] == null) return;
        menuNavigator.RegisterMenu(menuId, lobbyUIs[index], defaultPresentation, pairedScene, defaultSelected);
    }

    private GameObject GetSceneByIndex(int index)
    {
        if (lobbyScenes == null || index < 0 || index >= lobbyScenes.Length) return null;
        return lobbyScenes[index];
    }

    private void OnMenuActivated(LobbyMenuId activatedMenu, bool isReturning)
    {
        if (activatedMenu == LobbyMenuId.PartyLobby && !isReturning)
        {
            if (partyScreenUI != null && LobbyController.Instance != null)
            {
                partyScreenUI.InitializeUI(LobbyController.Instance.Lobby);
            }
        }

        var mainScene = GetSceneByIndex(0);
        if (mainScene != null && mainScene.activeSelf && trainerModel != null)
        {
            if (!trainerModel.IsInitialized)
            {
                UpdateTrainerModel();
            }
            else if (activatedMenu == LobbyMenuId.MainMenu)
            {
                PlayTrainerModelAnimation();
            }
        }
    }

    private void OnBeforeMenuBackExit(LobbyMenuId exitingMenu)
    {
        if (exitingMenu == LobbyMenuId.Clothes || exitingMenu == LobbyMenuId.TrainerCardEditor)
        {
            RefreshPlayerMenuTrainerCard();
        }

        if (exitingMenu == LobbyMenuId.Clothes)
        {
            UpdateTrainerModel();
        }
    }

    private bool OnRootBackRequested(LobbyMenuId rootMenu)
    {
        if (rootMenu == LobbyMenuId.PartyLobby &&
            exitLobbyButton != null &&
            exitLobbyButton.gameObject.activeInHierarchy &&
            exitLobbyButton.interactable &&
            (LobbyController.Instance == null || !LobbyController.Instance.IsMatchmaking))
        {
            exitLobbyButton.onClick.Invoke();
            return true;
        }

        return false;
    }

    private void RefreshPlayerMenuTrainerCard()
    {
        int index = (int)LobbyMenuId.PlayerMenu;
        if (lobbyUIs == null || index < 0 || index >= lobbyUIs.Length || lobbyUIs[index] == null) return;
        var playerMenu = lobbyUIs[index].GetComponent<PlayerMenuUI>();
        if (playerMenu != null)
        {
            playerMenu.RefreshTrainerCard();
        }
    }

    public void NavigateBack()
    {
        EnsureNavigator().NavigateBack(triggeredByInput: false);
    }

    public bool TryNavigateBack()
    {
        return EnsureNavigator().NavigateBack(triggeredByInput: false);
    }

    public void OpenSettingsMenu()
    {
        if (SettingsManager.Instance != null && !SettingsManager.Instance.IsMenuOpen)
        {
            SettingsManager.Instance.OpenSettings();
        }
    }

    public void ShowPlayerMenuUI()
    {
        EnsureNavigator().OpenMenu(LobbyMenuId.PlayerMenu);
    }

    public void ShowLobbyUI()
    {
        EnsureNavigator().SetRoot(LobbyMenuId.PartyLobby);
    }

    public void ShowMainMenuUI()
    {
        EnsureNavigator().SetRoot(LobbyMenuId.MainMenu);
    }

    public void ShowClothesMenu()
    {
        EnsureNavigator().OpenMenu(LobbyMenuId.Clothes);
    }

    public void ShowPokemonMenu()
    {
        EnsureNavigator().OpenMenu(LobbyMenuId.Pokemon);
    }

    public void ShowTrainerCardEditorMenu()
    {
        EnsureNavigator().OpenMenu(LobbyMenuId.TrainerCardEditor);
    }

    public void ShowFindLobbyMenu()
    {
        EnsureNavigator().OpenMenu(LobbyMenuId.FindLobby);
    }

    public void ShowPlayerProfileMenu()
    {
        EnsureNavigator().OpenMenu(LobbyMenuId.PlayerProfile);
    }

    public void UpdatePartyScreenUI()
    {
        partyScreenUI.UpdatePlayers(LobbyController.Instance.Lobby);
    }

    public void UpdateTrainerModel()
    {
        if (lastTrainerModelUpdateFrame == Time.frameCount) return;
        lastTrainerModelUpdateFrame = Time.frameCount;
        StartCoroutine(UpdateTrainerModelRoutine());
    }

    private IEnumerator UpdateTrainerModelRoutine()
    {
        PlayerClothesInfo clothesInfo = PlayerClothesInfo.Deserialize(LobbyController.Instance.Player.Data["ClothingInfo"].Value);

        trainerModel.InitializeClothes(clothesInfo);

        while (trainerModel != null && trainerModel.IsLoading) yield return null;
        if (trainerModel != null && trainerModel.IsInitialized) PlayTrainerModelAnimation();
    }

    private void PlayTrainerModelAnimation()
    {
        string animName = trainerModel.PlayerClothesInfo.IsMale ? "ani_pos51_lob_male" : "ani_pos51_lob_female";
        trainerModel.ActiveAnimator.Play(animName);
    }

    public void LoadPhotoMaker()
    {
        LoadingScreen.Instance.ShowGenericLoadingScreen();

        AudioManager.StopAllMusic();
        AudioManager.PlayMusic(DefaultAudioMusic.PhotoMakerTheme, true);

        UnityEngine.SceneManagement.SceneManager.LoadSceneAsync("PhotoMaker");
    }

    public void ShowMatchmakingBarUI(System.Action onCancel)
    {
        matchmakingBarUI.SetCancelButtonAction(onCancel);
        matchmakingBarUI.StartSearching();
    }

    public void HideMatchmakingBarUI()
    {
        matchmakingBarUI.StopSearching();
    }

    public void SetMatchmakingEstimatedTime(string time)
    {
        matchmakingBarUI.SetEstimatedTime(time);
    }

    public void SetMatchmakingElapsedTime(string time)
    {
        matchmakingBarUI.SetElapsedTime(time);
    }
}
