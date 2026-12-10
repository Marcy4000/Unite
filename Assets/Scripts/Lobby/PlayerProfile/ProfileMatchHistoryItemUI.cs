using System;
using System.Globalization;
using TMPro;
using Unite.Statistics;
using Unite.UI.ControllerNavigation;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Unite.UI.PlayerProfile
{
    public class ProfileMatchHistoryItemUI : MonoBehaviour, ISelectHandler, IDeselectHandler
    {
        private static readonly Color SelectedRowColor = new Color(0.57f, 0.38f, 1f, 1f);
        private static readonly Color NormalRowColor = new Color(0.89f, 0.92f, 0.97f, 0.55f);
        private static readonly Color AlternateRowColor = new Color(0.84f, 0.88f, 0.95f, 0.55f);

        private static readonly Color NormalStatTextColor = new Color(0.55f, 0.53f, 0.64f, 1f);
        private static readonly Color NormalMetaTextColor = new Color(0.46f, 0.45f, 0.54f, 1f);
        private static readonly Color NormalArrowColor = new Color(0.15f, 0.10f, 0.28f, 1f);

        private static readonly Color DrawTextColor = new Color(0.82f, 0.85f, 0.92f, 1f);

        [SerializeField] private Button button;
        [SerializeField] private Image rowBackground;
        [SerializeField] private GameObject selectionBorder;
        [SerializeField] private GameObject selectionArrow;

        [SerializeField] private Image pokemonIcon;
        [SerializeField] private GameObject mvpBadge;

        [SerializeField] private Image outcomeImage;
        [SerializeField] private TMP_Text outcomeFallbackText;
        [SerializeField] private Sprite victorySprite;
        [SerializeField] private Sprite defeatSprite;

        [SerializeField] private TMP_Text scoreText;
        [SerializeField] private TMP_Text killsText;
        [SerializeField] private TMP_Text assistsText;

        [SerializeField] private TMP_Text modeText;
        [SerializeField] private TMP_Text dateText;
        [SerializeField] private Image rightArrowImage;

        private MatchHistoryEntry entry;
        private Action<ProfileMatchHistoryItemUI> onClicked;
        private Action<ProfileMatchHistoryItemUI> onFocused;
        private bool isAlternateRow;

        public MatchHistoryEntry Entry => entry;
        public Button Button => button;

        private void Awake()
        {
            if (selectionBorder != null) selectionBorder.SetActive(false);
            if (selectionArrow != null) selectionArrow.SetActive(false);

            var host = button != null ? button.gameObject : gameObject;
            var focusTarget = host.GetComponent<ControllerFocusTarget>();
            if (focusTarget == null)
            {
                focusTarget = host.AddComponent<ControllerFocusTarget>();
                focusTarget.ConfigureVisual(ControllerFocusFrameStyle.RoundedRect, new Vector4(3f, 3f, 3f, 3f), true, ControllerArrowSide.Left);
                focusTarget.SetConfirmPrompt("Details");
            }
        }

        public void Bind(
            MatchHistoryEntry historyEntry,
            bool alternateRow,
            Action<ProfileMatchHistoryItemUI> clickHandler,
            Action<ProfileMatchHistoryItemUI> focusHandler = null)
        {
            entry = historyEntry;
            isAlternateRow = alternateRow;
            onClicked = clickHandler;
            onFocused = focusHandler;

            if (button != null)
            {
                button.onClick.RemoveListener(HandleClick);
                button.onClick.AddListener(HandleClick);
            }

            var player = historyEntry.localPlayer;
            var charInfo = ProfileCharacterLookup.ResolveCharacter(player.pokemonId, player.pokemonName);

            if (pokemonIcon != null)
            {
                Sprite sprite = charInfo != null ? (charInfo.icon != null ? charInfo.icon : charInfo.portrait) : null;
                pokemonIcon.sprite = sprite;
                pokemonIcon.enabled = sprite != null;
            }

            if (mvpBadge != null)
            {
                mvpBadge.SetActive(player.isMvp);
            }

            ApplyOutcomeVisual(player.outcome);

            if (scoreText != null)
                scoreText.text = player.stats.pointsScored.ToString(CultureInfo.InvariantCulture);

            if (killsText != null)
                killsText.text = player.stats.kills.ToString(CultureInfo.InvariantCulture);

            if (assistsText != null)
                assistsText.text = player.stats.assists.ToString(CultureInfo.InvariantCulture);

            if (modeText != null)
                modeText.text = ProfileCharacterLookup.FormatModeDisplay(historyEntry.context);

            if (dateText != null)
                dateText.text = ProfileCharacterLookup.FormatTimestamp(historyEntry.context.timestampUtcSeconds);

            SetSelected(false);
        }

        public void OnSelect(BaseEventData eventData)
        {
            onFocused?.Invoke(this);
        }

        public void OnDeselect(BaseEventData eventData)
        {
        }

        public void SetSelected(bool selected)
        {
            if (rowBackground != null)
            {
                rowBackground.color = selected
                    ? SelectedRowColor
                    : (isAlternateRow ? AlternateRowColor : NormalRowColor);
            }

            // Shared ControllerFocusOverlay renders the scalable NS frame + DOTween arrow.
            if (selectionBorder != null && selectionBorder.activeSelf)
            {
                selectionBorder.SetActive(false);
            }

            if (selectionArrow != null && selectionArrow.activeSelf)
            {
                selectionArrow.SetActive(false);
            }

            Color statColor = selected ? Color.white : NormalStatTextColor;
            Color metaColor = selected ? Color.white : NormalMetaTextColor;
            Color arrowColor = selected ? Color.white : NormalArrowColor;

            if (killsText != null) killsText.color = statColor;
            if (assistsText != null) assistsText.color = statColor;
            if (modeText != null) modeText.color = metaColor;
            if (dateText != null) dateText.color = metaColor;
            if (rightArrowImage != null) rightArrowImage.color = arrowColor;
        }

        private void ApplyOutcomeVisual(MatchOutcome outcome)
        {
            bool useSprite = false;
            Sprite chosenSprite = null;

            if (outcome == MatchOutcome.Win && victorySprite != null)
            {
                useSprite = true;
                chosenSprite = victorySprite;
            }
            else if (outcome == MatchOutcome.Loss && defeatSprite != null)
            {
                useSprite = true;
                chosenSprite = defeatSprite;
            }

            if (outcomeImage != null)
            {
                outcomeImage.gameObject.SetActive(useSprite);
                if (useSprite)
                {
                    outcomeImage.sprite = chosenSprite;
                }
            }

            if (outcomeFallbackText != null)
            {
                outcomeFallbackText.gameObject.SetActive(!useSprite);
                if (!useSprite)
                {
                    switch (outcome)
                    {
                        case MatchOutcome.Win:
                            outcomeFallbackText.text = "VICTORY";
                            outcomeFallbackText.color = new Color(1f, 0.85f, 0.2f, 1f);
                            break;
                        case MatchOutcome.Loss:
                            outcomeFallbackText.text = "DEFEAT";
                            outcomeFallbackText.color = new Color(0.55f, 0.88f, 1f, 1f);
                            break;
                        case MatchOutcome.Draw:
                            outcomeFallbackText.text = "DRAW";
                            outcomeFallbackText.color = DrawTextColor;
                            break;
                        default:
                            outcomeFallbackText.text = "---";
                            outcomeFallbackText.color = DrawTextColor;
                            break;
                    }
                }
            }
        }

        private void HandleClick()
        {
            onClicked?.Invoke(this);
        }
    }
}
