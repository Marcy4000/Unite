using Unite.UI.ControllerNavigation;
using UnityEngine;
using UnityEngine.UI;

public class HeldItemsMenu : MonoBehaviour
{
    [SerializeField] private GameObject itemPickerUI;
    [SerializeField] private CurrentItemsMenu currentItemsMenu;

    private void Awake()
    {
        var closeBtn = transform.Find("BackgroundMask/TopBarHolder/Close")?.GetComponent<Button>();
        var confirmBtn = itemPickerUI != null
            ? itemPickerUI.transform.Find("BottomBar/ConfirmButton")?.GetComponent<Button>()
            : transform.Find("BackgroundMask/ItemPicker/BottomBar/ConfirmButton")?.GetComponent<Button>();

        var scope = GetComponent<ControllerMenuScope>();
        if (scope == null)
        {
            scope = gameObject.AddComponent<ControllerMenuScope>();
            scope.Configure(
                name: "HeldItemsMenu",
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
            scope.SetRuntimeButtonAction(ControllerPromptButton.Plus, "Equip", confirmBtn, promptOrder: 20);
        }
    }

    private void Start()
    {
        currentItemsMenu.OnItemsChanged += SaveChanges;

        CancelAndExit();
    }

    private void OnEnable()
    {
        currentItemsMenu.InitializeIcons(HeldItemDatabase.DeserializeHeldItems(LobbyController.Instance.Player.Data["HeldItems"].Value));
    }

    private void SaveChanges()
    {
        byte[] battleItemsIDs = CharactersList.Instance.GetHeldItemsIDs(currentItemsMenu.SelectedHeldItems);
        LobbyController.Instance.UpdatePlayerHeldItems(HeldItemDatabase.SerializeHeldItems(battleItemsIDs));
    }

    public void CancelAndExit()
    {
        gameObject.SetActive(false);
        ControllerNavigationManager.Instance?.RequestFocusRefresh();
    }

    public void Open()
    {
        gameObject.SetActive(true);
        ControllerNavigationManager.Instance?.RequestFocusRefresh();
    }

    public void ShowItemPickerUI(bool show)
    {
        itemPickerUI.SetActive(show);
        ControllerNavigationManager.Instance?.RequestFocusRefresh();
    }
}
