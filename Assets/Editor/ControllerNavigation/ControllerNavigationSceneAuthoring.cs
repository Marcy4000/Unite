using Unite.UI.ControllerNavigation;
using Unite.UI.LobbyNavigation;
using Unite.UI.PlayerProfile;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace Unite.Editor.ControllerNavigation
{
    /// <summary>
    /// Editor utility that authors serialized ControllerMenuScope / ControllerFocusTarget / ControllerNavigationGroup
    /// components and Inspector-editable Menu Actions onto key prefabs and scenes so designers can freely inspect
    /// and customize every menu's flow and controller shortcuts directly in the Editor.
    /// </summary>
    public static class ControllerNavigationSceneAuthoring
    {
        private const string PlayerProfilePrefabPath = "Assets/Prefabs/UI/PlayerProfile/PlayerProfileMenu.prefab";
        private const string MatchHistoryItemPrefabPath = "Assets/Prefabs/UI/PlayerProfile/ProfileMatchHistoryItem.prefab";
        private const string StatCardPrefabPath = "Assets/Prefabs/UI/PlayerProfile/ProfilePokemonStatCard.prefab";
        private const string OpenWorldHudPrefabPath = "Assets/Prefabs/Lobby/OpenWorldLobbyHUD.prefab";
        private const string PrepUiCanvasPrefabPath = "Assets/Prefabs/CharacterSelect/PrepUICanvas.prefab";
        private const string BootScenePath = "Assets/Scenes/BootScene.unity";
        private const string LobbyScenePath = "Assets/Scenes/LobbyScene.unity";
        private const string CharacterSelectScenePath = "Assets/Scenes/CharacterSelect.unity";
        private const string DraftSelectScenePath = "Assets/Scenes/DraftSelect.unity";

        [MenuItem("Tools/Controller Navigation/Author Prefabs & Core Scenes")]
        public static void AuthorAll()
        {
            ControllerNavigationAssetBuilder.RebuildAllAssets();
            AuthorPlayerProfilePrefabs();
            AuthorOpenWorldHudPrefab();
            AuthorPrepUiCanvasPrefab();
            AuthorBootScene();
            AuthorLobbyScene();
            AuthorCharacterSelectScene();
            AuthorDraftSelectScene();
            AssetDatabase.SaveAssets();
            Debug.Log("[ControllerNavigation] Finished authoring prefabs and core scenes with Inspector-editable Menu Actions.");
        }

        private static void AddButtonActionIfEmpty(
            ControllerMenuScope scope,
            ControllerPromptButton button,
            string label,
            Button targetButton,
            int promptOrder,
            bool playConfirmSound = false)
        {
            if (scope == null || targetButton == null) return;
            scope.MenuActions.Add(new ControllerActionBinding
            {
                button = button,
                promptLabel = label,
                enabled = true,
                showInPromptBar = true,
                playConfirmSound = playConfirmSound,
                promptOrder = promptOrder,
                targetButton = targetButton,
                onTriggered = new UnityEvent()
            });
            scope.SetUseCodeFallbackActions(false);
            EditorUtility.SetDirty(scope);
        }

        private static void AddEventActionIfEmpty(
            ControllerMenuScope scope,
            ControllerPromptButton button,
            string label,
            UnityAction callback,
            int promptOrder,
            bool playConfirmSound = true)
        {
            if (scope == null || callback == null) return;
            var evt = new UnityEvent();
            UnityEventTools.AddVoidPersistentListener(evt, callback);
            scope.MenuActions.Add(new ControllerActionBinding
            {
                button = button,
                promptLabel = label,
                enabled = true,
                showInPromptBar = true,
                playConfirmSound = playConfirmSound,
                promptOrder = promptOrder,
                targetButton = null,
                onTriggered = evt
            });
            scope.SetUseCodeFallbackActions(false);
            EditorUtility.SetDirty(scope);
        }

        private static void AuthorPrepUiCanvasPrefab()
        {
            if (AssetDatabase.LoadAssetAtPath<GameObject>(PrepUiCanvasPrefabPath) == null) return;

            using (var scope = new PrefabUtility.EditPrefabContentsScope(PrepUiCanvasPrefabPath))
            {
                var root = scope.prefabContentsRoot;

                var prepHolder = root.transform.Find("PrepUIHolder");
                if (prepHolder != null)
                {
                    var prepClose = prepHolder.Find("BattlePrepMenu/PrepOptionsBG/TopBarHolder/Close")?.GetComponent<Button>();
                    var prepScope = prepHolder.GetComponent<ControllerMenuScope>() ?? prepHolder.gameObject.AddComponent<ControllerMenuScope>();
                    prepScope.Configure(name: "BattlePrep", scopePriority: 20, cancelButton: prepClose, cancelLabel: "Back");
                    prepScope.RegisterControllerOnlySelectable(prepClose, persistInInspector: true);

                    var optionsContent = prepHolder.Find("BattlePrepMenu/BattlePrepOptions/Viewport/Content");
                    if (optionsContent != null)
                    {
                        var group = optionsContent.GetComponent<ControllerNavigationGroup>() ?? optionsContent.gameObject.AddComponent<ControllerNavigationGroup>();
                        group.Configure(ControllerNavigationGroupLayout.VerticalList);
                    }
                }

                var heldItems = root.GetComponentInChildren<HeldItemsMenu>(true);
                if (heldItems != null)
                {
                    var closeBtn = heldItems.transform.Find("BackgroundMask/TopBarHolder/Close")?.GetComponent<Button>();
                    var confirmBtn = heldItems.transform.Find("BackgroundMask/ItemPicker/BottomBar/ConfirmButton")?.GetComponent<Button>();
                    var heldScope = heldItems.GetComponent<ControllerMenuScope>() ?? heldItems.gameObject.AddComponent<ControllerMenuScope>();
                    heldScope.Configure(name: "HeldItemsMenu", scopePriority: 30, cancelButton: closeBtn, cancelLabel: "Back", rememberSelection: false, confine: true);
                    heldScope.RegisterControllerOnlySelectable(closeBtn, persistInInspector: true);

                    if (heldScope.MenuActions.Count == 0 && confirmBtn != null)
                    {
                        AddButtonActionIfEmpty(heldScope, ControllerPromptButton.Plus, "Equip", confirmBtn, 20, playConfirmSound: false);
                    }
                }

                var warning = root.GetComponentInChildren<HeldItemsWarning>(true);
                if (warning != null)
                {
                    var wSO = new SerializedObject(warning);
                    var cancelBtn = wSO.FindProperty("cancelButton")?.objectReferenceValue as Button;
                    var confirmBtn = wSO.FindProperty("confirmButton")?.objectReferenceValue as Button;
                    var warnScope = warning.GetComponent<ControllerMenuScope>() ?? warning.gameObject.AddComponent<ControllerMenuScope>();
                    warnScope.Configure(name: "HeldItemsWarning", scopePriority: 40, defaultFocus: confirmBtn, cancelButton: cancelBtn, cancelLabel: "Cancel", rememberSelection: false, confine: true);
                    warnScope.RegisterControllerOnlySelectable(cancelBtn, persistInInspector: true);
                }

                var battleItem = root.GetComponentInChildren<BattleItemMenu>(true);
                if (battleItem != null)
                {
                    var closeBtn = battleItem.transform.Find("Background/TopBarHolder/Close")?.GetComponent<Button>();
                    var confirmBtn = battleItem.transform.Find("Background/BottomBar/ConfirmButton")?.GetComponent<Button>();
                    var biScope = battleItem.GetComponent<ControllerMenuScope>() ?? battleItem.gameObject.AddComponent<ControllerMenuScope>();
                    biScope.Configure(name: "BattleItemMenu", scopePriority: 30, cancelButton: closeBtn, cancelLabel: "Back", rememberSelection: false, confine: true);
                    biScope.RegisterControllerOnlySelectable(closeBtn, persistInInspector: true);

                    if (biScope.MenuActions.Count == 0 && confirmBtn != null)
                    {
                        AddButtonActionIfEmpty(biScope, ControllerPromptButton.Plus, "Confirm", confirmBtn, 20, playConfirmSound: false);
                    }
                }

                DisableAllScrollbars(root.transform);
            }
        }

        private static void AuthorOpenWorldHudPrefab()
        {
            if (AssetDatabase.LoadAssetAtPath<GameObject>(OpenWorldHudPrefabPath) == null) return;

            using (var scope = new PrefabUtility.EditPrefabContentsScope(OpenWorldHudPrefabPath))
            {
                var root = scope.prefabContentsRoot;

                var trainerMenu = root.GetComponentInChildren<OpenWorldTrainerMenu>(true);
                if (trainerMenu != null)
                {
                    var so = new SerializedObject(trainerMenu);
                    var panel = so.FindProperty("panel")?.objectReferenceValue as GameObject;
                    var closeBtn = so.FindProperty("closeButton")?.objectReferenceValue as Button;
                    var viewProfileBtn = so.FindProperty("viewProfileButton")?.objectReferenceValue as Button;
                    if (panel != null)
                    {
                        var ms = panel.GetComponent<ControllerMenuScope>() ?? panel.AddComponent<ControllerMenuScope>();
                        ms.Configure(
                            name: "OpenWorldTrainerMenu",
                            scopePriority: 15,
                            defaultFocus: viewProfileBtn != null ? (Selectable)viewProfileBtn : null,
                            cancelButton: closeBtn,
                            cancelLabel: "Close");
                    }
                }

                var pokemonMenu = root.GetComponentInChildren<OpenWorldPokemonMenu>(true);
                if (pokemonMenu != null)
                {
                    var so = new SerializedObject(pokemonMenu);
                    var panel = so.FindProperty("panel")?.objectReferenceValue as GameObject;
                    var scroll = so.FindProperty("scroll")?.objectReferenceValue as ScrollRect;
                    ConfigurePanelScope(panel, "OpenWorldPokemonMenu", 15);
                    if (scroll != null && scroll.content != null)
                    {
                        var group = scroll.content.GetComponent<ControllerNavigationGroup>() ?? scroll.content.gameObject.AddComponent<ControllerNavigationGroup>();
                        group.Configure(ControllerNavigationGroupLayout.VerticalList);
                    }
                }

                var stageMenu = root.GetComponentInChildren<OpenWorldStageMenu>(true);
                if (stageMenu != null)
                {
                    var so = new SerializedObject(stageMenu);
                    var panel = so.FindProperty("panel")?.objectReferenceValue as GameObject;
                    var closeBtn = so.FindProperty("closeButton")?.objectReferenceValue as Button;
                    var scroll = so.FindProperty("scroll")?.objectReferenceValue as ScrollRect;
                    if (panel != null)
                    {
                        var ms = panel.GetComponent<ControllerMenuScope>() ?? panel.AddComponent<ControllerMenuScope>();
                        ms.Configure(name: "OpenWorldStageMenu", scopePriority: 15, defaultFocus: null, cancelButton: closeBtn, cancelLabel: "Close");
                    }
                    if (scroll != null && scroll.content != null)
                    {
                        var group = scroll.content.GetComponent<ControllerNavigationGroup>() ?? scroll.content.gameObject.AddComponent<ControllerNavigationGroup>();
                        group.Configure(ControllerNavigationGroupLayout.VerticalList);
                    }
                }

                var emoteMenu = root.GetComponentInChildren<OpenWorldEmoteMenu>(true);
                if (emoteMenu != null)
                {
                    var so = new SerializedObject(emoteMenu);
                    var panel = so.FindProperty("panel")?.objectReferenceValue as GameObject;
                    var scroll = so.FindProperty("scroll")?.objectReferenceValue as ScrollRect;
                    ConfigurePanelScope(panel, "OpenWorldEmoteMenu", 15);
                    if (scroll != null && scroll.content != null)
                    {
                        var group = scroll.content.GetComponent<ControllerNavigationGroup>() ?? scroll.content.gameObject.AddComponent<ControllerNavigationGroup>();
                        group.Configure(ControllerNavigationGroupLayout.VerticalList);
                    }
                }

                var chatManager = root.GetComponentInChildren<ChatManager>(true);
                if (chatManager != null)
                {
                    var so = new SerializedObject(chatManager);
                    var container = so.FindProperty("chatContainer")?.objectReferenceValue as GameObject;
                    var inputField = so.FindProperty("chatInputField")?.objectReferenceValue as Selectable;
                    if (container != null)
                    {
                        var ms = container.GetComponent<ControllerMenuScope>() ?? container.AddComponent<ControllerMenuScope>();
                        ms.Configure(name: "LobbyChat", scopePriority: 25, defaultFocus: inputField, cancelLabel: "Close");
                    }
                }

                DisableAllScrollbars(root.transform);
            }
        }

        private static void AuthorPlayerProfilePrefabs()
        {
            // 1. ProfileMatchHistoryItem.prefab
            using (var scope = new PrefabUtility.EditPrefabContentsScope(MatchHistoryItemPrefabPath))
            {
                var root = scope.prefabContentsRoot;
                var itemUI = root.GetComponent<ProfileMatchHistoryItemUI>();
                if (itemUI != null)
                {
                    var so = new SerializedObject(itemUI);
                    var border = so.FindProperty("selectionBorder")?.objectReferenceValue as GameObject;
                    var arrow = so.FindProperty("selectionArrow")?.objectReferenceValue as GameObject;
                    if (border != null) border.SetActive(false);
                    if (arrow != null) arrow.SetActive(false);

                    var btn = so.FindProperty("button")?.objectReferenceValue as Button;
                    var host = btn != null ? btn.gameObject : root;
                    var focusTarget = host.GetComponent<ControllerFocusTarget>() ?? host.AddComponent<ControllerFocusTarget>();
                    focusTarget.ConfigureVisual(ControllerFocusFrameStyle.RoundedRect, new Vector4(3f, 3f, 3f, 3f), true, ControllerArrowSide.Left);
                    focusTarget.SetConfirmPrompt("Details");
                }
            }

            // 2. ProfilePokemonStatCard.prefab
            using (var scope = new PrefabUtility.EditPrefabContentsScope(StatCardPrefabPath))
            {
                var root = scope.prefabContentsRoot;
                var selectable = root.GetComponent<Selectable>();
                if (selectable == null)
                {
                    selectable = root.AddComponent<Selectable>();
                    selectable.transition = Selectable.Transition.None;
                }

                var focusTarget = root.GetComponent<ControllerFocusTarget>() ?? root.AddComponent<ControllerFocusTarget>();
                focusTarget.ConfigureVisual(ControllerFocusFrameStyle.RoundedRect, new Vector4(4f, 4f, 4f, 4f), true, ControllerArrowSide.Left);
                focusTarget.SetConfirmPrompt(string.Empty, hide: true);
            }

            // 3. PlayerProfileMenu.prefab
            using (var scope = new PrefabUtility.EditPrefabContentsScope(PlayerProfilePrefabPath))
            {
                var root = scope.prefabContentsRoot;
                var profileUI = root.GetComponent<PlayerProfileMenuUI>();
                if (profileUI == null) return;

                var profileSO = new SerializedObject(profileUI);
                var backBtn = profileSO.FindProperty("backButton")?.objectReferenceValue as Button;
                var tabsProp = profileSO.FindProperty("tabButtons");

                Selectable firstTab = null;
                if (tabsProp != null && tabsProp.isArray)
                {
                    for (int i = 0; i < tabsProp.arraySize; i++)
                    {
                        var tab = tabsProp.GetArrayElementAtIndex(i).objectReferenceValue as ProfileTabButton;
                        if (tab == null) continue;
                        var tabSO = new SerializedObject(tab);
                        var outline = tabSO.FindProperty("selectedOutline")?.objectReferenceValue as GameObject;
                        var arrow = tabSO.FindProperty("pointerArrow")?.objectReferenceValue as GameObject;
                        if (outline != null) outline.SetActive(false);
                        if (arrow != null) arrow.SetActive(false);

                        var toggle = tabSO.FindProperty("toggle")?.objectReferenceValue as Toggle;
                        if (firstTab == null && toggle != null) firstTab = toggle;

                        var host = toggle != null ? toggle.gameObject : tab.gameObject;
                        var focusTarget = host.GetComponent<ControllerFocusTarget>() ?? host.AddComponent<ControllerFocusTarget>();
                        focusTarget.ConfigureVisual(ControllerFocusFrameStyle.Pill, new Vector4(4f, 4f, 4f, 4f), true, ControllerArrowSide.Left);
                    }
                }

                var menuScope = root.GetComponent<ControllerMenuScope>() ?? root.AddComponent<ControllerMenuScope>();
                menuScope.Configure(
                    name: "PlayerProfile",
                    scopePriority: 15,
                    defaultFocus: firstTab,
                    cancelButton: backBtn,
                    cancelLabel: "Back",
                    showCancel: true,
                    handleCancel: true,
                    rememberSelection: true,
                    confine: true);
                menuScope.RegisterControllerOnlySelectable(backBtn, persistInInspector: true);

                Button editBtn = null;
                var overviewPanel = profileSO.FindProperty("overviewPanel")?.objectReferenceValue as ProfileOverviewPanelUI;
                if (overviewPanel != null)
                {
                    var ovSO = new SerializedObject(overviewPanel);
                    editBtn = ovSO.FindProperty("editCardButton")?.objectReferenceValue as Button;
                    menuScope.RegisterControllerOnlySelectable(editBtn, persistInInspector: true);
                }

                Button filterBtn = null;
                var battlePanel = profileSO.FindProperty("battleDataPanel")?.objectReferenceValue as ProfileBattleDataPanelUI;
                if (battlePanel != null)
                {
                    var bpSO = new SerializedObject(battlePanel);
                    filterBtn = bpSO.FindProperty("filterToggleButton")?.objectReferenceValue as Button;
                    menuScope.RegisterControllerOnlySelectable(filterBtn, persistInInspector: true);
                    var popupRoot = bpSO.FindProperty("filterPopupRoot")?.objectReferenceValue as GameObject;
                    var backdrop = bpSO.FindProperty("filterPopupBackdrop")?.objectReferenceValue as Button;
                    var matchContent = bpSO.FindProperty("matchListContent")?.objectReferenceValue as Transform;
                    var filterOpts = bpSO.FindProperty("filterOptions");

                    if (popupRoot != null)
                    {
                        var popupScope = popupRoot.GetComponent<ControllerMenuScope>() ?? popupRoot.AddComponent<ControllerMenuScope>();
                        popupScope.Configure(
                            name: "BattleDataFilterPopup",
                            scopePriority: 20,
                            cancelLabel: "Back",
                            showCancel: true,
                            handleCancel: true,
                            rememberSelection: false,
                            confine: true);
                        popupScope.ExcludeFromAutoFocus(backdrop);
                    }

                    if (filterOpts != null && filterOpts.isArray)
                    {
                        for (int i = 0; i < filterOpts.arraySize; i++)
                        {
                            var opt = filterOpts.GetArrayElementAtIndex(i);
                            var outline = opt.FindPropertyRelative("selectedOutline")?.objectReferenceValue as GameObject;
                            var arrow = opt.FindPropertyRelative("pointerArrow")?.objectReferenceValue as GameObject;
                            if (outline != null) outline.SetActive(false);
                            if (arrow != null) arrow.SetActive(false);

                            var btn = opt.FindPropertyRelative("button")?.objectReferenceValue as Button;
                            if (btn != null)
                            {
                                var ft = btn.GetComponent<ControllerFocusTarget>() ?? btn.gameObject.AddComponent<ControllerFocusTarget>();
                                ft.ConfigureVisual(ControllerFocusFrameStyle.Pill, new Vector4(4f, 4f, 4f, 4f), true, ControllerArrowSide.Left);
                            }
                        }
                    }

                    if (matchContent != null)
                    {
                        var group = matchContent.GetComponent<ControllerNavigationGroup>() ?? matchContent.gameObject.AddComponent<ControllerNavigationGroup>();
                        group.Configure(ControllerNavigationGroupLayout.VerticalList);
                    }
                }

                if (menuScope.MenuActions.Count == 0)
                {
                    AddButtonActionIfEmpty(menuScope, ControllerPromptButton.ActionY, "Edit Card", editBtn, 25, playConfirmSound: false);
                    AddButtonActionIfEmpty(menuScope, ControllerPromptButton.ActionX, "Filter", filterBtn, 30, playConfirmSound: false);
                }

                // Configure MostPickedPanel grid group
                var mostPicked = profileSO.FindProperty("mostPickedPanel")?.objectReferenceValue as ProfileMostPickedPanelUI;
                if (mostPicked != null)
                {
                    var mpSO = new SerializedObject(mostPicked);
                    var gridContent = mpSO.FindProperty("gridContent")?.objectReferenceValue as Transform;
                    if (gridContent != null)
                    {
                        var group = gridContent.GetComponent<ControllerNavigationGroup>() ?? gridContent.gameObject.AddComponent<ControllerNavigationGroup>();
                        group.Configure(ControllerNavigationGroupLayout.Grid, columns: 4);
                    }
                }

                DisableAllScrollbars(root.transform);
            }
        }

        private static void AuthorBootScene()
        {
            var previousScene = EditorSceneManager.GetActiveScene().path;
            var scene = EditorSceneManager.OpenScene(BootScenePath, OpenSceneMode.Single);

            var bootController = Object.FindFirstObjectByType<BootSceneController>(FindObjectsInactive.Include);
            if (bootController != null)
            {
                var bootSO = new SerializedObject(bootController);
                var startBtn = bootSO.FindProperty("startButton")?.objectReferenceValue as Button;
                var clearCacheBtn = bootSO.FindProperty("clearCacheButton")?.objectReferenceValue as Button;
                var downloadWin = bootSO.FindProperty("downloadWindow")?.objectReferenceValue as MessageBox;

                var scope = bootController.GetComponent<ControllerMenuScope>() ?? bootController.gameObject.AddComponent<ControllerMenuScope>();
                scope.Configure(name: "BootScene", scopePriority: 0, defaultFocus: startBtn, showCancel: false, handleCancel: false);

                var settingsBtn = bootController.transform.Find("SettingsButton")?.GetComponent<Button>();
                scope.RegisterControllerOnlySelectable(settingsBtn, persistInInspector: true);
                if (scope.MenuActions.Count == 0 && settingsBtn != null)
                {
                    AddButtonActionIfEmpty(scope, ControllerPromptButton.Plus, "Settings", settingsBtn, 80, playConfirmSound: false);
                }

                if (downloadWin != null)
                {
                    var dlClose = downloadWin.transform.Find("Background/TopBarHolder/Close")?.GetComponent<Button>();
                    var dlScroll = downloadWin.GetComponentInChildren<ScrollRect>(true);
                    var dlScope = downloadWin.GetComponent<ControllerMenuScope>() ?? downloadWin.gameObject.AddComponent<ControllerMenuScope>();
                    dlScope.Configure(
                        name: "DownloadWindow",
                        scopePriority: 20,
                        defaultFocus: clearCacheBtn,
                        cancelButton: dlClose,
                        cancelLabel: "Close",
                        showCancel: true,
                        handleCancel: true,
                        rememberSelection: false,
                        confine: true,
                        leftStickScroll: true,
                        scrollRect: dlScroll);
                    dlScope.RegisterControllerOnlySelectable(dlClose, persistInInspector: true);
                }

                var cacheWarning = bootController.transform.Find("CacheClearWarning");
                if (cacheWarning != null)
                {
                    var cwClose = cacheWarning.Find("Background/TopBarHolder/Close")?.GetComponent<Button>();
                    var cwCancel = cacheWarning.Find("Background/Scroll View/Viewport/CancelButton")?.GetComponent<Button>();
                    var cwConfirm = cacheWarning.Find("Background/Scroll View/Viewport/ClearCacheButton")?.GetComponent<Button>();
                    var cwScope = cacheWarning.GetComponent<ControllerMenuScope>() ?? cacheWarning.gameObject.AddComponent<ControllerMenuScope>();
                    cwScope.Configure(
                        name: "CacheClearWarning",
                        scopePriority: 25,
                        defaultFocus: cwConfirm,
                        cancelButton: cwCancel != null ? cwCancel : cwClose,
                        cancelLabel: "Cancel",
                        showCancel: true,
                        handleCancel: true,
                        rememberSelection: false,
                        confine: true);
                    cwScope.RegisterControllerOnlySelectable(cwClose, persistInInspector: true);
                    cwScope.RegisterControllerOnlySelectable(cwCancel, persistInInspector: true);
                }
            }

            var announcementMgr = Object.FindFirstObjectByType<AnnouncementManager>(FindObjectsInactive.Include);
            if (announcementMgr != null)
            {
                var annSO = new SerializedObject(announcementMgr);
                var msgBox = annSO.FindProperty("messageBox")?.objectReferenceValue as MessageBox;
                var wrongPopup = annSO.FindProperty("wrongVersionPopup")?.objectReferenceValue as MessageBox;
                var closeBtn = announcementMgr.transform.Find("CloseButton")?.GetComponent<Button>();
                var backdropBtn = announcementMgr.transform.Find("Background")?.GetComponent<Button>();
                var annScroll = msgBox != null
                    ? msgBox.GetComponentInChildren<ScrollRect>(true)
                    : announcementMgr.GetComponentInChildren<ScrollRect>(true);

                var annScope = announcementMgr.GetComponent<ControllerMenuScope>() ?? announcementMgr.gameObject.AddComponent<ControllerMenuScope>();
                annScope.Configure(
                    name: "BootAnnouncement",
                    scopePriority: 30,
                    cancelButton: closeBtn,
                    cancelLabel: "Close",
                    showCancel: true,
                    handleCancel: true,
                    rememberSelection: false,
                    confine: true,
                    leftStickScroll: true,
                    scrollRect: annScroll);
                annScope.RegisterControllerOnlySelectable(closeBtn, persistInInspector: true);
                annScope.RegisterControllerOnlySelectable(backdropBtn, persistInInspector: true);

                if (wrongPopup != null)
                {
                    var wrongClose = wrongPopup.transform.Find("Background/TopBarHolder/Close")?.GetComponent<Button>();
                    var wrongScroll = wrongPopup.GetComponentInChildren<ScrollRect>(true);
                    var wrongScope = wrongPopup.GetComponent<ControllerMenuScope>() ?? wrongPopup.gameObject.AddComponent<ControllerMenuScope>();
                    wrongScope.Configure(
                        name: "WrongVersionPopup",
                        scopePriority: 40,
                        cancelButton: wrongClose,
                        cancelLabel: "Close",
                        showCancel: true,
                        handleCancel: true,
                        rememberSelection: false,
                        confine: true,
                        leftStickScroll: true,
                        scrollRect: wrongScroll);
                    wrongScope.RegisterControllerOnlySelectable(wrongClose, persistInInspector: true);
                }
            }

            var settings = Object.FindFirstObjectByType<SettingsManager>(FindObjectsInactive.Include);
            if (settings != null)
            {
                var setSO = new SerializedObject(settings);
                ConfigurePanelScope(setSO.FindProperty("settingsPanel")?.objectReferenceValue as GameObject, "Settings", 100);
                ConfigurePanelScope(setSO.FindProperty("creditsPanel")?.objectReferenceValue as GameObject, "Credits", 110, leftStickScroll: true);
                ConfigurePanelScope(setSO.FindProperty("keybindsPanel")?.objectReferenceValue as GameObject, "Keybinds", 110);
            }

            DisableAllScrollbarsInScene(scene);
            EditorSceneManager.SaveScene(scene);

            if (!string.IsNullOrEmpty(previousScene) && previousScene != BootScenePath)
            {
                EditorSceneManager.OpenScene(previousScene, OpenSceneMode.Single);
            }
        }

        private static void AuthorLobbyScene()
        {
            var previousScene = EditorSceneManager.GetActiveScene().path;
            var scene = EditorSceneManager.OpenScene(LobbyScenePath, OpenSceneMode.Single);

            var mainMenu = Object.FindFirstObjectByType<MainMenuUI>(FindObjectsInactive.Include);
            if (mainMenu != null)
            {
                var so = new SerializedObject(mainMenu);
                var lobbyUIs = so.FindProperty("lobbyUIs");
                var startLobbyBtn = so.FindProperty("startLobbyButton")?.objectReferenceValue as Button;
                var exitLobbyBtn = so.FindProperty("exitLobbyButton")?.objectReferenceValue as Button;
                var partyScreen = so.FindProperty("partyScreenUI")?.objectReferenceValue as PartyScreenUI;

                if (lobbyUIs != null && lobbyUIs.isArray)
                {
                    for (int i = 0; i < lobbyUIs.arraySize; i++)
                    {
                        var menuObj = lobbyUIs.GetArrayElementAtIndex(i).objectReferenceValue as GameObject;
                        if (menuObj == null) continue;

                        var menuId = (LobbyMenuId)i;
                        var scope = menuObj.GetComponent<ControllerMenuScope>() ?? menuObj.AddComponent<ControllerMenuScope>();

                        int priority = menuId == LobbyMenuId.PlayerMenu ? 10 : 0;
                        bool showCancel = menuId != LobbyMenuId.MainMenu;
                        string cancelLabel = menuId == LobbyMenuId.PartyLobby ? "Leave" : "Back";
                        Selectable defaultFocus = menuId == LobbyMenuId.MainMenu ? startLobbyBtn : null;
                        Button cancelBtn = menuId == LobbyMenuId.PartyLobby ? exitLobbyBtn : null;

                        scope.Configure(
                            name: menuId.ToString(),
                            scopePriority: priority,
                            defaultFocus: defaultFocus,
                            cancelButton: cancelBtn,
                            cancelLabel: cancelLabel,
                            showCancel: showCancel,
                            handleCancel: showCancel,
                            rememberSelection: true,
                            confine: true);

                        if (menuId == LobbyMenuId.MainMenu)
                        {
                            var playerIcon = menuObj.transform.Find("TopRightCornerIcons/PlayerIcon")?.GetComponent<Button>();
                            var findLobbyBtn = menuObj.transform.Find("BottomBar/FindLobbyIcon/LobbyFinderButton")?.GetComponent<Button>();
                            scope.RegisterControllerOnlySelectable(playerIcon, persistInInspector: true);
                            scope.RegisterControllerOnlySelectable(findLobbyBtn, persistInInspector: true);

                            if (scope.MenuActions.Count == 0)
                            {
                                AddButtonActionIfEmpty(scope, ControllerPromptButton.ActionX, "Trainer Menu", playerIcon, 20, playConfirmSound: false);
                                AddButtonActionIfEmpty(scope, ControllerPromptButton.ActionY, "Find Lobby", findLobbyBtn, 30, playConfirmSound: false);
                                AddEventActionIfEmpty(scope, ControllerPromptButton.LeftBumper, "Pokémon", mainMenu.ShowPokemonMenu, 40, playConfirmSound: true);
                                AddEventActionIfEmpty(scope, ControllerPromptButton.RightBumper, "Closet", mainMenu.ShowClothesMenu, 45, playConfirmSound: true);
                                AddEventActionIfEmpty(scope, ControllerPromptButton.Plus, "Settings", mainMenu.OpenSettingsMenu, 80, playConfirmSound: true);
                            }
                        }
                        else if (menuId == LobbyMenuId.PartyLobby)
                        {
                            var startGameBtn = menuObj.transform.Find("StartGameButton")?.GetComponent<Button>();
                            var switchTeamBtn = menuObj.transform.Find("SwitchTeamButton")?.GetComponent<Button>();
                            var addBotsBtn = menuObj.transform.Find("AddBotsButton")?.GetComponent<Button>();
                            var clearBotsBtn = menuObj.transform.Find("ClearBotsButton")?.GetComponent<Button>();
                            var openChatBtn = menuObj.transform.Find("OpenChatButton")?.GetComponent<Button>();
                            var leaveBtn = menuObj.transform.Find("Topbar/LeaveLobbyButton")?.GetComponent<Button>();
                            var chatNotifBtn = menuObj.transform.Find("PartyChatNotification")?.GetComponent<Selectable>();

                            scope.RegisterControllerOnlySelectable(leaveBtn, persistInInspector: true);
                            scope.RegisterControllerOnlySelectable(chatNotifBtn, persistInInspector: true);

                            if (scope.MenuActions.Count == 0)
                            {
                                AddButtonActionIfEmpty(scope, ControllerPromptButton.Plus, "Start", startGameBtn, 15, playConfirmSound: false);
                                AddButtonActionIfEmpty(scope, ControllerPromptButton.ActionY, "Switch Team", switchTeamBtn, 35, playConfirmSound: false);
                                AddButtonActionIfEmpty(scope, ControllerPromptButton.ActionX, "Add Bots", addBotsBtn, 40, playConfirmSound: false);
                                AddButtonActionIfEmpty(scope, ControllerPromptButton.Minus, "Clear Bots", clearBotsBtn, 45, playConfirmSound: false);
                                AddButtonActionIfEmpty(scope, ControllerPromptButton.RightBumper, "Chat", openChatBtn, 65, playConfirmSound: false);
                            }
                        }
                        else if (menuId == LobbyMenuId.PlayerMenu)
                        {
                            var blackBg = menuObj.transform.Find("BlackBG")?.GetComponent<Button>();
                            scope.ExcludeFromAutoFocus(blackBg);
                            scope.RegisterControllerOnlySelectable(blackBg, persistInInspector: true);
                        }
                        else if (menuId == LobbyMenuId.FindLobby)
                        {
                            var leaveBtn = menuObj.transform.Find("Topbar/LeaveLobbyButton")?.GetComponent<Button>();
                            scope.RegisterControllerOnlySelectable(leaveBtn, persistInInspector: true);

                            var findLobbyUI = menuObj.GetComponentInChildren<FindLobbyMenuUI>(true);
                            if (scope.MenuActions.Count == 0 && findLobbyUI != null)
                            {
                                AddEventActionIfEmpty(scope, ControllerPromptButton.ActionX, "Refresh", findLobbyUI.TriggerManualRefresh, 30, playConfirmSound: true);
                            }
                        }
                        else if (menuId == LobbyMenuId.Pokemon)
                        {
                            var backBtn = menuObj.transform.Find("PokemonListMenu/BackButton")?.GetComponent<Button>();
                            var infoBtn = menuObj.transform.Find("PokemonListMenu/PokemonInfoButton")?.GetComponent<Button>();
                            var favBtn = menuObj.transform.Find("PokemonListMenu/FavouriteButton")?.GetComponent<Button>();
                            scope.RegisterControllerOnlySelectable(backBtn, persistInInspector: true);

                            if (scope.MenuActions.Count == 0)
                            {
                                AddButtonActionIfEmpty(scope, ControllerPromptButton.ActionX, "Progression", infoBtn, 30, playConfirmSound: false);
                                AddButtonActionIfEmpty(scope, ControllerPromptButton.ActionY, "Favourite", favBtn, 40, playConfirmSound: false);
                            }

                            var progMenu = menuObj.GetComponentInChildren<ProgressionMenu>(true);
                            if (progMenu != null)
                            {
                                var progBack = progMenu.transform.Find("BackButton")?.GetComponent<Button>();
                                var progScope = progMenu.GetComponent<ControllerMenuScope>() ?? progMenu.gameObject.AddComponent<ControllerMenuScope>();
                                progScope.Configure(name: "PokemonProgression", scopePriority: 20, cancelButton: progBack, cancelLabel: "Back");
                                progScope.RegisterControllerOnlySelectable(progBack, persistInInspector: true);
                                if (progScope.MenuActions.Count == 0)
                                {
                                    AddEventActionIfEmpty(progScope, ControllerPromptButton.LeftBumper, "Evolution", progMenu.SelectEvolutionTab, 60, playConfirmSound: true);
                                    AddEventActionIfEmpty(progScope, ControllerPromptButton.RightBumper, "Moves", progMenu.SelectMovesTab, 61, playConfirmSound: true);
                                }
                            }
                        }
                        else if (menuId == LobbyMenuId.Clothes)
                        {
                            var clothesSelector = menuObj.GetComponentInChildren<ClothesSelector>(true);
                            if (scope.MenuActions.Count == 0 && clothesSelector != null)
                            {
                                AddEventActionIfEmpty(scope, ControllerPromptButton.ActionY, "Colors", clothesSelector.ToggleColorPickers, 30, playConfirmSound: true);
                                AddEventActionIfEmpty(scope, ControllerPromptButton.LeftBumper, "Prev", clothesSelector.SelectPrevCategory, 60, playConfirmSound: true);
                                AddEventActionIfEmpty(scope, ControllerPromptButton.RightBumper, "Next", clothesSelector.SelectNextCategory, 61, playConfirmSound: true);
                            }
                        }
                        else if (menuId == LobbyMenuId.TrainerCardEditor)
                        {
                            var backBtn = menuObj.transform.Find("BackButton")?.GetComponent<Button>();
                            scope.RegisterControllerOnlySelectable(backBtn, persistInInspector: true);

                            var cardEditor = menuObj.GetComponentInChildren<TrainerCardEditor>(true);
                            if (scope.MenuActions.Count == 0 && cardEditor != null)
                            {
                                AddEventActionIfEmpty(scope, ControllerPromptButton.LeftBumper, "Prev Tab", cardEditor.SelectPrevTab, 60, playConfirmSound: true);
                                AddEventActionIfEmpty(scope, ControllerPromptButton.RightBumper, "Next Tab", cardEditor.SelectNextTab, 61, playConfirmSound: true);
                            }
                        }
                    }
                }
            }

            DisableAllScrollbarsInScene(scene);
            EditorSceneManager.SaveScene(scene);

            if (!string.IsNullOrEmpty(previousScene) && previousScene != LobbyScenePath)
            {
                EditorSceneManager.OpenScene(previousScene, OpenSceneMode.Single);
            }
        }

        private static void AuthorCharacterSelectScene()
        {
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(CharacterSelectScenePath) == null) return;
            var previousScene = EditorSceneManager.GetActiveScene().path;
            var scene = EditorSceneManager.OpenScene(CharacterSelectScenePath, OpenSceneMode.Single);

            var cs = Object.FindFirstObjectByType<CharacterSelectController>(FindObjectsInactive.Include);
            var lanePicker = Object.FindFirstObjectByType<LanePickerUI>(FindObjectsInactive.Include);
            if (cs != null)
            {
                var so = new SerializedObject(cs);
                var mainScreen = so.FindProperty("mainScreen")?.objectReferenceValue as GameObject;
                var previewUI = so.FindProperty("previewScreenUI")?.objectReferenceValue as Component;

                AuthorCharSelectScreenScope(mainScreen, "CharacterSelect", lanePicker);
                if (previewUI != null)
                {
                    AuthorCharSelectScreenScope(previewUI.gameObject, "CharacterSelectPreview", lanePicker);
                }
            }

            DisableAllScrollbarsInScene(scene);
            EditorSceneManager.SaveScene(scene);

            if (!string.IsNullOrEmpty(previousScene) && previousScene != CharacterSelectScenePath)
            {
                EditorSceneManager.OpenScene(previousScene, OpenSceneMode.Single);
            }
        }

        private static void AuthorCharSelectScreenScope(GameObject screen, string scopeName, LanePickerUI lanePicker)
        {
            if (screen == null) return;
            var scope = screen.GetComponent<ControllerMenuScope>() ?? screen.AddComponent<ControllerMenuScope>();
            scope.Configure(name: scopeName, scopePriority: 0, showCancel: false, handleCancel: false);

            var battlePrepBtn = screen.transform.Find("BattlePreparationsButton")?.GetComponent<Button>();
            if (scope.MenuActions.Count == 0)
            {
                AddButtonActionIfEmpty(scope, ControllerPromptButton.ActionX, "Battle Prep", battlePrepBtn, 30, playConfirmSound: false);
                if (lanePicker != null)
                {
                    var lpSO = new SerializedObject(lanePicker);
                    var openBtn = lpSO.FindProperty("openButton")?.objectReferenceValue as Button;
                    if (openBtn != null)
                    {
                        AddButtonActionIfEmpty(scope, ControllerPromptButton.ActionY, "Choose Path", openBtn, 40, playConfirmSound: false);
                    }
                    else
                    {
                        AddEventActionIfEmpty(scope, ControllerPromptButton.ActionY, "Choose Path", lanePicker.Open, 40, playConfirmSound: true);
                    }
                }
            }
        }

        private static void AuthorDraftSelectScene()
        {
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(DraftSelectScenePath) == null) return;
            var previousScene = EditorSceneManager.GetActiveScene().path;
            var scene = EditorSceneManager.OpenScene(DraftSelectScenePath, OpenSceneMode.Single);

            var draft = Object.FindFirstObjectByType<DraftSelectController>(FindObjectsInactive.Include);
            var lanePicker = Object.FindFirstObjectByType<LanePickerUI>(FindObjectsInactive.Include);
            if (draft != null)
            {
                var so = new SerializedObject(draft);
                var bg = so.FindProperty("background")?.objectReferenceValue as GameObject;
                var host = bg != null ? bg : draft.gameObject;

                var scope = host.GetComponent<ControllerMenuScope>() ?? host.AddComponent<ControllerMenuScope>();
                scope.Configure(name: "DraftSelect", scopePriority: 0, showCancel: false, handleCancel: false);

                if (scope.MenuActions.Count == 0)
                {
                    AddButtonActionIfEmpty(scope, ControllerPromptButton.Plus, "Confirm", so.FindProperty("confirmButton")?.objectReferenceValue as Button, 15, playConfirmSound: false);
                    AddButtonActionIfEmpty(scope, ControllerPromptButton.ActionX, "Battle Prep", so.FindProperty("battlePrepButton")?.objectReferenceValue as Button, 30, playConfirmSound: false);
                    AddButtonActionIfEmpty(scope, ControllerPromptButton.ActionY, "Switch", so.FindProperty("switchButton")?.objectReferenceValue as Button, 40, playConfirmSound: false);
                    AddButtonActionIfEmpty(scope, ControllerPromptButton.RightBumper, "Recommend Ban", so.FindProperty("banRequestButton")?.objectReferenceValue as Button, 45, playConfirmSound: false);
                    if (lanePicker != null)
                    {
                        var lpSO = new SerializedObject(lanePicker);
                        var openBtn = lpSO.FindProperty("openButton")?.objectReferenceValue as Button;
                        if (openBtn != null)
                        {
                            AddButtonActionIfEmpty(scope, ControllerPromptButton.Minus, "Choose Path", openBtn, 50, playConfirmSound: false);
                        }
                        else
                        {
                            AddEventActionIfEmpty(scope, ControllerPromptButton.Minus, "Choose Path", lanePicker.Open, 50, playConfirmSound: true);
                        }
                    }
                }
            }

            DisableAllScrollbarsInScene(scene);
            EditorSceneManager.SaveScene(scene);

            if (!string.IsNullOrEmpty(previousScene) && previousScene != DraftSelectScenePath)
            {
                EditorSceneManager.OpenScene(previousScene, OpenSceneMode.Single);
            }
        }

        private static void ConfigurePanelScope(GameObject panel, string scopeName, int priority, bool leftStickScroll = false)
        {
            if (panel == null) return;
            var closeBtn = panel.transform.Find("Background/TopBarHolder/Close")?.GetComponent<Button>();
            var scroll = leftStickScroll ? panel.GetComponentInChildren<ScrollRect>(true) : null;
            var scope = panel.GetComponent<ControllerMenuScope>() ?? panel.AddComponent<ControllerMenuScope>();
            scope.Configure(
                name: scopeName,
                scopePriority: priority,
                cancelButton: closeBtn,
                cancelLabel: "Back",
                showCancel: true,
                handleCancel: true,
                leftStickScroll: leftStickScroll,
                scrollRect: scroll);
            scope.RegisterControllerOnlySelectable(closeBtn, persistInInspector: true);
        }

        private static void DisableAllScrollbars(Transform root)
        {
            if (root == null) return;
            var scrollbars = root.GetComponentsInChildren<Scrollbar>(true);
            for (int i = 0; i < scrollbars.Length; i++)
            {
                var sb = scrollbars[i];
                if (sb == null) continue;
                var nav = sb.navigation;
                if (nav.mode != Navigation.Mode.None)
                {
                    nav.mode = Navigation.Mode.None;
                    sb.navigation = nav;
                }
            }
        }

        private static void DisableAllScrollbarsInScene(UnityEngine.SceneManagement.Scene scene)
        {
            if (!scene.IsValid()) return;
            var roots = scene.GetRootGameObjects();
            for (int i = 0; i < roots.Length; i++)
            {
                DisableAllScrollbars(roots[i].transform);
            }
        }
    }
}
