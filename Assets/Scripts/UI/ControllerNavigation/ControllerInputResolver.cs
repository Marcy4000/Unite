using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.InputSystem.UI;

namespace Unite.UI.ControllerNavigation
{
    /// <summary>
    /// Auto-detects Nintendo Switch vs Standard (Xbox/PS/Generic) gamepad layouts,
    /// provides rising-edge button queries with per-frame consumption, and keeps
    /// <see cref="InputSystemUIInputModule"/> Submit/Cancel aligned with the active layout.
    /// </summary>
    public static class ControllerInputResolver
    {
        private const float StickThresholdSqr = 0.09f; // 0.3 magnitude
        private const float TriggerPressThreshold = 0.55f;
        private const float TriggerReleaseThreshold = 0.35f;
        private const float MouseMoveThresholdSqr = 4f;

        private static ControllerLayoutType activeLayout = ControllerLayoutType.Standard;
        private static ControllerLayoutOverride layoutOverride = ControllerLayoutOverride.Auto;
        private static Gamepad lastActiveGamepad;

        private static int consumedFrame = -1;
        private static int consumedButtonMask;

        private static bool prevLeftTriggerDown;
        private static bool prevRightTriggerDown;
        private static bool leftTriggerPressedThisFrame;
        private static bool rightTriggerPressedThisFrame;
        private static int lastTriggerUpdateFrame = -1;

        private static InputSystemUIInputModule syncedModule;
        private static InputActionAsset clonedUiActionsAsset;
        private static ControllerLayoutType syncedModuleLayout = (ControllerLayoutType)(-1);

        public static ControllerLayoutType ActiveLayout => activeLayout;
        public static ControllerLayoutOverride LayoutOverride
        {
            get => layoutOverride;
            set
            {
                if (layoutOverride == value) return;
                layoutOverride = value;
                RefreshLayoutFromActiveGamepad();
            }
        }

        public static Gamepad ActiveGamepad
        {
            get
            {
                if (IsPhysicalGamepad(lastActiveGamepad) && lastActiveGamepad.added)
                {
                    return lastActiveGamepad;
                }

                if (IsPhysicalGamepad(Gamepad.current) && Gamepad.current.added)
                {
                    lastActiveGamepad = Gamepad.current;
                    return lastActiveGamepad;
                }

                lastActiveGamepad = FindFirstPhysicalGamepad();
                return lastActiveGamepad;
            }
        }

        public static event Action<ControllerLayoutType> OnLayoutChanged;

        public static void ResetRuntimeState()
        {
            lastActiveGamepad = null;
            consumedFrame = -1;
            consumedButtonMask = 0;
            prevLeftTriggerDown = false;
            prevRightTriggerDown = false;
            leftTriggerPressedThisFrame = false;
            rightTriggerPressedThisFrame = false;
            lastTriggerUpdateFrame = -1;
            ReleaseClonedUiAsset();
            syncedModule = null;
            syncedModuleLayout = (ControllerLayoutType)(-1);
        }

        public static bool IsPhysicalGamepad(Gamepad gamepad)
        {
            if (gamepad == null) return false;
            var usages = gamepad.usages;
            for (int i = 0; i < usages.Count; i++)
            {
                if (usages[i] == "OnScreen")
                {
                    return false;
                }
            }

            return true;
        }

        public static bool HasPhysicalGamepadConnected()
        {
            return FindFirstPhysicalGamepad() != null;
        }

        public static ControllerLayoutType DetectLayoutForDevice(Gamepad gamepad)
        {
            if (layoutOverride == ControllerLayoutOverride.ForceNintendoSwitch)
            {
                return ControllerLayoutType.NintendoSwitch;
            }

            if (layoutOverride == ControllerLayoutOverride.ForceStandard)
            {
                return ControllerLayoutType.Standard;
            }

            if (gamepad == null)
            {
                return ControllerLayoutType.Standard;
            }

            return IsNintendoSwitchDevice(
                gamepad.GetType().Name,
                gamepad.layout,
                gamepad.name,
                gamepad.description.manufacturer,
                gamepad.description.product)
                ? ControllerLayoutType.NintendoSwitch
                : ControllerLayoutType.Standard;
        }

        /// <summary>
        /// Pure classifier exposed for unit testing.
        /// </summary>
        public static bool IsNintendoSwitchDevice(
            string typeName,
            string layoutName,
            string deviceName,
            string manufacturer,
            string product)
        {
            return ContainsIgnoreCase(typeName, "Switch") ||
                   ContainsIgnoreCase(typeName, "NPad") ||
                   ContainsIgnoreCase(typeName, "JoyCon") ||
                   ContainsIgnoreCase(layoutName, "Switch") ||
                   ContainsIgnoreCase(layoutName, "NPad") ||
                   ContainsIgnoreCase(deviceName, "Switch") ||
                   ContainsIgnoreCase(deviceName, "Joy-Con") ||
                   ContainsIgnoreCase(manufacturer, "Nintendo") ||
                   ContainsIgnoreCase(product, "Pro Controller") ||
                   ContainsIgnoreCase(product, "Joy-Con") ||
                   ContainsIgnoreCase(product, "Switch");
        }

        /// <summary>
        /// Call once per frame before querying button presses to update trigger rising edges and active device layout.
        /// </summary>
        public static bool PollGamepadActivity(out bool anyGamepadInputThisFrame)
        {
            anyGamepadInputThisFrame = false;
            Gamepad detectedActive = null;

            var gamepads = Gamepad.all;
            for (int i = 0; i < gamepads.Count; i++)
            {
                var gp = gamepads[i];
                if (!IsPhysicalGamepad(gp)) continue;

                bool gpActive = false;
                if (gp.leftStick.ReadValue().sqrMagnitude > StickThresholdSqr ||
                    gp.rightStick.ReadValue().sqrMagnitude > StickThresholdSqr ||
                    gp.dpad.ReadValue().sqrMagnitude > 0.01f ||
                    gp.leftTrigger.ReadValue() > TriggerPressThreshold ||
                    gp.rightTrigger.ReadValue() > TriggerPressThreshold)
                {
                    gpActive = true;
                }
                else
                {
                    var controls = gp.allControls;
                    for (int c = 0; c < controls.Count; c++)
                    {
                        if (controls[c] is ButtonControl btn && btn.wasPressedThisFrame)
                        {
                            gpActive = true;
                            break;
                        }
                    }
                }

                if (gpActive)
                {
                    anyGamepadInputThisFrame = true;
                    detectedActive = gp;
                    break;
                }
            }

            if (detectedActive != null)
            {
                lastActiveGamepad = detectedActive;
            }
            else if (lastActiveGamepad == null || !lastActiveGamepad.added)
            {
                lastActiveGamepad = FindFirstPhysicalGamepad();
            }

            RefreshLayoutFromActiveGamepad();
            UpdateTriggerEdges();
            return HasPhysicalGamepadConnected();
        }

        public static bool WasPointerOrKeyboardInputDetectedThisFrame(bool ignoreKeyboard = false)
        {
            var mouse = Mouse.current;
            if (mouse != null)
            {
                if (mouse.leftButton.wasPressedThisFrame ||
                    mouse.rightButton.wasPressedThisFrame ||
                    mouse.middleButton.wasPressedThisFrame ||
                    mouse.scroll.ReadValue().sqrMagnitude > 0.01f ||
                    mouse.delta.ReadValue().sqrMagnitude > MouseMoveThresholdSqr)
                {
                    return true;
                }
            }

            var touch = Touchscreen.current;
            if (touch != null && touch.primaryTouch.press.wasPressedThisFrame)
            {
                return true;
            }

            if (!ignoreKeyboard)
            {
                var keyboard = Keyboard.current;
                if (keyboard != null && keyboard.anyKey.wasPressedThisFrame)
                {
                    return true;
                }
            }

            return false;
        }

        public static bool WasButtonPressedThisFrame(ControllerPromptButton button, bool respectConsumed = true)
        {
            if (respectConsumed && IsButtonConsumedThisFrame(button))
            {
                return false;
            }

            UpdateTriggerEdges();

            var gamepads = Gamepad.all;
            for (int i = 0; i < gamepads.Count; i++)
            {
                var gp = gamepads[i];
                if (!IsPhysicalGamepad(gp)) continue;

                var layout = DetectLayoutForDevice(gp);
                if (WasButtonPressedOnDevice(gp, layout, button))
                {
                    lastActiveGamepad = gp;
                    RefreshLayoutFromActiveGamepad();
                    return true;
                }
            }

            return false;
        }

        private static bool WasButtonPressedOnDevice(Gamepad gp, ControllerLayoutType layout, ControllerPromptButton button)
        {
            bool isSwitch = layout == ControllerLayoutType.NintendoSwitch;

            switch (button)
            {
                case ControllerPromptButton.Confirm:
                    return isSwitch ? gp.buttonEast.wasPressedThisFrame : gp.buttonSouth.wasPressedThisFrame;
                case ControllerPromptButton.Cancel:
                    return isSwitch ? gp.buttonSouth.wasPressedThisFrame : gp.buttonEast.wasPressedThisFrame;
                case ControllerPromptButton.ActionX:
                    return isSwitch ? gp.buttonNorth.wasPressedThisFrame : gp.buttonWest.wasPressedThisFrame;
                case ControllerPromptButton.ActionY:
                    return isSwitch ? gp.buttonWest.wasPressedThisFrame : gp.buttonNorth.wasPressedThisFrame;
                case ControllerPromptButton.LeftBumper:
                    return gp.leftShoulder.wasPressedThisFrame;
                case ControllerPromptButton.RightBumper:
                    return gp.rightShoulder.wasPressedThisFrame;
                case ControllerPromptButton.LeftTrigger:
                    return gp == ActiveGamepad && leftTriggerPressedThisFrame;
                case ControllerPromptButton.RightTrigger:
                    return gp == ActiveGamepad && rightTriggerPressedThisFrame;
                case ControllerPromptButton.Plus:
                    return gp.startButton.wasPressedThisFrame;
                case ControllerPromptButton.Minus:
                    return gp.selectButton.wasPressedThisFrame;
                case ControllerPromptButton.LeftStickClick:
                    return gp.leftStickButton.wasPressedThisFrame;
                case ControllerPromptButton.RightStickClick:
                    return gp.rightStickButton.wasPressedThisFrame;
                case ControllerPromptButton.DPadUp:
                    return gp.dpad.up.wasPressedThisFrame;
                case ControllerPromptButton.DPadDown:
                    return gp.dpad.down.wasPressedThisFrame;
                case ControllerPromptButton.DPadLeft:
                    return gp.dpad.left.wasPressedThisFrame;
                case ControllerPromptButton.DPadRight:
                    return gp.dpad.right.wasPressedThisFrame;
                default:
                    return false;
            }
        }

        public static Vector2 ReadRightStick()
        {
            var gp = ActiveGamepad;
            if (gp == null) return Vector2.zero;
            var val = gp.rightStick.ReadValue();
            return val.sqrMagnitude > StickThresholdSqr ? val : Vector2.zero;
        }

        public static Vector2 ReadLeftStick()
        {
            var gp = ActiveGamepad;
            if (gp == null) return Vector2.zero;
            var val = gp.leftStick.ReadValue();
            return val.sqrMagnitude > StickThresholdSqr ? val : Vector2.zero;
        }

        public static Vector2 ReadNavigationVector()
        {
            var gp = ActiveGamepad;
            if (gp == null) return Vector2.zero;

            var dpad = gp.dpad.ReadValue();
            if (dpad.sqrMagnitude > 0.01f)
            {
                return dpad;
            }

            var stick = gp.leftStick.ReadValue();
            return stick.sqrMagnitude > StickThresholdSqr ? stick : Vector2.zero;
        }

        public static void ConsumeButton(ControllerPromptButton button)
        {
            int frame = Time.frameCount;
            if (consumedFrame != frame)
            {
                consumedFrame = frame;
                consumedButtonMask = 0;
            }

            consumedButtonMask |= 1 << (int)button;
        }

        public static bool IsButtonConsumedThisFrame(ControllerPromptButton button)
        {
            return consumedFrame == Time.frameCount && (consumedButtonMask & (1 << (int)button)) != 0;
        }

        /// <summary>
        /// Ensures the active <see cref="InputSystemUIInputModule"/> uses Switch East=Submit / South=Cancel
        /// when a Nintendo Switch controller is active, and Standard South=Submit / East=Cancel otherwise.
        /// Uses a runtime clone of the UI action asset so package/project assets are never mutated.
        /// </summary>
        public static void SyncUIInputModule(EventSystem eventSystem)
        {
            if (eventSystem == null) return;
            var module = eventSystem.currentInputModule as InputSystemUIInputModule;
            if (module == null) return;

            if (syncedModule == module && syncedModuleLayout == activeLayout && clonedUiActionsAsset != null)
            {
                return;
            }

            if (syncedModule != module)
            {
                ReleaseClonedUiAsset();
                syncedModule = module;
                syncedModuleLayout = (ControllerLayoutType)(-1);

                var sourceAsset = module.actionsAsset;
                if (sourceAsset == null) return;

                clonedUiActionsAsset = UnityEngine.Object.Instantiate(sourceAsset);
                clonedUiActionsAsset.name = sourceAsset.name + " (ControllerNavRuntime)";
                module.actionsAsset = clonedUiActionsAsset;
                RebindModuleActionReferences(module, clonedUiActionsAsset);
            }

            if (clonedUiActionsAsset == null) return;

            ApplySubmitCancelBindings(clonedUiActionsAsset, activeLayout);
            syncedModuleLayout = activeLayout;
        }

        public static void ApplySubmitCancelBindings(InputActionAsset uiActionsAsset, ControllerLayoutType layout)
        {
            if (uiActionsAsset == null) return;

            var uiMap = uiActionsAsset.FindActionMap("UI", throwIfNotFound: false);
            if (uiMap == null) return;

            bool isSwitch = layout == ControllerLayoutType.NintendoSwitch;
            string submitGamepadPath = isSwitch ? "<Gamepad>/buttonEast" : "<Gamepad>/buttonSouth";
            string cancelGamepadPath = isSwitch ? "<Gamepad>/buttonSouth" : "<Gamepad>/buttonEast";

            ApplyGamepadBindingOverride(uiMap.FindAction("Submit", false), submitGamepadPath);
            ApplyGamepadBindingOverride(uiMap.FindAction("Cancel", false), cancelGamepadPath);
        }

        private static void ApplyGamepadBindingOverride(InputAction action, string targetPath)
        {
            if (action == null) return;

            bool overriddenAny = false;
            for (int i = 0; i < action.bindings.Count; i++)
            {
                var binding = action.bindings[i];
                if (binding.isComposite || binding.isPartOfComposite) continue;

                string path = binding.path ?? string.Empty;
                if (path.Contains("<Gamepad>/button", StringComparison.OrdinalIgnoreCase) ||
                    path.Contains("*/{Submit}", StringComparison.OrdinalIgnoreCase) ||
                    path.Contains("*/{Cancel}", StringComparison.OrdinalIgnoreCase))
                {
                    // Only override gamepad-specific or generic Submit/Cancel slots cleanly.
                    if (path.Contains("<Gamepad>", StringComparison.OrdinalIgnoreCase))
                    {
                        action.ApplyBindingOverride(i, targetPath);
                        overriddenAny = true;
                    }
                }
            }

            // Unity's DefaultInputActions uses "*/{Submit}" and "*/{Cancel}" which map to buttonSouth/buttonEast
            // internally on Gamepad! If there wasn't an explicit <Gamepad> binding, rewrite the generic slot for
            // keyboard/stick and add explicit gamepad binding so Switch East=Submit / South=Cancel is exact.
            if (!overriddenAny)
            {
                bool wasEnabled = action.enabled;
                if (wasEnabled) action.Disable();

                for (int i = 0; i < action.bindings.Count; i++)
                {
                    string path = action.bindings[i].path ?? string.Empty;
                    if (path.Contains("*/{Submit}", StringComparison.OrdinalIgnoreCase))
                    {
                        action.ApplyBindingOverride(i, "<Keyboard>/enter");
                    }
                    else if (path.Contains("*/{Cancel}", StringComparison.OrdinalIgnoreCase))
                    {
                        action.ApplyBindingOverride(i, "<Keyboard>/escape");
                    }
                }

                // Add or update dedicated gamepad + space bindings.
                bool hasGamepadSlot = false;
                for (int i = 0; i < action.bindings.Count; i++)
                {
                    if ((action.bindings[i].path ?? string.Empty).StartsWith("<Gamepad>/", StringComparison.OrdinalIgnoreCase))
                    {
                        action.ApplyBindingOverride(i, targetPath);
                        hasGamepadSlot = true;
                        break;
                    }
                }

                if (!hasGamepadSlot)
                {
                    action.AddBinding(targetPath);
                    if (action.name == "Submit")
                    {
                        action.AddBinding("<Keyboard>/space");
                        action.AddBinding("<Keyboard>/numpadEnter");
                    }
                }

                if (wasEnabled) action.Enable();
            }
        }

        private static void RebindModuleActionReferences(InputSystemUIInputModule module, InputActionAsset asset)
        {
            if (module == null || asset == null) return;
            var uiMap = asset.FindActionMap("UI", throwIfNotFound: false);
            if (uiMap == null) return;

            module.point = MakeReference(uiMap.FindAction("Point", false)) ?? module.point;
            module.leftClick = MakeReference(uiMap.FindAction("Click", false)) ?? module.leftClick;
            module.middleClick = MakeReference(uiMap.FindAction("MiddleClick", false)) ?? module.middleClick;
            module.rightClick = MakeReference(uiMap.FindAction("RightClick", false)) ?? module.rightClick;
            module.scrollWheel = MakeReference(uiMap.FindAction("ScrollWheel", false)) ?? module.scrollWheel;
            module.move = MakeReference(uiMap.FindAction("Navigate", false)) ?? module.move;
            module.submit = MakeReference(uiMap.FindAction("Submit", false)) ?? module.submit;
            module.cancel = MakeReference(uiMap.FindAction("Cancel", false)) ?? module.cancel;
        }

        private static InputActionReference MakeReference(InputAction action)
        {
            return action != null ? InputActionReference.Create(action) : null;
        }

        private static void ReleaseClonedUiAsset()
        {
            if (clonedUiActionsAsset != null)
            {
                clonedUiActionsAsset.Disable();
                UnityEngine.Object.Destroy(clonedUiActionsAsset);
                clonedUiActionsAsset = null;
            }
        }

        private static void RefreshLayoutFromActiveGamepad()
        {
            var next = DetectLayoutForDevice(lastActiveGamepad);
            if (next != activeLayout)
            {
                activeLayout = next;
                OnLayoutChanged?.Invoke(activeLayout);
            }
        }

        private static void UpdateTriggerEdges()
        {
            int frame = Time.frameCount;
            if (lastTriggerUpdateFrame == frame) return;
            lastTriggerUpdateFrame = frame;

            var gp = ActiveGamepad;
            if (gp == null)
            {
                prevLeftTriggerDown = false;
                prevRightTriggerDown = false;
                leftTriggerPressedThisFrame = false;
                rightTriggerPressedThisFrame = false;
                return;
            }

            float lt = gp.leftTrigger.ReadValue();
            float rt = gp.rightTrigger.ReadValue();

            bool ltDown = prevLeftTriggerDown ? lt > TriggerReleaseThreshold : lt > TriggerPressThreshold;
            bool rtDown = prevRightTriggerDown ? rt > TriggerReleaseThreshold : rt > TriggerPressThreshold;

            leftTriggerPressedThisFrame = ltDown && !prevLeftTriggerDown;
            rightTriggerPressedThisFrame = rtDown && !prevRightTriggerDown;

            prevLeftTriggerDown = ltDown;
            prevRightTriggerDown = rtDown;
        }

        private static Gamepad FindFirstPhysicalGamepad()
        {
            var all = Gamepad.all;
            for (int i = 0; i < all.Count; i++)
            {
                if (IsPhysicalGamepad(all[i]))
                {
                    return all[i];
                }
            }

            return null;
        }

        private static bool ContainsIgnoreCase(string source, string value)
        {
            return !string.IsNullOrEmpty(source) &&
                   source.IndexOf(value, StringComparison.OrdinalIgnoreCase) >= 0;
        }
    }
}
