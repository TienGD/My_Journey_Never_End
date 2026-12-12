using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Thực thi thuần tuý 2 kỹ năng theo phương thẳng đứng xuống:
/// 1. Rớt xuyên qua mảnh nền One-Way hợp lệ (khi bên dưới có nền đất để đáp xuống).
/// 2. Lao nhanh xuống đất (Fast-Fall) khi đang ở trên không.
/// Điều kiện trạng thái (Run / Slide / Air) do Locomotion FSM điều phối.
/// </summary>
[RequireComponent(typeof(Rigidbody2D), typeof(CapsuleCollider2D))]
public class PlayerDropPlatform : MonoBehaviour
{
    #region Fields & Properties
    [Header("Drop & Fast-Fall Settings")]
    [Tooltip("Tốc độ tụt xuống ngay khi bắt đầu rớt xuyên qua nền One-Way.")]
    [SerializeField] private float dropSpeed = 15f;

    [Tooltip("Tốc độ lao nhanh xuống đất khi ở trên không.")]
    [SerializeField] private float fastFallSpeed = 25f;

    [Tooltip("Độ dài tia kiểm tra nền One-Way dưới chân.")]
    [SerializeField] private float platformCheckDistance = 0.2f;

    [Tooltip("Layer của các nền One-Way. Nếu để trống sẽ tự tìm layer tên 'OneWayPlatform'.")]
    [SerializeField] private LayerMask oneWayPlatformLayer;

    [Header("Main Ground Safety (Chặn rớt ở nền đất chính / vực sâu)")]
    [Tooltip("Chỉ cho phép rớt xuống khi bên dưới mảnh nền hiện tại còn có một tầng đất khác để đáp xuống.")]
    [SerializeField] private bool requireGroundBelow = true;

    [Tooltip("Khoảng cách tối đa quét xuống dưới để tìm tầng đất đáp (units).")]
    [SerializeField, Min(2f)] private float maxDropCheckDepth = 25f;

    private static readonly WaitForFixedUpdate WaitFixed = new WaitForFixedUpdate();

    private Rigidbody2D rb;
    private CapsuleCollider2D col;

    private ContactFilter2D landableGroundFilter;
    private readonly RaycastHit2D[] lowerGroundHits = new RaycastHit2D[4];
    private readonly List<Collider2D> ignoredPlatforms = new List<Collider2D>();
    #endregion

    #region Unity Lifecycle
    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        col = GetComponent<CapsuleCollider2D>();

        if (oneWayPlatformLayer.value == 0)
        {
            oneWayPlatformLayer = LayerMask.GetMask("OneWayPlatform");
        }

        LayerMask groundMask = (TryGetComponent(out PlayerJump playerJump) && playerJump.whatIsGround.value != 0)
            ? (playerJump.whatIsGround | oneWayPlatformLayer)
            : (LayerMask.GetMask("Ground", "OneWayPlatform") | oneWayPlatformLayer);

        landableGroundFilter = new ContactFilter2D();
        landableGroundFilter.SetLayerMask(groundMask);
        landableGroundFilter.useTriggers = false;
    }

    private void OnDisable()
    {
        RestoreAllPlatforms();
    }
    #endregion

    #region Execution API
    /// <summary>Kiểm tra ngay dưới chân có mảnh nền One-Way hợp lệ để rớt xuống hay không.</summary>
    public bool HasValidOneWayBelow()
    {
        return rb != null && rb.linearVelocity.y <= 0.5f && GetOneWayPlatformBelow() != null;
    }

    /// <summary>Thực hiện rớt xuyên qua nền One-Way đang đứng. Trả về true nếu bắt đầu rớt thành công.</summary>
    public bool TryDropThroughOneWay()
    {
        if (rb == null || rb.linearVelocity.y > 0.5f) return false;

        Collider2D platformBelow = GetOneWayPlatformBelow();
        if (platformBelow == null) return false;

        StartCoroutine(DropThroughRoutine(platformBelow));
        return true;
    }

    /// <summary>Ngắt đà bay và ép nhân vật lao nhanh xuống đất (gọi từ PlayerAirState).</summary>
    public void TriggerFastFall()
    {
        if (rb == null) return;
        ApplyDownwardSpeed(fastFallSpeed);
    }

    /// <summary>Cho PlayerJump và PlayerLedgeClimb hỏi xem mảnh nền này có đang tạm tắt va chạm để rớt qua không.</summary>
    public bool IsIgnoringPlatform(Collider2D targetCollider)
    {
        return targetCollider != null && ignoredPlatforms.Contains(targetCollider);
    }
    #endregion

    #region Internal Physics Helpers
    private Collider2D GetOneWayPlatformBelow()
    {
        if (col == null) return null;

        Vector2 feetPos = new Vector2(col.bounds.center.x, col.bounds.min.y + 0.05f);
        RaycastHit2D hit = Physics2D.Raycast(feetPos, Vector2.down, platformCheckDistance + 0.05f, oneWayPlatformLayer);

        if (hit.collider == null || hit.distance <= 0f || !IsValidOneWayPlatform(hit.collider))
        {
            return null;
        }

        if (requireGroundBelow && !HasLandableGroundBelow(hit.collider))
        {
            return null;
        }

        return hit.collider;
    }

    private bool IsValidOneWayPlatform(Collider2D candidate)
    {
        if (candidate == null || IsIgnoringPlatform(candidate)) return false;
        if (!candidate.usedByEffector) return false;

        PlatformEffector2D effector = candidate.GetComponentInParent<PlatformEffector2D>();
        return effector != null && effector.enabled && effector.useOneWay;
    }

    private bool HasLandableGroundBelow(Collider2D currentPlatform)
    {
        Vector2 probeOrigin = new Vector2(col.bounds.center.x, currentPlatform.bounds.min.y - 0.05f);
        int hitCount = Physics2D.Raycast(probeOrigin, Vector2.down, landableGroundFilter, lowerGroundHits, maxDropCheckDepth);

        for (int i = 0; i < hitCount; i++)
        {
            Collider2D lowerCol = lowerGroundHits[i].collider;
            if (lowerCol == null || lowerCol == currentPlatform || IsIgnoringPlatform(lowerCol))
            {
                continue;
            }

            return true;
        }

        return false;
    }

    private void ApplyDownwardSpeed(float speed)
    {
        if (rb.linearVelocity.y > -speed)
        {
            rb.linearVelocity = new Vector2(rb.linearVelocity.x, -speed);
        }
    }

    private IEnumerator DropThroughRoutine(Collider2D platformCol)
    {
        ignoredPlatforms.Add(platformCol);
        Physics2D.IgnoreCollision(col, platformCol, true);

        ApplyDownwardSpeed(dropSpeed);

        yield return WaitFixed;

        float timer = 0f;
        while (platformCol != null && col != null && col.bounds.Intersects(platformCol.bounds))
        {
            timer += Time.deltaTime;
            if (timer > 1.5f) break;
            yield return null;
        }

        if (platformCol != null && col != null)
        {
            Physics2D.IgnoreCollision(col, platformCol, false);
        }

        ignoredPlatforms.Remove(platformCol);
    }

    private void RestoreAllPlatforms()
    {
        if (col != null)
        {
            for (int i = 0; i < ignoredPlatforms.Count; i++)
            {
                if (ignoredPlatforms[i] != null)
                {
                    Physics2D.IgnoreCollision(col, ignoredPlatforms[i], false);
                }
            }
        }

        ignoredPlatforms.Clear();
    }
    #endregion
}
