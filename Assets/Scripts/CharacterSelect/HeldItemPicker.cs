using TMPro;
using Unite.UI.ControllerNavigation;
using UnityEngine;
using UnityEngine.UI;

public class HeldItemPicker : MonoBehaviour
{
    [SerializeField] private GameObject itemIconPrefab;
    [SerializeField] private Transform iconHolder;

    [SerializeField] private TMP_Text itemName, itemDescription;

    [SerializeField] private ToggleGroup toggleGroup;
    [SerializeField] private TMP_Dropdown categoryDropdown;

    [SerializeField] private HeldItemsWarning heldItemsWarning;

    private ControllerNavigationGroup itemsGroup;

    public System.Action<HeldItemInfo> OnItemPicked;

    public Selectable GetFirstNavigableSelectable()
    {
        var first = itemsGroup != null ? itemsGroup.GetFirstInteractable() : null;
        if (first != null) return first;
        return categoryDropdown != null && categoryDropdown.gameObject.activeInHierarchy ? categoryDropdown : null;
    }

    private void Awake()
    {
        if (iconHolder != null)
        {
            itemsGroup = iconHolder.GetComponent<ControllerNavigationGroup>();
            if (itemsGroup == null)
            {
                itemsGroup = iconHolder.gameObject.AddComponent<ControllerNavigationGroup>();
                itemsGroup.Configure(ControllerNavigationGroupLayout.Grid);
            }

            var currentMenu = transform.parent != null ? transform.parent.GetComponentInChildren<CurrentItemsMenu>(true) : null;
            itemsGroup.SetDynamicEscapeProviders(
                up: () => categoryDropdown != null && categoryDropdown.gameObject.activeInHierarchy ? categoryDropdown : null,
                left: () => currentMenu != null ? currentMenu.GetFirstSlotSelectable() : null);
        }
    }

    public void InitializeIcons(HeldItemInfo selectedItem)
    {
        foreach (Transform child in iconHolder)
        {
            Destroy(child.gameObject);
        }

        foreach (var item in CharactersList.Instance.HeldItems)
        {
            if (item == null) continue;
            if (item.heldItemID == AvailableHeldItems.RustedSword)
            {
                var character = CharactersList.Instance.GetCharacterFromID(NumberEncoder.FromBase64<short>(LobbyController.Instance.Player.Data["SelectedCharacter"].Value));
                if (character == null || character.pokemonName != "Zacian") continue;
            }
            if (categoryDropdown.value != 0 && item.heldItemID != AvailableHeldItems.None)
            {
                if (categoryDropdown.value >= 1 && categoryDropdown.value <= 2)
                {
                    if ((int)item.damageType != (categoryDropdown.value - 1))
                    {
                        continue;
                    }
                }
                else if (categoryDropdown.value > 2)
                {
                    if ((int)item.heldItemCategory != (categoryDropdown.value - 3))
                    {
                        continue;
                    }
                }
            }

            var obj = Instantiate(itemIconPrefab, iconHolder);
            var itemIcon = obj.GetComponent<HeldItemIcon>();

            itemIcon.Toggle.group = toggleGroup;
            itemIcon.InitializeItem(item);

            itemIcon.Toggle.onValueChanged.AddListener(OnActiveToggleChanged);

            if (selectedItem != null && selectedItem == item)
            {
                itemIcon.Toggle.isOn = true;
            }
        }

        itemsGroup?.MarkDirty();
        ControllerNavigationManager.Instance?.RequestFocusRefresh();
    }

    private void OnActiveToggleChanged(bool value)
    {
        if (value)
        {
            var activeToggle = toggleGroup.GetFirstActiveToggle();
            var itemIcon = activeToggle.GetComponent<HeldItemIcon>();

            itemName.text = itemIcon.ItemInfo.heldItemName;
            itemDescription.text = itemIcon.ItemInfo.Description;
        }
    }

    public void OnConfirm()
    {
        var selectedCharacter = CharactersList.Instance.GetCharacterFromID(NumberEncoder.FromBase64<short>(LobbyController.Instance.Player.Data["SelectedCharacter"].Value));
        var activeToggle = toggleGroup.GetFirstActiveToggle();
        var itemIcon = activeToggle.GetComponent<HeldItemIcon>();
        var selectedItem = itemIcon.ItemInfo;

        if (selectedCharacter == null || selectedCharacter != null && (selectedItem.damageType == selectedCharacter.DamageType || selectedItem.damageType == DamageType.True))
        {
            OnItemPicked?.Invoke(selectedItem);
        }
        else
        {
            heldItemsWarning.ShowWarning(selectedItem, selectedCharacter);
            heldItemsWarning.OnDecisionMade += OnWarningDecision;
        }
    }

    private void OnWarningDecision(bool confirmed)
    {
        heldItemsWarning.OnDecisionMade -= OnWarningDecision;
        if (confirmed)
        {
            var activeToggle = toggleGroup.GetFirstActiveToggle();
            var itemIcon = activeToggle.GetComponent<HeldItemIcon>();
            OnItemPicked?.Invoke(itemIcon.ItemInfo);
        }
    }

    public HeldItemInfo GetSelectedItem()
    {
        var activeToggle = toggleGroup.GetFirstActiveToggle();
        var itemIcon = activeToggle.GetComponent<HeldItemIcon>();

        return itemIcon.ItemInfo;
    }
}
