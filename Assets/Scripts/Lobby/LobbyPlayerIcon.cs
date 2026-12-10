using TMPro;
using Unite.UI.ControllerNavigation;
using Player = Unite.Multiplayer.GameSessionPlayer;
using UnityEngine;
using UnityEngine.UI;

public class LobbyPlayerIcon : MonoBehaviour
{
    [SerializeField] private TMP_Text playerNameText;
    [SerializeField] private PlayerHeadUI playerHead;
    [SerializeField] private Button switchButton;
    [SerializeField] private Button kickButton;
    [SerializeField] private GameObject ownerStar;
    [SerializeField] private GameObject calculatingText;

    private Player assignedPlayer;
    private ControllerFocusTarget switchFocusTarget;

    private Team team;
    private short position = 0;

    public Team Team => team;
    public short Position => position;

    public Button SwitchButton => switchButton;
    public Button KickButton => kickButton;

    public string PlayerName => playerNameText.text;
    public string PlayerId => assignedPlayer?.Id;

    private void Awake()
    {
        EnsureFocusTarget();
    }

    private void EnsureFocusTarget()
    {
        if (switchFocusTarget != null || switchButton == null) return;
        switchFocusTarget = switchButton.GetComponent<ControllerFocusTarget>();
        if (switchFocusTarget == null)
        {
            switchFocusTarget = switchButton.gameObject.AddComponent<ControllerFocusTarget>();
            switchFocusTarget.ConfigureVisual(ControllerFocusFrameStyle.RoundedRect, new Vector4(3f, 3f, 3f, 3f), true, ControllerArrowSide.Left);
        }

        switchFocusTarget.SetRuntimeAction(
            ControllerPromptButton.ActionX,
            "Kick",
            () =>
            {
                if (kickButton != null && kickButton.gameObject.activeInHierarchy && kickButton.IsInteractable())
                {
                    kickButton.onClick.Invoke();
                }
            },
            () => kickButton != null && kickButton.gameObject.activeInHierarchy && kickButton.IsInteractable(),
            promptOrder: 20,
            targetButton: kickButton);

        if (kickButton != null)
        {
            var nav = kickButton.navigation;
            nav.mode = Navigation.Mode.None;
            kickButton.navigation = nav;
        }
    }

    public void InitializeElement(Team team, short position)
    {
        this.team = team;
        this.position = position;
        EnsureFocusTarget();
    }

    public void ResetName()
    {
        assignedPlayer = null;
        playerNameText.text = "No Player";
        playerHead.gameObject.SetActive(false);
        playerNameText.color = Color.white;
        ownerStar.SetActive(false);
        kickButton.gameObject.SetActive(false);
        kickButton.onClick.RemoveAllListeners();
        calculatingText.SetActive(false);
        EnsureFocusTarget();
        switchFocusTarget?.SetConfirmPrompt("Move Here");
    }

    public void InitializePlayer(Player player)
    {
        assignedPlayer = player;
        playerNameText.text = player.Data["PlayerName"].Value;
        playerHead.gameObject.SetActive(true);
        playerHead.InitializeHead(PlayerClothesInfo.Deserialize(player.Data["ClothingInfo"].Value));

        ownerStar.SetActive(player.Id == LobbyController.Instance.Lobby.HostId);
        kickButton.gameObject.SetActive(player.Id != LobbyController.Instance.Player.Id && LobbyController.Instance.Lobby.HostId == LobbyController.Instance.Player.Id);

        playerNameText.color = player.Id == LobbyController.Instance.Player.Id ? Color.yellow : Color.white;

        kickButton.onClick.AddListener(() => LobbyController.Instance.KickPlayer(player.Id));

        calculatingText.SetActive(LobbyController.Instance.IsPlayerInResultScreen(player));
        EnsureFocusTarget();
        switchFocusTarget?.SetConfirmPrompt("OK", hide: true);
    }
}
