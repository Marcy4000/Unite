using UnityEngine;
using UnityEngine.EventSystems;
using System.Collections.Generic;

public class MinimapManager : MonoBehaviour, IPointerDownHandler, IPointerUpHandler,
    IInitializePotentialDragHandler, IDragHandler, IEndDragHandler
{
    public static MinimapManager Instance;
    private readonly Dictionary<PlayerManager, MapPlayerIcon> playerIcons = new();

    public RectTransform minimapRect;
    [SerializeField] private RectTransform cameraFrame;

    private int? panPointerId;
    private CameraController panCamera;

    [SerializeField] private RectTransform[] minimapLayers;

    [SerializeField] private GameObject playerIconPrefab;
    [SerializeField] private GameObject goalzoneIconPrefab;
    [SerializeField] private GameObject objectiveIconPrefab;
    [SerializeField] private GameObject wildPokemonIconPrefab;
    [SerializeField] private GameObject pingIconPrefab;

    public float worldSizeX = 100f;
    public float worldSizeZ = 100f;

    private void Awake()
    {
        Instance = this;
    }

    public void OnPointerDown(PointerEventData eventData)
    {
        if (!isActiveAndEnabled || panPointerId.HasValue || eventData.button != PointerEventData.InputButton.Left
            || !TryGetMapPosition(eventData, out Vector3 position))
            return;

        CameraController camera = CameraController.Instance;
        if (camera == null || !camera.BeginMinimapPan(position)) return;

        panPointerId = eventData.pointerId;
        panCamera = camera;
    }

    public void OnInitializePotentialDrag(PointerEventData eventData)
    {
        eventData.useDragThreshold = false;
    }

    public void OnDrag(PointerEventData eventData)
    {
        if (panPointerId == eventData.pointerId && panCamera != null
            && TryGetMapPosition(eventData, out Vector3 position))
            panCamera.DragMinimapPan(position);
    }

    public void OnPointerUp(PointerEventData eventData)
    {
        if (panPointerId == eventData.pointerId && eventData.button == PointerEventData.InputButton.Left)
            ReleasePan();
    }

    public void OnEndDrag(PointerEventData eventData)
    {
        OnPointerUp(eventData);
    }

    private bool TryGetMapPosition(PointerEventData eventData, out Vector3 position)
    {
        position = default;
        if (minimapRect == null
            || !RectTransformUtility.ScreenPointToLocalPointInRectangle(
                minimapRect, eventData.position, eventData.pressEventCamera, out Vector2 localPoint))
            return false;

        Rect rect = minimapRect.rect;
        if (rect.width <= 0f || rect.height <= 0f) return false;

        Vector2 offset = new Vector2(
            Mathf.Clamp(localPoint.x, rect.xMin, rect.xMax),
            Mathf.Clamp(localPoint.y, rect.yMin, rect.yMax)) - rect.center;
        position = new Vector3(
            offset.x / rect.width * worldSizeX, 0f, offset.y / rect.height * worldSizeZ);
        return true;
    }

    private void LateUpdate()
    {
        if (cameraFrame == null) return;

        CameraController camera = CameraController.Instance;
        if (minimapRect != null && camera != null && camera.isActiveAndEnabled && camera.IsPanning
            && camera.TryGetMapCenter(out Vector3 center))
        {
            Rect rect = minimapRect.rect;
            cameraFrame.anchoredPosition = new Vector2(
                center.x / worldSizeX * rect.width, center.z / worldSizeZ * rect.height);
            if (!cameraFrame.gameObject.activeSelf) cameraFrame.gameObject.SetActive(true);
        }
        else if (cameraFrame.gameObject.activeSelf)
        {
            cameraFrame.gameObject.SetActive(false);
        }
    }

    private void ReleasePan()
    {
        if (panCamera != null) panCamera.EndMinimapPan();
        panCamera = null;
        panPointerId = null;
    }

    private void OnDisable()
    {
        ReleasePan();
        if (cameraFrame != null) cameraFrame.gameObject.SetActive(false);
    }

    private void OnApplicationFocus(bool hasFocus)
    {
        if (!hasFocus) ReleasePan();
    }

    private void OnApplicationPause(bool isPaused)
    {
        if (isPaused) ReleasePan();
    }

    public void CreatePlayerIcon(PlayerManager player)
    {
        if (player == null || player.Pokemon == null) return;
        if (playerIcons.TryGetValue(player, out var existing) && existing != null) return;
        GameObject icon = Instantiate(playerIconPrefab, minimapLayers[0]);
        MapPlayerIcon playerIcon = icon.GetComponent<MapPlayerIcon>();
        playerIcons[player] = playerIcon;
        playerIcon.Initialize(player);
        playerIcon.MinimapIcon.Initialize(minimapRect, worldSizeX, worldSizeZ);
    }

    public void RemovePlayerIcon(PlayerManager player)
    {
        if (!playerIcons.TryGetValue(player, out var icon)) return;
        playerIcons.Remove(player);
        if (icon != null) Destroy(icon.gameObject);
    }

    private void OnDestroy()
    {
        playerIcons.Clear();
        if (Instance == this) Instance = null;
    }

    public void CreateGoalzoneIcon(GoalZone goalZone)
    {
        GameObject icon = Instantiate(goalzoneIconPrefab, minimapLayers[3]);
        MapGoalzoneIcon goalzoneIcon = icon.GetComponent<MapGoalzoneIcon>();
        goalzoneIcon.Initialize(goalZone);
        goalzoneIcon.MinimapIcon.Initialize(minimapRect, worldSizeX, worldSizeZ);
    }

    public void CreateObjectiveIcon(WildPokemon wildPokemon)
    {
        GameObject icon = Instantiate(objectiveIconPrefab, minimapLayers[1]);
        MapObjective objectiveIcon = icon.GetComponent<MapObjective>();
        objectiveIcon.Initialize(wildPokemon);
        objectiveIcon.MinimapIcon.Initialize(minimapRect, worldSizeX, worldSizeZ);

        objectiveIcon.DoAnimation();
    }

    public void CreateWildPokemonIcon(WildPokemonSpawner wildPokemonSpawner)
    {
        CreateWildPokemonIcon().Initialize(wildPokemonSpawner);
    }

    public MapWildPokemon CreateWildPokemonCampIcon()
    {
        MapWildPokemon icon = CreateWildPokemonIcon();
        icon.EnlargeDot(6f);
        return icon;
    }

    private MapWildPokemon CreateWildPokemonIcon()
    {
        GameObject icon = Instantiate(wildPokemonIconPrefab, minimapLayers[2]);
        MapWildPokemon wildPokemonIcon = icon.GetComponent<MapWildPokemon>();
        wildPokemonIcon.MinimapIcon.Initialize(minimapRect, worldSizeX, worldSizeZ);
        return wildPokemonIcon;
    }

    public void CreatePingIcon(Vector3 position)
    {
        GameObject icon = Instantiate(pingIconPrefab, minimapLayers[4]);
        MapPing pingIcon = icon.GetComponent<MapPing>();
        pingIcon.DoAnimation();
        pingIcon.MinimapIcon.Initialize(minimapRect, worldSizeX, worldSizeZ);
        pingIcon.MinimapIcon.UpdateIconPosition(position);
    }
}
