using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Hệ thống chiến đấu song song (Combat FSM) của Player:
/// - Các pha: Ready -> Windup -> Active (quét Hitbox nhiều frame) -> Recovery -> Ready.
/// - Hoàn toàn độc lập với vận tốc chạy và Locomotion Layer 0: nhấn phím J vừa chạy/nhảy vừa chém mượt, không khựng bước chạy.
/// - Chưa cần có clip animation đánh vẫn hoạt động đầy đủ (hiển thị vùng chém qua Gizmos + phản ứng trúng đòn trên Enemy).
/// </summary>
[DisallowMultipleComponent]
public class PlayerCombat : MonoBehaviour
{
    public enum CombatPhase
    {
        Ready,
        Windup,
        Active,
        Recovery
    }

    #region Serialized Fields
    [Header("Combat State (Debug)")]
    [SerializeField] private CombatPhase currentPhase = CombatPhase.Ready;

    [Header("Attack Configuration")]
    [Tooltip("Cấu hình đòn chém trên mặt đất (nếu để trống sẽ tự dùng thông số mặc định).")]
    [SerializeField] private AttackData groundAttack;
    [Tooltip("Cấu hình đòn chém trên không (nếu để trống sẽ dùng chung groundAttack).")]
    [SerializeField] private AttackData airAttack;

    [Header("Hitbox & Target Layers")]
    [Tooltip("Tâm vùng chém (tự động tìm object con 'AttackPoint' dưới Player).")]
    [SerializeField] private Transform attackPoint;
    [Tooltip("Layer các mục tiêu có thể bị chém trúng (mặc định là Layer 'Enemy').")]
    [SerializeField] private LayerMask hittableLayers;

    [Header("Air Slash & Debug")]
    [Tooltip("Số lần chém tối đa trong một lượt nhảy trên không (hồi lại ngay khi chạm đất).")]
    [SerializeField, Min(1)] private int maxAirAttacksPerJump = 1;
    [SerializeField] private bool showHitboxGizmosAlways = true;
    [SerializeField] private bool logCombatDebug = true;
    #endregion

    #region Events & Runtime State (Zero GC Alloc)
    public event Action<AttackData> AttackStarted;
    public event Action<int> TargetsHit;

    private readonly Collider2D[] hitBuffer = new Collider2D[8];
    private readonly HashSet<IDamageable> hitTargetsThisSwing = new HashSet<IDamageable>();

    private ContactFilter2D hitFilter;
    private Player player;
    private Rigidbody2D rb;
    private AttackData fallbackAttack;
    private AttackData activeAttack;

    private float phaseTimer;
    private int airAttacksUsed;
    private bool comboQueued;
    #endregion

    #region Properties
    public CombatPhase CurrentPhase => currentPhase;
    public bool IsAttacking => currentPhase != CombatPhase.Ready;

    /// <summary>
    /// Thời gian vung kiếm tối thiểu (windup) để Player kích hoạt hitbox chém trong trạng thái hiện tại (mặt đất hoặc trên không).
    /// Dùng để Enemy giới hạn tốc độ đánh công bằng, đảm bảo Player luôn kịp vung kiếm phản đòn.
    /// </summary>
    public float CurrentAttackWindup
    {
        get
        {
            bool inAir = player != null && !player.IsGrounded;
            AttackData data = ChooseAttackData(inAir);
            return data != null ? Mathf.Max(0f, data.windupDuration) : 0.167f;
        }
    }
    #endregion

    #region Unity Lifecycle
    private void Awake()
    {
        player = GetComponent<Player>();
        rb = GetComponent<Rigidbody2D>();

        AutoAssignReferences();

        hitFilter = new ContactFilter2D();
        hitFilter.SetLayerMask(hittableLayers);
        hitFilter.useTriggers = true;

        if (groundAttack == null)
        {
            fallbackAttack = AttackData.CreateRuntimeDefault();
        }
    }

    private void OnEnable()
    {
        if (player != null && player.Animator != null)
        {
            player.Animator.AttackHitTriggered += HandleAnimEventHit;
            player.Animator.AttackEndTriggered += HandleAnimEventEnd;
        }
    }

    private void OnDisable()
    {
        if (player != null && player.Animator != null)
        {
            player.Animator.AttackHitTriggered -= HandleAnimEventHit;
            player.Animator.AttackEndTriggered -= HandleAnimEventEnd;
        }

        Interrupt();
    }

    private void OnValidate()
    {
        AutoAssignReferences();
    }

    private void AutoAssignReferences()
    {
        if (attackPoint == null)
        {
            attackPoint = transform.Find("AttackPoint");
        }

        if (hittableLayers.value == 0)
        {
            hittableLayers = LayerMask.GetMask("Enemy");
        }
    }
    #endregion

    #region Main Combat Loop (Được gọi từ Player.Update)
    public void TickCombat(float deltaTime)
    {
        if (player == null) return;

        if (player.IsGrounded)
        {
            airAttacksUsed = 0;
        }

        if (currentPhase == CombatPhase.Ready)
        {
            TryStartAttackFromInput();
            return;
        }

        // Ghi nhận bấm J nối đòn Combo trong pha Active / Recovery (sẵn sàng cho Giai đoạn 7)
        if (activeAttack != null
            && activeAttack.nextCombo != null
            && (currentPhase == CombatPhase.Active || currentPhase == CombatPhase.Recovery)
            && player.Input != null
            && player.Input.HasAttackBuffered)
        {
            player.Input.ConsumeAttack();
            comboQueued = true;
        }

        TickActiveSwing(deltaTime);
    }

    private void TryStartAttackFromInput()
    {
        if (player.Input == null || !player.Input.HasAttackBuffered) return;
        if (!player.AllowsAttack) return;

        bool inAir = !player.IsGrounded;
        if (inAir && airAttacksUsed >= maxAirAttacksPerJump)
        {
            return;
        }

        AttackData chosen = ChooseAttackData(inAir);
        if (chosen == null) return;
        if (inAir && !chosen.allowInAir) return;

        player.Input.ConsumeAttack();
        if (inAir)
        {
            airAttacksUsed++;
        }

        BeginAttack(chosen);
    }

    private AttackData ChooseAttackData(bool inAir)
    {
        if (inAir && airAttack != null)
        {
            return airAttack;
        }

        return groundAttack != null ? groundAttack : fallbackAttack;
    }

    private void BeginAttack(AttackData data)
    {
        activeAttack = data;
        comboQueued = false;
        hitTargetsThisSwing.Clear();
        hitFilter.SetLayerMask(hittableLayers);

        // Chỉ phát animation ở Layer 1 khi AttackData đã cấu hình tên state (hiện chưa cần animation thì giữ nguyên dáng tay chạy)
        if (data.HasAnimation && player.Animator != null)
        {
            player.Animator.PlayCombatAction(data.AnimHash);
        }

        AttackStarted?.Invoke(data);

        if (logCombatDebug)
        {
            Debug.Log($"[PlayerCombat] Bấm J vung đòn '{data.name}' (State chân hiện tại: {player.Locomotion.CurrentStateName})");
        }

        if (data.windupDuration <= 0.001f)
        {
            EnterActivePhase();
        }
        else
        {
            currentPhase = CombatPhase.Windup;
            phaseTimer = data.windupDuration;
        }
    }

    private void TickActiveSwing(float deltaTime)
    {
        if (activeAttack == null)
        {
            FinishAttack();
            return;
        }

        phaseTimer -= deltaTime;

        switch (currentPhase)
        {
            case CombatPhase.Windup:
                if (phaseTimer <= 0f)
                {
                    EnterActivePhase();
                }
                break;

            case CombatPhase.Active:
                PerformHitboxScan(deltaTime);
                if (phaseTimer <= 0f)
                {
                    currentPhase = CombatPhase.Recovery;
                    phaseTimer = activeAttack.recoveryDuration;
                }
                break;

            case CombatPhase.Recovery:
                if (phaseTimer <= 0f)
                {
                    if (comboQueued && activeAttack.nextCombo != null && player.AllowsAttack)
                    {
                        BeginAttack(activeAttack.nextCombo);
                    }
                    else
                    {
                        FinishAttack();
                    }
                }
                break;
        }
    }

    private void EnterActivePhase()
    {
        currentPhase = CombatPhase.Active;
        phaseTimer = activeAttack.activeDuration;
        PerformHitboxScan(Time.deltaTime);
    }

    private void PerformHitboxScan(float deltaTime)
    {
        if (activeAttack == null) return;

        GetWorldHitbox(activeAttack, deltaTime, out Vector2 center, out Vector2 size);

        int hits = HitboxUtility.OverlapBoxAndDealDamage(
            center,
            size,
            hitFilter,
            hitBuffer,
            hitTargetsThisSwing,
            activeAttack.damage,
            activeAttack.knockback,
            gameObject);

        if (hits > 0)
        {
            if (logCombatDebug)
            {
                Debug.Log($"[PlayerCombat] Chém trúng {hits} mục tiêu! (Sát thương: {activeAttack.damage})");
            }
            TargetsHit?.Invoke(hits);
        }
    }

    /// <summary>Ngắt đòn chém ngay lập tức (khi Player bị đâm tường, bị quái đánh văng hoặc chết).</summary>
    public void Interrupt()
    {
        if (currentPhase == CombatPhase.Ready && activeAttack == null) return;
        FinishAttack();
    }

    private void FinishAttack()
    {
        bool hadAnim = activeAttack != null && activeAttack.HasAnimation;
        activeAttack = null;
        comboQueued = false;
        phaseTimer = 0f;
        currentPhase = CombatPhase.Ready;
        hitTargetsThisSwing.Clear();

        if (hadAnim && player != null && player.Animator != null)
        {
            player.Animator.SetAttacking(false);
        }
    }
    #endregion

    #region Animation Event Callbacks (Sẵn sàng khi gắn clip chém sau này)
    private void HandleAnimEventHit()
    {
        if (currentPhase == CombatPhase.Windup && activeAttack != null)
        {
            EnterActivePhase();
        }
    }

    private void HandleAnimEventEnd()
    {
        if (IsAttacking)
        {
            FinishAttack();
        }
    }
    #endregion

    #region Hitbox Geometry & Gizmos
    private void GetWorldHitbox(AttackData data, float deltaTime, out Vector2 center, out Vector2 size)
    {
        Vector2 origin = attackPoint != null
            ? (Vector2)attackPoint.position
            : (Vector2)transform.position + new Vector2(1.6f, 1.5f);

        float extraForwardSweep = 0f;
        if (data.compensateRunSpeed && rb != null && rb.linearVelocity.x > 0f)
        {
            extraForwardSweep = rb.linearVelocity.x * Mathf.Max(0f, deltaTime);
        }

        size = new Vector2(data.hitboxSize.x + extraForwardSweep, data.hitboxSize.y);
        center = origin + data.hitboxOffset + new Vector2(extraForwardSweep * 0.5f, 0f);
    }

    private void OnDrawGizmos()
    {
        if (!showHitboxGizmosAlways && !IsAttacking) return;
        DrawHitboxGizmo();
    }

    private void OnDrawGizmosSelected()
    {
        if (!showHitboxGizmosAlways && !IsAttacking)
        {
            DrawHitboxGizmo();
        }
    }

    private void DrawHitboxGizmo()
    {
        AttackData preview = activeAttack != null
            ? activeAttack
            : (groundAttack != null ? groundAttack : fallbackAttack);

        Vector2 offset = preview != null ? preview.hitboxOffset : new Vector2(0.7f, 0.1f);
        Vector2 boxSize = preview != null ? preview.hitboxSize : new Vector2(2.4f, 2.4f);

        Transform ap = attackPoint != null ? attackPoint : transform.Find("AttackPoint");
        Vector2 origin = ap != null ? (Vector2)ap.position : (Vector2)transform.position + new Vector2(1.6f, 1.5f);
        Vector2 boxCenter = origin + offset;

        switch (currentPhase)
        {
            case CombatPhase.Windup:
                Gizmos.color = new Color(1f, 0.55f, 0f, 0.95f);
                break;
            case CombatPhase.Active:
                Gizmos.color = new Color(1f, 0.1f, 0.1f, 1f);
                Gizmos.DrawCube(boxCenter, boxSize * 0.98f); // Tô đặc nổi bật ngay khoảnh khắc kiếm đang chém Active!
                break;
            case CombatPhase.Recovery:
                Gizmos.color = Color.cyan;
                break;
            default:
                Gizmos.color = new Color(1f, 0.9f, 0.1f, 0.45f);
                break;
        }

        Gizmos.DrawWireCube(boxCenter, boxSize);
    }
    #endregion
}
