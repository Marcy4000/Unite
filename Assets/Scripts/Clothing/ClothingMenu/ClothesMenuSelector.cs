using UnityEngine;
using UnityEngine.UI;

public class ClothesMenuSelector : MonoBehaviour
{
    [SerializeField] private Toggle[] menuToggles;

    public event System.Action<ClothingType> OnSelectedMenuChanged;
    public int CategoryCount => menuToggles != null ? menuToggles.Length : 0;
    public Toggle[] MenuToggles => menuToggles;

    private void Start()
    {
        foreach (var toggle in menuToggles)
        {
            toggle.onValueChanged.AddListener(OnToggleValueChanged);
        }
    }

    public int GetActiveIndex()
    {
        if (menuToggles == null) return 0;
        for (int i = 0; i < menuToggles.Length; i++)
        {
            if (menuToggles[i] != null && menuToggles[i].isOn)
            {
                return i;
            }
        }
        return 0;
    }

    public void CycleCategory(int delta)
    {
        if (menuToggles == null || menuToggles.Length <= 1) return;
        int current = GetActiveIndex();
        int next = (current + delta % menuToggles.Length + menuToggles.Length) % menuToggles.Length;
        if (menuToggles[next] != null && menuToggles[next].gameObject.activeInHierarchy && menuToggles[next].interactable)
        {
            menuToggles[next].isOn = true;
        }
    }

    private void OnToggleValueChanged(bool isOn)
    {
        if (isOn)
        {
            for (int i = 0; i < menuToggles.Length; i++)
            {
                if (menuToggles[i].isOn)
                {
                    OnSelectedMenuChanged?.Invoke((ClothingType)i);
                }
            }
        }
    }
}
