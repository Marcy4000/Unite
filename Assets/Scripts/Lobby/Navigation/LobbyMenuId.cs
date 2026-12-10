namespace Unite.UI.LobbyNavigation
{
    /// <summary>
    /// Identifiers for top-level lobby menus. Enum values match the authored
    /// <see cref="MainMenuUI"/> lobbyUIs array indices so existing scene wiring stays intact.
    /// </summary>
    public enum LobbyMenuId
    {
        None = -1,
        MainMenu = 0,
        PartyLobby = 1,
        PlayerMenu = 2,
        Clothes = 3,
        Pokemon = 4,
        TrainerCardEditor = 5,
        FindLobby = 6,
        PlayerProfile = 7
    }

    /// <summary>
    /// Determines how a menu interacts with the navigation history stack and underlying visuals.
    /// </summary>
    public enum LobbyMenuPresentation
    {
        /// <summary>Replaces the entire stack as a new root screen (e.g., MainMenu, PartyLobby).</summary>
        Root,
        /// <summary>Pushes onto the stack and hides underlying menus while active.</summary>
        FullScreen,
        /// <summary>Pushes onto the stack while keeping underlying screens visible but out of focus scope.</summary>
        Overlay
    }

    /// <summary>
    /// Tracks whether the user is currently navigating with a pointer (mouse/touch) or directional/gamepad input.
    /// </summary>
    public enum LobbyNavigationInputMode
    {
        Pointer,
        Navigation
    }
}
