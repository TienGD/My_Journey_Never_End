using UnityEngine;

/// <summary>
/// Mở rộng chuyên biệt cho Đòn Chém Trên Không (Air Attack) — hoàn toàn bổ sung mới, không sửa script cũ:
/// 1. Air-Hang: Khi vung kiếm giữa không trung lúc đang rơi, hãm nhẹ tốc độ rơi tạo nhịp treo người chém uy lực.
/// 2. Air-Bounce (Pogo): Khi chém TRÚNG mục tiêu lúc đang ở trên không, nảy nhẹ nhân vật lên để giữ thế chủ động trên không.
/// Lắng nghe hoàn toàn qua sự kiện của PlayerCombat (Observer Pattern).
/// </summary>
[DisallowMultipleComponent]
public class PlayerAirSlashController : MonoBehaviour
{
    [Header("Air-Hang (Treo người nhẹ khi vung kiếm trên không)")]
    [SerializeField] private bool enableAirHangOnSlash = true;
    [Tooltip("Vận tốc Y nâng nhẹ khi bắt đầu vung kiếm lúc đang rơi trên không (giúp đòn không chiến đầm và không bị hụt tầm).")]
    [SerializeField] private float airHangLiftVelocity = 4.5f;

    [Header("Air Hit-Bounce (Nảy lên khi chém trúng quái trên không)")]
    [SerializeField] private bool enableBounceOnAirHit = true;
    [Tooltip("Lực bật nhẹ lên trên khi đòn không chiến chém trúng mục tiêu (kiểu Hollow Knight / Messenger).")]
    [SerializeField] private float airHitBounceVelocity = 9.5f;

    private Player player;
    private PlayerCombat combat;
    private Rigidbody2D rb;
    private bool currentSwingStartedInAir;
    private bool bouncedThisSwing;

    private void Awake()
    {
        player = GetComponent<Player>();
        combat = GetComponent<PlayerCombat>();
        rb = GetComponent<Rigidbody2D>();
    }

    private void OnEnable()
    {
        if (combat == null) combat = GetComponent<PlayerCombat>();
        if (combat != null)
        {
            combat.AttackStarted += HandleAttackStarted;
            combat.TargetsHit += HandleTargetsHit;
        }
    }

    private void OnDisable()
    {
        if (combat != null)
        {
            combat.AttackStarted -= HandleAttackStarted;
            combat.TargetsHit -= HandleTargetsHit;
        }
    }

    private void HandleAttackStarted(AttackData data)
    {
        bouncedThisSwing = false;
        currentSwingStartedInAir = player != null && !player.IsGrounded;

        if (!currentSwingStartedInAir || !enableAirHangOnSlash || rb == null)
        {
            return;
        }

        // Chỉ đỡ nhẹ trục Y nếu nhân vật đang rơi xuống hoặc đứng đỉnh nhảy (không kìm hãm nếu đang bật nhảy mạnh lên trên)
        if (rb.linearVelocity.y < airHangLiftVelocity)
        {
            rb.linearVelocity = new Vector2(rb.linearVelocity.x, airHangLiftVelocity);
        }
    }

    private void HandleTargetsHit(int hitCount)
    {
        if (hitCount <= 0 || bouncedThisSwing || !enableBounceOnAirHit || rb == null || player == null)
        {
            return;
        }

        // Đang ở trên không và chém trúng mục tiêu -> nảy nhẹ lên (chỉ tác động trục Y, giữ nguyên 100% tốc độ chạy trục X)
        if (!player.IsGrounded)
        {
            bouncedThisSwing = true;
            if (rb.linearVelocity.y < airHitBounceVelocity)
            {
                rb.linearVelocity = new Vector2(rb.linearVelocity.x, airHitBounceVelocity);
            }
        }
    }
}
