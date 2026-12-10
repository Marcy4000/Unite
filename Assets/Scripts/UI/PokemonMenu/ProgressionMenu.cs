using System.Collections.Generic;
using JSAM;
using Unite.UI.ControllerNavigation;
using Unite.UI.LobbyNavigation;
using UnityEngine;
using UnityEngine.UI;

public class ProgressionMenu : MonoBehaviour, ILobbyBackHandler, ILobbyFocusProvider, IControllerActionProvider
{
    [SerializeField] private EvolutionMenu evolutionMenu;
    [SerializeField] private MovesMenu movesMenu;

    [SerializeField] private Toggle[] menuToggles;

    public Transform ActiveFocusRoot =>
        movesMenu != null && movesMenu.gameObject.activeInHierarchy && movesMenu.IsMoveInfoOpen
            ? movesMenu.MoveInfoRoot
            : transform;

    private void Awake()
    {
        var scope = GetComponent<ControllerMenuScope>();
        if (scope == null)
        {
            scope = gameObject.AddComponent<ControllerMenuScope>();
            scope.Configure(name: "PokemonProgression", scopePriority: 20, cancelLabel: "Back");
        }
        scope.SetRuntimeCancelHandler(TryHandleBack, () => gameObject.activeInHierarchy, "Back");
        scope.RegisterControllerOnlySelectables(menuToggles);
        scope.RegisterControllerOnlySelectable(transform.Find("BackButton")?.GetComponent<Selectable>());
    }

    private void OnEnable()
    {
        menuToggles[0].onValueChanged.AddListener(OnEvolutionMenuToggle);
        menuToggles[1].onValueChanged.AddListener(OnMovesMenuToggle);
    }

    private void OnDisable()
    {
        menuToggles[0].onValueChanged.RemoveListener(OnEvolutionMenuToggle);
        menuToggles[1].onValueChanged.RemoveListener(OnMovesMenuToggle);
    }

    private void OnEvolutionMenuToggle(bool value)
    {
        if (value)
        {
            evolutionMenu.gameObject.SetActive(true);
            movesMenu.gameObject.SetActive(false);
        }
    }

    private void OnMovesMenuToggle(bool value)
    {
        if (value)
        {
            evolutionMenu.gameObject.SetActive(false);
            movesMenu.gameObject.SetActive(true);
        }
    }

    public void HideMenu()
    {
        gameObject.SetActive(false);
    }

    public bool TryHandleBack()
    {
        if (!gameObject.activeInHierarchy) return false;

        if (movesMenu != null && movesMenu.gameObject.activeInHierarchy && movesMenu.TryCloseMoveInfo())
        {
            PlayBackSoundSafe();
            return true;
        }

        PlayBackSoundSafe();
        HideMenu();
        return true;
    }

    public Selectable GetDefaultSelectable()
    {
        if (movesMenu != null && movesMenu.gameObject.activeInHierarchy && movesMenu.IsMoveInfoOpen)
        {
            return null;
        }

        if (movesMenu != null && movesMenu.gameObject.activeInHierarchy)
        {
            var candidates = movesMenu.GetComponentsInChildren<Selectable>(false);
            for (int i = 0; i < candidates.Length; i++)
            {
                if (candidates[i] != null && !(candidates[i] is Scrollbar) &&
                    candidates[i].IsInteractable() && candidates[i].navigation.mode != Navigation.Mode.None)
                {
                    return candidates[i];
                }
            }
        }

        return null;
    }

    public void InitializeMenus(PokemonBase pokemon, CharacterInfo characterInfo)
    {
        evolutionMenu.Initialize(pokemon, characterInfo);
        movesMenu.Initialize(pokemon);
    }

    public void SelectEvolutionTab()
    {
        if (movesMenu != null && movesMenu.gameObject.activeInHierarchy && movesMenu.IsMoveInfoOpen) return;
        if (menuToggles != null && menuToggles.Length > 0 && menuToggles[0] != null)
        {
            menuToggles[0].isOn = true;
        }
    }

    public void SelectMovesTab()
    {
        if (movesMenu != null && movesMenu.gameObject.activeInHierarchy && movesMenu.IsMoveInfoOpen) return;
        if (menuToggles != null && menuToggles.Length > 1 && menuToggles[1] != null)
        {
            menuToggles[1].isOn = true;
        }
    }

    public void CollectControllerPrompts(List<ControllerPromptEntry> prompts, GameObject selectedObject)
    {
        var scope = GetComponent<ControllerMenuScope>();
        if (scope != null && !scope.ShouldUseCodeFallbackActions()) return;
        if (movesMenu != null && movesMenu.gameObject.activeInHierarchy && movesMenu.IsMoveInfoOpen) return;
        if (menuToggles != null && menuToggles.Length > 1)
        {
            prompts.Add(new ControllerPromptEntry(ControllerPromptButton.LeftBumper, "Evolution", 60));
            prompts.Add(new ControllerPromptEntry(ControllerPromptButton.RightBumper, "Moves", 61));
        }
    }

    public bool TryHandleControllerAction(ControllerPromptButton button, GameObject selectedObject)
    {
        var scope = GetComponent<ControllerMenuScope>();
        if (scope != null && !scope.ShouldUseCodeFallbackActions()) return false;
        if (movesMenu != null && movesMenu.gameObject.activeInHierarchy && movesMenu.IsMoveInfoOpen) return false;
        if (menuToggles != null && menuToggles.Length >= 2)
        {
            if (button == ControllerPromptButton.LeftBumper && menuToggles[0] != null)
            {
                menuToggles[0].isOn = true;
                return true;
            }
            if (button == ControllerPromptButton.RightBumper && menuToggles[1] != null)
            {
                menuToggles[1].isOn = true;
                return true;
            }
        }
        return false;
    }

    private static void PlayBackSoundSafe()
    {
        if (AudioManager.Instance != null)
        {
            AudioManager.PlaySound(DefaultAudioSounds.Home_ui_back_01);
        }
    }
}
