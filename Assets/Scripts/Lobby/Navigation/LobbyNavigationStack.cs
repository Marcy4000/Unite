using System.Collections.Generic;
using UnityEngine;

namespace Unite.UI.LobbyNavigation
{
    /// <summary>
    /// Snapshot of a single menu entry in the lobby navigation history.
    /// </summary>
    public sealed class LobbyNavigationEntry
    {
        public LobbyMenuId MenuId { get; }
        public LobbyMenuPresentation Presentation { get; }

        /// <summary>
        /// Remembers the UI element that was focused before navigating deeper from this menu,
        /// so returning via Back restores controller focus cleanly.
        /// </summary>
        public GameObject LastSelected { get; set; }

        public LobbyNavigationEntry(LobbyMenuId menuId, LobbyMenuPresentation presentation, GameObject lastSelected = null)
        {
            MenuId = menuId;
            Presentation = presentation;
            LastSelected = lastSelected;
        }
    }

    /// <summary>
    /// Pure history stack tracking lobby menu openings, overlay visibility chains,
    /// cycle unwinding, and per-screen focus memory.
    /// </summary>
    public sealed class LobbyNavigationStack
    {
        private readonly List<LobbyNavigationEntry> entries = new List<LobbyNavigationEntry>();

        public int Count => entries.Count;
        public bool IsEmpty => entries.Count == 0;
        public bool CanGoBack => entries.Count > 1;
        public LobbyNavigationEntry Current => entries.Count > 0 ? entries[entries.Count - 1] : null;
        public LobbyMenuId CurrentMenuId => Current != null ? Current.MenuId : LobbyMenuId.None;
        public LobbyNavigationEntry Root => entries.Count > 0 ? entries[0] : null;
        public IReadOnlyList<LobbyNavigationEntry> Entries => entries;

        public void Clear()
        {
            entries.Clear();
        }

        /// <summary>
        /// Resets the navigation history to a single root screen (e.g., MainMenu or PartyLobby).
        /// </summary>
        public LobbyNavigationEntry SetRoot(LobbyMenuId menuId)
        {
            entries.Clear();
            var entry = new LobbyNavigationEntry(menuId, LobbyMenuPresentation.Root);
            entries.Add(entry);
            return entry;
        }

        /// <summary>
        /// Opens a menu on top of the current history.
        /// - If <paramref name="presentation"/> is <see cref="LobbyMenuPresentation.Root"/>, resets the stack.
        /// - If <paramref name="menuId"/> is already the current top entry, keeps the stack unchanged.
        /// - If <paramref name="menuId"/> already exists deeper in the stack, unwinds back to it to avoid back-button loops.
        /// - Otherwise records <paramref name="currentSelectedBeforePush"/> on the current top entry and pushes the new menu.
        /// </summary>
        public bool Push(LobbyMenuId menuId, LobbyMenuPresentation presentation, GameObject currentSelectedBeforePush = null)
        {
            if (menuId == LobbyMenuId.None) return false;

            if (presentation == LobbyMenuPresentation.Root)
            {
                SetRoot(menuId);
                return true;
            }

            if (entries.Count > 0 && entries[entries.Count - 1].MenuId == menuId)
            {
                return false;
            }

            // If this menu is already in the history, unwind back to it rather than creating a cycle.
            int existingIndex = FindIndex(menuId);
            if (existingIndex >= 0)
            {
                entries.RemoveRange(existingIndex + 1, entries.Count - (existingIndex + 1));
                return true;
            }

            if (entries.Count > 0 && currentSelectedBeforePush != null)
            {
                entries[entries.Count - 1].LastSelected = currentSelectedBeforePush;
            }

            entries.Add(new LobbyNavigationEntry(menuId, presentation));
            return true;
        }

        /// <summary>
        /// Pops the top menu from the stack if deeper than the root screen.
        /// </summary>
        public bool Pop(out LobbyNavigationEntry popped, out LobbyNavigationEntry revealed)
        {
            if (entries.Count <= 1)
            {
                popped = null;
                revealed = Current;
                return false;
            }

            int lastIndex = entries.Count - 1;
            popped = entries[lastIndex];
            entries.RemoveAt(lastIndex);
            revealed = entries[entries.Count - 1];
            return true;
        }

        /// <summary>
        /// Unwinds the stack down to the specified menu if it exists in history.
        /// </summary>
        public bool TryPopTo(LobbyMenuId targetMenuId)
        {
            int index = FindIndex(targetMenuId);
            if (index < 0 || index == entries.Count - 1) return false;
            entries.RemoveRange(index + 1, entries.Count - (index + 1));
            return true;
        }

        /// <summary>
        /// Updates the remembered selection on the current top entry.
        /// </summary>
        public void RecordSelection(GameObject selected)
        {
            if (entries.Count > 0 && selected != null)
            {
                entries[entries.Count - 1].LastSelected = selected;
            }
        }

        /// <summary>
        /// Returns the menus that should currently be visible, ordered bottom-to-top.
        /// Overlay menus leave underlying menus visible down to the nearest FullScreen or Root menu.
        /// </summary>
        public void GetVisibleMenus(List<LobbyMenuId> results)
        {
            results.Clear();
            if (entries.Count == 0) return;

            int bottomVisibleIndex = entries.Count - 1;
            while (bottomVisibleIndex > 0 && entries[bottomVisibleIndex].Presentation == LobbyMenuPresentation.Overlay)
            {
                bottomVisibleIndex--;
            }

            for (int i = bottomVisibleIndex; i < entries.Count; i++)
            {
                results.Add(entries[i].MenuId);
            }
        }

        public bool Contains(LobbyMenuId menuId) => FindIndex(menuId) >= 0;

        public int FindIndex(LobbyMenuId menuId)
        {
            for (int i = entries.Count - 1; i >= 0; i--)
            {
                if (entries[i].MenuId == menuId) return i;
            }
            return -1;
        }
    }
}
