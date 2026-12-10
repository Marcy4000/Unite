using System.Collections;
using System.Collections.Generic;
using JSAM;
using TMPro;
using UI.ThreeDimensional;
using Unite.UI.ControllerNavigation;
using Unite.UI.LobbyNavigation;
using UnityEngine;
using UnityEngine.UI;

public class ClothesSelector : MonoBehaviour, ILobbyBackHandler, ILobbyFocusProvider, ILobbyMenuExitHandler, IControllerActionProvider
{
    [SerializeField] private GameObject selectionPrefab;

    [SerializeField] private ScrollRect scrollRect;
    [SerializeField] private ToggleGroup selectionToggleGroup;
    [SerializeField] private UIObject3D trainerModelUI;
    [SerializeField] private ClothesMenuSelector clothesMenuSelector;

    [SerializeField] private Toggle[] genderToggles;

    [SerializeField] private GameObject colorPickersHolder;
    [SerializeField] private FlexibleColorPicker hairColor, eyeColor;
    [SerializeField] private TMP_Dropdown skinColor;

    private VirtualClothingList clothingList;

    private TrainerModel trainerModel;

    private ClothingType currentMenu;

    private bool isShowingColorPickers;
    private int lastSavedFrame = -1;

    private PlayerClothesInfo localPlayerClothesInfo;

    public PlayerClothesInfo LocalPlayerClothesInfo => localPlayerClothesInfo;
    public bool IsShowingColorPickers => isShowingColorPickers && colorPickersHolder != null && colorPickersHolder.activeInHierarchy;
    public Transform ActiveFocusRoot => IsShowingColorPickers ? colorPickersHolder.transform : transform;

    public bool TryHandleBack()
    {
        if (!IsShowingColorPickers) return false;
        if (AudioManager.Instance != null)
        {
            AudioManager.PlaySound(DefaultAudioSounds.Home_ui_back_01);
        }
        CloseColorPickers();
        return true;
    }

    public Selectable GetDefaultSelectable()
    {
        return null;
    }

    public void OnNavigateBackExit()
    {
        SaveClothingChanges();
    }

    public void SelectPrevCategory()
    {
        if (IsShowingColorPickers) return;
        if (clothesMenuSelector != null && clothesMenuSelector.CategoryCount > 1)
        {
            clothesMenuSelector.CycleCategory(-1);
        }
    }

    public void SelectNextCategory()
    {
        if (IsShowingColorPickers) return;
        if (clothesMenuSelector != null && clothesMenuSelector.CategoryCount > 1)
        {
            clothesMenuSelector.CycleCategory(1);
        }
    }

    public void CollectControllerPrompts(List<ControllerPromptEntry> prompts, GameObject selectedObject)
    {
        var scope = GetComponentInParent<ControllerMenuScope>();
        if (scope != null && !scope.ShouldUseCodeFallbackActions()) return;
        if (IsShowingColorPickers) return;

        if (colorPickersHolder != null)
        {
            prompts.Add(new ControllerPromptEntry(ControllerPromptButton.ActionY, "Colors", 30));
        }

        if (clothesMenuSelector != null && clothesMenuSelector.CategoryCount > 1)
        {
            prompts.Add(new ControllerPromptEntry(ControllerPromptButton.LeftBumper, "Prev", 60));
            prompts.Add(new ControllerPromptEntry(ControllerPromptButton.RightBumper, "Next", 61));
        }
    }

    public bool TryHandleControllerAction(ControllerPromptButton button, GameObject selectedObject)
    {
        var scope = GetComponentInParent<ControllerMenuScope>();
        if (scope != null && !scope.ShouldUseCodeFallbackActions()) return false;
        if (IsShowingColorPickers) return false;

        if (button == ControllerPromptButton.ActionY && colorPickersHolder != null)
        {
            ToggleColorPickers();
            return true;
        }

        if (clothesMenuSelector != null && clothesMenuSelector.CategoryCount > 1)
        {
            if (button == ControllerPromptButton.LeftBumper)
            {
                clothesMenuSelector.CycleCategory(-1);
                return true;
            }
            if (button == ControllerPromptButton.RightBumper)
            {
                clothesMenuSelector.CycleCategory(1);
                return true;
            }
        }

        return false;
    }

    private void Start()
    {
        PlayerClothesInfo playerClothesInfo = GetPlayerClothesInfo();
        localPlayerClothesInfo = playerClothesInfo;

        genderToggles[playerClothesInfo.IsMale ? 0 : 1].isOn = true;

        foreach (var toggle in genderToggles)
        {
            toggle.onValueChanged.AddListener((value) =>
            {
                if (!value) return;
                StartCoroutine(ChangeGender());
            });
        }

        hairColor.onColorChange.AddListener(ChangeHairColor);
        eyeColor.onColorChange.AddListener(ChangeEyeColor);

        hairColor.SetColorNoAlpha(playerClothesInfo.HairColor);
        eyeColor.SetColorNoAlpha(playerClothesInfo.EyeColor);

        skinColor.value = playerClothesInfo.SkinColor;

        skinColor.onValueChanged.AddListener(ChangeSkinColor);

        clothesMenuSelector.OnSelectedMenuChanged += (type) =>
        {
            currentMenu = type;
            InitializeMenuItems(localPlayerClothesInfo.IsMale);
        };

        isShowingColorPickers = false;
        colorPickersHolder.SetActive(isShowingColorPickers);

        if (colorPickersHolder != null && colorPickersHolder.GetComponent<ControllerMenuScope>() == null)
        {
            var colorScope = colorPickersHolder.AddComponent<ControllerMenuScope>();
            colorScope.Configure(name: "ClothesColorPicker", scopePriority: 20, cancelLabel: "Close");
            colorScope.SetRuntimeCancelHandler(TryHandleBack, () => IsShowingColorPickers, "Close");
        }

        // Exclude category tabs (switched via L/R) and back/color-picker buttons (triggered via B/Y) from stick navigation.
        var parentScope = GetComponentInParent<ControllerMenuScope>();
        if (parentScope != null)
        {
            if (clothesMenuSelector != null && clothesMenuSelector.MenuToggles != null)
            {
                parentScope.RegisterControllerOnlySelectables(clothesMenuSelector.MenuToggles);
            }

            var buttons = GetComponentsInChildren<Button>(true);
            for (int i = 0; i < buttons.Length; i++)
            {
                var btn = buttons[i];
                if (btn == null) continue;
                if (colorPickersHolder != null && btn.transform.IsChildOf(colorPickersHolder.transform)) continue;
                string n = btn.name;
                if (n.IndexOf("back", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                    n.IndexOf("color", System.StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    parentScope.RegisterControllerOnlySelectable(btn);
                }
            }
        }

        InitializeMenuItems(playerClothesInfo.IsMale);
    }

    public void SetNewClothesInfo(PlayerClothesInfo newClothesInfo)
    {
        localPlayerClothesInfo = newClothesInfo;

        genderToggles[localPlayerClothesInfo.IsMale ? 0 : 1].isOn = true;
        genderToggles[localPlayerClothesInfo.IsMale ? 1 : 0].isOn = false;

        hairColor.SetColorNoAlpha(localPlayerClothesInfo.HairColor);
        eyeColor.SetColorNoAlpha(localPlayerClothesInfo.EyeColor);

        skinColor.value = localPlayerClothesInfo.SkinColor;

        if (trainerModel != null)
            trainerModel.InitializeClothes(localPlayerClothesInfo);

        InitializeMenuItems(localPlayerClothesInfo.IsMale);
    }

    private void OnEnable()
    {
        StartCoroutine(SetTrainerModel());
    }

    private void OnDisable()
    {
        CloseColorPickers();
        trainerModel = null;
    }

    private IEnumerator SetTrainerModel()
    {
        while (trainerModelUI.TargetGameObject == null)
        {
            yield return null;
        }

        yield return null;

        trainerModel = trainerModelUI.TargetGameObject.GetComponent<TrainerModel>();
        trainerModel.InitializeClothes(localPlayerClothesInfo);
    }

    private void InitializeMenuItems(bool isMale)
    {
        if (clothingList == null)
        {
            clothingList = gameObject.AddComponent<VirtualClothingList>();
            clothingList.Initialize(scrollRect, selectionPrefab, selectionToggleGroup);
        }
        clothingList.SetItems(ClothesList.Instance.GetAvailableClothesOfType(currentMenu, isMale),
            localPlayerClothesInfo.GetClothingIndex(currentMenu), OnClothingSelected);
    }

    private void OnClothingSelected(int index)
    {
        localPlayerClothesInfo.SetClothingItem(currentMenu, (ushort)index);
        if (trainerModel != null) trainerModel.InitializeClothes(localPlayerClothesInfo);
    }

    private PlayerClothesInfo GetPlayerClothesInfo()
    {
        return PlayerClothesInfo.Deserialize(LobbyController.Instance.Player.Data["ClothingInfo"].Value);
    }

    private IEnumerator ChangeGender()
    {
        yield return null;

        localPlayerClothesInfo.IsMale = genderToggles[0].isOn;

        StartCoroutine(SetTrainerModel());

        InitializeMenuItems(localPlayerClothesInfo.IsMale);
    }

    public void SaveClothingChanges()
    {
        if (lastSavedFrame == Time.frameCount) return;
        lastSavedFrame = Time.frameCount;

        PlayerPrefs.SetString("ClothingInfo", localPlayerClothesInfo.Serialize());

        if (LobbyController.Instance != null)
        {
            LobbyController.Instance.UpdatePlayerClothes(localPlayerClothesInfo);
        }
    }

    private void ChangeHairColor(Color color)
    {
        localPlayerClothesInfo.HairColor = color;

        if (trainerModel != null)
            trainerModel.UpdateMaterialColors(localPlayerClothesInfo);
    }

    private void ChangeEyeColor(Color color)
    {
        localPlayerClothesInfo.EyeColor = color;

        if (trainerModel != null)
            trainerModel.UpdateMaterialColors(localPlayerClothesInfo);
    }

    private void ChangeSkinColor(int index)
    {
        localPlayerClothesInfo.SkinColor = (byte)index;

        if (trainerModel != null)
            trainerModel.UpdateMaterialColors(localPlayerClothesInfo);
    }

    public void ToggleColorPickers()
    {
        isShowingColorPickers = !isShowingColorPickers;
        if (colorPickersHolder != null) colorPickersHolder.SetActive(isShowingColorPickers);
    }

    public void CloseColorPickers()
    {
        isShowingColorPickers = false;
        if (colorPickersHolder != null) colorPickersHolder.SetActive(isShowingColorPickers);
    }

    #if UNITY_EDITOR
    private void Update()
    {
        if (UnityEngine.InputSystem.Keyboard.current != null &&
            UnityEngine.InputSystem.Keyboard.current.pKey.wasPressedThisFrame)
        {
            Debug.Log("Clothing Info: " + localPlayerClothesInfo.Serialize());
        }
    }
    #endif
}
