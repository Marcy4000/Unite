using System.Collections.Generic;
using UnityEngine;

namespace Unite.UI.ControllerNavigation
{
    /// <summary>
    /// Optional interface for menu controllers that provide dynamic contextual controller prompts
    /// or handle controller button actions based on live runtime state.
    /// </summary>
    public interface IControllerActionProvider
    {
        void CollectControllerPrompts(List<ControllerPromptEntry> prompts, GameObject selectedObject);
        bool TryHandleControllerAction(ControllerPromptButton button, GameObject selectedObject);
    }

    /// <summary>
    /// Optional interface for menus/popups outside the LobbyScene that want to intercept Cancel (B)
    /// before the outer menu scope handles it.
    /// </summary>
    public interface IControllerBackHandler
    {
        bool TryHandleControllerBack();
    }
}
