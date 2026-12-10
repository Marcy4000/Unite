using System.Collections.Generic;
using TMPro;
using Unite.UI.ControllerNavigation;
using Unite.UI.LobbyNavigation;
using UnityEngine;
using UnityEngine.UI;

public class TrainerCardEditor : MonoBehaviour, ILobbyMenuExitHandler, IControllerActionProvider
{
    [SerializeField] private TMP_Dropdown animationDropdown;
    [SerializeField] private Slider xPosSlider, yPosSlider, rotationSlider, scaleSlider;

    [SerializeField] private TrainerCardUI trainerCardUI;
    [SerializeField] private ClothesMenuSelector clothesMenuSelector;

    [SerializeField] private GameObject normalMenu;
    [SerializeField] private TrainerCardEditorMenu backgroundMenu, frameMenu;

    private int lastSavedFrame = -1;

    private void Start()
    {
        clothesMenuSelector.OnSelectedMenuChanged += OnSelectedMenuChanged;

        backgroundMenu.OnItemSelected += UpdateBackground;
        frameMenu.OnItemSelected += UpdateFrame;

        var parentScope = GetComponentInParent<ControllerMenuScope>();
        if (parentScope != null && clothesMenuSelector != null && clothesMenuSelector.MenuToggles != null)
        {
            parentScope.RegisterControllerOnlySelectables(clothesMenuSelector.MenuToggles);
        }
    }

    private void OnEnable()
    {
        SetActiveMenu(0);

        PlayerClothesInfo playerClothesInfo = GetPlayerClothesInfo();

        float xPos = (playerClothesInfo.TrainerCardInfo.TrainerOffestX / (float)short.MaxValue);
        float yPos = (playerClothesInfo.TrainerCardInfo.TrainerOffestY / (float)short.MaxValue);
        xPosSlider.value = xPos;
        yPosSlider.value = yPos;
        rotationSlider.value = playerClothesInfo.TrainerCardInfo.RotationOffset;
        scaleSlider.value = playerClothesInfo.TrainerCardInfo.TrainerScale;
        animationDropdown.value = playerClothesInfo.TrainerCardInfo.TrainerAnimation;

        xPosSlider.onValueChanged.AddListener(UpdateXPos);
        yPosSlider.onValueChanged.AddListener(UpdateYPos);
        rotationSlider.onValueChanged.AddListener(UpdateRotation);
        scaleSlider.onValueChanged.AddListener(UpdateScale);
        animationDropdown.onValueChanged.AddListener(UpdateAnimation);

        trainerCardUI.Initialize(playerClothesInfo);
    }

    private void OnDisable()
    {
        if (xPosSlider != null) xPosSlider.onValueChanged.RemoveListener(UpdateXPos);
        if (yPosSlider != null) yPosSlider.onValueChanged.RemoveListener(UpdateYPos);
        if (rotationSlider != null) rotationSlider.onValueChanged.RemoveListener(UpdateRotation);
        if (scaleSlider != null) scaleSlider.onValueChanged.RemoveListener(UpdateScale);
        if (animationDropdown != null) animationDropdown.onValueChanged.RemoveListener(UpdateAnimation);
    }

    public void OnNavigateBackExit()
    {
        SaveClothingChanges();
    }

    public void SelectPrevTab()
    {
        if (clothesMenuSelector != null && clothesMenuSelector.CategoryCount > 1)
        {
            clothesMenuSelector.CycleCategory(-1);
        }
    }

    public void SelectNextTab()
    {
        if (clothesMenuSelector != null && clothesMenuSelector.CategoryCount > 1)
        {
            clothesMenuSelector.CycleCategory(1);
        }
    }

    public void CollectControllerPrompts(List<ControllerPromptEntry> prompts, GameObject selectedObject)
    {
        var scope = GetComponentInParent<ControllerMenuScope>();
        if (scope != null && !scope.ShouldUseCodeFallbackActions()) return;
        if (clothesMenuSelector != null && clothesMenuSelector.CategoryCount > 1)
        {
            prompts.Add(new ControllerPromptEntry(ControllerPromptButton.LeftBumper, "Prev Tab", 60));
            prompts.Add(new ControllerPromptEntry(ControllerPromptButton.RightBumper, "Next Tab", 61));
        }
    }

    public bool TryHandleControllerAction(ControllerPromptButton button, GameObject selectedObject)
    {
        var scope = GetComponentInParent<ControllerMenuScope>();
        if (scope != null && !scope.ShouldUseCodeFallbackActions()) return false;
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

    private void OnSelectedMenuChanged(ClothingType clothingType)
    {
        SetActiveMenu((int)clothingType);
    }

    private void UpdateXPos(float value)
    {
        PlayerClothesInfo playerClothesInfo = GetPlayerClothesInfo();

        playerClothesInfo.TrainerCardInfo.TrainerOffestX = (short)(value * short.MaxValue);

        LobbyController.Instance.UpdatePlayerClothes(playerClothesInfo);
        trainerCardUI.UpdateCardPlayer(playerClothesInfo.TrainerCardInfo);
    }

    private void UpdateYPos(float value)
    {
        PlayerClothesInfo playerClothesInfo = GetPlayerClothesInfo();

        playerClothesInfo.TrainerCardInfo.TrainerOffestY = (short)(value * short.MaxValue);

        LobbyController.Instance.UpdatePlayerClothes(playerClothesInfo);
        trainerCardUI.UpdateCardPlayer(playerClothesInfo.TrainerCardInfo);
    }

    private void UpdateRotation(float value)
    {
        PlayerClothesInfo playerClothesInfo = GetPlayerClothesInfo();

        playerClothesInfo.TrainerCardInfo.RotationOffset = (sbyte)value;

        LobbyController.Instance.UpdatePlayerClothes(playerClothesInfo);
        trainerCardUI.UpdateCardPlayer(playerClothesInfo.TrainerCardInfo);
    }

    private void UpdateScale(float value)
    {
        PlayerClothesInfo playerClothesInfo = GetPlayerClothesInfo();

        playerClothesInfo.TrainerCardInfo.TrainerScale = (byte)value;

        LobbyController.Instance.UpdatePlayerClothes(playerClothesInfo);
        trainerCardUI.UpdateCardPlayer(playerClothesInfo.TrainerCardInfo);
    }

    private void UpdateAnimation(int value)
    {
        PlayerClothesInfo playerClothesInfo = GetPlayerClothesInfo();

        playerClothesInfo.TrainerCardInfo.TrainerAnimation = (byte)value;

        LobbyController.Instance.UpdatePlayerClothes(playerClothesInfo);
        trainerCardUI.UpdateCardPlayer(playerClothesInfo.TrainerCardInfo);
    }

    private void UpdateBackground(int index)
    {
        PlayerClothesInfo playerClothesInfo = GetPlayerClothesInfo();
        playerClothesInfo.TrainerCardInfo.BackgroundIndex = (byte)index;
        LobbyController.Instance.UpdatePlayerClothes(playerClothesInfo);
        trainerCardUI.UpdateCardFrame(playerClothesInfo.TrainerCardInfo);
    }

    private void UpdateFrame(int index)
    {
        PlayerClothesInfo playerClothesInfo = GetPlayerClothesInfo();
        playerClothesInfo.TrainerCardInfo.FrameIndex = (byte)index;
        LobbyController.Instance.UpdatePlayerClothes(playerClothesInfo);
        trainerCardUI.UpdateCardFrame(playerClothesInfo.TrainerCardInfo);
    }

    public void SaveClothingChanges()
    {
        if (lastSavedFrame == Time.frameCount) return;
        lastSavedFrame = Time.frameCount;

        if (LobbyController.Instance?.Player == null) return;
        PlayerClothesInfo playerClothesInfo = GetPlayerClothesInfo();
        PlayerPrefs.SetString("ClothingInfo", playerClothesInfo.Serialize());
    }

    private PlayerClothesInfo GetPlayerClothesInfo()
    {
        return PlayerClothesInfo.Deserialize(LobbyController.Instance.Player.Data["ClothingInfo"].Value);
    }

    private void SetActiveMenu(int index)
    {
        normalMenu.SetActive(index == 0);
        backgroundMenu.gameObject.SetActive(index == 1);
        frameMenu.gameObject.SetActive(index == 2);
    }
}
