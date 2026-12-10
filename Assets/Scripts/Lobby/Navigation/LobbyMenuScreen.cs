using UnityEngine;
using UnityEngine.UI;

namespace Unite.UI.LobbyNavigation
{
    /// <summary>
    /// Optional metadata component for any Lobby menu root.
    /// Allows designers to configure presentation mode, default controller selection,
    /// and cancel behavior directly in the Inspector. Menus without this component
    /// still work automatically using sensible defaults in <see cref="LobbyMenuNavigator"/>.
    /// </summary>
    [DisallowMultipleComponent]
    public class LobbyMenuScreen : MonoBehaviour
    {
        [SerializeField] private LobbyMenuId menuId = LobbyMenuId.None;
        [SerializeField] private LobbyMenuPresentation presentation = LobbyMenuPresentation.FullScreen;
        [SerializeField] private Selectable defaultSelected;
        [SerializeField] private Button backButton;
        [SerializeField] private bool restoreLastSelectionOnReturn = true;
        [SerializeField] private bool allowCancelInput = true;
        [SerializeField] private Selectable[] excludedFromDefaultFocus;

        public LobbyMenuId MenuId => menuId;
        public LobbyMenuPresentation Presentation => presentation;
        public Selectable DefaultSelected => defaultSelected;
        public Button BackButton => backButton;
        public bool RestoreLastSelectionOnReturn => restoreLastSelectionOnReturn;
        public bool AllowCancelInput => allowCancelInput;

        public bool IsExcludedFromDefaultFocus(Selectable selectable)
        {
            if (selectable == null || excludedFromDefaultFocus == null) return false;
            for (int i = 0; i < excludedFromDefaultFocus.Length; i++)
            {
                if (excludedFromDefaultFocus[i] == selectable) return true;
            }
            return false;
        }

        public void Configure(
            LobbyMenuId id,
            LobbyMenuPresentation presentationMode,
            Selectable defaultFocus = null,
            Button back = null,
            bool restoreLastSelection = true,
            bool allowCancel = true)
        {
            menuId = id;
            presentation = presentationMode;
            defaultSelected = defaultFocus;
            backButton = back;
            restoreLastSelectionOnReturn = restoreLastSelection;
            allowCancelInput = allowCancel;
        }
    }
}
