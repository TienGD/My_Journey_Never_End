using UnityEngine;

/// <summary>
/// Thực thi thuần tuý kỹ năng Nhảy / Nhảy đôi và kiểm tra tiếp đất (Ground Check).
/// Không tự đọc Input, không phụ thuộc Player/Animator/Slide/Climb — có thể tái sử dụng độc lập.
/// </summary>
[RequireComponent(typeof(Rigidbody2D), typeof(CapsuleCollider2D))]
public class PlayerJump : MonoBehaviour
{
    #region Fields & Properties
    [SerializeField] private float jumpForce = 20f;

    [Header("Collision Info")]
    [SerializeField] private float groundCheckDistance = 0.11f;
    [SerializeField] private bool isGrounded;
    public LayerMask whatIsGround;

    private bool canDoubleJump;
    private Rigidbody2D rb;
    private CapsuleCollider2D col;
    private PlayerDropPlatform dropPlatform;

    public bool IsGrounded => isGrounded;
    public bool CanDoubleJump => canDoubleJump;
    public float VerticalVelocity => rb != null ? rb.linearVelocity.y : 0f;
    #endregion

    #region Unity Lifecycle
    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        col = GetComponent<CapsuleCollider2D>();
        dropPlatform = GetComponent<PlayerDropPlatform>();
    }
    #endregion

    #region Ground Check & Jump Execution
    /// <summary>
    /// Cập nhật trạng thái chạm đất và làm mới lượt nhảy đôi. Được gọi bởi bộ điều phối trước khi Tick FSM.
    /// </summary>
    public void CheckGround()
    {
        if (rb == null || col == null) return;

        // 1. Đang bay lên (nhảy xuyên qua nền từ dưới lên) -> chắc chắn chưa chạm đất
        if (rb.linearVelocity.y > 0.1f)
        {
            isGrounded = false;
            return;
        }

        // 2. Lấy vị trí ngay dưới đáy chân Collider (nâng nhẹ lên 0.05f ở mắt cá chân)
        Vector2 feetPos = new Vector2(col.bounds.center.x, col.bounds.min.y + 0.05f);

        // 3. Bắn tia từ chân xuống đất
        RaycastHit2D hit = Physics2D.Raycast(feetPos, Vector2.down, groundCheckDistance + 0.05f, whatIsGround);

        // Bỏ qua nếu tia chạm trúng mảnh nền One-Way mà nhân vật vừa rớt xuyên qua
        if (hit.collider != null && dropPlatform != null && dropPlatform.IsIgnoringPlatform(hit.collider))
        {
            isGrounded = false;
            return;
        }

        // hit.distance > 0f: chỉ tính khi tia bắn từ TRÊN mặt nền xuống (bỏ qua khi chân đang chìm giữa nền)
        isGrounded = hit.collider != null && hit.distance > 0f;
        if (isGrounded)
        {
            canDoubleJump = true;
        }
    }

    /// <summary>
    /// Thực hiện nhảy đất hoặc nhảy đôi nếu còn lượt. Trả về true nếu đã bật nhảy.
    /// </summary>
    public bool TryJump()
    {
        if (rb == null) return false;

        if (isGrounded)
        {
            canDoubleJump = true;
            isGrounded = false;
            rb.linearVelocity = new Vector2(rb.linearVelocity.x, jumpForce);
            return true;
        }

        if (canDoubleJump)
        {
            canDoubleJump = false;
            rb.linearVelocity = new Vector2(rb.linearVelocity.x, jumpForce);
            return true;
        }

        return false;
    }
    #endregion

    #region Gizmos
    private void OnDrawGizmos()
    {
        CapsuleCollider2D capsule = col != null ? col : GetComponent<CapsuleCollider2D>();
        if (capsule == null) return;

        Vector2 feetPos = new Vector2(capsule.bounds.center.x, capsule.bounds.min.y + 0.05f);
        Gizmos.color = Color.red;
        Gizmos.DrawRay(feetPos, Vector2.down * (groundCheckDistance + 0.05f));
    }
    #endregion
}
