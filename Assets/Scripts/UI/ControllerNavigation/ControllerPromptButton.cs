using System;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace Unite.UI.ControllerNavigation
{
    /// <summary>
    /// Semantic controller buttons used for UI shortcuts and bottom-bar prompts.
    /// Physical mapping auto-adapts between Nintendo Switch and Standard (Xbox/PS) controllers.
    /// </summary>
    public enum ControllerPromptButton
    {
        Confirm = 0,
        Cancel = 1,
        ActionX = 2,
        ActionY = 3,
        LeftBumper = 4,
        RightBumper = 5,
        LeftTrigger = 6,
        RightTrigger = 7,
        Plus = 8,
        Minus = 9,
        LeftStickClick = 10,
        RightStickClick = 11,
        DPadUp = 12,
        DPadDown = 13,
        DPadLeft = 14,
        DPadRight = 15,
        LeftStick = 16,
        RightStick = 17
    }

    public enum ControllerLayoutType
    {
        Standard = 0,
        NintendoSwitch = 1
    }

    public enum ControllerLayoutOverride
    {
        Auto = 0,
        ForceNintendoSwitch = 1,
        ForceStandard = 2
    }

    public enum ControllerFocusFrameStyle
    {
        Auto = 0,
        RoundedRect = 1,
        Pill = 2,
        Circle = 3,
        CustomSprite = 4,
        None = 5
    }

    public enum ControllerArrowSide
    {
        Left = 0,
        Right = 1,
        Top = 2,
        Bottom = 3
    }

    public readonly struct ControllerPromptEntry : IEquatable<ControllerPromptEntry>
    {
        public ControllerPromptButton Button { get; }
        public string Label { get; }
        public int SortOrder { get; }
        public bool Interactable { get; }

        public ControllerPromptEntry(
            ControllerPromptButton button,
            string label,
            int sortOrder = 50,
            bool interactable = true)
        {
            Button = button;
            Label = label ?? string.Empty;
            SortOrder = sortOrder;
            Interactable = interactable;
        }

        public bool Equals(ControllerPromptEntry other)
        {
            return Button == other.Button &&
                   string.Equals(Label, other.Label, StringComparison.Ordinal) &&
                   SortOrder == other.SortOrder &&
                   Interactable == other.Interactable;
        }

        public override bool Equals(object obj) => obj is ControllerPromptEntry other && Equals(other);

        public override int GetHashCode()
        {
            unchecked
            {
                int hash = (int)Button;
                hash = (hash * 397) ^ (Label != null ? StringComparer.Ordinal.GetHashCode(Label) : 0);
                hash = (hash * 397) ^ SortOrder;
                hash = (hash * 397) ^ Interactable.GetHashCode();
                return hash;
            }
        }
    }

    /// <summary>
    /// Inspector-editable shortcut binding that ties a controller button to either a UI Button
    /// or custom UnityEvent/runtime callback, and automatically publishes a bottom-bar prompt.
    /// </summary>
    [Serializable]
    public class ControllerActionBinding
    {
        [Tooltip("Controller button that activates this action.")]
        public ControllerPromptButton button = ControllerPromptButton.ActionX;

        [Tooltip("Short label shown next to the button icon in the bottom prompt bar.")]
        public string promptLabel = "Action";

        [Tooltip("When disabled, the shortcut will not trigger or appear in the prompt bar.")]
        public bool enabled = true;

        [Tooltip("Show this binding in the bottom black prompt bar when available.")]
        public bool showInPromptBar = true;

        [Tooltip("Play the standard UI confirm sound when triggered via shortcut.")]
        public bool playConfirmSound = true;

        [Tooltip("Controls left-to-right ordering in the bottom bar (Confirm=0, shortcuts=10..90, Back=100).")]
        public int promptOrder = 50;

        [Tooltip("Optional UI Button invoked when pressed. Binding automatically hides when this button is inactive or non-interactable.")]
        public Button targetButton;

        [Tooltip("Optional UnityEvent invoked when this controller button is pressed.")]
        public UnityEvent onTriggered;

        [NonSerialized] private Action runtimeAction;
        [NonSerialized] private Func<bool> runtimeCondition;
        [NonSerialized] private Func<string> runtimeLabelProvider;

        public void SetRuntimeCallback(Action callback, Func<bool> condition = null, Func<string> labelProvider = null)
        {
            runtimeAction = callback;
            runtimeCondition = condition;
            runtimeLabelProvider = labelProvider;
        }

        public bool IsAvailable()
        {
            if (!enabled) return false;

            if (runtimeCondition != null && !runtimeCondition())
            {
                return false;
            }

            if (targetButton != null)
            {
                if (!targetButton.gameObject.activeInHierarchy || !targetButton.IsInteractable())
                {
                    return false;
                }
            }

            bool hasHandler = targetButton != null ||
                              runtimeAction != null ||
                              (onTriggered != null && onTriggered.GetPersistentEventCount() > 0);
            return hasHandler;
        }

        public string ResolveLabel()
        {
            if (runtimeLabelProvider != null)
            {
                string dynamicLabel = runtimeLabelProvider();
                if (!string.IsNullOrEmpty(dynamicLabel))
                {
                    return dynamicLabel;
                }
            }

            return promptLabel;
        }

        public bool TryInvoke()
        {
            if (!IsAvailable()) return false;

            if (targetButton != null)
            {
                targetButton.onClick.Invoke();
            }

            onTriggered?.Invoke();
            runtimeAction?.Invoke();
            return true;
        }
    }

    /// <summary>
    /// Inspector-editable directional navigation link between Selectables inside a menu scope.
    /// </summary>
    [Serializable]
    public struct ControllerNavigationLink
    {
        public Selectable source;
        public Selectable up;
        public Selectable down;
        public Selectable left;
        public Selectable right;
    }
}
