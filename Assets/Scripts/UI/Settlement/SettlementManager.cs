using JSAM;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.ResourceManagement.AsyncOperations;
using UnityEngine.UI;
using DG.Tweening;
using System.Linq;
using Unite.UI.ControllerNavigation;

public class SettlementManager : MonoBehaviour
{
    [SerializeField] private ResultBarsUI resultBarsUI;
    [SerializeField] private GameInfoUI gameInfoUI;
    [SerializeField] private BattleInfoUI battleInfoUI;

    [SerializeField] private TMP_Text blueScoreText;
    [SerializeField] private TMP_Text orangeScoreText;

    [SerializeField] private GameObject timerObject;
    [SerializeField] private TMP_Text timerText;

    [SerializeField] private Image blueScoreboard, orangeScoreboard;
    [SerializeField] private Image blueResultText, orangeResultText;

    [SerializeField] private Sprite[] blueTeamResults;
    [SerializeField] private Sprite[] orangeTeamResults;

    [SerializeField] private Button returnLobbyButton;
    [SerializeField] private Button returnMainMenu;
    [SerializeField] private GameObject continueButton;
    [SerializeField] private GameObject mainUI;

    [SerializeField] private SettlementTeamModels settlementTeamModels;
    [SerializeField] private TeamPlayersMenu teamPlayersMenu;
    [SerializeField] private RankedResultsMenu rankedResultsMenu;

    private AsyncOperationHandle<Sprite> blueScoreboardHandle;
    private AsyncOperationHandle<Sprite> orangeScoreboardHandle;

    private int blueScoreValue;
    private int orangeScoreValue;

    private bool gameWon;
    private bool isRankedGame;
    private PlayerRankData previousRankData;

    private bool skipPointsAnimation = false;

    private IEnumerator Start()
    {
        gameInfoUI.Initialize();
        battleInfoUI.Initialize(LobbyController.Instance.GameResults);
        blueScoreText.gameObject.SetActive(false);
        orangeScoreText.gameObject.SetActive(false);

        blueResultText.gameObject.SetActive(false);
        orangeResultText.gameObject.SetActive(false);

        returnMainMenu.onClick.AddListener(() =>
        {
            AudioManager.StopMusic(DefaultAudioMusic.GameEnd);
            LobbyController.Instance.ReturnToLobby(true);
        });

        returnLobbyButton.onClick.AddListener(() =>
        {
            AudioManager.StopMusic(DefaultAudioMusic.GameEnd);
            LobbyController.Instance.ReturnToHomeWithoutLeavingLobby();
        });

        settlementTeamModels.Initialize(LobbyController.Instance.GetTeamPlayers(LobbyController.Instance.ResultsPerspectiveTeam));
        teamPlayersMenu.Initialize(LobbyController.Instance.GetTeamPlayers(LobbyController.Instance.ResultsPerspectiveTeam));

        yield return InitializeScoreboards();

        LoadingScreen.Instance.HideGenericLoadingScreen();

        ConfigureControllerScope();
        ShowScore();
    }

    private void ConfigureControllerScope()
    {
        if (mainUI != null)
        {
            var mainScope = mainUI.GetComponent<ControllerMenuScope>();
            if (mainScope == null)
            {
                mainScope = mainUI.AddComponent<ControllerMenuScope>();
                var continueBtn = continueButton != null ? continueButton.GetComponent<Selectable>() : null;
                mainScope.Configure(name: "GameResultsMain", scopePriority: 0, defaultFocus: continueBtn, showCancel: false, handleCancel: false);
            }

            var mainBattleDataBtn = mainUI.transform.Find("BattleData")?.GetComponent<Button>();
            var mainContinueBtn = continueButton != null ? continueButton.GetComponent<Button>() : null;
            if (mainBattleDataBtn != null && mainContinueBtn != null)
            {
                var cNav = new Navigation
                {
                    mode = Navigation.Mode.Explicit,
                    selectOnUp = mainBattleDataBtn,
                    selectOnLeft = mainBattleDataBtn,
                    selectOnRight = mainBattleDataBtn
                };
                mainContinueBtn.navigation = cNav;

                var bNav = new Navigation
                {
                    mode = Navigation.Mode.Explicit,
                    selectOnDown = mainContinueBtn,
                    selectOnLeft = mainContinueBtn,
                    selectOnRight = mainContinueBtn
                };
                mainBattleDataBtn.navigation = bNav;
            }
        }

        if (teamPlayersMenu != null)
        {
            var teamScope = teamPlayersMenu.GetComponent<ControllerMenuScope>();
            if (teamScope == null)
            {
                teamScope = teamPlayersMenu.gameObject.AddComponent<ControllerMenuScope>();
                teamScope.Configure(name: "GameResultsTeam", scopePriority: 0, defaultFocus: returnLobbyButton, showCancel: false, handleCancel: false);
            }

            var teamBattleDataBtn = teamPlayersMenu.transform.Find("BattleData")?.GetComponent<Button>();
            WireResultsActionButtons(returnLobbyButton, returnMainMenu, teamBattleDataBtn);
        }
    }

    private static void WireResultsActionButtons(Button returnLobby, Button mainMenu, Button battleData)
    {
        if (returnLobby != null)
        {
            var nav = new Navigation
            {
                mode = Navigation.Mode.Explicit,
                selectOnLeft = mainMenu,
                selectOnRight = mainMenu,
                selectOnUp = battleData,
                selectOnDown = mainMenu
            };
            returnLobby.navigation = nav;
        }

        if (mainMenu != null)
        {
            var nav = new Navigation
            {
                mode = Navigation.Mode.Explicit,
                selectOnLeft = returnLobby,
                selectOnRight = returnLobby,
                selectOnUp = battleData,
                selectOnDown = returnLobby
            };
            mainMenu.navigation = nav;
        }

        if (battleData != null)
        {
            var fallback = returnLobby != null ? returnLobby : mainMenu;
            var nav = new Navigation
            {
                mode = Navigation.Mode.Explicit,
                selectOnDown = fallback,
                selectOnLeft = fallback,
                selectOnRight = mainMenu != null ? mainMenu : fallback
            };
            battleData.navigation = nav;
        }
    }

    private IEnumerator InitializeScoreboards()
    {
        MapInfo currentMap = CharactersList.Instance.GetCurrentLobbyMap();

        blueScoreboardHandle = Addressables.LoadAssetAsync<Sprite>(currentMap.mapResultsBlue);

        if (currentMap.customProperties.Any(prop => prop.key == "skipPointsAnimation"))
        {
            skipPointsAnimation = true;
        }

        yield return blueScoreboardHandle;

        if (this == null || !blueScoreboardHandle.IsValid()) yield break;
        if (blueScoreboardHandle.Status == AsyncOperationStatus.Succeeded)
        {
            blueScoreboard.gameObject.SetActive(true);
            blueScoreboard.sprite = blueScoreboardHandle.Result;
        }

        orangeScoreboardHandle = Addressables.LoadAssetAsync<Sprite>(currentMap.mapResultsOrange);

        yield return orangeScoreboardHandle;

        if (this == null || !orangeScoreboardHandle.IsValid()) yield break;
        if (orangeScoreboardHandle.Status == AsyncOperationStatus.Succeeded)
        {
            orangeScoreboard.gameObject.SetActive(true);
            orangeScoreboard.sprite = orangeScoreboardHandle.Result;
        }
    }

    private void OnDestroy()
    {
        StopAllCoroutines();
        if (blueScoreboardHandle.IsValid()) Addressables.Release(blueScoreboardHandle);
        if (orangeScoreboardHandle.IsValid()) Addressables.Release(orangeScoreboardHandle);
        blueScoreboardHandle = default;
        orangeScoreboardHandle = default;
    }

    public void ShowScore()
    {
        resultBarsUI.gameObject.SetActive(true);
        gameInfoUI.gameObject.SetActive(false);
        continueButton.SetActive(false);

        blueScoreValue = LobbyController.Instance.GameResults.BlueTeamScore;
        orangeScoreValue = LobbyController.Instance.GameResults.OrangeTeamScore;

        UpdateTimerText(LobbyController.Instance.GameResults.TotalGameTime);

        int maxScore = blueScoreValue;
        if (orangeScoreValue > maxScore)
        {
            maxScore = orangeScoreValue;
        }

        resultBarsUI.InitializeUI(maxScore);

        if (skipPointsAnimation)
        {
            resultBarsUI.SetBars(blueScoreValue, orangeScoreValue);
            OnShowScoreEnded();
            return;
        }

        AnimateAppear(resultBarsUI.gameObject);

        StartCoroutine(ShowScoreRoutine());
    }

    private IEnumerator ShowScoreRoutine()
    {
        bool finished = false;
        GameResults gameResults = LobbyController.Instance.GameResults;

        yield return new WaitForSeconds(1.5f);

        float totalTime = gameResults.TotalGameTime;
        Debug.Log($"Total Game Time: {totalTime}");

        float animationDuration = 3.5f;
        AudioManager.PlaySound(DefaultAudioSounds.Play_JieSuan_FenShu);

        float timeElapsed = 0f;

        while (!finished)
        {
            timeElapsed += Time.deltaTime;

            float interpolatedTime = Mathf.Lerp(0f, totalTime, timeElapsed / animationDuration);

            finished = timeElapsed >= animationDuration;
            blueScoreValue = gameResults.GetAnimatedScore(Team.Blue, interpolatedTime, finished);
            orangeScoreValue = gameResults.GetAnimatedScore(Team.Orange, interpolatedTime, finished);

            UpdateTimerText(totalTime - interpolatedTime);

            resultBarsUI.SetBars(blueScoreValue, orangeScoreValue);

            if (finished)
            {
                UpdateTimerText(0f);
                yield return new WaitForSeconds(1f);
                OnShowScoreEnded();
            }

            yield return null;
        }
    }

    void UpdateTimerText(float timer)
    {
        int minutes = Mathf.FloorToInt(timer / 60f);
        int seconds = Mathf.FloorToInt(timer % 60f);
        timerText.text = string.Format("{0:00}m {1:00}s", minutes, seconds);
    }

    private void OnShowScoreEnded()
    {
        AudioManager.StopSound(DefaultAudioSounds.Play_JieSuan_FenShu);

        resultBarsUI.gameObject.SetActive(false);
        gameInfoUI.gameObject.SetActive(true);

        UpdateVictoryText();
        StartCoroutine(ShowScoreAndVictoryTextsWithDelay());

        timerObject.SetActive(false);

        blueScoreText.text = blueScoreValue.ToString();
        orangeScoreText.text = orangeScoreValue.ToString();

        Team localPlayerTeam = LobbyController.Instance.ResultsPerspectiveTeam;
        gameWon = LobbyController.Instance.GameResults.WinningTeam == localPlayerTeam;
        
        ProcessRankedResults(gameWon);
        
        StartCoroutine(PlayResultSound(gameWon));
    }
    
    private void ProcessRankedResults(bool won)
    {
        if (LobbyController.Instance.IsLocalSpectator) { isRankedGame = false; return; }
        if (RankedManager.Instance == null)
        {
            Debug.LogWarning("RankedManager not found, skipping rank processing");
            isRankedGame = false;
            return;
        }
        
        bool wasMatchmakingGame = false;
        if (LobbyController.Instance.Lobby != null && 
            LobbyController.Instance.Lobby.Data != null && 
            LobbyController.Instance.Lobby.Data.ContainsKey("IsMatchmakingLobby"))
        {
            wasMatchmakingGame = LobbyController.Instance.Lobby.Data["IsMatchmakingLobby"].Value == "true";
        }
        
        if (!wasMatchmakingGame && LobbyController.Instance.CurrentLobbyType == LobbyController.LobbyType.Standards)
        {
            wasMatchmakingGame = true;
        }
        
        isRankedGame = wasMatchmakingGame;
        
        if (isRankedGame)
        {
            previousRankData = RankedManager.Instance.GetPlayerRankData();
            
            RankedManager.Instance.ProcessMatchResult(won, wasMatchmakingGame);
            
            if (rankedResultsMenu != null)
            {
                var currentRankData = RankedManager.Instance.GetPlayerRankData();
                rankedResultsMenu.Initialize(this, previousRankData, currentRankData);
            }
        }
        
        Debug.Log($"Processing game result: Won={won}, WasMatchmaking={wasMatchmakingGame}");
    }

    private IEnumerator ShowScoreAndVictoryTextsWithDelay()
    {
        AnimateAppearInward(blueScoreText.gameObject);
        AnimateAppearInward(orangeScoreText.gameObject);

        yield return new WaitForSeconds(0.35f);

        AnimateAppearInward(blueResultText.gameObject);
        AnimateAppearInward(orangeResultText.gameObject);

        yield return new WaitForSeconds(0.15f);

        AnimateAppear(continueButton);
    }

    private void AnimateAppearInward(GameObject go)
    {
        go.SetActive(true);
        var cg = go.GetComponent<CanvasGroup>();
        if (cg == null)
        {
            cg = go.AddComponent<CanvasGroup>();
        }
        cg.alpha = 0f;
        cg.transform.localScale = Vector3.one * 1.4f;
        cg.DOFade(1f, 0.45f).SetEase(Ease.OutQuad);
        cg.transform.DOScale(1f, 0.45f).SetEase(Ease.InBack);
    }

    private void AnimateAppear(GameObject go)
    {
        go.SetActive(true);
        var cg = go.GetComponent<CanvasGroup>();
        if (cg == null)
        {
            cg = go.AddComponent<CanvasGroup>();
        }
        cg.alpha = 0f;
        cg.transform.localScale = Vector3.one * 0.7f;
        cg.DOFade(1f, 0.5f).SetEase(Ease.OutQuad);
        cg.transform.DOScale(1f, 0.5f).SetEase(Ease.OutBack);
    }

    private void UpdateVictoryText()
    {
        GameResults gameResults = LobbyController.Instance.GameResults;

        if (gameResults.WinningTeam == Team.Blue)
        {
            blueResultText.sprite = blueTeamResults[0];
            if (gameResults.Surrendered)
            {
                orangeResultText.sprite = orangeTeamResults[2];
            }
            else
            {
                orangeResultText.sprite = orangeTeamResults[1];
            }
        }
        else
        {
            orangeResultText.sprite = orangeTeamResults[0];
            if (gameResults.Surrendered)
            {
                blueResultText.sprite = blueTeamResults[2];
            }
            else
            {
                blueResultText.sprite = blueTeamResults[1];
            }
        }

        if (LobbyController.Instance.ResultsPerspectiveTeam == Team.Blue)
        {
            teamPlayersMenu.SetGameResultImage(blueResultText.sprite);
        }
        else
        {
            teamPlayersMenu.SetGameResultImage(orangeResultText.sprite);
        }
    }

    private IEnumerator PlayResultSound(bool gameWon)
    {
        if (gameWon)
        {
            AudioManager.PlaySound(DefaultAudioSounds.JingleVictory);
            AudioManager.PlaySound(DefaultAudioSounds.AnnouncerYouWin);
            AudioManager.PlaySound(DefaultAudioSounds.Play_JieSuan_ShengLi);
        }
        else
        {
            AudioManager.PlaySound(DefaultAudioSounds.JingleLose);
            AudioManager.PlaySound(DefaultAudioSounds.AnnouncerYouLose);
            AudioManager.PlaySound(DefaultAudioSounds.Play_JieSuan_ShiBai);
        }

        DefaultAudioSounds jingle = gameWon ? DefaultAudioSounds.JingleVictory : DefaultAudioSounds.JingleLose;

        AudioManager.TryGetPlayingSound(jingle, out SoundChannelHelper helper);
        while (helper.AudioSource.isPlaying)
        {
            yield return null;
        }

        AudioManager.PlayMusic(DefaultAudioMusic.GameEnd, true);
    }

    public void GoToNextMenu()
    {
        if (isRankedGame && rankedResultsMenu != null)
        {
            mainUI.SetActive(false);
            rankedResultsMenu.ShowMenu();
        }
        else
        {
            GoToTeamMenu();
        }
    }

    public void GoToTeamMenu()
    {
        mainUI.SetActive(false);
        teamPlayersMenu.ShowMenu();

        if (gameWon)
            settlementTeamModels.PlayVictoryAnimations();
    }
}
