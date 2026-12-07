using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

public class Player : MonoBehaviour
{
    #region Fields & Properties
    private static readonly int IsRunningHash = Animator.StringToHash("isRunning");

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

    [Header("Input Information")]
    [SerializeField] private InputAction runAction;

    private float defaultSpeed;
    private float speedMilestone;
    private float defaultMilestoneIncreaser;
    private bool wallDetected;
    private bool isDead;
    private readonly RaycastHit2D[] wallHits = new RaycastHit2D[4];

    private Animator anim;
    private Rigidbody2D rb;
    private CapsuleCollider2D col;
    private PlayerJump playerJump;
    private PlayerSlide playerSlide;
    private PlayerLedgeClimb playerLedgeClimb;
    private PlayerHealth playerHealth;

    public bool WallDetected { get => wallDetected; set => wallDetected = value; }
    public bool IsRunBegun { get => isRunBegun; private set => isRunBegun = value; }
    #endregion

    #region Unity Lifecycle
    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        if (rb != null)
        {
            rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
        }
        anim = GetComponent<Animator>();
        col = GetComponent<CapsuleCollider2D>();
        sr = GetComponent<SpriteRenderer>();
        playerJump = GetComponent<PlayerJump>();
        playerSlide = GetComponent<PlayerSlide>();
        playerLedgeClimb = GetComponent<PlayerLedgeClimb>();
        playerHealth = GetComponent<PlayerHealth>();

        if (whatIsGround.value == 0 && playerJump != null)
        {
            whatIsGround = playerJump.whatIsGround;
        }

        speedMilestone = milestoneIncreaser;
        defaultSpeed = moveSpeed;
        defaultMilestoneIncreaser = milestoneIncreaser;
    }

    private void OnEnable()
    {
        runAction?.Enable();
    }

    private void OnDisable()
    {
        runAction?.Disable();
    }

    private void Update()
    {
        if (isKnock || isDead)
        {
            return;
        }

        if (playerLedgeClimb != null)
        {
            playerLedgeClimb.CheckAndTriggerLedgeClimb();
        }

        // Khi đang trèo tường thì nhường quyền di chuyển cho PlayerLedgeClimb
        bool isClimbing = playerLedgeClimb != null && playerLedgeClimb.IsClimbing;

        CheckWallCollision(isClimbing);

        if (wallDetected)
        {
            KnockBack();
            ResetSpeed();
            return;
        }

        CheckInput();

        if (IsRunBegun && !isClimbing)
        {
            UpdateRunningVelocity();
        }

        UpdateSpeedMilestone();
        UpdateAnimator();
    }
    #endregion

    #region Movement & Speed
    private void CheckInput()
    {
        if (runAction != null && runAction.WasPressedThisFrame())
        {
            IsRunBegun = true;
        }
    }

    private void UpdateRunningVelocity()
    {
        float currentSpeed = (playerSlide != null && playerSlide.IsSliding)
            ? playerSlide.SlideSpeed
            : moveSpeed;

        rb.linearVelocity = new Vector2(currentSpeed, rb.linearVelocity.y);
    }

    private void UpdateSpeedMilestone()
    {
        if (moveSpeed >= maxSpeed)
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

    private void ResetSpeed()
    {
        moveSpeed = defaultSpeed;
        milestoneIncreaser = defaultMilestoneIncreaser;
        speedMilestone = transform.position.x + defaultMilestoneIncreaser;
    }
    #endregion

    #region Collision, Knockback & Death
    private void CheckWallCollision(bool isClimbing)
    {
        if (isClimbing || col == null || !col.enabled)
        {
            wallDetected = false;
            return;
        }

        GetWallCheckCast(col, out Vector2 castOrigin, out Vector2 castSize, out float castDistance);
        ContactFilter2D wallFilter = new ContactFilter2D();
        wallFilter.SetLayerMask(whatIsGround);
        wallFilter.useTriggers = false;

        int hitCount = Physics2D.BoxCast(castOrigin, castSize, 0f, Vector2.right, wallFilter, wallHits, castDistance);

        wallDetected = false;
        for (int i = 0; i < hitCount; i++)
        {
            RaycastHit2D hit = wallHits[i];
            // Chỉ tính là đâm tường khi quét trúng bề mặt dựng đứng chắn trước mặt (normal hướng ngược sang trái)
            if (hit.collider != null && hit.distance > 0f && hit.normal.x < -0.7f)
            {
                wallDetected = true;
                break;
            }
        }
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

    public void KnockBack(int damage = 1)
    {
        // Nếu đang bất tử (nhấp nháy) hoặc đã chết thì bỏ qua, không trừ máu
        if (!canBeKnock || isDead)
        {
            return;
        }
        ResetSpeed();
        if (playerHealth != null)
        {
            playerHealth.TakeDamage(damage);
            if (playerHealth.IsDead)
            {
                StartCoroutine(DieRoutine());
            }
        }
        isKnock = true;
        rb.linearVelocity = knockbackDirection;
        StartCoroutine(KnockbackAndInvincibilityRoutine());
    }

    private IEnumerator KnockbackAndInvincibilityRoutine()
    {
        Color originalColor = sr.color;
        Color darkenColor = new Color(originalColor.r, originalColor.g, originalColor.b, 0.5f);

        canBeKnock = false;

        sr.color = darkenColor;
        yield return new WaitForSeconds(0.1f);
        sr.color = originalColor;
        yield return new WaitForSeconds(0.1f);

        sr.color = darkenColor;
        yield return new WaitForSeconds(0.25f);
        sr.color = originalColor;
        yield return new WaitForSeconds(0.25f);

        sr.color = darkenColor;
        yield return new WaitForSeconds(0.35f);
        sr.color = originalColor;
        yield return new WaitForSeconds(0.3f);

        sr.color = originalColor;
        isKnock = false;
        canBeKnock = true;
    }

    private IEnumerator DieRoutine()
    {
        isDead = true;
        yield return new WaitForSeconds(1f);
        Debug.Log("Player is dead");
        rb.linearVelocity = Vector2.zero;

        yield return new WaitForSeconds(1f);

        GameManager.instance.RestartLevel();
        IsRunBegun = false;
        isRunning = false;
    }
    #endregion

    #region Animation & Gizmos
    private void UpdateAnimator()
    {
        isRunning = Mathf.Abs(rb.linearVelocity.x) > 0.01f;
        if (anim != null)
        {
            anim.SetBool(IsRunningHash, isRunning);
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
