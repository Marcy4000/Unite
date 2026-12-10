using System.Collections;
using Unite.UI.ControllerNavigation;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.UI;

public class AnnouncementManager : MonoBehaviour
{
    [SerializeField] private MessageBox messageBox;
    [SerializeField] private MessageBox wrongVersionPopup;

    private string jsonFileUrl = "https://drive.google.com/uc?export=download&id=1lzgromQKs8eySkDQdo3f1vCs4PKENZ1D"; // This doesn't work on WebGL

    private Announcement loadingAnnouncement = new Announcement
    {
        title = "Loading...",
        message = "Downloading latest announcement, please wait...",
        date = "",
    };

    private Announcement webGlAnnouncement = new Announcement
    {
        title = "WebGL Notice",
        message = "WebGL build currently does not support downloading announcements.",
        date = "",
    };

    private void Awake()
    {
        loadingAnnouncement.appVersion = Application.version;
        webGlAnnouncement.appVersion = Application.version;
        ConfigureControllerScopes();
    }

    private void ConfigureControllerScopes()
    {
        var closeBtn = transform.Find("CloseButton")?.GetComponent<Button>();
        var backdropBtn = transform.Find("Background")?.GetComponent<Button>();
        var announcementScroll = messageBox != null
            ? messageBox.GetComponentInChildren<ScrollRect>(true)
            : GetComponentInChildren<ScrollRect>(true);

        var scope = GetComponent<ControllerMenuScope>();
        if (scope == null)
        {
            scope = gameObject.AddComponent<ControllerMenuScope>();
            scope.Configure(
                name: "BootAnnouncement",
                scopePriority: 30,
                cancelButton: closeBtn,
                cancelLabel: "Close",
                showCancel: true,
                handleCancel: true,
                rememberSelection: false,
                confine: true,
                leftStickScroll: true,
                scrollRect: announcementScroll);
        }
        else
        {
            scope.SetLeftStickScroll(true, announcementScroll);
        }

        scope.SetRuntimeCancelHandler(() =>
        {
            if (!gameObject.activeInHierarchy) return false;
            if (closeBtn != null && closeBtn.gameObject.activeInHierarchy && closeBtn.IsInteractable())
            {
                closeBtn.onClick.Invoke();
            }
            else
            {
                HideAnnouncement();
            }
            return true;
        }, () => gameObject.activeInHierarchy, "Close");

        scope.RegisterControllerOnlySelectable(closeBtn);
        scope.RegisterControllerOnlySelectable(backdropBtn);

        if (wrongVersionPopup != null)
        {
            var wrongCloseBtn = wrongVersionPopup.transform.Find("Background/TopBarHolder/Close")?.GetComponent<Button>();
            var wrongScroll = wrongVersionPopup.GetComponentInChildren<ScrollRect>(true);
            var wrongScope = wrongVersionPopup.GetComponent<ControllerMenuScope>();
            if (wrongScope == null)
            {
                wrongScope = wrongVersionPopup.gameObject.AddComponent<ControllerMenuScope>();
                wrongScope.Configure(
                    name: "WrongVersionPopup",
                    scopePriority: 40,
                    cancelButton: wrongCloseBtn,
                    cancelLabel: "Close",
                    showCancel: true,
                    handleCancel: true,
                    rememberSelection: false,
                    confine: true,
                    leftStickScroll: true,
                    scrollRect: wrongScroll);
            }
            else
            {
                wrongScope.SetLeftStickScroll(true, wrongScroll);
            }

            wrongScope.SetRuntimeCancelHandler(() =>
            {
                if (!wrongVersionPopup.gameObject.activeInHierarchy) return false;
                wrongVersionPopup.Hide();
                return true;
            }, () => wrongVersionPopup.gameObject.activeInHierarchy, "Close");
            wrongScope.RegisterControllerOnlySelectable(wrongCloseBtn);
        }
    }

    public void ShowAnnouncement()
    {
        gameObject.SetActive(true);
        ControllerNavigationManager.Instance?.RequestFocusRefresh();
    }

    public void HideAnnouncement()
    {
        gameObject.SetActive(false);
        ControllerNavigationManager.Instance?.RequestFocusRefresh();
    }

    public void Start()
    {
        wrongVersionPopup.Hide();
        StartCoroutine(DownloadAndDisplayAnnouncement());
    }

    private IEnumerator DownloadAndDisplayAnnouncement()
    {
        messageBox.SetAnnouncement(loadingAnnouncement);

        if (Application.platform == RuntimePlatform.WebGLPlayer)
        {
            messageBox.SetAnnouncement(webGlAnnouncement);
            yield break;
        }

        using UnityWebRequest request = UnityWebRequest.Get(jsonFileUrl);
        request.timeout = 20;
        yield return request.SendWebRequest();

        if (request.result == UnityWebRequest.Result.ConnectionError || request.result == UnityWebRequest.Result.ProtocolError)
        {
            Debug.LogError("Error downloading JSON file: " + request.error);
            messageBox.SetAnnouncement(new Announcement
            {
                title = "Error",
                message = "Failed to download announcement. Please try again later.",
                date = "",
                appVersion = Application.version
            });
        }
        else
        {
            // Save the downloaded JSON content
            string jsonContent = request.downloadHandler.text;

            // Parse the JSON content
            try
            {
                Announcement notification = JsonUtility.FromJson<Announcement>(jsonContent);
                messageBox.SetAnnouncement(notification);


            }
            catch (System.Exception e) {
                Debug.LogError("Error parsing JSON content: " + e.Message);
                messageBox.SetAnnouncement(new Announcement
                {
                    title = "Error",
                    message = "Failed to parse announcement. If you see this error then i messed up\nPlease try again later.",
                    date = "",
                    appVersion = Application.version
                });
            }
        }
    }
}
