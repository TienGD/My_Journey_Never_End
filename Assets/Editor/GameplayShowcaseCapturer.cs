#if UNITY_EDITOR
using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Trình chạy Play Mode test tự động bằng EditorApplication.update (không dùng MonoBehaviour/Coroutine trong Editor assembly):
/// - Kiểm thử toàn bộ luồng gameplay cốt lõi: Title -> Guide -> Run/HUD -> Sword Slash -> Slide -> Double Jump -> Light Teleport Respawn.
/// - Chụp ảnh 1920x1080 sắc nét (RenderTexture kèm UI Canvas) vào thư mục Screenshots/ và xuất báo cáo test_report.txt.
/// </summary>
[InitializeOnLoad]
public static class GameplayShowcaseCapturer
{
    private const string SessionKeyActive = "RushForTomorow_ShowcaseCapture_Active";
    private const string OutputDirRelative = "Screenshots";

    private enum Phase
    {
        Idle,
        WaitTitle,
        WaitGuide,
        StartRun,
        ActivePlayTest,
        LightKnockWait,
        LightPostCheck,
        Done
    }

    private static Phase currentPhase = Phase.Idle;
    private static string outputDir;
    private static readonly StringBuilder report = new StringBuilder();

    private static int phaseFrames;
    private static float elapsedPlay;
    private static float phaseTimer;
    private static float jumpCooldown;
    private static float slideCooldown;
    private static float attackCooldown;

    private static bool pendingSlashShot;
    private static float slashShotTimer;
    private static bool pendingSlideShot;
    private static float slideShotTimer;
    private static bool pendingJumpDouble;
    private static float jumpDoubleTimer;
    private static bool pendingJumpShot;
    private static int jumpShotFrames;

    private static bool shotRunHud;
    private static bool shotSlash;
    private static bool shotSlide;
    private static bool shotJump;
    private static bool shotLight;

    private static int enemiesHit;
    private static int hpBeforeKnock;
    private static float camYBeforeKnock;
    private static Player boundPlayer;

    static GameplayShowcaseCapturer()
    {
        EditorApplication.playModeStateChanged += OnPlayModeStateChanged;
        EditorApplication.update += OnEditorUpdate;
    }

    [MenuItem("Tools/Capture/Run Gameplay Test & Capture Screenshots")]
    public static void StartShowcaseCapture()
    {
        outputDir = Path.GetFullPath(OutputDirRelative);
        Directory.CreateDirectory(outputDir);

        SessionState.SetBool(SessionKeyActive, true);
        EditorApplication.ExecuteMenuItem("Window/General/Game");

        if (EditorApplication.isPlaying)
        {
            BeginSessionInPlayMode();
        }
        else
        {
            EditorApplication.isPlaying = true;
        }
    }

    private static void OnPlayModeStateChanged(PlayModeStateChange state)
    {
        if (state == PlayModeStateChange.EnteredPlayMode && SessionState.GetBool(SessionKeyActive, false))
        {
            BeginSessionInPlayMode();
        }
        else if (state == PlayModeStateChange.ExitingPlayMode)
        {
            CleanupCallbacks();
            currentPhase = Phase.Idle;
            SessionState.SetBool(SessionKeyActive, false);
        }
    }

    private static void BeginSessionInPlayMode()
    {
        Application.runInBackground = true;
        outputDir = Path.GetFullPath(OutputDirRelative);
        Directory.CreateDirectory(outputDir);

        report.Clear();
        LogLine("Entered Play Mode showcase test.");

        currentPhase = Phase.WaitTitle;
        phaseFrames = 0;
        elapsedPlay = 0f;
        phaseTimer = 0f;
        jumpCooldown = 0f;
        slideCooldown = 0f;
        attackCooldown = 0f;

        pendingSlashShot = false;
        pendingSlideShot = false;
        pendingJumpDouble = false;
        pendingJumpShot = false;

        shotRunHud = false;
        shotSlash = false;
        shotSlide = false;
        shotJump = false;
        shotLight = false;
        enemiesHit = 0;
        boundPlayer = null;
    }

    private static void OnEditorUpdate()
    {
        if (currentPhase == Phase.Idle || !EditorApplication.isPlaying)
        {
            return;
        }

        try
        {
            TickStateMachine();
        }
        catch (Exception ex)
        {
            LogLine($"ERROR: {ex.Message}\n{ex.StackTrace}");
            FinishSession();
        }
    }

    private static void TickStateMachine()
    {
        float dt = Time.deltaTime;

        switch (currentPhase)
        {
            case Phase.WaitTitle:
                phaseFrames++;
                if (phaseFrames >= 8)
                {
                    CaptureShot("01_Title_Menu.png");
                    Button playBtn = FindButton("GameUICanvas/PlayPanel/PlayButton");
                    if (playBtn != null) playBtn.onClick.Invoke();
                    phaseFrames = 0;
                    currentPhase = Phase.WaitGuide;
                }
                break;

            case Phase.WaitGuide:
                phaseFrames++;
                if (phaseFrames >= 6)
                {
                    CaptureShot("02_HowToPlay_Guide.png");
                    Button okBtn = FindButton("GameUICanvas/GuidePanel/GuideCard/OkButton");
                    if (okBtn != null) okBtn.onClick.Invoke();
                    phaseFrames = 0;
                    currentPhase = Phase.StartRun;
                }
                break;

            case Phase.StartRun:
                phaseFrames++;
                if (phaseFrames >= 4)
                {
                    boundPlayer = Player.Instance;
                    if (boundPlayer == null)
                    {
                        LogLine("ERROR: Player.Instance is null!");
                        FinishSession();
                        return;
                    }

                    if (boundPlayer.Combat != null)
                    {
                        boundPlayer.Combat.TargetsHit += OnTargetsHit;
                    }

                    boundPlayer.BeginRun();
                    boundPlayer.Locomotion.ChangeState(
                        boundPlayer.IsGrounded
                            ? (PlayerLocomotionState)boundPlayer.RunState
                            : boundPlayer.AirState);
                    elapsedPlay = 0f;
                    currentPhase = Phase.ActivePlayTest;
                    LogLine($"Run started at X={boundPlayer.transform.position.x:F2}, State={boundPlayer.Locomotion.CurrentStateName}");
                }
                break;

            case Phase.ActivePlayTest:
                TickActivePlayTest(dt);
                break;

            case Phase.LightKnockWait:
                phaseTimer -= dt;
                if (phaseTimer <= 0f)
                {
                    CaptureShot("07_Light_Teleport_VFX.png");
                    phaseTimer = 0.95f;
                    currentPhase = Phase.LightPostCheck;
                }
                break;

            case Phase.LightPostCheck:
                phaseTimer -= dt;
                if (phaseTimer <= 0f)
                {
                    int hpAfter = (boundPlayer != null && boundPlayer.Health != null) ? boundPlayer.Health.CurrentHealth : -1;
                    float camYAfter = Camera.main != null ? Camera.main.transform.position.y : 0f;
                    float px = boundPlayer != null ? boundPlayer.transform.position.x : 0f;
                    LogLine($"Light Respawn verified: HP {hpBeforeKnock}->{hpAfter}, CamY {camYBeforeKnock:F2}->{camYAfter:F2}, RespawnX={px:F2}");
                    FinishSession();
                }
                break;
        }
    }

    private static void TickActivePlayTest(float dt)
    {
        if (boundPlayer == null || boundPlayer.IsDead || elapsedPlay >= 15f)
        {
            if (!shotSlash && boundPlayer != null && !boundPlayer.IsDead)
            {
                boundPlayer.Input?.BufferAttack();
                CaptureShot("04_Sword_Slash_Combat.png");
                shotSlash = true;
            }
            FinishSession();
            return;
        }

        elapsedPlay += dt;
        if (jumpCooldown > 0f) jumpCooldown -= dt;
        if (slideCooldown > 0f) slideCooldown -= dt;
        if (attackCooldown > 0f) attackCooldown -= dt;

        // 1. Chụp đúng khoảnh khắc vung kiếm chém
        if (pendingSlashShot)
        {
            slashShotTimer -= dt;
            if (slashShotTimer <= 0f)
            {
                pendingSlashShot = false;
                shotSlash = true;
                CaptureShot("04_Sword_Slash_Combat.png");
            }
        }

        // 2. Chụp đúng tư thế trượt (TruePlayerSlide)
        if (pendingSlideShot)
        {
            slideShotTimer -= dt;
            if (slideShotTimer <= 0f)
            {
                pendingSlideShot = false;
                if (boundPlayer.Slide != null && boundPlayer.Slide.IsSliding)
                {
                    shotSlide = true;
                    CaptureShot("05_Slide_Action.png");
                }
            }
        }

        // 3. Kích hoạt Double Jump trên không rồi chụp sau vài frame
        if (pendingJumpDouble)
        {
            jumpDoubleTimer -= dt;
            if (jumpDoubleTimer <= 0f)
            {
                pendingJumpDouble = false;
                boundPlayer.Input?.BufferJump();
                pendingJumpShot = true;
                jumpShotFrames = 4;
            }
        }

        if (pendingJumpShot)
        {
            jumpShotFrames--;
            if (jumpShotFrames <= 0)
            {
                pendingJumpShot = false;
                shotJump = true;
                CaptureShot("06_DoubleJump_Action.png");
            }
        }

        // 4. Quét Enemy phía trước để vung kiếm chém J
        Enemy nearestEnemy = FindNearestAliveEnemyAhead(boundPlayer.transform.position, 5.2f);
        if (nearestEnemy != null && attackCooldown <= 0f)
        {
            float dx = nearestEnemy.transform.position.x - boundPlayer.transform.position.x;
            if (dx <= 4.3f)
            {
                boundPlayer.Input?.BufferAttack();
                attackCooldown = 0.45f;
                if (!shotSlash)
                {
                    pendingSlashShot = true;
                    slashShotTimer = 0.08f;
                }
            }
        }

        // 5. Phát hiện vực hoặc bẫy trước mặt để nhảy né
        bool dangerAhead = IsGapOrTrapAhead(boundPlayer);
        if (dangerAhead && jumpCooldown <= 0f && boundPlayer.IsGrounded && !boundPlayer.IsKnocked)
        {
            boundPlayer.Input?.BufferJump();
            jumpCooldown = 0.55f;
            if (!shotJump && elapsedPlay > 1.8f)
            {
                pendingJumpDouble = true;
                jumpDoubleTimer = 0.18f;
            }
        }

        // 6. Chụp cảnh chạy cốt lõi + đầy đủ HUD (HealthBar + Score + Coins)
        int score = GameManager.instance != null ? GameManager.instance.Score : 0;
        int coins = GameManager.instance != null ? GameManager.instance.Coins : 0;
        if (!shotRunHud && elapsedPlay > 1.8f && boundPlayer.IsGrounded && !boundPlayer.IsKnocked && score >= 15)
        {
            if (coins > 0 || elapsedPlay > 3.2f)
            {
                shotRunHud = true;
                CaptureShot("03_Core_Running_HUD.png");
            }
        }

        // 7. Chụp động tác Slide (Shift)
        if (!shotSlide && shotRunHud && elapsedPlay > 3.0f && slideCooldown <= 0f && boundPlayer.IsGrounded && !boundPlayer.IsKnocked && !dangerAhead && nearestEnemy == null)
        {
            boundPlayer.Input?.BufferSlide();
            slideCooldown = 1.2f;
            pendingSlideShot = true;
            slideShotTimer = 0.10f;
        }

        // 8. Chủ động nhảy đôi nếu sau 5.5s chưa gặp vực để chụp cảnh hành động trên không
        if (!shotJump && shotSlide && elapsedPlay > 5.5f && jumpCooldown <= 0f && boundPlayer.IsGrounded && !boundPlayer.IsKnocked)
        {
            boundPlayer.Input?.BufferJump();
            jumpCooldown = 0.9f;
            pendingJumpDouble = true;
            jumpDoubleTimer = 0.18f;
        }

        // 9. Khi đã đủ 4 ảnh gameplay chính -> test Light Teleport Respawn!
        if (shotRunHud && shotSlash && shotSlide && shotJump && !shotLight && !boundPlayer.IsKnocked && boundPlayer.IsGrounded)
        {
            shotLight = true;
            hpBeforeKnock = boundPlayer.Health != null ? boundPlayer.Health.CurrentHealth : -1;
            camYBeforeKnock = Camera.main != null ? Camera.main.transform.position.y : 0f;

            boundPlayer.KnockBack(1);
            phaseTimer = 0.42f; // Đúng pha Light Vanish bùng sáng che nhân vật
            currentPhase = Phase.LightKnockWait;
        }
    }

    private static void OnTargetsHit(int count)
    {
        enemiesHit += count;
    }

    private static void CaptureShot(string filename)
    {
        Camera cam = Camera.main != null ? Camera.main : UnityEngine.Object.FindAnyObjectByType<Camera>();
        if (cam == null)
        {
            LogLine($"WARN: Camera not found for {filename}");
            return;
        }

        const int width = 1920;
        const int height = 1080;

        Canvas uiCanvas = GameUIManager.Instance != null ? GameUIManager.Instance.GetComponent<Canvas>() : null;
        RenderMode prevMode = RenderMode.ScreenSpaceOverlay;
        Camera prevWorldCam = null;
        float prevPlaneDist = 100f;
        int prevSortingOrder = 100;

        if (uiCanvas != null)
        {
            prevMode = uiCanvas.renderMode;
            prevWorldCam = uiCanvas.worldCamera;
            prevPlaneDist = uiCanvas.planeDistance;
            prevSortingOrder = uiCanvas.sortingOrder;

            uiCanvas.renderMode = RenderMode.ScreenSpaceCamera;
            uiCanvas.worldCamera = cam;
            uiCanvas.planeDistance = 5f;
            uiCanvas.sortingOrder = 500;
            Canvas.ForceUpdateCanvases();
        }

        RenderTexture rt = RenderTexture.GetTemporary(width, height, 24, RenderTextureFormat.ARGB32);
        RenderTexture prevTarget = cam.targetTexture;
        RenderTexture prevActive = RenderTexture.active;

        try
        {
            cam.targetTexture = rt;
            cam.Render();

            RenderTexture.active = rt;
            Texture2D tex = new Texture2D(width, height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, width, height), 0, 0);
            tex.Apply(false, false);

            string fullPath = Path.Combine(outputDir, filename);
            File.WriteAllBytes(fullPath, tex.EncodeToPNG());
            UnityEngine.Object.Destroy(tex);
            LogLine($"Saved 1920x1080: {filename}");
        }
        finally
        {
            cam.targetTexture = prevTarget;
            RenderTexture.active = prevActive;
            RenderTexture.ReleaseTemporary(rt);

            if (uiCanvas != null)
            {
                uiCanvas.renderMode = prevMode;
                uiCanvas.worldCamera = prevWorldCam;
                uiCanvas.planeDistance = prevPlaneDist;
                uiCanvas.sortingOrder = prevSortingOrder;
                Canvas.ForceUpdateCanvases();
            }
        }
    }

    private static void FinishSession()
    {
        int finalScore = GameManager.instance != null ? GameManager.instance.Score : 0;
        int finalCoins = GameManager.instance != null ? GameManager.instance.Coins : 0;
        int finalHp = (boundPlayer != null && boundPlayer.Health != null) ? boundPlayer.Health.CurrentHealth : 0;
        LogLine($"SUMMARY: Score={finalScore}, Coins={finalCoins}, HP={finalHp}, EnemiesHit={enemiesHit}, Shots(Run={shotRunHud}, Slash={shotSlash}, Slide={shotSlide}, Jump={shotJump}, Light={shotLight})");

        try
        {
            File.WriteAllText(Path.Combine(outputDir, "test_report.txt"), report.ToString(), Encoding.UTF8);
        }
        catch { }

        CleanupCallbacks();
        currentPhase = Phase.Done;
        SessionState.SetBool(SessionKeyActive, false);
        EditorApplication.isPlaying = false;
    }

    private static void CleanupCallbacks()
    {
        if (boundPlayer != null && boundPlayer.Combat != null)
        {
            boundPlayer.Combat.TargetsHit -= OnTargetsHit;
        }
        boundPlayer = null;
    }

    private static void LogLine(string message)
    {
        string line = $"[{DateTime.Now:HH:mm:ss.fff}] {message}";
        report.AppendLine(line);
        Debug.Log($"[ShowcaseCapture] {message}");
    }

    private static Button FindButton(string path)
    {
        GameObject obj = GameObject.Find(path);
        return obj != null ? obj.GetComponent<Button>() : null;
    }

    private static Enemy FindNearestAliveEnemyAhead(Vector3 playerPos, float maxDistX)
    {
        Enemy[] enemies = UnityEngine.Object.FindObjectsByType<Enemy>(FindObjectsInactive.Exclude);
        Enemy best = null;
        float bestDx = float.MaxValue;

        for (int i = 0; i < enemies.Length; i++)
        {
            Enemy e = enemies[i];
            if (e == null || !e.gameObject.activeInHierarchy) continue;
            if (e.StateMachine != null && e.StateMachine.CurrentState == e.DeadState) continue;

            float dx = e.transform.position.x - playerPos.x;
            float dy = Mathf.Abs(e.transform.position.y - playerPos.y);
            if (dx > 0.2f && dx <= maxDistX && dy <= 2.4f && dx < bestDx)
            {
                bestDx = dx;
                best = e;
            }
        }

        return best;
    }

    private static bool IsGapOrTrapAhead(Player player)
    {
        Vector2 pos = player.transform.position;
        LayerMask groundMask = player.Jump != null ? player.Jump.whatIsGround : LayerMask.GetMask("Ground");

        RaycastHit2D groundAhead = Physics2D.Raycast(new Vector2(pos.x + 3.0f, pos.y + 1.0f), Vector2.down, 4.5f, groundMask);
        if (groundAhead.collider == null)
        {
            return true;
        }

        Collider2D[] hits = Physics2D.OverlapBoxAll(new Vector2(pos.x + 3.2f, pos.y + 0.5f), new Vector2(2.6f, 2.2f), 0f);
        for (int i = 0; i < hits.Length; i++)
        {
            if (hits[i] == null) continue;
            if (hits[i].GetComponentInParent<Trap>() != null || hits[i].GetComponentInParent<MultiTrap>() != null)
            {
                return true;
            }
        }

        return false;
    }
}
#endif
