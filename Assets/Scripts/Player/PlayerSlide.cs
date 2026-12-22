using UnityEngine;

/// <summary>
/// Thực thi thuần tuý hình học kỹ năng Trượt (Slide): thu nhỏ / khôi phục CapsuleCollider2D,
/// kiểm tra trần chắn phía trên đầu và tính toán vận tốc trượt.
/// Vòng đời thời gian trượt và chuyển đổi trạng thái do PlayerSlideState điều phối.
/// </summary>
[RequireComponent(typeof(CapsuleCollider2D))]
public class PlayerSlide : MonoBehaviour
{
    #region Fields & Properties
    [Header("Slide Information")]
    [SerializeField] private float slideSpeed = 20f;
    [Tooltip("Hệ số nhân tốc độ trượt tối thiểu so với tốc độ chạy hiện tại (giữ cú lướt luôn nhanh hơn chạy kể cả khi đạt maxSpeed)")]
    [SerializeField, Min(1f)] private float minSlideSpeedMultiplier = 1.2f;
    [SerializeField] private float slideCounter = 0.3f;
    [SerializeField] private bool isSliding;
    [SerializeField] private LayerMask whatIsGround;

    private CapsuleCollider2D body;

    // Các thông số hình học được tính sẵn 1 lần (Cache - Zero GC Alloc)
    private Vector2 originalSize;
    private Vector2 originalOffset;
    private Vector2 slideSize;
    private Vector2 slideOffset;
    private Vector2 ceilingBoxOffset;
    private Vector2 ceilingBoxSize;

    public bool IsSliding => isSliding;
    public float SlideDuration => slideCounter;
    #endregion

    #region Unity Lifecycle
    private void Awake()
    {
        body = GetComponent<CapsuleCollider2D>();

        if (whatIsGround.value == 0 && TryGetComponent(out PlayerJump playerJump))
        {
            whatIsGround = playerJump.whatIsGround;
        }

        CacheColliderGeometry();
    }

    private void OnDisable()
    {
        ForceEndSlide();
    }
    #endregion

    #region Slide Execution & Geometry
    public float GetSlideSpeed(float currentMoveSpeed)
    {
        return Mathf.Max(slideSpeed, currentMoveSpeed * minSlideSpeedMultiplier);
    }

    public void BeginSlide()
    {
        if (isSliding || body == null) return;

        isSliding = true;
        body.offset = slideOffset;
        body.size = slideSize;
    }

    /// <summary>
    /// Thử đứng dậy kết thúc trượt. Trả về false nếu phía trên đầu đang bị trần thấp chắn.
    /// </summary>
    public bool TryEndSlide()
    {
        if (!isSliding) return true;
        if (CeilingDetected()) return false;

        ForceEndSlide();
        return true;
    }

    public void ForceEndSlide()
    {
        if (!isSliding) return;

        isSliding = false;
        if (body != null)
        {
            body.size = originalSize;
            body.offset = originalOffset;
        }
    }

    public bool CeilingDetected()
    {
        Vector2 checkCenter = (Vector2)transform.position + ceilingBoxOffset;
        return Physics2D.OverlapBox(checkCenter, ceilingBoxSize, 0f, whatIsGround) != null;
    }

    private void CacheColliderGeometry()
    {
        originalSize = body.size;
        originalOffset = body.offset;

        // Thu nhỏ chiều cao đi 1/2, giữ nguyên đáy Collider ở chân
        slideSize = new Vector2(originalSize.x, originalSize.y * 0.5f);
        slideOffset = new Vector2(originalOffset.x, originalOffset.y - (originalSize.y * 0.25f));

        // Hộp kiểm tra trần nhà bao phủ toàn bộ nửa thân trên khi đứng dậy
        ceilingBoxOffset = new Vector2(originalOffset.x, originalOffset.y + (originalSize.y * 0.25f));
        ceilingBoxSize = new Vector2(originalSize.x * 0.9f, originalSize.y * 0.5f);
    }
    #endregion

    #region Gizmos
    private void OnDrawGizmosSelected()
    {
        CapsuleCollider2D col = body != null ? body : GetComponent<CapsuleCollider2D>();
        if (col == null) return;

        Vector2 size = body != null ? originalSize : col.size;
        Vector2 offset = body != null ? originalOffset : col.offset;

        Vector2 boxCenter = (Vector2)transform.position + new Vector2(offset.x, offset.y + (size.y * 0.25f));
        Vector2 boxSize = new Vector2(size.x * 0.9f, size.y * 0.5f);

        Gizmos.color = Color.yellow;
        Gizmos.DrawWireCube(boxCenter, boxSize);
    }
    #endregion
}
