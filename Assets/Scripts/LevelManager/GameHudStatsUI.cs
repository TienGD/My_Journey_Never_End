using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Hiển thị HUD điểm số (chính giữa trên cùng) và số xu tích lũy kèm biểu tượng đồng xu (góc trên bên phải):
/// - Tự đồng bộ theo sự kiện ScoreChanged / CoinsChanged của GameManager.
/// - Chỉ hiển thị khi nhân vật bắt đầu chạy (giống HealthBarHUD).
/// </summary>
public class GameHudStatsUI : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private GameObject rootContainer;
    [SerializeField] private Text scoreValueText;
    [SerializeField] private Text coinValueText;

    private GameManager boundManager;
    private bool isVisible;
    private int lastDisplayedScore = -1;
    private int lastDisplayedCoins = -1;

    private void Awake()
    {
        if (rootContainer == null)
        {
            rootContainer = gameObject;
        }
    }

    private void OnEnable()
    {
        TryBindGameManager();
        RefreshVisibility();
    }

    private void OnDisable()
    {
        UnbindGameManager();
    }

    private void Update()
    {
        if (boundManager == null)
        {
            TryBindGameManager();
        }
        else if (boundManager.Coins != lastDisplayedCoins)
        {
            HandleCoinsChanged(boundManager.Coins);
        }

        RefreshVisibility();
    }

    public void SetVisible(bool visible)
    {
        isVisible = visible;
        if (rootContainer != null && rootContainer.activeSelf != visible)
        {
            rootContainer.SetActive(visible);
        }
    }

    public void RefreshVisibility()
    {
        Player player = Player.Instance;
        bool shouldShow = player != null
            && player.IsRunBegun
            && !player.IsDead
            && (GameUIManager.Instance == null || !GameUIManager.Instance.IsBlockingRunInput);

        if (isVisible != shouldShow || (rootContainer != null && rootContainer.activeSelf != shouldShow))
        {
            SetVisible(shouldShow);
        }
    }

    private void TryBindGameManager()
    {
        GameManager gm = GameManager.instance != null ? GameManager.instance : FindAnyObjectByType<GameManager>();
        if (gm == null || boundManager == gm) return;

        UnbindGameManager();
        boundManager = gm;
        boundManager.ScoreChanged += HandleScoreChanged;
        boundManager.CoinsChanged += HandleCoinsChanged;

        HandleScoreChanged(boundManager.Score);
        HandleCoinsChanged(boundManager.Coins);
    }

    private void UnbindGameManager()
    {
        if (boundManager != null)
        {
            boundManager.ScoreChanged -= HandleScoreChanged;
            boundManager.CoinsChanged -= HandleCoinsChanged;
            boundManager = null;
        }
    }

    private void HandleScoreChanged(int newScore)
    {
        if (newScore == lastDisplayedScore) return;
        lastDisplayedScore = newScore;

        if (scoreValueText != null)
        {
            scoreValueText.text = newScore.ToString("N0");
        }
    }

    private void HandleCoinsChanged(int newCoins)
    {
        if (newCoins == lastDisplayedCoins) return;
        lastDisplayedCoins = newCoins;

        if (coinValueText != null)
        {
            coinValueText.text = newCoins.ToString("N0");
        }
    }
}
