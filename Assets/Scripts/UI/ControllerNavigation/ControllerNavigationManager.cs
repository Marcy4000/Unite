using System;
using System.Collections.Generic;
using JSAM;
using TMPro;
using Unite.UI.LobbyNavigation;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Unite.UI.ControllerNavigation
{
    /// <summary>
    /// Global persistent coordinator for controller menu navigation across all scenes.
    /// Drives:
    /// - Gamepad-only controller navigation mode (mouse/keyboard/touch hides NS overlay & bar)
    /// - Auto-detected Nintendo Switch vs Standard gamepad Submit/Cancel/X/Y mapping
    /// - Non-auto-activating input fields (move freely across InputFields; press A to edit, B to exit)
    /// - Scrollbar navigation exclusion + automatic scroll-into-view + Left-Stick text area scrolling
    /// - Switch move SFX (Play_UI_Switch_vSwitch) and boundary wiggle + SFX (Play_UI_Boundary_vNS)
    /// - Active ControllerMenuScope resolution, focus confinement, and redundant shortcut-button exclusion
    /// - Item-specific and menu-level controller button shortcuts
    /// - Shared NS focus frame + DOTween sine-wave arrow overlay & bottom black prompt bar
    /// </summary>
    [DefaultExecutionOrder(-50)]
    public class ControllerNavigationManager : MonoBehaviour
    {
        private const string ResourcesRootPrefabPath = "ControllerNavigation/ControllerNavigationRoot";
        private const string ResourcesThemePath = "ControllerNavigation/DefaultControllerPromptTheme";
        private const float StickScrollSpeed = 720f;
        private const float NavDirectionDeadzone = 0.5f;

        private static readonly ControllerPromptButton[] DispatchableButtons =
        {
            ControllerPromptButton.ActionX,
            ControllerPromptButton.ActionY,
            ControllerPromptButton.LeftBumper,
            ControllerPromptButton.RightBumper,
            ControllerPromptButton.LeftTrigger,
            ControllerPromptButton.RightTrigger,
            ControllerPromptButton.Plus,
            ControllerPromptButton.Minus,
            ControllerPromptButton.LeftStickClick,
            ControllerPromptButton.RightStickClick,
            ControllerPromptButton.DPadUp,
            ControllerPromptButton.DPadDown,
            ControllerPromptButton.DPadLeft,
            ControllerPromptButton.DPadRight
        };

        public static ControllerNavigationManager Instance { get; private set; }

        private static readonly List<ControllerMenuScope> ActiveScopes = new List<ControllerMenuScope>(16);

        [Header("Assets & Views")]
        [SerializeField] private ControllerPromptTheme theme;
        [SerializeField] private ControllerFocusOverlay focusOverlay;
        [SerializeField] private ControllerPromptBarUI promptBar;

        [Header("Behavior")]
        [SerializeField] private ControllerLayoutOverride layoutOverride = ControllerLayoutOverride.Auto;
        [SerializeField] private bool playNavigationMoveSound = true;

        private readonly List<ControllerPromptEntry> rawPromptsBuffer = new List<ControllerPromptEntry>(12);
        private readonly List<ControllerPromptEntry> finalPromptsBuffer = new List<ControllerPromptEntry>(12);
        private readonly HashSet<ControllerPromptButton> seenButtonsBuffer = new HashSet<ControllerPromptButton>();
        private readonly Dictionary<Transform, GameObject> lastSelectionByScope = new Dictionary<Transform, GameObject>();
        private readonly Dictionary<TMP_InputField, bool> savedTmpActivateOnSelect = new Dictionary<TMP_InputField, bool>();
        private readonly Dictionary<InputField, bool> savedLegacyActivateOnSelect = new Dictionary<InputField, bool>();
        private readonly Dictionary<Selectable, Navigation> suppressedOutOfScopeNav = new Dictionary<Selectable, Navigation>();
        private readonly List<Selectable> tempRestoreList = new List<Selectable>(32);
        private readonly List<TMP_InputField> deadTmpBuffer = new List<TMP_InputField>(4);
        private readonly List<InputField> deadLegacyBuffer = new List<InputField>(4);
        private ControllerMenuScope isolatedForScope;
        private int isolatedSelectableCount = -1;

        private bool isControllerMode;
        private bool pendingFocusRefresh;
        private bool suppressMoveSoundOnce;
        private ControllerMenuScope lastActiveScope;
        private GameObject lastFocusedObject;
        private GameObject lastScrolledObject;
        private bool wasBlockingControlActive;
        private int lastKnownSelectableCount = -1;

        // Directional move repeat & boundary feedback tracking
        private MoveDirection heldNavDirection = MoveDirection.None;
        private MoveDirection attemptedMoveDirThisFrame = MoveDirection.None;
        private float nextNavRepeatTime;
        private bool boundaryLatchedForHeldDirection;
        private bool didLeftStickScrollThisFrame;
        private float lastTrackedSliderValue;

        public bool IsControllerMode => isControllerMode;
        public ControllerMenuScope ActiveScope => ResolveActiveScope();
        public ControllerPromptTheme Theme => theme;
        public ControllerFocusOverlay FocusOverlay => focusOverlay;
        public ControllerPromptBarUI PromptBar => promptBar;

        public event Action<bool> OnControllerModeChanged;
        public event Action<ControllerMenuScope> OnActiveScopeChanged;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoBootstrap()
        {
            EnsureInstance();
        }

        public static ControllerNavigationManager EnsureInstance()
        {
            if (Instance != null) return Instance;

            var existing = FindFirstObjectByType<ControllerNavigationManager>();
            if (existing != null)
            {
                Instance = existing;
                return existing;
            }

            var prefab = Resources.Load<GameObject>(ResourcesRootPrefabPath);
            if (prefab != null)
            {
                var instantiated = Instantiate(prefab);
                instantiated.name = "ControllerNavigationManager";
                Instance = instantiated.GetComponent<ControllerNavigationManager>();
                if (Instance != null)
                {
                    return Instance;
                }
            }

            var go = new GameObject("ControllerNavigationManager");
            Instance = go.AddComponent<ControllerNavigationManager>();
            return Instance;
        }

        public static void RegisterScope(ControllerMenuScope scope)
        {
            if (scope == null) return;
            if (!ActiveScopes.Contains(scope))
            {
                ActiveScopes.Add(scope);
            }

            if (Instance != null)
            {
                Instance.RequestFocusRefresh();
            }
        }

        public static void UnregisterScope(ControllerMenuScope scope)
        {
            if (scope == null) return;
            ActiveScopes.Remove(scope);
            if (Instance != null)
            {
                Instance.RequestFocusRefresh();
            }
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            DontDestroyOnLoad(gameObject);

            if (theme == null)
            {
                theme = Resources.Load<ControllerPromptTheme>(ResourcesThemePath);
            }

            ControllerInputResolver.LayoutOverride = layoutOverride;
            EnsureSubViews();
            SceneManager.sceneLoaded += HandleSceneLoaded;
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                RestoreOutOfScopeNavigation();
                RestoreInputFieldActivationSettings();
                SceneManager.sceneLoaded -= HandleSceneLoaded;
                ControllerInputResolver.ResetRuntimeState();
                Instance = null;
            }
        }

        private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            RestoreOutOfScopeNavigation();
            lastActiveScope = null;
            lastFocusedObject = null;
            lastScrolledObject = null;
            lastKnownSelectableCount = -1;
            pendingFocusRefresh = true;
            suppressMoveSoundOnce = true;
            ResetMoveTracking();
            PruneDeadScopes();
        }

        public void RequestFocusRefresh()
        {
            pendingFocusRefresh = true;
        }

        public void SetControllerModeForTesting(bool enabled)
        {
            SetControllerMode(enabled);
        }

        private void EnsureSubViews()
        {
            if (focusOverlay == null)
            {
                focusOverlay = GetComponentInChildren<ControllerFocusOverlay>(true);
                if (focusOverlay == null)
                {
                    var overlayGo = new GameObject("ControllerFocusOverlay");
                    overlayGo.transform.SetParent(transform, false);
                    focusOverlay = overlayGo.AddComponent<ControllerFocusOverlay>();
                }
            }

            if (promptBar == null)
            {
                promptBar = GetComponentInChildren<ControllerPromptBarUI>(true);
                if (promptBar == null)
                {
                    var barGo = new GameObject("ControllerPromptBar");
                    barGo.transform.SetParent(transform, false);
                    promptBar = barGo.AddComponent<ControllerPromptBarUI>();
                }
            }

            focusOverlay.Initialize(theme);
            promptBar.Initialize(theme);
        }

        private void Update()
        {
            attemptedMoveDirThisFrame = MoveDirection.None;
            didLeftStickScrollThisFrame = false;

            ControllerInputResolver.LayoutOverride = layoutOverride;
            bool hasGamepad = ControllerInputResolver.PollGamepadActivity(out bool gamepadActiveThisFrame);

            UpdateControllerMode(hasGamepad, gamepadActiveThisFrame);

            var eventSystem = EventSystem.current;
            ControllerInputResolver.SyncUIInputModule(eventSystem);

            if (IsGloballyBlocked())
            {
                wasBlockingControlActive = false;
                RestoreOutOfScopeNavigation();
                ResetMoveTracking();
                HideOverlays();
                return;
            }

            var activeScope = ResolveActiveScope();
            if (activeScope != lastActiveScope)
            {
                RestoreOutOfScopeNavigation();
                lastActiveScope = activeScope;
                lastScrolledObject = null;
                pendingFocusRefresh = true;
                suppressMoveSoundOnce = true;
                ResetMoveTracking();
                if (activeScope != null)
                {
                    activeScope.ApplyControllerActionExclusions();
                }
                OnActiveScopeChanged?.Invoke(activeScope);
            }

            if (!isControllerMode || !ShouldPresentControllerUI(activeScope))
            {
                wasBlockingControlActive = false;
                RestoreOutOfScopeNavigation();
                ResetMoveTracking();
                HideOverlays();
                return;
            }

            // Ensure scrollbars are excluded, input fields require pressing A, and menus underneath a confined scope are isolated.
            SyncControllerSelectableGuards(force: pendingFocusRefresh);
            SyncOutOfScopeNavigationIsolation(activeScope, force: pendingFocusRefresh);
            if (activeScope != null && pendingFocusRefresh)
            {
                activeScope.ApplyControllerActionExclusions();
            }

            bool blockingControlNow = IsTextInputOrDropdownBlockingCancel();
            bool suppressCancel = blockingControlNow || wasBlockingControlActive;
            wasBlockingControlActive = blockingControlNow;

            if (blockingControlNow)
            {
                ResetMoveTracking();
                if (ControllerInputResolver.WasButtonPressedThisFrame(ControllerPromptButton.Cancel))
                {
                    HandleBlockingControlCancel();
                    ControllerInputResolver.ConsumeButton(ControllerPromptButton.Cancel);
                }
                return;
            }

            // Pressing A (Confirm) on a hovered non-focused InputField enters text edit mode cleanly.
            if (TryActivateHoveredInputFieldOnConfirm(eventSystem))
            {
                ResetMoveTracking();
                return;
            }

            UpdateMoveDirectionTracking(eventSystem);
            ProcessShortcutButtons(activeScope, eventSystem);

            if (!suppressCancel && ControllerInputResolver.WasButtonPressedThisFrame(ControllerPromptButton.Cancel))
            {
                if (TryHandleCancel(activeScope))
                {
                    ControllerInputResolver.ConsumeButton(ControllerPromptButton.Cancel);
                }
            }

            didLeftStickScrollThisFrame = HandleStickScrolling(activeScope, eventSystem);
        }

        private void LateUpdate()
        {
            if (IsGloballyBlocked())
            {
                HideOverlays();
                return;
            }

            var activeScope = ResolveActiveScope();
            if (!isControllerMode || !ShouldPresentControllerUI(activeScope))
            {
                HideOverlays();
                return;
            }

            var eventSystem = EventSystem.current;
            if (eventSystem == null)
            {
                HideOverlays();
                return;
            }

            SyncControllerSelectableGuards(force: false);
            SyncOutOfScopeNavigationIsolation(activeScope, force: false);
            MaintainFocusInScope(activeScope, eventSystem);

            var currentSelected = eventSystem.currentSelectedGameObject;
            bool selectionChanged = currentSelected != lastFocusedObject;

            if (selectionChanged)
            {
                if (!suppressMoveSoundOnce && playNavigationMoveSound &&
                    currentSelected != null && lastFocusedObject != null)
                {
                    PlayMoveSoundSafe();
                }

                lastFocusedObject = currentSelected;
                lastTrackedSliderValue = ReadSliderValue(currentSelected);
                boundaryLatchedForHeldDirection = false;
                suppressMoveSoundOnce = false;
            }
            else if (currentSelected != null)
            {
                float currentSliderValue = ReadSliderValue(currentSelected);
                bool sliderValueChanged = currentSelected.TryGetComponent<Slider>(out _) &&
                                          !Mathf.Approximately(currentSliderValue, lastTrackedSliderValue);
                lastTrackedSliderValue = currentSliderValue;

                if (attemptedMoveDirThisFrame != MoveDirection.None &&
                    !boundaryLatchedForHeldDirection &&
                    !didLeftStickScrollThisFrame &&
                    !sliderValueChanged &&
                    !suppressMoveSoundOnce &&
                    !IsTextInputOrDropdownBlockingCancel() &&
                    IsDirectionBlocked(currentSelected, attemptedMoveDirThisFrame, activeScope))
                {
                    boundaryLatchedForHeldDirection = true;
                    focusOverlay?.PlayBoundaryWiggle(attemptedMoveDirThisFrame);
                    PlayBoundarySoundSafe();
                }
            }

            if (currentSelected != null && (activeScope == null || activeScope.AutoScrollIntoView))
            {
                ScrollSelectionIntoView(currentSelected);
            }

            // Update shared NS focus frame + DOTween arrow overlay.
            if (DialogueSystem.Instance != null && DialogueSystem.Instance.IsVisible)
            {
                focusOverlay.Hide();
            }
            else
            {
                focusOverlay.UpdateFocusVisual(currentSelected);
            }

            // Rebuild & show bottom black prompt bar.
            BuildPrompts(activeScope, currentSelected, finalPromptsBuffer);
            promptBar.SetPrompts(finalPromptsBuffer);
            promptBar.SetVisible(finalPromptsBuffer.Count > 0);
        }

        private void UpdateControllerMode(bool hasGamepad, bool gamepadActiveThisFrame)
        {
            if (!hasGamepad)
            {
                SetControllerMode(false);
                return;
            }

            // Allow typing on keyboard while actively editing an InputField without exiting controller mode.
            var selectedObj = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
            bool typingInInputField = isControllerMode && IsInputFieldActivelyFocused(selectedObj);

            if (ControllerInputResolver.WasPointerOrKeyboardInputDetectedThisFrame(ignoreKeyboard: typingInInputField))
            {
                SetControllerMode(false);
                return;
            }

            if (gamepadActiveThisFrame)
            {
                SetControllerMode(true);
                return;
            }

            if (!typingInInputField && InputManager.Instance != null && !InputManager.Instance.IsControllerMode && isControllerMode)
            {
                SetControllerMode(false);
            }
        }

        private void SetControllerMode(bool enabled)
        {
            if (isControllerMode == enabled) return;
            isControllerMode = enabled;

            if (enabled)
            {
                pendingFocusRefresh = true;
                suppressMoveSoundOnce = true;
                lastKnownSelectableCount = -1;
                SyncControllerSelectableGuards(force: true);
                var scope = ResolveActiveScope();
                if (scope != null) scope.ApplyControllerActionExclusions();
            }
            else
            {
                ResetMoveTracking();
                RestoreOutOfScopeNavigation();
                RestoreInputFieldActivationSettings();
                HideOverlays();
            }

            OnControllerModeChanged?.Invoke(enabled);
        }

        private void HideOverlays()
        {
            if (focusOverlay != null) focusOverlay.Hide();
            if (promptBar != null) promptBar.SetVisible(false);
        }

        private void ResetMoveTracking()
        {
            heldNavDirection = MoveDirection.None;
            attemptedMoveDirThisFrame = MoveDirection.None;
            nextNavRepeatTime = 0f;
            boundaryLatchedForHeldDirection = false;
        }

        /// <summary>
        /// Enforces controller-friendly rules on active Selectables:
        /// 1. Scrollbars are never selectable via directional navigation.
        /// 2. InputFields do not auto-activate text editing on selection; pressing A enters edit mode.
        /// </summary>
        public void SyncControllerSelectableGuards(bool force)
        {
            int count = Selectable.allSelectableCount;
            if (!force && count == lastKnownSelectableCount) return;
            lastKnownSelectableCount = count;

            var all = Selectable.allSelectablesArray;
            for (int i = 0; i < count; i++)
            {
                var sel = all[i];
                if (sel == null) continue;

                if (sel is Scrollbar)
                {
                    var nav = sel.navigation;
                    if (nav.mode != Navigation.Mode.None)
                    {
                        nav.mode = Navigation.Mode.None;
                        sel.navigation = nav;
                    }
                }
                else if (sel is TMP_InputField tmpInput)
                {
                    if (!savedTmpActivateOnSelect.ContainsKey(tmpInput))
                    {
                        savedTmpActivateOnSelect[tmpInput] = tmpInput.shouldActivateOnSelect;
                    }
                    if (tmpInput.shouldActivateOnSelect)
                    {
                        tmpInput.shouldActivateOnSelect = false;
                    }
                }
                else if (sel is InputField legacyInput)
                {
                    if (!savedLegacyActivateOnSelect.ContainsKey(legacyInput))
                    {
                        savedLegacyActivateOnSelect[legacyInput] = legacyInput.shouldActivateOnSelect;
                    }
                    if (legacyInput.shouldActivateOnSelect)
                    {
                        legacyInput.shouldActivateOnSelect = false;
                    }
                }
            }
        }

        private void RestoreInputFieldActivationSettings()
        {
            deadTmpBuffer.Clear();
            foreach (var kvp in savedTmpActivateOnSelect)
            {
                if (kvp.Key != null)
                {
                    kvp.Key.shouldActivateOnSelect = kvp.Value;
                }
                else
                {
                    deadTmpBuffer.Add(kvp.Key);
                }
            }
            savedTmpActivateOnSelect.Clear();

            deadLegacyBuffer.Clear();
            foreach (var kvp in savedLegacyActivateOnSelect)
            {
                if (kvp.Key != null)
                {
                    kvp.Key.shouldActivateOnSelect = kvp.Value;
                }
                else
                {
                    deadLegacyBuffer.Add(kvp.Key);
                }
            }
            savedLegacyActivateOnSelect.Clear();
        }

        /// <summary>
        /// Isolates Unity's automatic/explicit navigation to the active confined <see cref="ControllerMenuScope"/>
        /// by temporarily setting <see cref="Navigation.Mode.None"/> on selectables outside the scope
        /// (preventing submenus or overlays from conflicting with buttons from menus underneath).
        /// Restores original navigation settings cleanly whenever the active scope changes or controller mode exits.
        /// </summary>
        public void SyncOutOfScopeNavigationIsolation(ControllerMenuScope activeScope, bool force)
        {
            if (activeScope == null || !activeScope.ConfineNavigationToScope)
            {
                RestoreOutOfScopeNavigation();
                return;
            }

            if (isolatedForScope != activeScope)
            {
                RestoreOutOfScopeNavigation();
                isolatedForScope = activeScope;
                isolatedSelectableCount = -1;
            }

            int count = Selectable.allSelectableCount;
            if (!force && count == isolatedSelectableCount) return;
            isolatedSelectableCount = count;

            Transform scopeRoot = activeScope.FocusRoot;

            // Restore any previously suppressed selectable that is now inside this scope (or a dropdown descendant).
            tempRestoreList.Clear();
            foreach (var kvp in suppressedOutOfScopeNav)
            {
                var sel = kvp.Key;
                if (sel == null || IsSelectableInsideOrDropdownOf(sel, scopeRoot))
                {
                    tempRestoreList.Add(sel);
                }
            }

            for (int i = 0; i < tempRestoreList.Count; i++)
            {
                var sel = tempRestoreList[i];
                if (sel != null && suppressedOutOfScopeNav.TryGetValue(sel, out var savedNav))
                {
                    if (sel.navigation.mode == Navigation.Mode.None)
                    {
                        sel.navigation = savedNav;
                    }
                }
                suppressedOutOfScopeNav.Remove(sel);
            }

            // Suppress any active selectable outside this confined scope.
            var all = Selectable.allSelectablesArray;
            for (int i = 0; i < count; i++)
            {
                var sel = all[i];
                if (sel == null || sel is Scrollbar) continue;
                if (IsSelectableInsideOrDropdownOf(sel, scopeRoot)) continue;

                var nav = sel.navigation;
                if (nav.mode == Navigation.Mode.None) continue;

                if (!suppressedOutOfScopeNav.ContainsKey(sel))
                {
                    suppressedOutOfScopeNav[sel] = nav;
                }

                nav.mode = Navigation.Mode.None;
                sel.navigation = nav;
            }
        }

        public void RestoreOutOfScopeNavigation()
        {
            if (suppressedOutOfScopeNav.Count > 0)
            {
                foreach (var kvp in suppressedOutOfScopeNav)
                {
                    var sel = kvp.Key;
                    if (sel != null && sel.navigation.mode == Navigation.Mode.None)
                    {
                        sel.navigation = kvp.Value;
                    }
                }
                suppressedOutOfScopeNav.Clear();
            }

            isolatedForScope = null;
            isolatedSelectableCount = -1;
        }

        private static bool IsSelectableInsideOrDropdownOf(Selectable sel, Transform scopeRoot)
        {
            if (sel == null || scopeRoot == null) return false;
            if (sel.transform.IsChildOf(scopeRoot)) return true;

            var dropdown = sel.GetComponentInParent<TMP_Dropdown>();
            return dropdown != null && dropdown.transform.IsChildOf(scopeRoot);
        }

        private static void PrepareSelectableForControllerFocus(GameObject target)
        {
            if (target == null) return;
            if (target.TryGetComponent<TMP_InputField>(out var tmpInput))
            {
                tmpInput.shouldActivateOnSelect = false;
            }
            else if (target.TryGetComponent<InputField>(out var legacyInput))
            {
                legacyInput.shouldActivateOnSelect = false;
            }
        }

        private static bool TryActivateHoveredInputFieldOnConfirm(EventSystem eventSystem)
        {
            if (eventSystem == null) return false;
            var selected = eventSystem.currentSelectedGameObject;
            if (selected == null) return false;

            if (!ControllerInputResolver.WasButtonPressedThisFrame(ControllerPromptButton.Confirm))
            {
                return false;
            }

            if (selected.TryGetComponent<TMP_InputField>(out var tmpInput) && tmpInput.IsInteractable() && !tmpInput.isFocused)
            {
                tmpInput.ActivateInputField();
                ControllerInputResolver.ConsumeButton(ControllerPromptButton.Confirm);
                return true;
            }

            if (selected.TryGetComponent<InputField>(out var legacyInput) && legacyInput.IsInteractable() && !legacyInput.isFocused)
            {
                legacyInput.ActivateInputField();
                ControllerInputResolver.ConsumeButton(ControllerPromptButton.Confirm);
                return true;
            }

            return false;
        }

        private void UpdateMoveDirectionTracking(EventSystem eventSystem)
        {
            var navVec = ControllerInputResolver.ReadNavigationVector();
            MoveDirection dir = VectorToMoveDirection(navVec);

            if (dir == MoveDirection.None)
            {
                ResetMoveTracking();
                return;
            }

            float repeatDelay = 0.5f;
            float repeatRate = 0.1f;
            if (eventSystem != null && eventSystem.currentInputModule is InputSystemUIInputModule uiModule)
            {
                repeatDelay = Mathf.Max(0.1f, uiModule.moveRepeatDelay);
                repeatRate = Mathf.Max(0.04f, uiModule.moveRepeatRate);
            }

            float now = Time.unscaledTime;
            if (dir != heldNavDirection)
            {
                heldNavDirection = dir;
                attemptedMoveDirThisFrame = dir;
                nextNavRepeatTime = now + repeatDelay;
                boundaryLatchedForHeldDirection = false;
            }
            else if (now >= nextNavRepeatTime)
            {
                attemptedMoveDirThisFrame = dir;
                nextNavRepeatTime = now + repeatRate;
            }
            else
            {
                attemptedMoveDirThisFrame = MoveDirection.None;
            }
        }

        private static MoveDirection VectorToMoveDirection(Vector2 vec)
        {
            float absX = Mathf.Abs(vec.x);
            float absY = Mathf.Abs(vec.y);
            if (absX < NavDirectionDeadzone && absY < NavDirectionDeadzone)
            {
                return MoveDirection.None;
            }

            if (absX >= absY)
            {
                return vec.x > 0f ? MoveDirection.Right : MoveDirection.Left;
            }

            return vec.y > 0f ? MoveDirection.Up : MoveDirection.Down;
        }

        private bool IsDirectionBlocked(GameObject selectedObj, MoveDirection dir, ControllerMenuScope activeScope)
        {
            if (selectedObj == null || dir == MoveDirection.None) return false;
            if (!selectedObj.TryGetComponent<Selectable>(out var sel)) return false;

            // Check Slider axis boundaries accurately so adjusting a slider never falsely triggers boundary wiggle.
            if (sel is Slider slider)
            {
                bool isHorizontal = slider.direction == Slider.Direction.LeftToRight || slider.direction == Slider.Direction.RightToLeft;
                if (isHorizontal && (dir == MoveDirection.Left || dir == MoveDirection.Right))
                {
                    bool increases = (slider.direction == Slider.Direction.LeftToRight && dir == MoveDirection.Right) ||
                                     (slider.direction == Slider.Direction.RightToLeft && dir == MoveDirection.Left);
                    bool atLimit = increases
                        ? Mathf.Approximately(slider.value, slider.maxValue)
                        : Mathf.Approximately(slider.value, slider.minValue);
                    if (!atLimit) return false;
                }
                else if (!isHorizontal && (dir == MoveDirection.Up || dir == MoveDirection.Down))
                {
                    bool increases = (slider.direction == Slider.Direction.BottomToTop && dir == MoveDirection.Up) ||
                                     (slider.direction == Slider.Direction.TopToBottom && dir == MoveDirection.Down);
                    bool atLimit = increases
                        ? Mathf.Approximately(slider.value, slider.maxValue)
                        : Mathf.Approximately(slider.value, slider.minValue);
                    if (!atLimit) return false;
                }
            }

            Selectable next = FindSelectableInDirection(sel, dir);
            if (next == null || next == sel) return true;

            Transform scopeRoot = activeScope != null ? activeScope.FocusRoot : null;
            return !IsSelectionValidInScope(next.gameObject, scopeRoot, allowDropdownDescendants: true, activeScope: activeScope);
        }

        private static Selectable FindSelectableInDirection(Selectable sel, MoveDirection dir)
        {
            if (sel == null) return null;
            switch (dir)
            {
                case MoveDirection.Left:
                    return sel.FindSelectableOnLeft();
                case MoveDirection.Right:
                    return sel.FindSelectableOnRight();
                case MoveDirection.Up:
                    return sel.FindSelectableOnUp();
                case MoveDirection.Down:
                    return sel.FindSelectableOnDown();
                default:
                    return null;
            }
        }

        private static float ReadSliderValue(GameObject obj)
        {
            if (obj != null && obj.TryGetComponent<Slider>(out var slider))
            {
                return slider.value;
            }
            return 0f;
        }

        private bool ShouldPresentControllerUI(ControllerMenuScope activeScope)
        {
            // During active match gameplay, only show controller menu UI if a menu/modal scope is open
            // (e.g., Settings, Surrender, Dialogue) — never interfere with combat controls.
            if (GameManager.Instance != null &&
                (GameManager.Instance.GameState == GameState.Playing ||
                 GameManager.Instance.GameState == GameState.Starting))
            {
                if (activeScope != null) return true;
                if (SettingsManager.Instance != null && SettingsManager.Instance.IsMenuOpen) return true;
                if (DialogueSystem.Instance != null && DialogueSystem.Instance.BlocksWorldInput) return true;
                return false;
            }

            // In Open World (ChineseLobby), only engage controller menu UI when a menu/overlay scope is active!
            if (IsInOpenWorldExplorationWithoutMenu(activeScope))
            {
                return false;
            }

            return true;
        }

        private static bool IsInOpenWorldExplorationWithoutMenu(ControllerMenuScope activeScope)
        {
            if (activeScope != null) return false;
            if (SettingsManager.Instance != null && SettingsManager.Instance.IsMenuOpen) return false;
            if (DialogueSystem.Instance != null && DialogueSystem.Instance.BlocksWorldInput) return false;

            var scene = SceneManager.GetActiveScene();
            return scene.IsValid() && string.Equals(scene.name, "ChineseLobby", StringComparison.OrdinalIgnoreCase);
        }

        private static bool IsGloballyBlocked()
        {
            if (LoadingScreen.Instance != null && LoadingScreen.Instance.IsBlockingInput)
            {
                return true;
            }

            return false;
        }

        private ControllerMenuScope ResolveActiveScope()
        {
            PruneDeadScopes();
            ControllerMenuScope best = null;
            int bestDepth = -1;

            for (int i = 0; i < ActiveScopes.Count; i++)
            {
                var scope = ActiveScopes[i];
                if (scope == null || !scope.isActiveAndEnabled || !scope.gameObject.activeInHierarchy)
                {
                    continue;
                }

                int depth = GetTransformDepth(scope.transform);
                if (best == null ||
                    scope.Priority > best.Priority ||
                    (scope.Priority == best.Priority && depth > bestDepth) ||
                    (scope.Priority == best.Priority && depth == bestDepth && scope.ActivationOrder > best.ActivationOrder))
                {
                    best = scope;
                    bestDepth = depth;
                }
            }

            return best;
        }

        private static void PruneDeadScopes()
        {
            for (int i = ActiveScopes.Count - 1; i >= 0; i--)
            {
                if (ActiveScopes[i] == null)
                {
                    ActiveScopes.RemoveAt(i);
                }
            }
        }

        private static int GetTransformDepth(Transform t)
        {
            int depth = 0;
            while (t != null)
            {
                depth++;
                t = t.parent;
            }
            return depth;
        }

        private void MaintainFocusInScope(ControllerMenuScope activeScope, EventSystem eventSystem)
        {
            var currentSelected = eventSystem.currentSelectedGameObject;
            Transform scopeRoot = activeScope != null ? activeScope.FocusRoot : null;

            if (activeScope != null)
            {
                bool valid = IsSelectionValidInScope(currentSelected, scopeRoot, allowDropdownDescendants: true, activeScope: activeScope);
                if (valid)
                {
                    lastSelectionByScope[scopeRoot] = currentSelected;
                    if (activeScope.RememberLastSelection && !IsDropdownDescendantOutsideScope(currentSelected, scopeRoot))
                    {
                        activeScope.LastRememberedSelection = currentSelected;
                    }
                    pendingFocusRefresh = false;
                    return;
                }

                if (activeScope.ConfineNavigationToScope || currentSelected == null || pendingFocusRefresh)
                {
                    if (activeScope.AutoFocusOnEnable || currentSelected != null || pendingFocusRefresh)
                    {
                        SelectBestInScope(activeScope, scopeRoot, eventSystem);
                    }
                }
                pendingFocusRefresh = false;
                return;
            }

            // Fallback when scene has no ControllerMenuScope yet: ensure some valid non-scrollbar Selectable is focused.
            if (!IsSelectableValid(currentSelected))
            {
                var fallback = FindFirstInteractableInActiveScene();
                if (fallback != null)
                {
                    PrepareSelectableForControllerFocus(fallback.gameObject);
                    suppressMoveSoundOnce = true;
                    eventSystem.SetSelectedGameObject(fallback.gameObject);
                }
            }
            pendingFocusRefresh = false;
        }

        private void SelectBestInScope(ControllerMenuScope scope, Transform scopeRoot, EventSystem eventSystem)
        {
            if (scope.RememberLastSelection)
            {
                if (IsSelectionValidInScope(scope.LastRememberedSelection, scopeRoot, allowDropdownDescendants: false, activeScope: scope))
                {
                    PrepareSelectableForControllerFocus(scope.LastRememberedSelection);
                    suppressMoveSoundOnce = true;
                    eventSystem.SetSelectedGameObject(scope.LastRememberedSelection);
                    return;
                }

                if (lastSelectionByScope.TryGetValue(scopeRoot, out var remembered) &&
                    IsSelectionValidInScope(remembered, scopeRoot, allowDropdownDescendants: false, activeScope: scope))
                {
                    PrepareSelectableForControllerFocus(remembered);
                    suppressMoveSoundOnce = true;
                    eventSystem.SetSelectedGameObject(remembered);
                    return;
                }
            }

            var defaultSel = scope.ResolveDefaultSelectable();
            if (defaultSel != null && IsSelectionValidInScope(defaultSel.gameObject, scopeRoot, allowDropdownDescendants: false, activeScope: scope))
            {
                PrepareSelectableForControllerFocus(defaultSel.gameObject);
                suppressMoveSoundOnce = true;
                eventSystem.SetSelectedGameObject(defaultSel.gameObject);
                return;
            }

            // Check ILobbyFocusProvider on scope root if present.
            var providers = scopeRoot.GetComponentsInChildren<MonoBehaviour>(false);
            for (int i = providers.Length - 1; i >= 0; i--)
            {
                if (providers[i] is ILobbyFocusProvider lobbyProvider && providers[i].isActiveAndEnabled)
                {
                    var provided = lobbyProvider.GetDefaultSelectable();
                    if (provided != null && IsSelectionValidInScope(provided.gameObject, scopeRoot, allowDropdownDescendants: false, activeScope: scope))
                    {
                        PrepareSelectableForControllerFocus(provided.gameObject);
                        suppressMoveSoundOnce = true;
                        eventSystem.SetSelectedGameObject(provided.gameObject);
                        return;
                    }
                }
            }

            // Fall back to first active interactable non-scrollbar, non-shortcut selectable inside scopeRoot.
            var candidates = scopeRoot.GetComponentsInChildren<Selectable>(false);
            for (int i = 0; i < candidates.Length; i++)
            {
                var cand = candidates[i];
                if (cand == null || cand is Scrollbar) continue;
                if (!cand.gameObject.activeInHierarchy || !cand.IsInteractable()) continue;
                if (cand.navigation.mode == Navigation.Mode.None) continue;
                if (scope.IsExcludedFromAutoFocus(cand)) continue;

                PrepareSelectableForControllerFocus(cand.gameObject);
                suppressMoveSoundOnce = true;
                eventSystem.SetSelectedGameObject(cand.gameObject);
                return;
            }

            // If this confined scope has zero navigable controls (e.g. text-only Announcement or Credits popup),
            // clear selection so focus never remains trapped on a background menu behind the popup.
            if (scope.ConfineNavigationToScope && eventSystem.currentSelectedGameObject != null)
            {
                suppressMoveSoundOnce = true;
                eventSystem.SetSelectedGameObject(null);
            }
        }

        private void ProcessShortcutButtons(ControllerMenuScope activeScope, EventSystem eventSystem)
        {
            var selectedObj = eventSystem != null ? eventSystem.currentSelectedGameObject : null;
            var focusTarget = selectedObj != null ? selectedObj.GetComponent<ControllerFocusTarget>() : null;

            for (int i = 0; i < DispatchableButtons.Length; i++)
            {
                var button = DispatchableButtons[i];
                if (!ControllerInputResolver.WasButtonPressedThisFrame(button)) continue;

                // 1. Focused item-specific actions have highest priority.
                if (focusTarget != null && focusTarget.TryHandleItemAction(button, out bool itemSound))
                {
                    ControllerInputResolver.ConsumeButton(button);
                    if (itemSound) PlayConfirmSoundSafe();
                    return;
                }

                // 2. Dynamic IControllerActionProvider handlers on active scope.
                if (activeScope != null && TryInvokeActionProviders(activeScope.FocusRoot, button, selectedObj))
                {
                    ControllerInputResolver.ConsumeButton(button);
                    return;
                }

                // 3. Scope-level Inspector/runtime action bindings.
                if (activeScope != null && activeScope.TryHandleScopeAction(button, out bool scopeSound))
                {
                    ControllerInputResolver.ConsumeButton(button);
                    if (scopeSound) PlayConfirmSoundSafe();
                    return;
                }
            }
        }

        private bool TryHandleCancel(ControllerMenuScope activeScope)
        {
            // 1. Settings overlay takes global top priority if open.
            if (SettingsManager.Instance != null && SettingsManager.Instance.IsMenuOpen)
            {
                if (SettingsManager.Instance.TryHandleBack())
                {
                    PlayBackSoundSafe();
                    return true;
                }
            }

            // 2. Active scope internal IControllerBackHandler / ILobbyBackHandler.
            if (activeScope != null)
            {
                var behaviours = activeScope.FocusRoot.GetComponentsInChildren<MonoBehaviour>(false);
                for (int i = behaviours.Length - 1; i >= 0; i--)
                {
                    var behaviour = behaviours[i];
                    if (behaviour == null || !behaviour.isActiveAndEnabled) continue;

                    if (behaviour is IControllerBackHandler controllerBack && controllerBack.TryHandleControllerBack())
                    {
                        RequestFocusRefresh();
                        return true;
                    }

                    if (behaviour is ILobbyBackHandler lobbyBack && lobbyBack.TryHandleBack())
                    {
                        RequestFocusRefresh();
                        return true;
                    }
                }

                // 3. Scope's own configured cancel handler / back button / UnityEvent.
                if (activeScope.TryInvokeCancel())
                {
                    RequestFocusRefresh();
                    return true;
                }
            }

            return false;
        }

        private static bool TryInvokeActionProviders(Transform scopeRoot, ControllerPromptButton button, GameObject selectedObject)
        {
            if (scopeRoot == null) return false;
            var behaviours = scopeRoot.GetComponentsInChildren<MonoBehaviour>(false);
            for (int i = behaviours.Length - 1; i >= 0; i--)
            {
                if (behaviours[i] is IControllerActionProvider provider && behaviours[i].isActiveAndEnabled)
                {
                    if (provider.TryHandleControllerAction(button, selectedObject))
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        private void BuildPrompts(ControllerMenuScope activeScope, GameObject selectedObject, List<ControllerPromptEntry> output)
        {
            rawPromptsBuffer.Clear();
            output.Clear();
            seenButtonsBuffer.Clear();

            // Special prompts when a Dropdown or InputField is actively capturing input.
            if (IsDropdownExpanded(selectedObject))
            {
                output.Add(new ControllerPromptEntry(ControllerPromptButton.Confirm, "Select", 0));
                output.Add(new ControllerPromptEntry(ControllerPromptButton.Cancel, "Close", 100));
                return;
            }

            if (IsInputFieldActivelyFocused(selectedObject))
            {
                output.Add(new ControllerPromptEntry(ControllerPromptButton.Cancel, "Done", 100));
                return;
            }

            var focusTarget = selectedObject != null ? selectedObject.GetComponent<ControllerFocusTarget>() : null;

            // 1. Confirm (A) prompt based on selected element + target override.
            bool scopeShowsConfirm = activeScope == null || activeScope.ShowConfirmPrompt;
            bool targetHidesConfirm = focusTarget != null && focusTarget.HideConfirmPrompt;
            if (scopeShowsConfirm && !targetHidesConfirm && selectedObject != null &&
                selectedObject.TryGetComponent<Selectable>(out var selectedSelectable) &&
                selectedSelectable.IsInteractable() && !(selectedSelectable is Slider))
            {
                string confirmLabel = ResolveConfirmLabel(selectedSelectable, focusTarget, activeScope);
                if (!string.IsNullOrEmpty(confirmLabel))
                {
                    rawPromptsBuffer.Add(new ControllerPromptEntry(ControllerPromptButton.Confirm, confirmLabel, 0));
                }
            }

            // 2. Item-specific actions (only while this item is selected).
            if (focusTarget != null)
            {
                focusTarget.CollectItemPrompts(rawPromptsBuffer);
            }

            // 3. Dynamic IControllerActionProvider prompts on the active scope.
            if (activeScope != null)
            {
                var behaviours = activeScope.FocusRoot.GetComponentsInChildren<MonoBehaviour>(false);
                for (int i = behaviours.Length - 1; i >= 0; i--)
                {
                    if (behaviours[i] is IControllerActionProvider provider && behaviours[i].isActiveAndEnabled)
                    {
                        provider.CollectControllerPrompts(rawPromptsBuffer, selectedObject);
                    }
                }

                // 4. Scope-level Inspector/runtime menu actions.
                activeScope.CollectScopePrompts(rawPromptsBuffer);

                // 5. Cancel (B) prompt.
                if (activeScope.ShowCancelPrompt && CanScopeShowCancelPrompt(activeScope))
                {
                    rawPromptsBuffer.Add(new ControllerPromptEntry(
                        ControllerPromptButton.Cancel,
                        activeScope.CancelPromptLabel,
                        100));
                }
            }

            // Deduplicate by button (earlier/higher-priority entries win) and never include LeftStick navigation.
            for (int i = 0; i < rawPromptsBuffer.Count; i++)
            {
                var entry = rawPromptsBuffer[i];
                if (entry.Button == ControllerPromptButton.LeftStick) continue;
                if (string.IsNullOrEmpty(entry.Label)) continue;
                if (seenButtonsBuffer.Add(entry.Button))
                {
                    output.Add(entry);
                }
            }

            output.Sort((a, b) =>
            {
                int cmp = a.SortOrder.CompareTo(b.SortOrder);
                return cmp != 0 ? cmp : ((int)a.Button).CompareTo((int)b.Button);
            });
        }

        private static bool CanScopeShowCancelPrompt(ControllerMenuScope activeScope)
        {
            if (!activeScope.HandleCancelButton) return true;
            if (activeScope.CanTriggerCancel()) return true;

            var behaviours = activeScope.FocusRoot.GetComponentsInChildren<MonoBehaviour>(false);
            for (int i = 0; i < behaviours.Length; i++)
            {
                if (behaviours[i] != null && behaviours[i].isActiveAndEnabled &&
                    (behaviours[i] is IControllerBackHandler || behaviours[i] is ILobbyBackHandler))
                {
                    return true;
                }
            }

            return false;
        }

        private static string ResolveConfirmLabel(Selectable selectable, ControllerFocusTarget target, ControllerMenuScope scope)
        {
            if (target != null && target.OverrideConfirmLabel)
            {
                return target.ConfirmLabel;
            }

            if (selectable is TMP_InputField || selectable is InputField) return "Edit";
            if (selectable is TMP_Dropdown || selectable is Dropdown) return "Select";
            if (selectable is Toggle) return scope != null ? scope.DefaultConfirmLabel : "OK";

            return scope != null ? scope.DefaultConfirmLabel : "OK";
        }

        /// <summary>
        /// Handles Left-Stick scrolling in text-area / scroll-only menus (such as Announcements & Credits)
        /// and Right-Stick scrolling in general scrollable menus. Returns true when Left Stick consumed scroll input.
        /// </summary>
        private bool HandleStickScrolling(ControllerMenuScope activeScope, EventSystem eventSystem)
        {
            bool leftStickScrolled = false;
            var selected = eventSystem != null ? eventSystem.currentSelectedGameObject : null;

            // 1. Left-Stick (and D-Pad) scrolling for explicit left-stick scroll scopes or text-only scroll areas.
            var leftStick = ControllerInputResolver.ReadNavigationVector();
            if (leftStick != Vector2.zero)
            {
                bool explicitLeftScroll = activeScope != null && activeScope.AllowLeftStickScroll;
                bool hasNoSelection = selected == null;
                bool blockedInStickDir = selected != null &&
                                         IsDirectionBlocked(selected, VectorToMoveDirection(leftStick), activeScope);

                if (explicitLeftScroll || hasNoSelection || blockedInStickDir)
                {
                    var targetScroll = ResolveScrollRectForLeftStick(activeScope, selected, requireTextOnly: !explicitLeftScroll && !hasNoSelection);
                    if (targetScroll != null)
                    {
                        ApplyScrollInput(targetScroll, leftStick);
                        leftStickScrolled = true;
                    }
                }
            }

            // 2. Right-Stick scrolling (if enabled on scope).
            if (activeScope == null || activeScope.AllowRightStickScroll)
            {
                var rightStick = ControllerInputResolver.ReadRightStick();
                if (rightStick != Vector2.zero)
                {
                    var targetScroll = ResolveScrollRectForRightStick(activeScope, selected);
                    if (targetScroll != null)
                    {
                        ApplyScrollInput(targetScroll, rightStick);
                    }
                }
            }

            return leftStickScrolled;
        }

        private static ScrollRect ResolveScrollRectForLeftStick(ControllerMenuScope activeScope, GameObject selected, bool requireTextOnly)
        {
            if (activeScope != null && activeScope.PrimaryScrollRect != null &&
                IsScrollRectScrollable(activeScope.PrimaryScrollRect))
            {
                if (!requireTextOnly || IsTextOnlyScrollRect(activeScope.PrimaryScrollRect, activeScope))
                {
                    return activeScope.PrimaryScrollRect;
                }
            }

            if (activeScope != null && activeScope.FocusRoot != null)
            {
                var scrolls = activeScope.FocusRoot.GetComponentsInChildren<ScrollRect>(false);
                for (int i = 0; i < scrolls.Length; i++)
                {
                    var scroll = scrolls[i];
                    if (!IsScrollRectScrollable(scroll)) continue;
                    if (requireTextOnly && !IsTextOnlyScrollRect(scroll, activeScope)) continue;
                    return scroll;
                }
            }

            return null;
        }

        private static ScrollRect ResolveScrollRectForRightStick(ControllerMenuScope activeScope, GameObject selected)
        {
            if (activeScope != null && activeScope.PrimaryScrollRect != null &&
                IsScrollRectScrollable(activeScope.PrimaryScrollRect))
            {
                return activeScope.PrimaryScrollRect;
            }

            if (selected != null)
            {
                var parentScroll = selected.GetComponentInParent<ScrollRect>();
                if (IsScrollRectScrollable(parentScroll)) return parentScroll;
            }

            if (activeScope != null && activeScope.FocusRoot != null)
            {
                var scrolls = activeScope.FocusRoot.GetComponentsInChildren<ScrollRect>(false);
                for (int i = 0; i < scrolls.Length; i++)
                {
                    if (IsScrollRectScrollable(scrolls[i])) return scrolls[i];
                }
            }

            return null;
        }

        private static bool IsScrollRectScrollable(ScrollRect scroll)
        {
            if (scroll == null || scroll.content == null || !scroll.gameObject.activeInHierarchy || !scroll.enabled)
            {
                return false;
            }

            var viewport = scroll.viewport != null ? scroll.viewport : scroll.GetComponent<RectTransform>();
            if (viewport == null) return false;

            if (scroll.vertical && scroll.content.rect.height - viewport.rect.height > 1f) return true;
            if (scroll.horizontal && scroll.content.rect.width - viewport.rect.width > 1f) return true;
            return false;
        }

        private static bool IsTextOnlyScrollRect(ScrollRect scroll, ControllerMenuScope activeScope)
        {
            if (scroll == null || scroll.content == null) return false;
            var childSelectables = scroll.content.GetComponentsInChildren<Selectable>(false);
            for (int i = 0; i < childSelectables.Length; i++)
            {
                var sel = childSelectables[i];
                if (sel == null || sel is Scrollbar) continue;
                if (!sel.gameObject.activeInHierarchy || !sel.IsInteractable()) continue;
                if (sel.navigation.mode == Navigation.Mode.None) continue;
                if (activeScope != null && activeScope.IsHandledByControllerAction(sel)) continue;
                return false;
            }

            return true;
        }

        private static void ApplyScrollInput(ScrollRect scroll, Vector2 stickInput)
        {
            if (scroll == null || scroll.content == null) return;
            var viewport = scroll.viewport != null ? scroll.viewport : scroll.GetComponent<RectTransform>();
            if (viewport == null) return;

            float dt = Time.unscaledDeltaTime;
            if (scroll.vertical)
            {
                float scrollableHeight = scroll.content.rect.height - viewport.rect.height;
                if (scrollableHeight > 1f)
                {
                    float deltaNorm = (stickInput.y * StickScrollSpeed * dt) / scrollableHeight;
                    scroll.verticalNormalizedPosition = Mathf.Clamp01(scroll.verticalNormalizedPosition + deltaNorm);
                }
            }

            if (scroll.horizontal)
            {
                float scrollableWidth = scroll.content.rect.width - viewport.rect.width;
                if (scrollableWidth > 1f)
                {
                    float deltaNorm = (stickInput.x * StickScrollSpeed * dt) / scrollableWidth;
                    scroll.horizontalNormalizedPosition = Mathf.Clamp01(scroll.horizontalNormalizedPosition + deltaNorm);
                }
            }
        }

        private void ScrollSelectionIntoView(GameObject selected)
        {
            if (selected == null || selected == lastScrolledObject) return;
            lastScrolledObject = selected;

            var scroll = selected.GetComponentInParent<ScrollRect>();
            if (scroll == null || scroll.content == null) return;

            var viewport = scroll.viewport != null ? scroll.viewport : scroll.GetComponent<RectTransform>();
            if (viewport == null || !selected.transform.IsChildOf(scroll.content)) return;

            var bounds = RectTransformUtility.CalculateRelativeRectTransformBounds(viewport, selected.transform);
            var viewRect = viewport.rect;
            const float margin = 20f;
            var delta = Vector2.zero;

            if (scroll.vertical)
            {
                if (bounds.max.y > viewRect.yMax - margin) delta.y = (viewRect.yMax - margin) - bounds.max.y;
                else if (bounds.min.y < viewRect.yMin + margin) delta.y = (viewRect.yMin + margin) - bounds.min.y;
            }

            if (scroll.horizontal)
            {
                if (bounds.max.x > viewRect.xMax - margin) delta.x = (viewRect.xMax - margin) - bounds.max.x;
                else if (bounds.min.x < viewRect.xMin + margin) delta.x = (viewRect.xMin + margin) - bounds.min.x;
            }

            if (Mathf.Approximately(delta.x, 0f) && Mathf.Approximately(delta.y, 0f)) return;
            scroll.StopMovement();
            scroll.content.anchoredPosition += delta;
        }

        private static void HandleBlockingControlCancel()
        {
            var selected = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
            if (selected == null) return;

            if (selected.TryGetComponent<TMP_InputField>(out var tmpInput) && tmpInput.isFocused)
            {
                tmpInput.DeactivateInputField();
                return;
            }

            if (selected.TryGetComponent<InputField>(out var legacyInput) && legacyInput.isFocused)
            {
                legacyInput.DeactivateInputField();
                return;
            }

            var dropdown = selected.GetComponentInParent<TMP_Dropdown>();
            if (dropdown != null && dropdown.IsExpanded)
            {
                dropdown.Hide();
                EventSystem.current?.SetSelectedGameObject(dropdown.gameObject);
            }
        }

        private static bool IsTextInputOrDropdownBlockingCancel()
        {
            var selected = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
            return IsInputFieldActivelyFocused(selected) || IsDropdownExpanded(selected);
        }

        private static bool IsInputFieldActivelyFocused(GameObject selected)
        {
            if (selected == null) return false;
            if (selected.TryGetComponent<TMP_InputField>(out var tmpInput) && tmpInput.isFocused) return true;
            if (selected.TryGetComponent<InputField>(out var legacyInput) && legacyInput.isFocused) return true;
            return false;
        }

        private static bool IsDropdownExpanded(GameObject selected)
        {
            if (selected == null) return false;
            var dropdown = selected.GetComponentInParent<TMP_Dropdown>();
            return dropdown != null && dropdown.IsExpanded;
        }

        private static bool IsSelectableValid(GameObject candidate)
        {
            return candidate != null &&
                   candidate.activeInHierarchy &&
                   candidate.TryGetComponent<Selectable>(out var sel) &&
                   !(sel is Scrollbar) &&
                   sel.IsInteractable() &&
                   sel.navigation.mode != Navigation.Mode.None;
        }

        private static bool IsSelectionValidInScope(
            GameObject candidate,
            Transform activeScopeRoot,
            bool allowDropdownDescendants,
            ControllerMenuScope activeScope = null)
        {
            if (!IsSelectableValid(candidate)) return false;

            if (activeScope != null && candidate.TryGetComponent<Selectable>(out var sel) &&
                activeScope.IsHandledByControllerAction(sel))
            {
                return false;
            }

            if (activeScopeRoot == null) return true;
            if (candidate.transform.IsChildOf(activeScopeRoot)) return true;

            if (allowDropdownDescendants)
            {
                var dropdown = candidate.GetComponentInParent<TMP_Dropdown>();
                if (dropdown != null && dropdown.transform.IsChildOf(activeScopeRoot)) return true;
            }

            return false;
        }

        private static bool IsDropdownDescendantOutsideScope(GameObject candidate, Transform activeScope)
        {
            return candidate != null && activeScope != null && !candidate.transform.IsChildOf(activeScope);
        }

        private static Selectable FindFirstInteractableInActiveScene()
        {
            var all = Selectable.allSelectablesArray;
            int count = Selectable.allSelectableCount;
            for (int i = 0; i < count; i++)
            {
                var sel = all[i];
                if (sel == null || sel is Scrollbar) continue;
                if (!sel.gameObject.activeInHierarchy || !sel.IsInteractable()) continue;
                if (sel.navigation.mode == Navigation.Mode.None) continue;
                return sel;
            }

            return null;
        }

        private static void PlayMoveSoundSafe()
        {
            if (AudioManager.Instance != null)
            {
                AudioManager.PlaySound(DefaultAudioSounds.Play_UI_Switch_vSwitch);
            }
        }

        private static void PlayBoundarySoundSafe()
        {
            if (AudioManager.Instance != null)
            {
                AudioManager.PlaySound(DefaultAudioSounds.Play_UI_Boundary_vNS);
            }
        }

        private static void PlayConfirmSoundSafe()
        {
            if (AudioManager.Instance != null)
            {
                AudioManager.PlaySound(DefaultAudioSounds.Play_Home_UI_Commom_02);
            }
        }

        private static void PlayBackSoundSafe()
        {
            if (AudioManager.Instance != null)
            {
                AudioManager.PlaySound(DefaultAudioSounds.Home_ui_back_01);
            }
        }
    }
}
