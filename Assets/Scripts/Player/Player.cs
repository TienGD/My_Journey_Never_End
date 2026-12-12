using UnityEngine;

/// <summary>
/// Bộ điều phối trung tâm (Mediator / Context) của Player:
/// - Sở hữu máy trạng thái chuyển động (Locomotion FSM: Idle, Run, Air, Slide, Climb, Knocked, Dead).
/// - Là đầu mối duy nhất chạy Update/FixedUpdate, đọc Input, cập nhật Animator và quản lý tốc độ / Floating Origin.
/// - Mở sẵn cổng AllowsAttack để trục Combat (Giai đoạn 6) chạy song song mà không ngắt animation chạy.
/// </summary>
[DefaultExecutionOrder(-50)]
public class Player : MonoBehaviour, IDamageable
{
    #region Singleton
    public static Player Instance { get; private set; }
    #endregion

    #region Serialized Fields
    [Header("Locomotion State Machine")]
    [Tooltip("Trạng thái chuyển động hiện tại (hiển thị trực tiếp khi chạy game để theo dõi).")]
    [SerializeField] private string currentStateName;
    [Tooltip("Cho phép nhân vật vừa trượt (Slide) vừa vung đòn chém khi lắp hệ thống Combat.")]
    [SerializeField] private bool allowAttackWhileSliding;

    [Header("Movement & Speed")]
    [SerializeField] private bool isRunBegun;
    [SerializeField] private float moveSpeed;
    [SerializeField] private float maxSpeed;
    [SerializeField] private float speedMultiplier;
    [Space]
    [SerializeField] private float milestoneIncreaser;

    [Header("Knockback Info")]
    [SerializeField] private Vector2 knockbackDirection;
    [SerializeField] private bool isKnock;
    [SerializeField] private bool canBeKnock = true;
    [SerializeField] private SpriteRenderer sr;

    [Header("Wall Collision Check")]
    [SerializeField] private bool isRunning;
    [SerializeField] private float wallCheckWidth = 0.08f;
    [SerializeField, Range(0.2f, 0.9f)] private float wallCheckHeightRatio = 0.6f;
    [SerializeField] private LayerMask whatIsGround;
    #endregion

    #region Private Runtime State
    private float initialStartX;
    private Vector3 initialStartPosition;
    private float accumulatedOriginShift;
    private float defaultSpeed;
    private float speedMilestone;
    private float defaultMilestoneIncreaser;
    private bool wallDetected;
    private bool isDead;
    private SpriteRenderer[] visualRenderers;
    private Color[] baseRendererColors;

    private ContactFilter2D wallFilter;
    private readonly RaycastHit2D[] wallHits = new RaycastHit2D[4];

    private Rigidbody2D rb;
    private CapsuleCollider2D col;
    private Unity.Cinemachine.CinemachineCamera cachedVcam;
    private float initialCameraWorldY;
    private bool hasInitialCameraY;
    private float groundedBaselineY;
    private bool hasGroundedBaselineY;
    private float pendingLightRevealTimer;
    #endregion

    #region Sub-Components & State Machine Properties
    public PlayerInputHandler Input { get; private set; }
    public PlayerAnimator Animator { get; private set; }
    public PlayerJump Jump { get; private set; }
    public PlayerSlide Slide { get; private set; }
    public PlayerLedgeClimb LedgeClimb { get; private set; }
    public PlayerDropPlatform DropPlatform { get; private set; }
    public PlayerHealth Health { get; private set; }
    public PlayerCombat Combat { get; private set; }

    public PlayerLocomotionMachine Locomotion { get; private set; }
    public PlayerIdleState IdleState { get; private set; }
    public PlayerRunState RunState { get; private set; }
    public PlayerAirState AirState { get; private set; }
    public PlayerSlideState SlideState { get; private set; }
    public PlayerClimbState ClimbState { get; private set; }
    public PlayerKnockedState KnockedState { get; private set; }
    public PlayerDeadState DeadState { get; private set; }

    public bool WallDetected { get => wallDetected; set => wallDetected = value; }
    public bool IsRunBegun { get => isRunBegun; private set => isRunBegun = value; }
    public bool IsGrounded => Jump != null && Jump.IsGrounded;
    public bool IsKnocked => isKnock;
    public bool IsDead => isDead;
    public bool IsAlive => !isDead && (Health == null || !Health.IsDead);
    public bool AllowAttackWhileSliding => allowAttackWhileSliding;
    public bool AllowsAttack => Locomotion != null && Locomotion.AllowsAttack;
    public float MoveSpeed => moveSpeed;
    public float DefaultSpeed => defaultSpeed > 0.001f ? defaultSpeed : moveSpeed;
    public float MaxSpeed => maxSpeed > 0.001f ? maxSpeed : DefaultSpeed;
    public float SpeedScaleRatio => DefaultSpeed > 0.001f ? Mathf.Max(1f, moveSpeed / DefaultSpeed) : 1f;
    public float SpeedProgress01 => MaxSpeed > DefaultSpeed + 0.001f
        ? Mathf.Clamp01((moveSpeed - DefaultSpeed) / (MaxSpeed - DefaultSpeed))
        : 0f;
    public Vector2 KnockbackDirection => knockbackDirection;

    /// <summary>
    /// Tổng quãng đường thực tế nhân vật đã chạy (luôn chính xác ngay cả sau khi Floating Origin dịch gốc toạ độ).
    /// </summary>
    public float TotalDistanceRun => Mathf.Max(0f, accumulatedOriginShift + (transform.position.x - initialStartX));
    #endregion

    #region Unity Lifecycle
    private void Awake()
    {
        Instance = this;

        rb = GetComponent<Rigidbody2D>();
        if (rb != null)
        {
            rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
        }

        Input = TryGetComponent(out PlayerInputHandler existingInput)
            ? existingInput
            : gameObject.AddComponent<PlayerInputHandler>();
        Animator = PlayerAnimator.GetOrAdd(gameObject);

        col = GetComponent<CapsuleCollider2D>();
        CacheVisualRenderers();

        Jump = GetComponent<PlayerJump>();
        Slide = GetComponent<PlayerSlide>();
        LedgeClimb = GetComponent<PlayerLedgeClimb>();
        DropPlatform = GetComponent<PlayerDropPlatform>();
        Health = GetComponent<PlayerHealth>();
        Combat = TryGetComponent(out PlayerCombat existingCombat)
            ? existingCombat
            : gameObject.AddComponent<PlayerCombat>();

        if (whatIsGround.value == 0 && Jump != null)
        {
            whatIsGround = Jump.whatIsGround;
        }

        wallFilter = new ContactFilter2D();
        wallFilter.SetLayerMask(whatIsGround);
        wallFilter.useTriggers = false;

        initialStartX = transform.position.x;
        initialStartPosition = transform.position;
        defaultSpeed = moveSpeed;
        defaultMilestoneIncreaser = milestoneIncreaser;
        speedMilestone = transform.position.x + milestoneIncreaser;

        InitializeStateMachine();
    }

    private void Start()
    {
        cachedVcam = FindAnyObjectByType<Unity.Cinemachine.CinemachineCamera>();
        if (cachedVcam != null)
        {
            initialCameraWorldY = cachedVcam.transform.position.y;
            hasInitialCameraY = true;
        }

        if (Locomotion.CurrentState == null)
        {
            Jump?.CheckGround();
            PlayerLocomotionState startState = isRunBegun
                ? (IsGrounded ? RunState : AirState)
                : IdleState;
            Locomotion.Initialize(startState);
        }

        currentStateName = Locomotion.CurrentStateName;

        if (GameManager.PendingLightAppear)
        {
            GameManager.PendingLightAppear = false;
            TriggerSpawnLightAppear();
        }
    }

    private void TriggerSpawnLightAppear()
    {
        SetBodyVisualVisible(false);
        pendingLightRevealTimer = 0.045f;
        Animator?.PlayLightFlash();
    }

    private void OnDestroy()
    {
        if (Instance == this)
        {
            Instance = null;
        }
    }

    private void Update()
    {
        if (pendingLightRevealTimer > 0f)
        {
            pendingLightRevealTimer -= Time.deltaTime;
            if (pendingLightRevealTimer <= 0f)
            {
                pendingLightRevealTimer = 0f;
                SetBodyVisualVisible(true);
            }
        }

        Jump?.CheckGround();
        if (!hasGroundedBaselineY && IsGrounded)
        {
            groundedBaselineY = transform.position.y;
            hasGroundedBaselineY = true;
        }
        Locomotion.Tick();
        Combat?.TickCombat(Time.deltaTime);
        currentStateName = Locomotion.CurrentStateName;
        UpdateAnimator();
    }

    private void FixedUpdate()
    {
        Locomotion.FixedTick();
    }
    #endregion

    #region State Machine Setup
    private void InitializeStateMachine()
    {
        Locomotion = new PlayerLocomotionMachine();
        IdleState = new PlayerIdleState(this, Locomotion);
        RunState = new PlayerRunState(this, Locomotion);
        AirState = new PlayerAirState(this, Locomotion);
        SlideState = new PlayerSlideState(this, Locomotion);
        ClimbState = new PlayerClimbState(this, Locomotion);
        KnockedState = new PlayerKnockedState(this, Locomotion);
        DeadState = new PlayerDeadState(this, Locomotion);
    }
    #endregion

    #region Movement, Speed & Floating Origin
    public void BeginRun()
    {
        bool wasRunBegun = IsRunBegun;
        IsRunBegun = true;

        // Lần nhấn đầu tiên dùng để khởi động chạy -> xoá buffer nhảy trùng phím Space/Tap để không tự nhảy ngay frame đầu
        if (!wasRunBegun)
        {
            Input?.ClearAllBuffers();
        }

        ApplyRunningVelocity();
    }

    public void ApplyRunningVelocity()
    {
        if (rb == null) return;

        float currentSpeed = (Slide != null && Slide.IsSliding)
            ? Slide.GetSlideSpeed(moveSpeed)
            : moveSpeed;

        rb.linearVelocity = new Vector2(currentSpeed, rb.linearVelocity.y);
    }

    public void SetVelocity(Vector2 velocity)
    {
        if (rb == null) return;
        rb.linearVelocity = velocity;
    }

    public void UpdateSpeedMilestone()
    {
        if (moveSpeed >= maxSpeed || milestoneIncreaser <= 0f)
        {
            return;
        }

        if (transform.position.x > speedMilestone)
        {
            speedMilestone += milestoneIncreaser;
            moveSpeed = Mathf.Min(moveSpeed * speedMultiplier, maxSpeed);
            milestoneIncreaser *= speedMultiplier;
        }
    }

    public void ResetSpeed()
    {
        moveSpeed = defaultSpeed;
        milestoneIncreaser = defaultMilestoneIncreaser;
        speedMilestone = transform.position.x + defaultMilestoneIncreaser;
    }

    /// <summary>
    /// Dịch toạ độ X của nhân vật và mốc tăng tốc khi LevelGenerator kích hoạt Floating Origin.
    /// </summary>
    public void ShiftWorldX(float deltaX)
    {
        transform.position += new Vector3(deltaX, 0f, 0f);
        initialStartPosition += new Vector3(deltaX, 0f, 0f);
        speedMilestone += deltaX;
        accumulatedOriginShift -= deltaX;
    }
    #endregion

    #region Wall Check, Hit Reaction & Death
    public bool CheckWallCollision()
    {
        if (col == null || !col.enabled)
        {
            wallDetected = false;
            return false;
        }

        GetWallCheckCast(col, out Vector2 castOrigin, out Vector2 castSize, out float castDistance);
        wallFilter.SetLayerMask(whatIsGround);

        int hitCount = Physics2D.BoxCast(castOrigin, castSize, 0f, Vector2.right, wallFilter, wallHits, castDistance);

        wallDetected = false;
        for (int i = 0; i < hitCount; i++)
        {
            RaycastHit2D hit = wallHits[i];
            if (hit.collider == null || hit.collider.usedByEffector) continue;

            // Chỉ tính là đâm tường khi quét trúng bề mặt dựng đứng chắn trước mặt (normal hướng ngược sang trái)
            if (hit.distance > 0f && hit.normal.x < -0.7f)
            {
                wallDetected = true;
                break;
            }
        }

        return wallDetected;
    }

    private void GetWallCheckCast(CapsuleCollider2D capsule, out Vector2 castOrigin, out Vector2 castSize, out float castDistance)
    {
        float boxWidth = capsule.size.x * 0.5f;
        float boxHeight = capsule.size.y * wallCheckHeightRatio;
        castSize = new Vector2(boxWidth, boxHeight);

        float centerX = transform.position.x + capsule.offset.x;
        // Nâng nhẹ tâm hộp quét lên phần thân trên để tránh quệt sát đế giày vào mặt đất
        float centerY = transform.position.y + capsule.offset.y + (capsule.size.y * 0.1f);
        castOrigin = new Vector2(centerX, centerY);

        // Quét từ giữa thân ra vượt quá mép trước Collider một khoảng wallCheckWidth
        castDistance = (capsule.size.x * 0.25f) + wallCheckWidth;
    }

    /// <summary>Triển khai giao diện IDamageable dùng chung cho toàn bộ hệ thống chiến đấu.</summary>
    public bool TakeDamage(in DamageInfo damageInfo)
    {
        if (!canBeKnock || isDead)
        {
            return false;
        }

        KnockBack(damageInfo.Amount);
        return true;
    }

    /// <summary>Nhận sát thương và phản ứng bị đánh văng.</summary>
    public void TakeHit(int damage = 1)
    {
        KnockBack(damage);
    }

    /// <summary>Giữ tương thích ngược cho Enemy, Trap và va chạm tường hiện tại.</summary>
    public void KnockBack(int damage = 1)
    {
        if (!canBeKnock || isDead)
        {
            return;
        }

        Animator?.SetKnocked(true);
        Combat?.Interrupt();
        Input?.ClearAllBuffers();
        ResetSpeed();

        if (Health != null)
        {
            Health.TakeDamage(damage);
            if (Health.IsDead)
            {
                Locomotion.ChangeState(DeadState);
                return;
            }
        }

        Locomotion.ChangeState(KnockedState);
    }

    public void SetKnockFlags(bool knocked, bool canBeKnocked)
    {
        isKnock = knocked;
        canBeKnock = canBeKnocked;
    }

    public void SetDeadFlag(bool dead)
    {
        isDead = dead;
    }

    public void CacheVisualRenderers()
    {
        SpriteRenderer[] allRenderers = GetComponentsInChildren<SpriteRenderer>(true);
        int count = 0;
        for (int i = 0; i < allRenderers.Length; i++)
        {
            if (allRenderers[i] != null && allRenderers[i].gameObject.name == "LightVFX") continue;
            count++;
        }

        visualRenderers = new SpriteRenderer[count];
        baseRendererColors = new Color[count];
        int idx = 0;
        for (int i = 0; i < allRenderers.Length; i++)
        {
            if (allRenderers[i] == null || allRenderers[i].gameObject.name == "LightVFX") continue;
            visualRenderers[idx] = allRenderers[i];
            baseRendererColors[idx] = allRenderers[i].color;
            idx++;
        }

        if (sr == null && visualRenderers.Length > 0)
        {
            sr = visualRenderers[0];
        }
    }

    public void SetBodyVisualVisible(bool visible)
    {
        if (visualRenderers == null || visualRenderers.Length == 0)
        {
            CacheVisualRenderers();
        }

        for (int i = 0; i < visualRenderers.Length; i++)
        {
            if (visualRenderers[i] != null && visualRenderers[i].gameObject.name != "SlashVFX")
            {
                visualRenderers[i].enabled = visible;
            }
        }
    }

    public void SetPhysicsFrozenForTeleport(bool frozen)
    {
        if (col != null)
        {
            col.enabled = !frozen;
        }

        if (rb != null)
        {
            if (frozen)
            {
                rb.linearVelocity = Vector2.zero;
                rb.simulated = false;
            }
            else
            {
                rb.simulated = true;
                rb.linearVelocity = Vector2.zero;
            }
        }
    }

    public void TeleportToLevelStartPoint()
    {
        Vector3 oldPos = transform.position;
        Vector3 targetPos = initialStartPosition;

        if (LevelGenerator.Instance != null
            && LevelGenerator.Instance.TryGetCurrentPartStartPoint(oldPos.x, whatIsGround, out Vector3 partStart, out bool foundGround, out float groundSurfaceY))
        {
            targetPos = partStart;
            if (foundGround)
            {
                // Bù đúng khoảng hở đáy CapsuleCollider2D (offset.y - size.y * 0.5) để Player chạm đất ngay lập tức,
                // không bị đặt lơ lửng +0.45u khiến DeadZone của Cinemachine giữ camera lệch lên trên.
                float colliderBottomLocalY = col != null ? (col.offset.y - col.size.y * 0.5f) : 0f;
                targetPos.y = groundSurfaceY - colliderBottomLocalY + 0.01f;
            }
        }

        float deltaX = targetPos.x - oldPos.x;
        accumulatedOriginShift -= deltaX;

        transform.position = targetPos;
        isRunning = false;
        Animator?.SetRunning(false);
        if (rb != null)
        {
            rb.linearVelocity = Vector2.zero;
        }

        speedMilestone = targetPos.x + defaultMilestoneIncreaser;
        Physics2D.SyncTransforms();

        // Giải pháp 1: Chỉ dịch chuyển Camera theo trục X và khóa cao độ Y về đúng cao độ chuẩn đầu trận
        // (cộng thêm chênh lệch độ cao nếu StartPoint của LevelPart nằm ở cao độ khác) để không bị lệch lên/xuống.
        if (cachedVcam == null)
        {
            cachedVcam = FindAnyObjectByType<Unity.Cinemachine.CinemachineCamera>();
        }
        if (cachedVcam != null)
        {
            float baseCamY = hasInitialCameraY ? initialCameraWorldY : cachedVcam.transform.position.y;
            float heightDelta = hasGroundedBaselineY ? (targetPos.y - groundedBaselineY) : 0f;
            float desiredCamY = baseCamY + heightDelta;
            float camDeltaY = desiredCamY - cachedVcam.transform.position.y;

            Unity.Cinemachine.CinemachineCore.OnTargetObjectWarped(
                transform,
                new Vector3(deltaX, camDeltaY, 0f));
        }

        Jump?.CheckGround();
    }

    public void SetFlashDimmed(bool dimmed)
    {
        if (visualRenderers == null || visualRenderers.Length == 0)
        {
            CacheVisualRenderers();
        }

        for (int i = 0; i < visualRenderers.Length; i++)
        {
            SpriteRenderer rendererItem = visualRenderers[i];
            if (rendererItem == null) continue;

            Color baseCol = baseRendererColors[i];
            float targetAlpha = dimmed ? 0.5f : baseCol.a;
            rendererItem.color = new Color(baseCol.r, baseCol.g, baseCol.b, targetAlpha);
        }
    }

    public void CompleteDeathAndRestart()
    {
        IsRunBegun = false;
        isRunning = false;

        if (GameManager.instance != null)
        {
            GameManager.instance.HandlePlayerDeath();
        }
    }

    public void ForceStopForGameOver()
    {
        isDead = true;
        IsRunBegun = false;
        isRunning = false;
        Combat?.Interrupt();
        Input?.ClearAllBuffers();
        SetPhysicsFrozenForTeleport(true);
    }
    #endregion

    #region Animation & Gizmos
    private void UpdateAnimator()
    {
        if (Animator == null) return;

        if (!isKnock && !isDead)
        {
            isRunning = rb != null && Mathf.Abs(rb.linearVelocity.x) > 0.01f;
        }
        else if (isDead)
        {
            isRunning = false;
        }

        Animator.SetRunning(isRunning);

        if (Jump != null)
        {
            Animator.SetGrounded(Jump.IsGrounded);
            Animator.SetYVelocity(Jump.VerticalVelocity);
        }
    }

    private void OnDrawGizmos()
    {
        CapsuleCollider2D capsule = col != null ? col : GetComponent<CapsuleCollider2D>();
        if (capsule == null) return;

        GetWallCheckCast(capsule, out Vector2 castOrigin, out Vector2 castSize, out float castDistance);
        float frontEdgeX = castOrigin.x + (castSize.x * 0.5f) + castDistance - (wallCheckWidth * 0.5f);
        Vector2 gizmoCenter = new Vector2(frontEdgeX, castOrigin.y);
        Vector2 gizmoSize = new Vector2(wallCheckWidth, castSize.y);

        Gizmos.color = Color.red;
        Gizmos.DrawWireCube(gizmoCenter, gizmoSize);
    }
    #endregion
}
