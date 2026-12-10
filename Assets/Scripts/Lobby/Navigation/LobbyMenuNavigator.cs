using System;
using System.Collections.Generic;
using JSAM;
using TMPro;
using Unite.Multiplayer;
using Unite.UI.ControllerNavigation;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace Unite.UI.LobbyNavigation
{
    public readonly struct LobbyNavigationSnapshot
    {
        public LobbyMenuId CurrentMenu { get; }
        public int StackDepth { get; }
        public bool CanGoBack { get; }
        public Transform ActiveFocusRoot { get; }

        public LobbyNavigationSnapshot(LobbyMenuId currentMenu, int stackDepth, bool canGoBack, Transform activeFocusRoot)
        {
            CurrentMenu = currentMenu;
            StackDepth = stackDepth;
            CanGoBack = canGoBack;
            ActiveFocusRoot = activeFocusRoot;
        }
    }

    /// <summary>
    /// Coordinates Lobby Scene menu history, visibility stacking, smart back navigation,
    /// and controller-ready focus scoping / restoration.
    /// </summary>
    public class LobbyMenuNavigator : MonoBehaviour
    {
        private sealed class RegisteredMenu
        {
            public LobbyMenuId MenuId;
            public GameObject Root;
            public GameObject PairedScene;
            public LobbyMenuPresentation Presentation;
            public LobbyMenuScreen Screen;
            public Selectable FallbackDefaultSelected;
        }

        private readonly LobbyNavigationStack stack = new LobbyNavigationStack();
        private readonly Dictionary<LobbyMenuId, RegisteredMenu> menus = new Dictionary<LobbyMenuId, RegisteredMenu>();
        private readonly List<LobbyMenuId> visibleMenusBuffer = new List<LobbyMenuId>(4);
        private readonly HashSet<GameObject> activeScenesBuffer = new HashSet<GameObject>();
        private readonly Dictionary<Transform, GameObject> lastValidSelectionByScope = new Dictionary<Transform, GameObject>();

        private GameObject sceneRoot;
        private Action<LobbyMenuId, bool> onMenuActivated;
        private Action<LobbyMenuId> onBeforeMenuBackExit;
        private Func<LobbyMenuId, bool> onRootBackRequested;

        private bool isNavigating;
        private bool pendingFocusRefresh;
        private GameObject lastScrolledSelection;
        private Transform lastActiveFocusRoot;
        private GameObject selectionBeforeSettings;
        private bool wasSettingsOpen;
        private bool wasBlockingControlActive;

        public LobbyNavigationStack Stack => stack;
        public LobbyMenuId CurrentMenuId => stack.CurrentMenuId;
        public bool CanGoBack => stack.CanGoBack;
        public LobbyNavigationInputMode CurrentInputMode { get; private set; } = LobbyNavigationInputMode.Pointer;

        public event Action<LobbyNavigationSnapshot> OnNavigationChanged;
        public event Action<LobbyNavigationInputMode> OnInputModeChanged;

        public void Initialize(
            GameObject lobbySceneRoot,
            Action<LobbyMenuId, bool> menuActivatedCallback = null,
            Action<LobbyMenuId> beforeMenuBackExitCallback = null,
            Func<LobbyMenuId, bool> rootBackRequestedCallback = null)
        {
            sceneRoot = lobbySceneRoot;
            onMenuActivated = menuActivatedCallback;
            onBeforeMenuBackExit = beforeMenuBackExitCallback;
            onRootBackRequested = rootBackRequestedCallback;
            menus.Clear();
            stack.Clear();
            lastValidSelectionByScope.Clear();
            lastScrolledSelection = null;
            lastActiveFocusRoot = null;
            selectionBeforeSettings = null;
            wasSettingsOpen = false;
        }

        public void RegisterMenu(
            LobbyMenuId menuId,
            GameObject root,
            LobbyMenuPresentation defaultPresentation,
            GameObject pairedScene = null,
            Selectable defaultSelected = null)
        {
            if (menuId == LobbyMenuId.None || root == null) return;

            var screen = root.GetComponent<LobbyMenuScreen>();
            var presentation = screen != null ? screen.Presentation : defaultPresentation;

            var scope = root.GetComponent<ControllerMenuScope>();
            if (scope == null)
            {
                scope = root.AddComponent<ControllerMenuScope>();
                scope.Configure(
                    name: menuId.ToString(),
                    scopePriority: presentation == LobbyMenuPresentation.Overlay ? 10 : 0,
                    defaultFocus: screen != null && screen.DefaultSelected != null ? screen.DefaultSelected : defaultSelected,
                    cancelButton: screen != null ? screen.BackButton : null,
                    cancelLabel: menuId == LobbyMenuId.PartyLobby ? "Leave" : "Back",
                    showCancel: menuId != LobbyMenuId.MainMenu,
                    handleCancel: screen == null || screen.AllowCancelInput,
                    rememberSelection: screen == null || screen.RestoreLastSelectionOnReturn,
                    confine: true);
            }

            LobbyMenuId capturedMenuId = menuId;
            scope.SetRuntimeCancelHandler(
                () => NavigateBack(triggeredByInput: true),
                () => CanShowBackPromptForMenu(capturedMenuId),
                capturedMenuId == LobbyMenuId.PartyLobby ? "Leave" : "Back");

            menus[menuId] = new RegisteredMenu
            {
                MenuId = menuId,
                Root = root,
                PairedScene = pairedScene,
                Presentation = presentation,
                Screen = screen,
                FallbackDefaultSelected = defaultSelected
            };
        }

        public void SetRoot(LobbyMenuId menuId)
        {
            if (!menus.ContainsKey(menuId)) return;

            stack.SetRoot(menuId);
            ApplyVisibility(menuId, isReturning: false);
            FocusCurrentMenu(restorePrevious: false);
            NotifyNavigationChanged();
        }

        public void OpenMenu(LobbyMenuId menuId)
        {
            if (!menus.TryGetValue(menuId, out var target)) return;

            if (target.Presentation == LobbyMenuPresentation.Root || stack.IsEmpty)
            {
                SetRoot(menuId);
                return;
            }

            if (stack.CurrentMenuId == menuId)
            {
                ApplyVisibility(menuId, isReturning: false);
                RequestFocusRefresh();
                return;
            }

            var previousSelection = CaptureCurrentSelectionForTopMenu();
            if (!stack.Push(menuId, target.Presentation, previousSelection))
            {
                return;
            }

            ApplyVisibility(menuId, isReturning: false);
            FocusCurrentMenu(restorePrevious: false);
            NotifyNavigationChanged();
        }

        public bool NavigateBack(bool triggeredByInput = false)
        {
            if (isNavigating) return false;
            if (sceneRoot != null && !sceneRoot.activeInHierarchy) return false;

            isNavigating = true;
            try
            {
                if (triggeredByInput && SettingsManager.Instance != null && SettingsManager.Instance.IsMenuOpen)
                {
                    if (SettingsManager.Instance.TryHandleBack())
                    {
                        PlayBackSoundSafe();
                        return true;
                    }
                }

                if (stack.IsEmpty) return false;

                var currentId = stack.CurrentMenuId;
                if (menus.TryGetValue(currentId, out var currentMenu) && currentMenu.Root != null)
                {
                    if (triggeredByInput && currentMenu.Screen != null && !currentMenu.Screen.AllowCancelInput)
                    {
                        return false;
                    }

                    if (TryInvokeInternalBackHandlers(currentMenu.Root))
                    {
                        RequestFocusRefresh();
                        NotifyNavigationChanged();
                        return true;
                    }
                }

                if (!stack.CanGoBack)
                {
                    if (triggeredByInput && onRootBackRequested != null)
                    {
                        return onRootBackRequested.Invoke(currentId);
                    }
                    return false;
                }

                if (currentMenu != null && currentMenu.Root != null)
                {
                    InvokeExitHandlers(currentMenu.Root);
                }

                onBeforeMenuBackExit?.Invoke(currentId);

                if (triggeredByInput)
                {
                    PlayBackSoundSafe();
                }

                if (!stack.Pop(out _, out var revealed))
                {
                    return false;
                }

                ApplyVisibility(revealed.MenuId, isReturning: true);
                FocusCurrentMenu(restorePrevious: true);
                NotifyNavigationChanged();
                return true;
            }
            finally
            {
                isNavigating = false;
            }
        }

        public void RequestFocusRefresh()
        {
            pendingFocusRefresh = true;
        }

        public Transform GetActiveFocusRoot()
        {
            if (SettingsManager.Instance != null && SettingsManager.Instance.IsMenuOpen)
            {
                var settingsRoot = SettingsManager.Instance.ActiveOverlayRoot;
                if (settingsRoot != null && settingsRoot.gameObject.activeInHierarchy)
                {
                    return settingsRoot;
                }
            }

            if (stack.IsEmpty || !menus.TryGetValue(stack.CurrentMenuId, out var current) || current.Root == null)
            {
                return null;
            }

            var providedRoot = FindProvidedFocusRoot(current.Root);
            if (providedRoot != null)
            {
                return providedRoot;
            }

            return current.Root.transform;
        }

        private void Update()
        {
            if (!IsLobbyInputActive())
            {
                wasBlockingControlActive = false;
                return;
            }

            UpdateInputMode();
            TrackSettingsOverlayTransition();

            bool blockingControlNow = IsTextInputOrDropdownBlockingCancel();
            bool suppressCancel = blockingControlNow || wasBlockingControlActive;
            wasBlockingControlActive = blockingControlNow;

            if (IsInputBlockedByModal() || suppressCancel) return;

            if (WasCancelPressedThisFrame())
            {
                bool isGamepadCancel = ControllerInputResolver.WasButtonPressedThisFrame(ControllerPromptButton.Cancel);
                if (isGamepadCancel)
                {
                    SetInputMode(LobbyNavigationInputMode.Navigation);
                }

                if (NavigateBack(triggeredByInput: true) && isGamepadCancel)
                {
                    ControllerInputResolver.ConsumeButton(ControllerPromptButton.Cancel);
                }
            }
        }

        private void LateUpdate()
        {
            if (!IsLobbyInputActive()) return;
            if (IsInputBlockedByModal()) return;

            var eventSystem = EventSystem.current;
            if (eventSystem == null) return;

            var activeScope = GetActiveFocusRoot();
            if (activeScope == null) return;

            if (activeScope != lastActiveFocusRoot)
            {
                lastActiveFocusRoot = activeScope;
                lastScrolledSelection = null;
                pendingFocusRefresh = true;
            }

            var currentSelected = eventSystem.currentSelectedGameObject;
            bool isSettingsOpen = SettingsManager.Instance != null && SettingsManager.Instance.IsMenuOpen;

            if (IsSelectionValidInScope(currentSelected, activeScope, allowDropdownDescendants: true))
            {
                lastValidSelectionByScope[activeScope] = currentSelected;
                if (!isSettingsOpen)
                {
                    stack.RecordSelection(currentSelected);
                }

                if (CurrentInputMode == LobbyNavigationInputMode.Navigation)
                {
                    ScrollSelectionIntoView(currentSelected);
                }
                pendingFocusRefresh = false;
                return;
            }

            // Never allow selection to linger on a background menu behind an active overlay or modal.
            if (currentSelected != null && !IsChildOrDropdownOf(currentSelected, activeScope))
            {
                if (CurrentInputMode == LobbyNavigationInputMode.Navigation)
                {
                    RestoreOrSelectDefaultInScope(activeScope, eventSystem);
                }
                else
                {
                    eventSystem.SetSelectedGameObject(null);
                }
                pendingFocusRefresh = false;
                return;
            }

            if (CurrentInputMode == LobbyNavigationInputMode.Navigation || pendingFocusRefresh)
            {
                if (CurrentInputMode == LobbyNavigationInputMode.Navigation)
                {
                    RestoreOrSelectDefaultInScope(activeScope, eventSystem);
                }
                pendingFocusRefresh = false;
            }
        }

        private void ApplyVisibility(LobbyMenuId activatedMenuId, bool isReturning)
        {
            stack.GetVisibleMenus(visibleMenusBuffer);
            activeScenesBuffer.Clear();

            foreach (var kvp in menus)
            {
                var menu = kvp.Value;
                bool shouldBeVisible = visibleMenusBuffer.Contains(kvp.Key);
                if (menu.Root != null && menu.Root.activeSelf != shouldBeVisible)
                {
                    menu.Root.SetActive(shouldBeVisible);
                }

                if (shouldBeVisible && menu.PairedScene != null)
                {
                    activeScenesBuffer.Add(menu.PairedScene);
                }
            }

            foreach (var kvp in menus)
            {
                var scene = kvp.Value.PairedScene;
                if (scene == null) continue;
                bool shouldSceneBeActive = activeScenesBuffer.Contains(scene);
                if (scene.activeSelf != shouldSceneBeActive)
                {
                    scene.SetActive(shouldSceneBeActive);
                }
            }

            onMenuActivated?.Invoke(activatedMenuId, isReturning);
        }

        private void FocusCurrentMenu(bool restorePrevious)
        {
            var eventSystem = EventSystem.current;
            var activeScope = GetActiveFocusRoot();
            lastActiveFocusRoot = activeScope;
            lastScrolledSelection = null;

            if (eventSystem == null || activeScope == null)
            {
                pendingFocusRefresh = true;
                return;
            }

            if (CurrentInputMode != LobbyNavigationInputMode.Navigation)
            {
                var selected = eventSystem.currentSelectedGameObject;
                if (selected != null && !IsChildOrDropdownOf(selected, activeScope))
                {
                    eventSystem.SetSelectedGameObject(null);
                }
                return;
            }

            if (restorePrevious && TryRestoreSavedSelection(activeScope, eventSystem))
            {
                return;
            }

            SelectDefaultInScope(activeScope, eventSystem);
        }

        private bool TryRestoreSavedSelection(Transform activeScope, EventSystem eventSystem)
        {
            if (!stack.IsEmpty && menus.TryGetValue(stack.CurrentMenuId, out var current))
            {
                bool allowRestore = current.Screen == null || current.Screen.RestoreLastSelectionOnReturn;
                if (allowRestore)
                {
                    var remembered = stack.Current.LastSelected;
                    if (IsSelectionValidInScope(remembered, activeScope, allowDropdownDescendants: false))
                    {
                        eventSystem.SetSelectedGameObject(remembered);
                        ScrollSelectionIntoView(remembered);
                        return true;
                    }
                }
            }

            if (lastValidSelectionByScope.TryGetValue(activeScope, out var scopeRemembered) &&
                IsSelectionValidInScope(scopeRemembered, activeScope, allowDropdownDescendants: false))
            {
                eventSystem.SetSelectedGameObject(scopeRemembered);
                ScrollSelectionIntoView(scopeRemembered);
                return true;
            }

            return false;
        }

        private void RestoreOrSelectDefaultInScope(Transform activeScope, EventSystem eventSystem)
        {
            if (TryRestoreSavedSelection(activeScope, eventSystem)) return;
            SelectDefaultInScope(activeScope, eventSystem);
        }

        private void SelectDefaultInScope(Transform activeScope, EventSystem eventSystem)
        {
            var best = FindBestSelectable(activeScope);
            if (best != null)
            {
                eventSystem.SetSelectedGameObject(best.gameObject);
                lastValidSelectionByScope[activeScope] = best.gameObject;
                if (SettingsManager.Instance == null || !SettingsManager.Instance.IsMenuOpen)
                {
                    stack.RecordSelection(best.gameObject);
                }
                ScrollSelectionIntoView(best.gameObject);
            }
            else
            {
                eventSystem.SetSelectedGameObject(null);
                pendingFocusRefresh = true;
            }
        }

        private Selectable FindBestSelectable(Transform activeScope)
        {
            if (activeScope == null) return null;

            RegisteredMenu currentMenu = null;
            if (!stack.IsEmpty)
            {
                menus.TryGetValue(stack.CurrentMenuId, out currentMenu);
            }

            bool isSettingsScope = SettingsManager.Instance != null && SettingsManager.Instance.IsMenuOpen;
            if (!isSettingsScope && currentMenu != null && currentMenu.Root != null)
            {
                var provided = FindProvidedDefaultSelectable(currentMenu.Root, activeScope);
                if (provided != null)
                {
                    return provided;
                }

                if (currentMenu.Screen != null && currentMenu.Screen.DefaultSelected != null &&
                    IsSelectionValidInScope(currentMenu.Screen.DefaultSelected.gameObject, activeScope, allowDropdownDescendants: false))
                {
                    return currentMenu.Screen.DefaultSelected;
                }

                if (currentMenu.FallbackDefaultSelected != null &&
                    IsSelectionValidInScope(currentMenu.FallbackDefaultSelected.gameObject, activeScope, allowDropdownDescendants: false))
                {
                    return currentMenu.FallbackDefaultSelected;
                }
            }

            var candidates = activeScope.GetComponentsInChildren<Selectable>(false);
            var scope = activeScope.GetComponentInParent<ControllerMenuScope>();
            for (int i = 0; i < candidates.Length; i++)
            {
                var candidate = candidates[i];
                if (candidate == null || candidate is Scrollbar) continue;
                if (!candidate.gameObject.activeInHierarchy || !candidate.IsInteractable()) continue;
                if (candidate.navigation.mode == Navigation.Mode.None) continue;
                if (scope != null && scope.IsHandledByControllerAction(candidate)) continue;
                if (!isSettingsScope && currentMenu?.Screen != null && currentMenu.Screen.IsExcludedFromDefaultFocus(candidate)) continue;

                return candidate;
            }

            return null;
        }

        private GameObject CaptureCurrentSelectionForTopMenu()
        {
            var eventSystem = EventSystem.current;
            if (eventSystem == null) return null;

            var selected = eventSystem.currentSelectedGameObject;
            var scope = GetActiveFocusRoot();
            if (IsSelectionValidInScope(selected, scope, allowDropdownDescendants: false))
            {
                return selected;
            }

            if (scope != null && lastValidSelectionByScope.TryGetValue(scope, out var lastValid) &&
                IsSelectionValidInScope(lastValid, scope, allowDropdownDescendants: false))
            {
                return lastValid;
            }

            return null;
        }

        private void TrackSettingsOverlayTransition()
        {
            bool isSettingsOpen = SettingsManager.Instance != null && SettingsManager.Instance.IsMenuOpen;
            if (isSettingsOpen == wasSettingsOpen) return;

            wasSettingsOpen = isSettingsOpen;
            var eventSystem = EventSystem.current;

            if (isSettingsOpen)
            {
                selectionBeforeSettings = eventSystem != null ? eventSystem.currentSelectedGameObject : null;
                pendingFocusRefresh = true;
            }
            else if (eventSystem != null && CurrentInputMode == LobbyNavigationInputMode.Navigation)
            {
                var scope = GetActiveFocusRoot();
                if (selectionBeforeSettings != null && IsSelectionValidInScope(selectionBeforeSettings, scope, allowDropdownDescendants: false))
                {
                    eventSystem.SetSelectedGameObject(selectionBeforeSettings);
                }
                else if (scope != null)
                {
                    RestoreOrSelectDefaultInScope(scope, eventSystem);
                }
                selectionBeforeSettings = null;
            }
            else
            {
                selectionBeforeSettings = null;
            }
        }

        private void UpdateInputMode()
        {
            if (ControllerNavigationManager.Instance != null)
            {
                SetInputMode(ControllerNavigationManager.Instance.IsControllerMode
                    ? LobbyNavigationInputMode.Navigation
                    : LobbyNavigationInputMode.Pointer);
                return;
            }

            if (WasNavigationInputDetected())
            {
                SetInputMode(LobbyNavigationInputMode.Navigation);
                return;
            }

            if (WasPointerInputDetected())
            {
                SetInputMode(LobbyNavigationInputMode.Pointer);
            }
        }

        private bool CanShowBackPromptForMenu(LobbyMenuId menuId)
        {
            if (stack.IsEmpty || stack.CurrentMenuId != menuId) return false;
            if (stack.CanGoBack) return true;
            if (menuId == LobbyMenuId.PartyLobby && onRootBackRequested != null)
            {
                return LobbyController.Instance == null || !LobbyController.Instance.IsMatchmaking;
            }
            return false;
        }

        private void SetInputMode(LobbyNavigationInputMode mode)
        {
            if (CurrentInputMode == mode) return;
            CurrentInputMode = mode;
            if (mode == LobbyNavigationInputMode.Navigation)
            {
                pendingFocusRefresh = true;
            }
            OnInputModeChanged?.Invoke(mode);
        }

        private static bool WasNavigationInputDetected()
        {
            var gamepad = ControllerInputResolver.ActiveGamepad;
            if (gamepad != null)
            {
                if (gamepad.leftStick.ReadValue().sqrMagnitude > 0.09f ||
                    gamepad.rightStick.ReadValue().sqrMagnitude > 0.09f ||
                    gamepad.dpad.ReadValue().sqrMagnitude > 0.01f ||
                    gamepad.buttonSouth.wasPressedThisFrame ||
                    gamepad.buttonEast.wasPressedThisFrame ||
                    gamepad.buttonWest.wasPressedThisFrame ||
                    gamepad.buttonNorth.wasPressedThisFrame ||
                    gamepad.leftShoulder.wasPressedThisFrame ||
                    gamepad.rightShoulder.wasPressedThisFrame ||
                    gamepad.startButton.wasPressedThisFrame ||
                    gamepad.selectButton.wasPressedThisFrame)
                {
                    return true;
                }
            }

            return false;
        }

        private static bool WasPointerInputDetected()
        {
            return ControllerInputResolver.WasPointerOrKeyboardInputDetectedThisFrame();
        }

        private static bool WasCancelPressedThisFrame()
        {
            if (ControllerInputResolver.WasButtonPressedThisFrame(ControllerPromptButton.Cancel))
            {
                return true;
            }

            var keyboard = Keyboard.current;
            if (keyboard != null && keyboard.escapeKey.wasPressedThisFrame) return true;

            return false;
        }

        private bool IsLobbyInputActive()
        {
            return isActiveAndEnabled && (sceneRoot == null || sceneRoot.activeInHierarchy);
        }

        private static bool IsInputBlockedByModal()
        {
            if (LoadingScreen.Instance != null && LoadingScreen.Instance.IsBlockingInput) return true;
            if (DialogueSystem.Instance != null && DialogueSystem.Instance.BlocksWorldInput) return true;

            var lobbyController = LobbyController.Instance;
            if (lobbyController != null && !lobbyController.IsHandlingConnectionFailure &&
                (lobbyController.LastConnectionFailure != SessionFailureReason.None ||
                 !string.IsNullOrEmpty(lobbyController.LastOperationError)))
            {
                return true;
            }

            return false;
        }

        private static bool IsInputFieldFocused()
        {
            var selected = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
            if (selected == null) return false;
            if (selected.TryGetComponent<TMP_InputField>(out var tmpInput) && tmpInput.isFocused) return true;
            if (selected.TryGetComponent<InputField>(out var legacyInput) && legacyInput.isFocused) return true;
            return false;
        }

        private static bool IsTextInputOrDropdownBlockingCancel()
        {
            var selected = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
            if (selected == null) return false;

            if (selected.TryGetComponent<TMP_InputField>(out var tmpInput) && tmpInput.isFocused) return true;
            if (selected.TryGetComponent<InputField>(out var legacyInput) && legacyInput.isFocused) return true;

            var dropdown = selected.GetComponentInParent<TMP_Dropdown>();
            if (dropdown != null && dropdown.IsExpanded) return true;

            return false;
        }

        private static bool IsSelectionValidInScope(GameObject candidate, Transform activeScope, bool allowDropdownDescendants)
        {
            if (candidate == null || !candidate.activeInHierarchy) return false;
            if (!candidate.TryGetComponent<Selectable>(out var selectable) || !selectable.IsInteractable()) return false;
            if (selectable is Scrollbar) return false;
            if (selectable.navigation.mode == Navigation.Mode.None) return false;

            if (activeScope != null)
            {
                var scope = activeScope.GetComponentInParent<ControllerMenuScope>();
                if (scope != null && scope.IsHandledByControllerAction(selectable)) return false;
            }

            if (activeScope == null) return true;
            if (candidate.transform.IsChildOf(activeScope)) return true;

            if (allowDropdownDescendants)
            {
                var dropdown = candidate.GetComponentInParent<TMP_Dropdown>();
                if (dropdown != null && dropdown.transform.IsChildOf(activeScope)) return true;
            }

            return false;
        }

        private static bool IsChildOrDropdownOf(GameObject candidate, Transform activeScope)
        {
            if (candidate == null || activeScope == null) return false;
            if (candidate.transform.IsChildOf(activeScope)) return true;
            var dropdown = candidate.GetComponentInParent<TMP_Dropdown>();
            return dropdown != null && dropdown.transform.IsChildOf(activeScope);
        }

        private static bool TryInvokeInternalBackHandlers(GameObject menuRoot)
        {
            if (menuRoot == null) return false;
            var handlers = menuRoot.GetComponentsInChildren<MonoBehaviour>(false);
            // Reverse order gives deeper child sub-panels/popups priority over outer containers.
            for (int i = handlers.Length - 1; i >= 0; i--)
            {
                if (handlers[i] is ILobbyBackHandler backHandler && handlers[i].isActiveAndEnabled)
                {
                    if (backHandler.TryHandleBack())
                    {
                        return true;
                    }
                }
            }
            return false;
        }

        private static void InvokeExitHandlers(GameObject menuRoot)
        {
            if (menuRoot == null) return;
            var behaviours = menuRoot.GetComponentsInChildren<MonoBehaviour>(false);
            for (int i = 0; i < behaviours.Length; i++)
            {
                if (behaviours[i] is ILobbyMenuExitHandler exitHandler && behaviours[i].isActiveAndEnabled)
                {
                    exitHandler.OnNavigateBackExit();
                }
            }
        }

        private static Transform FindProvidedFocusRoot(GameObject menuRoot)
        {
            if (menuRoot == null) return null;
            var behaviours = menuRoot.GetComponentsInChildren<MonoBehaviour>(false);
            // Deeper active sub-panels take precedence over parent containers.
            for (int i = behaviours.Length - 1; i >= 0; i--)
            {
                if (behaviours[i] is ILobbyFocusProvider provider && behaviours[i].isActiveAndEnabled)
                {
                    var root = provider.ActiveFocusRoot;
                    if (root != null && root.gameObject.activeInHierarchy)
                    {
                        return root;
                    }
                }
            }
            return null;
        }

        private static Selectable FindProvidedDefaultSelectable(GameObject menuRoot, Transform activeScope)
        {
            if (menuRoot == null) return null;
            var behaviours = menuRoot.GetComponentsInChildren<MonoBehaviour>(false);
            for (int i = behaviours.Length - 1; i >= 0; i--)
            {
                if (behaviours[i] is ILobbyFocusProvider provider && behaviours[i].isActiveAndEnabled)
                {
                    var provided = provider.GetDefaultSelectable();
                    if (provided != null && IsSelectionValidInScope(provided.gameObject, activeScope, allowDropdownDescendants: false))
                    {
                        return provided;
                    }
                }
            }
            return null;
        }

        private void ScrollSelectionIntoView(GameObject selected)
        {
            if (selected == null || selected == lastScrolledSelection) return;
            lastScrolledSelection = selected;

            var scroll = selected.GetComponentInParent<ScrollRect>();
            if (scroll == null || scroll.content == null) return;

            var viewport = scroll.viewport != null ? scroll.viewport : scroll.GetComponent<RectTransform>();
            if (viewport == null || !selected.transform.IsChildOf(scroll.content)) return;

            var bounds = RectTransformUtility.CalculateRelativeRectTransformBounds(viewport, selected.transform);
            var viewRect = viewport.rect;
            var delta = Vector2.zero;

            if (scroll.vertical)
            {
                if (bounds.max.y > viewRect.yMax) delta.y = viewRect.yMax - bounds.max.y;
                else if (bounds.min.y < viewRect.yMin) delta.y = viewRect.yMin - bounds.min.y;
            }

            if (scroll.horizontal)
            {
                if (bounds.max.x > viewRect.xMax) delta.x = viewRect.xMax - bounds.max.x;
                else if (bounds.min.x < viewRect.xMin) delta.x = viewRect.xMin - bounds.min.x;
            }

            if (Mathf.Approximately(delta.x, 0f) && Mathf.Approximately(delta.y, 0f)) return;
            scroll.StopMovement();
            scroll.content.anchoredPosition += delta;
        }

        private static void PlayBackSoundSafe()
        {
            if (AudioManager.Instance != null)
            {
                AudioManager.PlaySound(DefaultAudioSounds.Home_ui_back_01);
            }
        }

        private void NotifyNavigationChanged()
        {
            OnNavigationChanged?.Invoke(new LobbyNavigationSnapshot(
                stack.CurrentMenuId,
                stack.Count,
                stack.CanGoBack,
                GetActiveFocusRoot()));
        }
    }
}
