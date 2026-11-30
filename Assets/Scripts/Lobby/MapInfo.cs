using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AddressableAssets;

[CreateAssetMenu(fileName = "MapInfo", menuName = "Create New Map")]
public class MapInfo : ScriptableObject
{
    [Header("Map Identity")]
    [Tooltip("Display name of the map.")]
    public string mapName;
    [Tooltip("Icon shown for the map in the lobby.")]
    public Sprite mapIcon;
    [Tooltip("Unity scene name associated with this map.")]
    public string sceneName;
    [Tooltip("Addressables key for the map scene.")]
    public string mapSceneKey;
    [Tooltip("Type of result screen to display after the game.")]
    public string resultScreenScene = "GameResults";

    [Space]
[Header("Teams & Results")]
[Tooltip("Teams available for this map/gamemode.")]
public System.Collections.Generic.List<Team> availableTeams = new System.Collections.Generic.List<Team> { Team.Blue, Team.Orange };

[Tooltip("Maximum number of players per team.")]
public int maxTeamSize;

[Tooltip("Result screen sprite for the blue team.")]
public AssetReferenceSprite mapResultsBlue;
    [Tooltip("Result screen sprite for the orange team.")]
    public AssetReferenceSprite mapResultsOrange;

    [Space]
    [Header("Bots")]
    [Tooltip("Allow bots on this map in custom lobbies. Lane brains also require a lane picker layout.")]
    public bool supportsBots;
    [Tooltip("Brain used by bots on this map.")]
    public Unite.Multiplayer.BotGameMode botBrain = Unite.Multiplayer.BotGameMode.Lanes;

    [Header("Game Rules")]
    [Tooltip("Game mode for this map.")]
    public GameMode gameMode;
    [Tooltip("Total match duration in seconds.")]
    public float gameTime;
    [Tooltip("Final stretch phase duration in seconds.")]
    public float finalStretchTime;
    [Tooltip("Maximum score achievable.")]
    public ushort maxScore;
    [Tooltip("If enabled, the GameManager won't automatically go to the standard results screen.")]
    public bool overrideDefaultResultScreen = false;
    [Tooltip("Additional custom properties for the map.")]
    public List<CustomMapProperties> customProperties = new List<CustomMapProperties>();

    [Tooltip("Lane picker graphics and available lanes. Leave empty for maps without lane selection. Presence of the disableLaneSelection custom property also hides all lane UI.")]
    public LanePickerLayout lanePickerLayout;

    public bool SupportsLaneSelection => lanePickerLayout != null && lanePickerLayout.lanes != null &&
        lanePickerLayout.lanes.Length > 0 &&
        (customProperties == null || !customProperties.Exists(property => property != null && property.HasProperty("disableLaneSelection")));

    [Space]
    [Header("Passive Exp")]
    [Tooltip("Passive exp schedule ordered by the elapsed match time when each value becomes active.")]
    public PassiveExpSetting[] passiveExpSettings = new PassiveExpSetting[2]
    {
        new PassiveExpSetting { activationTime = 0f, value = 4 },
        new PassiveExpSetting { activationTime = 480f, value = 6 }
    };

    [Space]
    [Header("Audio")]
    [Tooltip("Background music for normal gameplay.")]
    public DefaultAudioMusic normalMusic;
    [Tooltip("Background music for the final stretch phase.")]
    public DefaultAudioMusic finalStretchMusic;

    [Space]
    [Header("Selection & Restrictions")]
    [Tooltip("Character selection type.")]
    public CharacterSelectType characterSelectType;
    [Tooltip("Restrictions for starting the match.")]
    public StartRestriction startRestriction;

    [Header("Spectator Presentation (custom lobbies)")]
    [Tooltip("Independent of combat teams and scoring rules. BlueVersusOthers groups all non-Blue combatants on the orange side.")]
    public SpectatorTeamLayout spectatorBattleLayout = SpectatorTeamLayout.BlueVersusOthers;
    public SpectatorTeamLayout spectatorSelectionLayout = SpectatorTeamLayout.ProportionalTeams;
    [Tooltip("Use the existing score-bearing timer for spectators, preserving this map's countdown/count-up rules.")]
    public bool spectatorScoreTimerOverride;
    [Tooltip("World-space point the spectator camera initially looks at. Usually the map center.")]
    public Vector3 spectatorCameraStart = Vector3.zero;

    [Space]
    [Header("Respawn Settings")]
    [Tooltip("Base respawn duration for each level (index = level, value = seconds). Used as the starting value in the respawn time calculation.")]
    public int[] respawnLevelDurations = new int[15] { 4, 4, 4, 4, 5, 6, 8, 9, 10, 11, 12, 15, 17, 19, 19 };
    [Tooltip("Kills since last death are divided by this value before being added to the respawn time.")]
    public float killsDivisor = 2f;
    [Tooltip("Minimum value that the kills contribution can add to the respawn time.")]
    public float killsClampMin = 0f;
    [Tooltip("Maximum value that the kills contribution can add to the respawn time.")]
    public float killsClampMax = 10f;
    [Tooltip("Points since last death are divided by this value before being added to the respawn time.")]
    public float pointsDivisor = 60f;
    [Tooltip("Minimum value that the points contribution can add to the respawn time.")]
    public float pointsClampMin = 0f;
    [Tooltip("Maximum value that the points contribution can add to the respawn time.")]
    public float pointsClampMax = 10f;
    [Tooltip("Minimum total respawn time allowed after all calculations.")]
    public int timeClampMin = 0;
    [Tooltip("Maximum total respawn time allowed after all calculations.")]
    public int timeClampMax = 45;
    [Tooltip("Custom thresholds for respawn time based on the remaining match time. Each threshold defines a time range and the respawn time value to use if the remaining time falls within that range.")]
    public RespawnTimeThreshold[] respawnTimeThresholds;
    [Tooltip("Seconds added to or subtracted from the respawn time once Final Stretch begins.")]
    public int finalStretchRespawnTimeOffset = 0;
}

[System.Serializable]
public class RespawnTimeThreshold
{
    [Tooltip("Inclusive minimum remaining match time (in seconds) for this threshold.")]
    public float minTime;
    [Tooltip("Exclusive maximum remaining match time (in seconds) for this threshold.")]
    public float maxTime;
    [Tooltip("Respawn time value to use if the remaining time is within this range.")]
    public int value;
}

[System.Serializable]
public class PassiveExpSetting
{
    [Tooltip("Elapsed match time in seconds when this passive exp value becomes active.")]
    public float activationTime;
    [Tooltip("Passive exp amount awarded every second while this setting is active.")]
    public int value;
}

public enum GameMode : byte
{
    Timed,
    Timeless
}

public enum CharacterSelectType : byte
{
    BlindPick,
    Draft,
    PsyduckRacing
}

public enum StartRestriction : byte
{
    None,
    SameTeamSizes,
    FullTeams
}

[System.Serializable]
public class CustomMapProperties
{
    public string key;
    public string value;

    public bool HasProperty(string checkKey)
    {
        return key == checkKey;
    }
}
