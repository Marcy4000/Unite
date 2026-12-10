using UnityEngine;
using UnityEngine.UI;

namespace Unite.UI.LobbyNavigation
{
    /// <summary>
    /// Optional hook for menus that contain internal sub-panels or modal overlays (such as
    /// move info popups, color pickers, match detail overlays, or chat) that should be dismissed
    /// before popping the menu itself from the lobby navigation stack.
    /// </summary>
    public interface ILobbyBackHandler
    {
        /// <summary>
        /// Attempts to handle a Back/Cancel request internally.
        /// Return <c>true</c> if the request was consumed (preventing the navigator from popping this menu).
        /// </summary>
        bool TryHandleBack();
    }

    /// <summary>
    /// Optional hook for menus that want to customize controller focus scoping and default selection
    /// based on their current internal state (e.g., active tab, open sub-panel, or dynamically spawned list).
    /// </summary>
    public interface ILobbyFocusProvider
    {
        /// <summary>
        /// The active Transform subtree that controller focus should stay within.
        /// Return null to fall back to the menu root Transform.
        /// </summary>
        Transform ActiveFocusRoot { get; }

        /// <summary>
        /// Returns the preferred <see cref="Selectable"/> to focus when entering or recovering focus
        /// in the current state, or null to fall back to the first active interactable Selectable.
        /// </summary>
        Selectable GetDefaultSelectable();
    }

    /// <summary>
    /// Optional lifecycle hook invoked right before the navigator leaves a menu via Back navigation
    /// (for example, to persist edits when leaving via controller/Escape as well as the on-screen Back button).
    /// </summary>
    public interface ILobbyMenuExitHandler
    {
        void OnNavigateBackExit();
    }
}
