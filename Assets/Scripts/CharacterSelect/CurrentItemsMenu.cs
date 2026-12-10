using System.Collections;
using System.Collections.Generic;
using TMPro;
using Unite.UI.ControllerNavigation;
using UnityEngine;
using UnityEngine.UI;

public class CurrentItemsMenu : MonoBehaviour
{
    [SerializeField] private TMP_Text itemName, itemDescription;
    [SerializeField] private ToggleGroup iconHolder;

    [SerializeField] private GameObject statBoostPrefab;
    [SerializeField] private Transform statBoostsHolder;

    [SerializeField] private GameObject itemIconPrefab;
    [SerializeField] private HeldItemPicker heldItemPicker;

    private List<HeldItemInfo> selectedHeldItems;
    private List<Toggle> toggles = new List<Toggle>();

    public List<HeldItemInfo> SelectedHeldItems => selectedHeldItems;

    public Selectable GetFirstSlotSelectable()
    {
        for (int i = 0; i < toggles.Count; i++)
        {
            if (toggles[i] != null && toggles[i].gameObject.activeInHierarchy && toggles[i].IsInteractable())
            {
                return toggles[i];
            }
        }
        return null;
    }

    public System.Action OnItemsChanged;

    private void Start()
    {
        heldItemPicker.OnItemPicked += UpdateSelectedItem;
    }

    public void InitializeIcons(List<HeldItemInfo> heldItems)
    {
        selectedHeldItems = heldItems;

        foreach (Transform child in iconHolder.transform)
        {
            Destroy(child.gameObject);
        }

        toggles.Clear();

        for (int i = 0; i < heldItems.Count; i++)
        {
            var obj = Instantiate(itemIconPrefab, iconHolder.transform);
            var itemIcon = obj.GetComponent<HeldItemIcon>();

            itemIcon.Toggle.group = iconHolder;
            itemIcon.InitializeItem(heldItems[i]);

            itemIcon.Toggle.onValueChanged.AddListener(OnSelectedHeldItemChange);

            toggles.Add(itemIcon.Toggle);
        }

        if (iconHolder != null)
        {
            var group = iconHolder.GetComponent<ControllerNavigationGroup>();
            if (group == null)
            {
                group = iconHolder.gameObject.AddComponent<ControllerNavigationGroup>();
                group.Configure(ControllerNavigationGroupLayout.HorizontalList);
            }
            group.SetDynamicEscapeProviders(right: () => heldItemPicker != null ? heldItemPicker.GetFirstNavigableSelectable() : null);
            group.MarkDirty();
        }

        StartCoroutine(InitializeItemPicker(heldItems[0]));
    }

    private void OnSelectedHeldItemChange(bool value)
    {
        if (value)
        {
            var activeToggle = iconHolder.GetFirstActiveToggle();
            var itemIcon = activeToggle.GetComponent<HeldItemIcon>();

            itemName.text = itemIcon.ItemInfo.heldItemName;
            itemDescription.text = itemIcon.ItemInfo.Description;

            InitializeStatBoost(itemIcon.ItemInfo);

            StartCoroutine(InitializeItemPicker(null));
        }
    }

    private void InitializeStatBoost(HeldItemInfo itemInfo)
    {
        foreach (Transform child in statBoostsHolder)
        {
            Destroy(child.gameObject);
        }

        foreach (var statBoost in itemInfo.StatBoosts)
        {
            if (statBoost == null) continue;
            var obj = Instantiate(statBoostPrefab, statBoostsHolder);
            var statBoostUI = obj.GetComponent<ItemStatBoostUI>();

            statBoostUI.Initialize(statBoost);
        }
    }

    private IEnumerator InitializeItemPicker(HeldItemInfo heldItem)
    {
        yield return null;

        HeldItemInfo selectedItem = heldItem ?? heldItemPicker.GetSelectedItem();

        heldItemPicker.InitializeIcons(selectedItem);
    }

    private void UpdateSelectedItem(HeldItemInfo itemInfo)
    {
        HeldItemIcon selectedIcon = iconHolder.GetFirstActiveToggle().GetComponent<HeldItemIcon>();
        int selectedIconID = selectedIcon.Toggle.transform.GetSiblingIndex();

        if (CheckForDuplicate(itemInfo))
        {
            return;
        }

        selectedHeldItems[selectedIconID] = itemInfo;

        selectedIcon.InitializeItem(itemInfo);
        OnItemsChanged?.Invoke();
        OnSelectedHeldItemChange(true);

        if (itemInfo.heldItemID != AvailableHeldItems.None)
        {
            SelectNextSlot();
        }
    }

    private void SelectNextSlot()
    {
        int acriveToggleIndex = iconHolder.GetFirstActiveToggle().transform.GetSiblingIndex();

        if (acriveToggleIndex + 1 < iconHolder.transform.childCount)
        {
            toggles[acriveToggleIndex + 1].isOn = true;
        }
    }

    private bool CheckForDuplicate(HeldItemInfo itemInfo)
    {
        if (itemInfo.heldItemID == AvailableHeldItems.None)
        {
            return false;
        }

        foreach (var item in selectedHeldItems)
        {
            if (item == itemInfo)
            {
                return true;
            }
        }

        return false;
    }
}
