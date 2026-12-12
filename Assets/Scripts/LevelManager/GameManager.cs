using System;
using UnityEngine;
using UnityEngine.SceneManagement;

public class GameManager : MonoBehaviour
{
    public static GameManager instance;
    public static bool PendingLightAppear;
    public static bool SkipStartMenuOnNextLoad;

    [Header("Score & Coin Settings")]
    [Tooltip("Điểm cộng dồn mỗi giây ở tốc độ chạy mặc định (tự tăng tỷ lệ thuận khi Player chạy nhanh hơn).")]
    [SerializeField, Min(0f)] private float scorePerSecond = 10f;
    [Tooltip("Điểm thưởng cộng thêm mỗi khi nhặt 1 đồng xu.")]
    [SerializeField, Min(0)] private int bonusScorePerCoin = 10;
    [Tooltip("Điểm thưởng cộng thêm mỗi khi hạ gục 1 Enemy.")]
    [SerializeField, Min(0)] private int bonusScorePerEnemyKill = 50;

    [Header("Runtime Stats")]
    public int coins;
    [SerializeField] private int score;

    private float scoreAccumulator;

    public int Coins => coins;
    public int Score => score;

    public event Action<int> CoinsChanged;
    public event Action<int> ScoreChanged;

    private void Awake()
    {
        instance = this;
        scoreAccumulator = score;
    }

    private void Update()
    {
        Player player = Player.Instance;
        if (player == null || !player.IsRunBegun || player.IsDead || player.IsKnocked || player.WallDetected)
        {
            return;
        }

        if (GameUIManager.Instance != null && GameUIManager.Instance.IsBlockingRunInput)
        {
            return;
        }

        if (scorePerSecond <= 0f)
        {
            return;
        }

        float deltaScore = scorePerSecond * player.SpeedScaleRatio * Time.deltaTime;
        if (deltaScore > 0f)
        {
            scoreAccumulator += deltaScore;
            SyncDisplayedScore();
        }
    }

    public void AddCoin(int amount = 1)
    {
        if (amount <= 0) return;

        coins += amount;
        CoinsChanged?.Invoke(coins);

        if (bonusScorePerCoin > 0)
        {
            AddScore(amount * bonusScorePerCoin);
        }
    }

    public void AddEnemyKillScore()
    {
        if (bonusScorePerEnemyKill > 0)
        {
            AddScore(bonusScorePerEnemyKill);
        }
    }

    public void AddScore(int amount)
    {
        if (amount <= 0) return;

        scoreAccumulator += amount;
        SyncDisplayedScore();
    }

    private void SyncDisplayedScore()
    {
        int newScore = Mathf.FloorToInt(scoreAccumulator);
        if (newScore != score)
        {
            score = newScore;
            ScoreChanged?.Invoke(score);
        }
    }

    public void HandlePlayerDeath()
    {
        if (GameUIManager.Instance != null)
        {
            GameUIManager.Instance.ShowReplayMenu();
        }
        else
        {
            RestartLevel();
        }
    }

    public void RestartLevel()
    {
        PendingLightAppear = true;
        SkipStartMenuOnNextLoad = true;
        SceneManager.LoadScene(0);
    }
}
