using UnityEngine;

/// <summary>
/// Thực thi thuần tuý kỹ năng Leo Mép Tường (Ledge Climb):
/// - Quét tìm mép tường hợp lệ khi đang ở trên không (Lazy Raycasting).
/// - Nội suy kéo nhân vật lên đỉnh tường qua 2 nhịp (Zero GC Alloc, không dùng Coroutine rời).
/// Được điều phối bởi PlayerAirState và PlayerClimbState.
/// </summary>
[RequireComponent(typeof(Rigidbody2D), typeof(CapsuleCollider2D))]
public class PlayerLedgeClimb : MonoBehaviour
{
    #region Fields & Properties
    [Header("Ledge Detection Window (Khoảng nhảy thụt cho phép)")]
    [Tooltip("Độ cao Tia Trên (ngang đỉnh đầu) tính từ chân. Phía trên tia này phải thoáng mới trèo được.")]
    [SerializeField] private float upperRayHeight = 3.1f;

    [Tooltip("Độ cao Tia Dưới (ngang bụng/ngực) tính từ chân. Mép tường lọt vào giữa Tia Dưới và Tia Trên sẽ tự động trèo lên.")]
    [SerializeField] private float lowerRayHeight = 1.2f;

    [Tooltip("Khoảng cách vươn tay bắt mép tường tính từ mặt trước Collider.")]
    [SerializeField] private float detectDistance = 0.65f;

    [Tooltip("Layer của mặt đất / tường có thể leo lên.")]
    [SerializeField] private LayerMask whatIsGround;

    [Header("Climb Settings (Thông số trèo tường)")]
    [Tooltip("Tổng thời gian kéo nhân vật trèo lên đỉnh tường (giây).")]
    [SerializeField] private float climbDuration = 0.18f;

    [Tooltip("Khoảng cách bước chân vào bên trong mặt tường sau khi trèo xong.")]
    [SerializeField] private float standForwardOffset = 0.4f;

    [Tooltip("Thời gian nghỉ ngắn sau khi trèo xong để chống bắt lặp lại mép vừa trèo.")]
    [SerializeField] private float climbCooldown = 0.15f;

    private Rigidbody2D rb;
    private CapsuleCollider2D col;
    private PlayerDropPlatform dropPlatform;

    private bool isClimbing;
    private float nextClimbAllowedTime;
    private float defaultGravityScale;

    // Dữ liệu nội suy trong quá trình leo (Zero GC Alloc)
    private Vector2 climbStartPos;
    private Vector2 climbPullUpPos;
    private Vector2 climbTargetStandPos;
    private float pullUpDuration;
    private float stepForwardDuration;
    private float climbElapsed;

    public bool IsClimbing => isClimbing;
    #endregion

    #region Unity Lifecycle
    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        col = GetComponent<CapsuleCollider2D>();
        dropPlatform = GetComponent<PlayerDropPlatform>();

        defaultGravityScale = rb.gravityScale;

        if (whatIsGround.value == 0 && TryGetComponent(out PlayerJump playerJump))
        {
            whatIsGround = playerJump.whatIsGround;
        }
    }

    private void OnDisable()
    {
        CancelClimb();
    }
    #endregion

    #region Ledge Detection & Step-by-Step Climb Execution
    /// <summary>
    /// Quét tìm mép tường phía trước và bắt đầu quá trình leo nếu thoả mãn điều kiện hình học.
    /// Chỉ được gọi từ PlayerAirState (nhân vật đã chắc chắn đang ở trên không).
    /// </summary>
    public bool TryStartClimb()
    {
        if (isClimbing || Time.time < nextClimbAllowedTime || col == null || rb == null)
        {
            return false;
        }

        if (!TryFindLedge(out Vector2 targetStandPos))
        {
            return false;
        }

        isClimbing = true;
        defaultGravityScale = rb.gravityScale;
        rb.gravityScale = 0f;
        rb.linearVelocity = Vector2.zero;
        col.enabled = false;

        climbStartPos = transform.position;
        climbPullUpPos = new Vector2(climbStartPos.x, targetStandPos.y);
        climbTargetStandPos = targetStandPos;

        pullUpDuration = Mathf.Max(0.01f, climbDuration * 0.6f);
        stepForwardDuration = Mathf.Max(0.01f, climbDuration * 0.4f);
        climbElapsed = 0f;

        return true;
    }

    /// <summary>
    /// Tiến hành 1 bước nội suy leo mép tường. Trả về true nếu vẫn đang leo, false khi đã đứng hẳn lên đỉnh tường.
    /// </summary>
    public bool TickClimb(float deltaTime)
    {
        if (!isClimbing) return false;

        climbElapsed += deltaTime;

        if (climbElapsed < pullUpDuration)
        {
            // Nhịp 1: Kéo người thẳng lên ngang mặt tường
            float t = Mathf.Clamp01(climbElapsed / pullUpDuration);
            transform.position = Vector2.Lerp(climbStartPos, climbPullUpPos, t);
            return true;
        }

        float stepElapsed = climbElapsed - pullUpDuration;
        if (stepElapsed < stepForwardDuration)
        {
            // Nhịp 2: Bước chân vào bên trong mặt tường
            float t = Mathf.Clamp01(stepElapsed / stepForwardDuration);
            transform.position = Vector2.Lerp(climbPullUpPos, climbTargetStandPos, t);
            return true;
        }

        // Hoàn tất quá trình leo
        transform.position = climbTargetStandPos;
        RestorePhysics();
        nextClimbAllowedTime = Time.time + climbCooldown;
        return false;
    }

    /// <summary>
    /// Huỷ leo và khôi phục ngay Collider + trọng lực (an toàn khi bị ngắt trạng thái giữa chừng).
    /// </summary>
    public void CancelClimb()
    {
        if (!isClimbing) return;
        RestorePhysics();
    }

    private void RestorePhysics()
    {
        isClimbing = false;
        if (col != null) col.enabled = true;
        if (rb != null) rb.gravityScale = defaultGravityScale;
    }

    private bool TryFindLedge(out Vector2 targetStandPos)
    {
        targetStandPos = default;

        float centerX = transform.position.x + col.offset.x;
        float halfWidth = col.size.x * 0.5f;
        float horizontalRayLength = halfWidth + detectDistance;
        float playerY = transform.position.y;

        // TIA 1 (Tia Ngang Trên): Kiểm tra phía trên mép tường có thoáng không (bỏ qua nền One-Way không chặn đầu)
        Vector2 upperOrigin = new Vector2(centerX, playerY + upperRayHeight);
        RaycastHit2D upperHit = Physics2D.Raycast(upperOrigin, Vector2.right, horizontalRayLength, whatIsGround);
        if (upperHit.collider != null && !upperHit.collider.usedByEffector)
        {
            return false;
        }

        // TIA 2 (Tia Dọc Từ Trên Xuống): Quét trong cửa sổ [lowerRayHeight -> upperRayHeight]
        float windowHeight = upperRayHeight - lowerRayHeight;
        if (windowHeight <= 0f) return false;

        float nearProbeX = centerX + halfWidth + 0.15f;
        float farProbeX = centerX + halfWidth + (detectDistance * 0.75f);

        RaycastHit2D topHit = Physics2D.Raycast(new Vector2(nearProbeX, playerY + upperRayHeight), Vector2.down, windowHeight, whatIsGround);
        if (topHit.collider == null || topHit.normal.y < 0.7f)
        {
            topHit = Physics2D.Raycast(new Vector2(farProbeX, playerY + upperRayHeight), Vector2.down, windowHeight, whatIsGround);
        }

        if (topHit.collider == null || topHit.normal.y < 0.7f) return false;

        // Không tự động tóm mép kéo ngược lên lại chính mảnh nền mà nhân vật vừa rớt xuyên xuống
        if (dropPlatform != null && dropPlatform.IsIgnoringPlatform(topHit.collider))
        {
            return false;
        }

        float ledgeTopY = topHit.point.y;
        float platformStartX = topHit.collider.bounds.min.x;
        float playerFrontX = centerX + halfWidth;

        // Chỉ cho leo khi nhân vật còn ở ĐẦU vật thể (tránh tóm nhầm khi đang nhảy xuyên từ gầm nền lên)
        if (centerX >= platformStartX || playerFrontX > platformStartX + 0.25f)
        {
            return false;
        }

        targetStandPos = new Vector2(platformStartX + standForwardOffset, ledgeTopY + 0.02f);

        // Kiểm tra khoảng trống trên đỉnh tường có đủ chỗ đứng không (bỏ qua nền One-Way)
        Vector2 standBoxCenter = targetStandPos + new Vector2(col.offset.x, col.offset.y + 0.05f);
        Vector2 standBoxSize = new Vector2(col.size.x * 0.8f, col.size.y * 0.9f);
        Collider2D ceilingBlock = Physics2D.OverlapBox(standBoxCenter, standBoxSize, 0f, whatIsGround);
        if (ceilingBlock != null && !ceilingBlock.usedByEffector)
        {
            return false;
        }

        return true;
    }
    #endregion

    #region Gizmos
    private void OnDrawGizmosSelected()
    {
        CapsuleCollider2D capsule = col != null ? col : GetComponent<CapsuleCollider2D>();
        if (capsule == null) return;

        float centerX = transform.position.x + capsule.offset.x;
        float halfWidth = capsule.size.x * 0.5f;
        float horizontalRayLength = halfWidth + detectDistance;
        float playerY = transform.position.y;

        Vector3 upperStart = new Vector3(centerX, playerY + upperRayHeight, 0f);
        Gizmos.color = Color.green;
        Gizmos.DrawLine(upperStart, upperStart + (Vector3.right * horizontalRayLength));

        Vector3 lowerStart = new Vector3(centerX, playerY + lowerRayHeight, 0f);
        Gizmos.color = Color.cyan;
        Gizmos.DrawLine(lowerStart, lowerStart + (Vector3.right * horizontalRayLength));

        float farProbeX = centerX + halfWidth + (detectDistance * 0.75f);
        Gizmos.color = new Color(1f, 0.5f, 0f);
        Gizmos.DrawLine(
            new Vector3(farProbeX, playerY + upperRayHeight, 0f),
            new Vector3(farProbeX, playerY + lowerRayHeight, 0f)
        );
    }
    #endregion
}
