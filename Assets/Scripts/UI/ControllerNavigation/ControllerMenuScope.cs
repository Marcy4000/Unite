using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace Unite.UI.ControllerNavigation
{
    /// <summary>
    /// Editor-customizable controller navigation scope for any Menu, Submenu, Overlay, or Popup.
    /// Drop this onto any UI root to define:
    /// - Layer priority and focus confinement
    /// - Default selection and selection memory
    /// - Scrolling behavior (auto-scroll into view, right-stick scroll, left-stick text area scroll)
    /// - Back/Cancel behavior and bottom-bar prompt
    /// - Menu-level controller button shortcuts (X, Y, L, R, ZL, ZR, +, -, etc.)
    /// - Automatic exclusion of shortcut-handled buttons from stick navigation to avoid redundant actions
    /// - Explicit directional navigation overrides between Selectables in this menu
    /// </summary>
    [DisallowMultipleComponent]
    public class ControllerMenuScope : MonoBehaviour
    {
        [Header("Scope Identity & Layering")]
        [SerializeField] private string scopeName;
        [Tooltip("Higher priority wins when multiple scopes are active (Base=0, Submenu=10, Popup=20, Settings=100, Dialogue=120).")]
        [SerializeField] private int priority;
        [Tooltip("Optional subtree root for focus confinement. Defaults to this GameObject's Transform.")]
        [SerializeField] private Transform focusRootOverride;

        [Header("Focus Behavior")]
        [SerializeField] private Selectable defaultSelected;
        [SerializeField] private bool rememberLastSelection = true;
        [SerializeField] private bool autoFocusOnEnable = true;
        [SerializeField] private bool confineNavigationToScope = true;
        [SerializeField] private bool autoScrollIntoView = true;
        [SerializeField] private bool allowRightStickScroll = true;
        [Tooltip("Enable Left Stick (and D-Pad) scrolling for text areas or scroll-only popups such as Announcements and Credits.")]
        [SerializeField] private bool allowLeftStickScroll;
        [Tooltip("Optional explicit ScrollRect scrolled by stick input. If empty, auto-detects active ScrollRect under this scope.")]
        [SerializeField] private ScrollRect primaryScrollRect;
        [SerializeField] private List<Selectable> excludedFromAutoFocus = new List<Selectable>();

        [Header("Avoid Redundant Actions")]
        [Tooltip("Automatically exclude Cancel/Back buttons and shortcut target buttons from stick navigation so each action has one clear input path.")]
        [SerializeField] private bool excludeShortcutButtonsFromNavigation = true;
        [Tooltip("Additional UI Selectables (e.g. Back buttons or L/R-controlled tab toggles) performed via controller shortcuts instead of stick navigation.")]
        [SerializeField] private List<Selectable> controllerActionOnlySelectables = new List<Selectable>();

        [Header("Confirm Prompt")]
        [SerializeField] private bool showConfirmPrompt = true;
        [SerializeField] private string defaultConfirmLabel = "OK";

        [Header("Cancel / Back Behavior")]
        [SerializeField] private bool handleCancelButton = true;
        [SerializeField] private bool showCancelPrompt = true;
        [SerializeField] private string cancelPromptLabel = "Back";
        [Tooltip("Optional Back/Close button invoked when pressing B/Cancel.")]
        [SerializeField] private Button cancelTargetButton;
        [SerializeField] private UnityEvent onCancel;

        [Header("Menu-Level Button Shortcuts")]
        [Tooltip("When enabled, menu scripts may register default runtime shortcuts if none were authored in Menu Actions. Automatically disabled when actions are authored in the Inspector.")]
        [SerializeField] private bool useCodeFallbackActions = true;
        [SerializeField] private List<ControllerActionBinding> menuActions = new List<ControllerActionBinding>();

        [Header("Custom Explicit Navigation Links")]
        [SerializeField] private List<ControllerNavigationLink> customNavigationLinks = new List<ControllerNavigationLink>();

        private readonly List<ControllerActionBinding> runtimeActions = new List<ControllerActionBinding>();
        private readonly HashSet<Selectable> runtimeControllerOnlySelectables = new HashSet<Selectable>();
        private readonly HashSet<Selectable> activeExcludedSelectables = new HashSet<Selectable>();
        private readonly List<Selectable> tempTargetBuffer = new List<Selectable>(8);

        private Func<Selectable> runtimeDefaultSelectableProvider;
        private Func<bool> runtimeCancelHandler;
        private Func<bool> runtimeCanCancelProvider;
        private GameObject lastRememberedSelection;
        private int activationOrder;
        private static int globalActivationCounter;

        public string ScopeName => string.IsNullOrEmpty(scopeName) ? gameObject.name : scopeName;
        public int Priority => priority;
        public int ActivationOrder => activationOrder;
        public Transform FocusRoot => focusRootOverride != null ? focusRootOverride : transform;
        public Selectable DefaultSelected => defaultSelected;
        public bool RememberLastSelection => rememberLastSelection;
        public bool AutoFocusOnEnable => autoFocusOnEnable;
        public bool ConfineNavigationToScope => confineNavigationToScope;
        public bool AutoScrollIntoView => autoScrollIntoView;
        public bool AllowRightStickScroll => allowRightStickScroll;
        public bool AllowLeftStickScroll => allowLeftStickScroll;
        public ScrollRect PrimaryScrollRect => primaryScrollRect;
        public bool ExcludeShortcutButtonsFromNavigation => excludeShortcutButtonsFromNavigation;
        public bool ShowConfirmPrompt => showConfirmPrompt;
        public string DefaultConfirmLabel => string.IsNullOrEmpty(defaultConfirmLabel) ? "OK" : defaultConfirmLabel;
        public bool HandleCancelButton => handleCancelButton;
        public bool ShowCancelPrompt => showCancelPrompt;
        public string CancelPromptLabel => string.IsNullOrEmpty(cancelPromptLabel) ? "Back" : cancelPromptLabel;
        public Button CancelTargetButton => cancelTargetButton;
        public bool UseCodeFallbackActions => useCodeFallbackActions;
        public List<ControllerActionBinding> MenuActions => menuActions;
        public IReadOnlyList<ControllerActionBinding> RuntimeActions => runtimeActions;
        public List<ControllerNavigationLink> CustomNavigationLinks => customNavigationLinks;
        public List<Selectable> ControllerActionOnlySelectables => controllerActionOnlySelectables;
        public GameObject LastRememberedSelection
        {
            get => lastRememberedSelection;
            set => lastRememberedSelection = value;
        }

        private void OnEnable()
        {
            activationOrder = ++globalActivationCounter;
            ApplyCustomNavigationLinks();
            ApplyControllerActionExclusions();
            ControllerNavigationManager.RegisterScope(this);
        }

        private void OnDisable()
        {
            ControllerNavigationManager.UnregisterScope(this);
        }

        public void Configure(
            string name = null,
            int scopePriority = 0,
            Selectable defaultFocus = null,
            Button cancelButton = null,
            string cancelLabel = "Back",
            bool showCancel = true,
            bool handleCancel = true,
            bool rememberSelection = true,
            bool confine = true,
            bool leftStickScroll = false,
            ScrollRect scrollRect = null)
        {
            if (!string.IsNullOrEmpty(name)) scopeName = name;
            priority = scopePriority;
            if (defaultFocus != null) defaultSelected = defaultFocus;
            if (cancelButton != null) cancelTargetButton = cancelButton;
            cancelPromptLabel = cancelLabel;
            showCancelPrompt = showCancel;
            handleCancelButton = handleCancel;
            rememberLastSelection = rememberSelection;
            confineNavigationToScope = confine;
            allowLeftStickScroll = leftStickScroll;
            if (scrollRect != null) primaryScrollRect = scrollRect;

            ApplyControllerActionExclusions();
        }

        public void SetLeftStickScroll(bool enabled, ScrollRect scrollRect = null)
        {
            allowLeftStickScroll = enabled;
            if (scrollRect != null) primaryScrollRect = scrollRect;
        }

        public void SetUseCodeFallbackActions(bool enabled)
        {
            useCodeFallbackActions = enabled;
        }

        public bool ShouldUseCodeFallbackActions()
        {
            return useCodeFallbackActions && (menuActions == null || menuActions.Count == 0);
        }

        public void SetDefaultSelected(Selectable selectable)
        {
            defaultSelected = selectable;
        }

        public void SetDefaultSelectableProvider(Func<Selectable> provider)
        {
            runtimeDefaultSelectableProvider = provider;
        }

        public void SetRuntimeCancelHandler(Func<bool> cancelHandler, Func<bool> canCancelProvider = null, string label = null)
        {
            runtimeCancelHandler = cancelHandler;
            runtimeCanCancelProvider = canCancelProvider;
            if (!string.IsNullOrEmpty(label)) cancelPromptLabel = label;
        }

        public void ExcludeFromAutoFocus(Selectable selectable)
        {
            if (selectable == null) return;
            if (!excludedFromAutoFocus.Contains(selectable))
            {
                excludedFromAutoFocus.Add(selectable);
            }
        }

        public bool IsExcludedFromAutoFocus(Selectable selectable)
        {
            if (selectable == null) return false;
            if (IsHandledByControllerAction(selectable)) return true;
            return excludedFromAutoFocus != null && excludedFromAutoFocus.Contains(selectable);
        }

        /// <summary>
        /// Marks a Selectable as performed via a controller button shortcut (e.g. Back, X, Y, L/R tabs)
        /// so it will not be redundantly reachable through stick UI navigation.
        /// Mouse and touch clicks continue to work normally.
        /// </summary>
        public void RegisterControllerOnlySelectable(Selectable selectable, bool persistInInspector = false)
        {
            if (selectable == null) return;

            if (persistInInspector)
            {
                if (controllerActionOnlySelectables == null)
                {
                    controllerActionOnlySelectables = new List<Selectable>();
                }
                if (!controllerActionOnlySelectables.Contains(selectable))
                {
                    controllerActionOnlySelectables.Add(selectable);
                }
            }
            else
            {
                runtimeControllerOnlySelectables.Add(selectable);
            }

            if (excludeShortcutButtonsFromNavigation)
            {
                DisableSelectableNavigation(selectable);
            }
        }

        public void RegisterControllerOnlySelectables(IEnumerable<Selectable> selectables, bool persistInInspector = false)
        {
            if (selectables == null) return;
            foreach (var sel in selectables)
            {
                RegisterControllerOnlySelectable(sel, persistInInspector);
            }
        }

        public void UnregisterControllerOnlySelectable(Selectable selectable)
        {
            if (selectable == null) return;
            runtimeControllerOnlySelectables.Remove(selectable);
            controllerActionOnlySelectables?.Remove(selectable);
            activeExcludedSelectables.Remove(selectable);
        }

        public bool IsHandledByControllerAction(Selectable selectable)
        {
            if (selectable == null || !excludeShortcutButtonsFromNavigation) return false;

            if (handleCancelButton && cancelTargetButton == selectable) return true;
            if (runtimeControllerOnlySelectables.Contains(selectable)) return true;
            if (controllerActionOnlySelectables != null && controllerActionOnlySelectables.Contains(selectable)) return true;
            if (activeExcludedSelectables.Contains(selectable)) return true;

            if (ContainsTargetButton(runtimeActions, selectable)) return true;
            if (ContainsTargetButton(menuActions, selectable)) return true;

            return false;
        }

        /// <summary>
        /// Enforces <see cref="Navigation.Mode.None"/> on all selectables handled directly by controller shortcuts
        /// within this scope so stick navigation never lands on redundant buttons.
        /// </summary>
        public void ApplyControllerActionExclusions()
        {
            activeExcludedSelectables.Clear();
            if (!excludeShortcutButtonsFromNavigation) return;

            if (handleCancelButton && cancelTargetButton != null)
            {
                AddAndDisable(cancelTargetButton);
            }

            if (controllerActionOnlySelectables != null)
            {
                for (int i = 0; i < controllerActionOnlySelectables.Count; i++)
                {
                    AddAndDisable(controllerActionOnlySelectables[i]);
                }
            }

            foreach (var sel in runtimeControllerOnlySelectables)
            {
                AddAndDisable(sel);
            }

            DisableBindingButtons(menuActions);
            DisableBindingButtons(runtimeActions);

            var root = FocusRoot;
            if (root != null)
            {
                var focusTargets = root.GetComponentsInChildren<ControllerFocusTarget>(true);
                for (int i = 0; i < focusTargets.Length; i++)
                {
                    if (focusTargets[i] == null) continue;
                    tempTargetBuffer.Clear();
                    focusTargets[i].CollectShortcutButtons(tempTargetBuffer);
                    for (int j = 0; j < tempTargetBuffer.Count; j++)
                    {
                        AddAndDisable(tempTargetBuffer[j]);
                    }
                }
            }
        }

        private void DisableBindingButtons(List<ControllerActionBinding> list)
        {
            if (list == null) return;
            for (int i = 0; i < list.Count; i++)
            {
                var binding = list[i];
                if (binding != null && binding.enabled && binding.targetButton != null)
                {
                    AddAndDisable(binding.targetButton);
                }
            }
        }

        private void AddAndDisable(Selectable selectable)
        {
            if (selectable == null) return;
            activeExcludedSelectables.Add(selectable);
            DisableSelectableNavigation(selectable);
        }

        private static void DisableSelectableNavigation(Selectable selectable)
        {
            if (selectable == null) return;
            var nav = selectable.navigation;
            if (nav.mode != Navigation.Mode.None)
            {
                nav.mode = Navigation.Mode.None;
                selectable.navigation = nav;
            }
        }

        private static bool ContainsTargetButton(List<ControllerActionBinding> list, Selectable selectable)
        {
            if (list == null) return false;
            for (int i = 0; i < list.Count; i++)
            {
                var binding = list[i];
                if (binding != null && binding.enabled && binding.targetButton == selectable)
                {
                    return true;
                }
            }
            return false;
        }

        public Selectable ResolveDefaultSelectable()
        {
            if (runtimeDefaultSelectableProvider != null)
            {
                var dynamicDefault = runtimeDefaultSelectableProvider();
                if (dynamicDefault != null && dynamicDefault.gameObject.activeInHierarchy &&
                    dynamicDefault.IsInteractable() && !(dynamicDefault is Scrollbar) &&
                    !IsHandledByControllerAction(dynamicDefault) &&
                    dynamicDefault.navigation.mode != Navigation.Mode.None)
                {
                    return dynamicDefault;
                }
            }

            if (defaultSelected != null && defaultSelected.gameObject.activeInHierarchy &&
                defaultSelected.IsInteractable() && !(defaultSelected is Scrollbar) &&
                !IsHandledByControllerAction(defaultSelected) &&
                defaultSelected.navigation.mode != Navigation.Mode.None)
            {
                return defaultSelected;
            }

            return null;
        }

        public void SetRuntimeAction(
            ControllerPromptButton button,
            string label,
            Action callback,
            Func<bool> condition = null,
            int promptOrder = 50,
            bool playConfirmSound = true,
            bool showInBar = true)
        {
            for (int i = 0; i < runtimeActions.Count; i++)
            {
                if (runtimeActions[i].button == button)
                {
                    runtimeActions[i].promptLabel = label;
                    runtimeActions[i].promptOrder = promptOrder;
                    runtimeActions[i].playConfirmSound = playConfirmSound;
                    runtimeActions[i].showInPromptBar = showInBar;
                    runtimeActions[i].enabled = true;
                    runtimeActions[i].SetRuntimeCallback(callback, condition);
                    return;
                }
            }

            var binding = new ControllerActionBinding
            {
                button = button,
                promptLabel = label,
                promptOrder = promptOrder,
                playConfirmSound = playConfirmSound,
                showInPromptBar = showInBar,
                enabled = true
            };
            binding.SetRuntimeCallback(callback, condition);
            runtimeActions.Add(binding);
        }

        public void SetRuntimeButtonAction(
            ControllerPromptButton button,
            string label,
            Button targetButton,
            Func<bool> extraCondition = null,
            int promptOrder = 50,
            bool playConfirmSound = false)
        {
            for (int i = 0; i < runtimeActions.Count; i++)
            {
                if (runtimeActions[i].button == button)
                {
                    runtimeActions[i].promptLabel = label;
                    runtimeActions[i].targetButton = targetButton;
                    runtimeActions[i].promptOrder = promptOrder;
                    runtimeActions[i].playConfirmSound = playConfirmSound;
                    runtimeActions[i].showInPromptBar = true;
                    runtimeActions[i].enabled = true;
                    runtimeActions[i].SetRuntimeCallback(null, extraCondition);
                    if (excludeShortcutButtonsFromNavigation && targetButton != null)
                    {
                        AddAndDisable(targetButton);
                    }
                    return;
                }
            }

            var binding = new ControllerActionBinding
            {
                button = button,
                promptLabel = label,
                targetButton = targetButton,
                promptOrder = promptOrder,
                playConfirmSound = playConfirmSound,
                showInPromptBar = true,
                enabled = true
            };
            binding.SetRuntimeCallback(null, extraCondition);
            runtimeActions.Add(binding);

            if (excludeShortcutButtonsFromNavigation && targetButton != null)
            {
                AddAndDisable(targetButton);
            }
        }

        public void RemoveRuntimeAction(ControllerPromptButton button)
        {
            for (int i = runtimeActions.Count - 1; i >= 0; i--)
            {
                if (runtimeActions[i].button == button)
                {
                    runtimeActions.RemoveAt(i);
                }
            }
        }

        public bool CanTriggerCancel()
        {
            if (!handleCancelButton) return false;
            if (runtimeCanCancelProvider != null) return runtimeCanCancelProvider();
            if (runtimeCancelHandler != null) return true;
            if (cancelTargetButton != null && cancelTargetButton.gameObject.activeInHierarchy && cancelTargetButton.IsInteractable())
                return true;
            if (onCancel != null && onCancel.GetPersistentEventCount() > 0) return true;
            return false;
        }

        public bool TryInvokeCancel()
        {
            if (!handleCancelButton) return false;

            if (runtimeCancelHandler != null && runtimeCancelHandler())
            {
                return true;
            }

            if (cancelTargetButton != null && cancelTargetButton.gameObject.activeInHierarchy && cancelTargetButton.IsInteractable())
            {
                cancelTargetButton.onClick.Invoke();
                return true;
            }

            if (onCancel != null && onCancel.GetPersistentEventCount() > 0)
            {
                onCancel.Invoke();
                return true;
            }

            return false;
        }

        public void CollectScopePrompts(List<ControllerPromptEntry> results)
        {
            CollectFromList(runtimeActions, results);
            CollectFromList(menuActions, results);
        }

        public bool TryHandleScopeAction(ControllerPromptButton button, out bool playConfirmSound)
        {
            if (TryInvokeFromList(runtimeActions, button, out playConfirmSound)) return true;
            if (TryInvokeFromList(menuActions, button, out playConfirmSound)) return true;
            playConfirmSound = false;
            return false;
        }

        public void ApplyCustomNavigationLinks()
        {
            if (customNavigationLinks == null || customNavigationLinks.Count == 0) return;
            for (int i = 0; i < customNavigationLinks.Count; i++)
            {
                var link = customNavigationLinks[i];
                if (link.source == null) continue;

                var nav = link.source.navigation;
                nav.mode = Navigation.Mode.Explicit;
                if (link.up != null) nav.selectOnUp = link.up;
                if (link.down != null) nav.selectOnDown = link.down;
                if (link.left != null) nav.selectOnLeft = link.left;
                if (link.right != null) nav.selectOnRight = link.right;
                link.source.navigation = nav;
            }
        }

        public void RequestFocusRefresh()
        {
            ControllerNavigationManager.Instance?.RequestFocusRefresh();
        }

        private static void CollectFromList(List<ControllerActionBinding> list, List<ControllerPromptEntry> results)
        {
            if (list == null) return;
            for (int i = 0; i < list.Count; i++)
            {
                var binding = list[i];
                if (binding == null || !binding.showInPromptBar || !binding.IsAvailable()) continue;
                results.Add(new ControllerPromptEntry(binding.button, binding.ResolveLabel(), binding.promptOrder, true));
            }
        }

        private static bool TryInvokeFromList(List<ControllerActionBinding> list, ControllerPromptButton button, out bool playSound)
        {
            playSound = false;
            if (list == null) return false;
            for (int i = 0; i < list.Count; i++)
            {
                var binding = list[i];
                if (binding == null || binding.button != button) continue;
                if (binding.TryInvoke())
                {
                    playSound = binding.playConfirmSound;
                    return true;
                }
            }

            return false;
        }
    }
}
