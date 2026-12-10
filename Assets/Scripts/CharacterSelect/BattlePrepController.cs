using Unite.UI.ControllerNavigation;
using UnityEngine;
using UnityEngine.UI;

public class BattlePrepController : MonoBehaviour
{
    [SerializeField] private GameObject battlePrepHolder;

    public bool IsOpen => battlePrepHolder != null && battlePrepHolder.activeInHierarchy;

    private void Awake()
    {
        if (battlePrepHolder != null)
        {
            var closeBtn = battlePrepHolder.transform.Find("BattlePrepMenu/PrepOptionsBG/TopBarHolder/Close")?.GetComponent<Button>();
            var scope = battlePrepHolder.GetComponent<ControllerMenuScope>();
            if (scope == null)
            {
                scope = battlePrepHolder.AddComponent<ControllerMenuScope>();
                scope.Configure(name: "BattlePrep", scopePriority: 20, cancelButton: closeBtn, cancelLabel: "Back");
            }
            scope.SetRuntimeCancelHandler(() =>
            {
                if (!IsOpen) return false;
                HideBattlePrep();
                return true;
            }, () => IsOpen, "Back");
            scope.RegisterControllerOnlySelectable(closeBtn);

            var optionsContent = battlePrepHolder.transform.Find("BattlePrepMenu/BattlePrepOptions/Viewport/Content");
            if (optionsContent != null && optionsContent.GetComponent<ControllerNavigationGroup>() == null)
            {
                var group = optionsContent.gameObject.AddComponent<ControllerNavigationGroup>();
                group.Configure(ControllerNavigationGroupLayout.VerticalList);
            }
        }
    }

    private void Start()
    {
        HideBattlePrep();
    }

    public void ShowBattlePrep()
    {
        battlePrepHolder.SetActive(true);
        ControllerNavigationManager.Instance?.RequestFocusRefresh();
    }

    public void HideBattlePrep()
    {
        battlePrepHolder.SetActive(false);
        ControllerNavigationManager.Instance?.RequestFocusRefresh();
    }
}
