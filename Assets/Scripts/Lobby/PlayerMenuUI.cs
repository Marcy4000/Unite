using DG.Tweening;
using TMPro;
using Unite.UI.LobbyNavigation;
using Player = Unite.Multiplayer.GameSessionPlayer;
using UnityEngine;
using UnityEngine.UI;

public class PlayerMenuUI : MonoBehaviour, ILobbyFocusProvider
{
    [SerializeField] private TMP_Text playerName;
    [SerializeField] private TrainerCardUI trainerCard;
    [SerializeField] private RectTransform background;

    private Player currentPlayer;
    private Button backdropDismissButton;

    public Player CurrentPlayer => currentPlayer;
    public Transform ActiveFocusRoot => transform;

    private void Awake()
    {
        var backdrop = transform.Find("BlackBG");
        if (backdrop != null && backdrop.TryGetComponent(out backdropDismissButton))
        {
            var nav = backdropDismissButton.navigation;
            nav.mode = Navigation.Mode.None;
            backdropDismissButton.navigation = nav;
        }
    }

    private void Start()
    {
        currentPlayer = LobbyController.Instance.Player;
        playerName.text = currentPlayer.Data["PlayerName"].Value;
        trainerCard.Initialize(PlayerClothesInfo.Deserialize(currentPlayer.Data["ClothingInfo"].Value));
    }

    private void OnEnable()
    {
        DoFadeInAnimation();
    }

    public void RefreshTrainerCard()
    {
        if (trainerCard == null || LobbyController.Instance?.Player == null) return;
        currentPlayer = LobbyController.Instance.Player;
        trainerCard.Initialize(PlayerClothesInfo.Deserialize(currentPlayer.Data["ClothingInfo"].Value));
    }

    public Selectable GetDefaultSelectable()
    {
        if (trainerCard != null)
        {
            var cardButton = trainerCard.GetComponentInParent<Selectable>();
            if (cardButton != null && cardButton != backdropDismissButton &&
                cardButton.gameObject.activeInHierarchy && cardButton.IsInteractable())
            {
                return cardButton;
            }
        }

        if (background != null)
        {
            var selectables = background.GetComponentsInChildren<Selectable>(false);
            for (int i = 0; i < selectables.Length; i++)
            {
                var candidate = selectables[i];
                if (candidate == null || candidate == backdropDismissButton || candidate is Scrollbar) continue;
                if (candidate.gameObject.activeInHierarchy && candidate.IsInteractable() &&
                    candidate.navigation.mode != Navigation.Mode.None)
                {
                    return candidate;
                }
            }
        }

        return null;
    }

    private void DoFadeInAnimation()
    {
        background.anchoredPosition = new Vector2(-513.5554f, background.anchoredPosition.y);
        background.sizeDelta = new Vector2(656.8892f, background.rect.height);

        background.DOAnchorPosX(1.1009f, 0.5f);
        background.DOSizeDelta(new Vector2(1686.202f, background.rect.height), 0.5f);
    }
}
