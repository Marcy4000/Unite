using System.Collections;
using System.Collections.Generic;
using Unite.UI.ControllerNavigation;
using UnityEngine;

public class FindLobbyMenuUI : MonoBehaviour, IControllerActionProvider
{
    [SerializeField] private GameObject lobbyItemPrefab;
    [SerializeField] private Transform lobbyListContent;
    [SerializeField] private GameObject noLobbiesText;

    private Coroutine refreshCoroutine;
    private ControllerNavigationGroup listGroup;

    private void Awake()
    {
        if (lobbyListContent != null)
        {
            listGroup = lobbyListContent.GetComponent<ControllerNavigationGroup>();
            if (listGroup == null)
            {
                listGroup = lobbyListContent.gameObject.AddComponent<ControllerNavigationGroup>();
                listGroup.Configure(ControllerNavigationGroupLayout.VerticalList);
            }
        }
    }

    private void OnEnable()
    {
        foreach (Transform child in lobbyListContent)
        {
            Destroy(child.gameObject);
        }

        refreshCoroutine = StartCoroutine(RefreshLobbyList());
    }

    private void OnDisable()
    {
        if (refreshCoroutine != null)
        {
            StopCoroutine(refreshCoroutine);
            refreshCoroutine = null;
        }
    }

    public void TriggerManualRefresh()
    {
        if (refreshCoroutine != null)
        {
            StopCoroutine(refreshCoroutine);
        }
        refreshCoroutine = StartCoroutine(RefreshLobbyList());
    }

    public void CollectControllerPrompts(List<ControllerPromptEntry> prompts, GameObject selectedObject)
    {
        var scope = GetComponentInParent<ControllerMenuScope>();
        if (scope != null && !scope.ShouldUseCodeFallbackActions()) return;
        prompts.Add(new ControllerPromptEntry(ControllerPromptButton.ActionX, "Refresh", 30));
    }

    public bool TryHandleControllerAction(ControllerPromptButton button, GameObject selectedObject)
    {
        var scope = GetComponentInParent<ControllerMenuScope>();
        if (scope != null && !scope.ShouldUseCodeFallbackActions()) return false;
        if (button == ControllerPromptButton.ActionX)
        {
            TriggerManualRefresh();
            return true;
        }
        return false;
    }

    private IEnumerator RefreshLobbyList()
    {
        while (true)
        {
            var lobbies = LobbyController.Instance.GetOpenLobbies();

            yield return new WaitUntil(() => lobbies.IsCompleted);

            if (lobbies.IsFaulted || lobbies.IsCanceled)
            {
                if (lobbies.Exception != null) Debug.LogWarning(lobbies.Exception.GetBaseException().Message);
                yield return new WaitForSeconds(5f);
                continue;
            }

            foreach (Transform child in lobbyListContent)
            {
                Destroy(child.gameObject);
            }

            foreach (var lobby in lobbies.Result.Sessions)
            {
                var lobbyItem = Instantiate(lobbyItemPrefab, lobbyListContent).GetComponent<LobbyItemUI>();
                lobbyItem.Initialize(lobby);
            }

            noLobbiesText.SetActive(lobbies.Result.Sessions.Count == 0);
            listGroup?.MarkDirty();
            ControllerNavigationManager.Instance?.RequestFocusRefresh();

            yield return new WaitForSeconds(5f);
        }
    }
}
