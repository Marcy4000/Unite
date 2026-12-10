using TMPro;
using Unite.UI.ControllerNavigation;
using UnityEngine;
using UnityEngine.UI;

public class BattleItemMenu : MonoBehaviour
{
    [SerializeField] private GameObject battleItemElementPrefab;
    [SerializeField] private Transform battleItemsHolder;
    [SerializeField] private ToggleGroup battleItemToggleGroup;
    [SerializeField] private TMP_Text battleItemName, battleItemDescription;

    private BattleItemAsset selectedBattleItem;
    private ControllerNavigationGroup itemsGroup;

    private void Awake()
    {
        var closeBtn = transform.Find("Background/TopBarHolder/Close")?.GetComponent<Button>();
        var confirmBtn = transform.Find("Background/BottomBar/ConfirmButton")?.GetComponent<Button>();

        var scope = GetComponent<ControllerMenuScope>();
        if (scope == null)
        {
            scope = gameObject.AddComponent<ControllerMenuScope>();
            scope.Configure(
                name: "BattleItemMenu",
                scopePriority: 30,
                cancelButton: closeBtn,
                cancelLabel: "Back",
                rememberSelection: false,
                confine: true);
        }

        scope.SetRuntimeCancelHandler(() =>
        {
            if (!gameObject.activeInHierarchy) return false;
            CancelAndExit();
            return true;
        }, () => gameObject.activeInHierarchy, "Back");
        scope.RegisterControllerOnlySelectable(closeBtn);

        if (confirmBtn != null && scope.ShouldUseCodeFallbackActions())
        {
            scope.SetRuntimeButtonAction(ControllerPromptButton.Plus, "Confirm", confirmBtn, promptOrder: 20);
        }

        if (battleItemsHolder != null)
        {
            itemsGroup = battleItemsHolder.GetComponent<ControllerNavigationGroup>();
            if (itemsGroup == null)
            {
                itemsGroup = battleItemsHolder.gameObject.AddComponent<ControllerNavigationGroup>();
                itemsGroup.Configure(ControllerNavigationGroupLayout.Grid);
            }
        }
    }

    private void Start()
    {
        selectedBattleItem = CharactersList.Instance.GetBattleItemByID(0);

        foreach (var battleItem in CharactersList.Instance.BattleItems)
        {
            if (battleItem.battleItemType == AvailableBattleItems.None)
            {
                continue;
            }

            var battleItemElement = Instantiate(battleItemElementPrefab, battleItemsHolder);
            battleItemElement.GetComponent<BattleItemElementUI>().Initialize(battleItem);
            Toggle toggle = battleItemElement.GetComponent<Toggle>();
            toggle.group = battleItemToggleGroup;
            toggle.onValueChanged.AddListener((value) =>
            {
                if (value)
                {
                    selectedBattleItem = battleItem;
                    battleItemName.text = battleItem.itemName;
                    battleItemDescription.SetText(battleItem.description);
                }
            });
        }

        battleItemToggleGroup.SetAllTogglesOff();
        itemsGroup?.MarkDirty();
        CancelAndExit();
    }

    private void OnEnable()
    {
        int selectedBattleItemId = int.Parse(LobbyController.Instance.Player.Data["BattleItem"].Value);
        selectedBattleItem = CharactersList.Instance.GetBattleItemByID(selectedBattleItemId);
        battleItemName.text = selectedBattleItem.itemName;
        battleItemDescription.text = selectedBattleItem.description;

        foreach (Transform child in battleItemsHolder)
        {
            BattleItemElementUI battleItemElement = child.GetComponent<BattleItemElementUI>();
            if (battleItemElement.BattleItem.battleItemType == selectedBattleItem.battleItemType)
            {
                battleItemElement.GetComponent<Toggle>().isOn = true;
            }
        }

        itemsGroup?.MarkDirty();
        ControllerNavigationManager.Instance?.RequestFocusRefresh();
    }

    public void SaveAndExit()
    {
        int battleItemID = (int)selectedBattleItem.battleItemType;
        LobbyController.Instance.ChangePlayerBattleItem(battleItemID.ToString());
        gameObject.SetActive(false);
    }

    public void CancelAndExit()
    {
        gameObject.SetActive(false);
    }

    public void Open()
    {
        gameObject.SetActive(true);
    }
}
