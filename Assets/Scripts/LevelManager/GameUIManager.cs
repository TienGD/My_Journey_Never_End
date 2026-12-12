using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// Quản lý UI đơn giản bằng Unity UI Canvas sẵn có:
/// - Đầu game: hiện nút Play; bấm Play -> hiện bảng hướng dẫn phím bấm (GuidePanel).
/// - Bấm OK trên bảng hướng dẫn -> vào game, hiện nhắc nhấn Space để bắt đầu chạy (và hiện thanh máu khi bắt đầu chạy).
/// - Khi Player chết: hiện nút Replay; bấm Replay -> nạp lại màn chơi (Light mang Player quay lại) và chờ Space để chạy.
/// </summary>
public class GameUIManager : MonoBehaviour
{
    public static GameUIManager Instance { get; private set; }

    [Header("UI References")]
    [SerializeField] private GameObject playPanel;
    [SerializeField] private Button playButton;
    [SerializeField] private GameObject guidePanel;
    [SerializeField] private Button guideOkButton;
    [SerializeField] private GameObject replayPanel;
    [SerializeField] private Button replayButton;
    [SerializeField] private Text replayStatsText;
    [SerializeField] private GameObject pressSpaceHint;
    [SerializeField] private PlayerHealthBarUI healthBarUI;
    [SerializeField] private GameHudStatsUI hudStatsUI;

    private bool isStartMenuOpen;
    private bool isGuideOpen;
    private bool isGameOverOpen;

    public bool IsBlockingRunInput => isStartMenuOpen || isGuideOpen || isGameOverOpen;

    private void Awake()
    {
        Instance = this;

        if (playButton != null)
        {
            DisableButtonNavigation(playButton);
            playButton.onClick.AddListener(OnPlayClicked);
        }

        if (guideOkButton != null)
        {
            DisableButtonNavigation(guideOkButton);
            guideOkButton.onClick.AddListener(OnGuideOkClicked);
        }

        if (replayButton != null)
        {
            DisableButtonNavigation(replayButton);
            replayButton.onClick.AddListener(OnReplayClicked);
        }
    }

    private void Start()
    {
        bool skipStartMenu = GameManager.SkipStartMenuOnNextLoad;
        GameManager.SkipStartMenuOnNextLoad = false;

        if (skipStartMenu)
        {
            ShowReadyToRunState();
        }
        else
        {
            ShowStartMenu();
        }
    }

    private void OnDestroy()
    {
        if (playButton != null)
        {
            playButton.onClick.RemoveListener(OnPlayClicked);
        }

        if (guideOkButton != null)
        {
            guideOkButton.onClick.RemoveListener(OnGuideOkClicked);
        }

        if (replayButton != null)
        {
            replayButton.onClick.RemoveListener(OnReplayClicked);
        }

        if (Instance == this)
        {
            Instance = null;
        }
    }

    private void Update()
    {
        if (pressSpaceHint != null && pressSpaceHint.activeSelf && Player.Instance != null && Player.Instance.IsRunBegun)
        {
            pressSpaceHint.SetActive(false);
        }

        if (healthBarUI != null)
        {
            healthBarUI.RefreshVisibility();
        }

        if (hudStatsUI != null)
        {
            hudStatsUI.RefreshVisibility();
        }
    }

    public void ShowStartMenu()
    {
        isStartMenuOpen = true;
        isGuideOpen = false;
        isGameOverOpen = false;

        if (playPanel != null) playPanel.SetActive(true);
        if (guidePanel != null) guidePanel.SetActive(false);
        if (replayPanel != null) replayPanel.SetActive(false);
        if (pressSpaceHint != null) pressSpaceHint.SetActive(false);
        if (healthBarUI != null) healthBarUI.RefreshVisibility();
        if (hudStatsUI != null) hudStatsUI.RefreshVisibility();

        ClearEventSystemSelection();
    }

    public void ShowGuideMenu()
    {
        isStartMenuOpen = false;
        isGuideOpen = true;
        isGameOverOpen = false;

        if (playPanel != null) playPanel.SetActive(false);
        if (guidePanel != null) guidePanel.SetActive(true);
        if (replayPanel != null) replayPanel.SetActive(false);
        if (pressSpaceHint != null) pressSpaceHint.SetActive(false);
        if (healthBarUI != null) healthBarUI.RefreshVisibility();
        if (hudStatsUI != null) hudStatsUI.RefreshVisibility();

        Player.Instance?.Input?.ClearAllBuffers();
        ClearEventSystemSelection();
    }

    public void ShowReadyToRunState()
    {
        isStartMenuOpen = false;
        isGuideOpen = false;
        isGameOverOpen = false;

        if (playPanel != null) playPanel.SetActive(false);
        if (guidePanel != null) guidePanel.SetActive(false);
        if (replayPanel != null) replayPanel.SetActive(false);
        if (pressSpaceHint != null) pressSpaceHint.SetActive(true);
        if (healthBarUI != null) healthBarUI.RefreshVisibility();
        if (hudStatsUI != null) hudStatsUI.RefreshVisibility();

        Player.Instance?.Input?.ClearAllBuffers();
        ClearEventSystemSelection();
    }

    public void ShowReplayMenu()
    {
        isStartMenuOpen = false;
        isGuideOpen = false;
        isGameOverOpen = true;

        if (playPanel != null) playPanel.SetActive(false);
        if (guidePanel != null) guidePanel.SetActive(false);
        if (replayPanel != null) replayPanel.SetActive(true);
        if (pressSpaceHint != null) pressSpaceHint.SetActive(false);
        if (healthBarUI != null) healthBarUI.RefreshVisibility();
        if (hudStatsUI != null) hudStatsUI.RefreshVisibility();

        if (replayStatsText != null && GameManager.instance != null)
        {
            replayStatsText.text = $"SCORE: {GameManager.instance.Score:N0}    |    COINS: {GameManager.instance.Coins:N0}";
        }

        ClearEventSystemSelection();
    }

    private void OnPlayClicked()
    {
        if (guidePanel != null)
        {
            ShowGuideMenu();
        }
        else
        {
            ShowReadyToRunState();
        }
    }

    private void OnGuideOkClicked()
    {
        ShowReadyToRunState();
    }

    private void OnReplayClicked()
    {
        isGameOverOpen = false;
        ClearEventSystemSelection();

        if (GameManager.instance != null)
        {
            GameManager.instance.RestartLevel();
        }
    }

    private static void DisableButtonNavigation(Button btn)
    {
        Navigation nav = btn.navigation;
        nav.mode = Navigation.Mode.None;
        btn.navigation = nav;
    }

    private static void ClearEventSystemSelection()
    {
        if (EventSystem.current != null)
        {
            EventSystem.current.SetSelectedGameObject(null);
        }
    }
}
