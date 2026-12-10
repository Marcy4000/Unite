using TMPro;
using Unite.UI.ControllerNavigation;
using Unite.UI.PlayerProfile;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>The city trainer interaction & profile menu, hosted by OpenWorldLobbyHUD.</summary>
public sealed class OpenWorldTrainerMenu : MonoBehaviour
{
    public static OpenWorldTrainerMenu Instance { get; private set; }
    public static bool IsProfileMenuOpen => Instance != null && Instance.playerProfileMenu != null && Instance.playerProfileMenu.gameObject.activeInHierarchy;
    public static bool IsMenuOpen => Instance != null && ((Instance.panel != null && Instance.panel.activeInHierarchy) || IsProfileMenuOpen);

    [SerializeField] private GameObject panel;
    [SerializeField] private TMP_Text playerName;
    [SerializeField] private TrainerCardUI card;
    [SerializeField] private Button closeButton;
    [SerializeField] private ChatManager chat;
    [SerializeField] private Button privateChat;
    [SerializeField] private Button viewProfileButton;
    [SerializeField] private TMP_Text profileStatusText;
    [SerializeField] private PlayerProfileMenuUI playerProfileMenu;

    private OpenWorldTrainerAvatar target;
    private bool isLoadingProfile;

    private void OnEnable()
    {
        Instance = this;
        if (closeButton != null) closeButton.onClick.AddListener(Close);
        if (privateChat != null) privateChat.onClick.AddListener(OpenPrivateChat);
        if (viewProfileButton != null) viewProfileButton.onClick.AddListener(OpenPlayerProfile);

        if (panel != null && panel.GetComponent<ControllerMenuScope>() == null)
        {
            var scope = panel.AddComponent<ControllerMenuScope>();
            scope.Configure(
                name: "OpenWorldTrainerMenu",
                scopePriority: 15,
                defaultFocus: viewProfileButton != null ? (Selectable)viewProfileButton : privateChat,
                cancelButton: closeButton,
                cancelLabel: "Close");
        }
    }

    public void Open(OpenWorldTrainerAvatar player)
    {
        if (panel == null || player == null || !player.IsSpawned || player == OpenWorldTrainerAvatar.LocalAvatar) return;
        Close();
        target = player;
        target.IdentityChanged += Refresh;
        Refresh(player);
        SetProfileStatus(string.Empty);
        isLoadingProfile = false;
        panel.transform.SetAsLastSibling();
        panel.SetActive(true);
        if (privateChat != null) privateChat.interactable = chat != null;
        if (viewProfileButton != null)
        {
            viewProfileButton.interactable = playerProfileMenu != null && target.GetComponent<OpenWorldTrainerProfileSync>() != null;
        }
    }

    private void Refresh(OpenWorldTrainerAvatar player)
    {
        if (playerName != null) playerName.text = player.PlayerName;
        if (card != null && !string.IsNullOrEmpty(player.Clothing))
        {
            try
            {
                card.Initialize(PlayerClothesInfo.Deserialize(player.Clothing));
            }
            catch (System.Exception ex)
            {
                Debug.LogWarning($"[OpenWorldTrainerMenu] Failed to apply trainer card clothing: {ex.Message}", this);
            }
        }
    }

    public void Close()
    {
        if (target != null)
        {
            target.IdentityChanged -= Refresh;
            var sync = target.GetComponent<OpenWorldTrainerProfileSync>();
            if (sync != null) sync.CancelPendingRequest();
        }

        target = null;
        isLoadingProfile = false;
        SetProfileStatus(string.Empty);

        if (playerProfileMenu != null)
        {
            playerProfileMenu.CloseMatchDetailOverlays();
            if (playerProfileMenu.gameObject.activeSelf)
            {
                playerProfileMenu.gameObject.SetActive(false);
            }
        }

        if (panel != null) panel.SetActive(false);
    }

    private void OpenPrivateChat()
    {
        if (target == null || !target.IsSpawned || chat == null) { Close(); return; }
        string id = target.PlayerId;
        Close();
        chat.OpenPrivateChat(id);
    }

    private void OpenPlayerProfile()
    {
        if (isLoadingProfile) return;
        if (target == null || !target.IsSpawned || playerProfileMenu == null) { Close(); return; }

        var sync = target.GetComponent<OpenWorldTrainerProfileSync>();
        if (sync == null)
        {
            SetProfileStatus("Profile unavailable.");
            return;
        }

        isLoadingProfile = true;
        if (viewProfileButton != null) viewProfileButton.interactable = false;
        SetProfileStatus("Loading profile...");

        var requestedTarget = target;
        sync.RequestProfile(
            snapshot =>
            {
                if (target != requestedTarget || target == null || !target.IsSpawned || playerProfileMenu == null) return;

                isLoadingProfile = false;
                if (viewProfileButton != null) viewProfileButton.interactable = true;
                SetProfileStatus(string.Empty);

                var viewData = new PlayerProfileViewData(
                    target.PlayerId,
                    target.PlayerName,
                    target.Clothing,
                    snapshot.HasRankData,
                    snapshot.RankData,
                    snapshot.CareerData,
                    isLocalPlayer: false,
                    allowEditCard: false);

                if (panel != null) panel.SetActive(false);
                playerProfileMenu.Open(viewData, onBack: HandleProfileMenuBack);
            },
            error =>
            {
                if (target != requestedTarget) return;

                isLoadingProfile = false;
                if (viewProfileButton != null)
                {
                    viewProfileButton.interactable = target != null && target.IsSpawned && playerProfileMenu != null;
                }
                SetProfileStatus(string.IsNullOrEmpty(error) ? "Could not load profile." : error);
            });
    }

    private void HandleProfileMenuBack()
    {
        if (playerProfileMenu != null)
        {
            playerProfileMenu.CloseMatchDetailOverlays();
            playerProfileMenu.gameObject.SetActive(false);
        }

        if (target != null && target.IsSpawned && OpenWorldTrainerAvatar.LocalAvatar != null && panel != null)
        {
            isLoadingProfile = false;
            SetProfileStatus(string.Empty);
            if (viewProfileButton != null)
            {
                viewProfileButton.interactable = playerProfileMenu != null && target.GetComponent<OpenWorldTrainerProfileSync>() != null;
            }
            panel.transform.SetAsLastSibling();
            panel.SetActive(true);
        }
        else
        {
            Close();
        }
    }

    private void SetProfileStatus(string message)
    {
        if (profileStatusText == null) return;
        bool hasMessage = !string.IsNullOrEmpty(message);
        profileStatusText.text = hasMessage ? message : string.Empty;
        profileStatusText.gameObject.SetActive(hasMessage);
    }

    private void Update()
    {
        if (!IsMenuOpen) return;
        if (target == null || !target.IsSpawned || OpenWorldTrainerAvatar.LocalAvatar == null)
        {
            Close();
            return;
        }

        bool keyboardEscape = Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame;
        bool gamepadCancel = ControllerInputResolver.WasButtonPressedThisFrame(ControllerPromptButton.Cancel);
        if (!keyboardEscape && !gamepadCancel) return;

        if (IsProfileMenuOpen)
        {
            if (playerProfileMenu.TryHandleBack())
            {
                if (gamepadCancel) ControllerInputResolver.ConsumeButton(ControllerPromptButton.Cancel);
                return;
            }

            if (gamepadCancel) ControllerInputResolver.ConsumeButton(ControllerPromptButton.Cancel);
            HandleProfileMenuBack();
            return;
        }

        if (gamepadCancel) ControllerInputResolver.ConsumeButton(ControllerPromptButton.Cancel);
        Close();
    }

    private void OnDisable()
    {
        Close();
        if (closeButton != null) closeButton.onClick.RemoveListener(Close);
        if (privateChat != null) privateChat.onClick.RemoveListener(OpenPrivateChat);
        if (viewProfileButton != null) viewProfileButton.onClick.RemoveListener(OpenPlayerProfile);
        if (Instance == this) Instance = null;
    }

    private void OnDestroy()
    {
        Close();
        if (Instance == this) Instance = null;
    }
}
