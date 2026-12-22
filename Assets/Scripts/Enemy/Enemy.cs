using UnityEngine;

[RequireComponent(typeof(Animator))]
public class Enemy : MonoBehaviour, IPoolable
{
    public static readonly int IsAttackingHash = Animator.StringToHash("isAttacking");
    public static readonly int IsDeadHash = Animator.StringToHash("isDead");
    private static readonly Color HitFlashColor = new Color(1f, 0.3f, 0.3f, 0.9f);
    private static bool isLayerCollisionConfigured;

    [Header("Detection Info (Vùng phát hiện - Vàng)")]
    [SerializeField] private Transform detectionPoint;
    [SerializeField] private float detectionRange = 3.5f;
    [SerializeField] private LayerMask playerLayer;

    [Header("Attack Info (Vùng gây sát thương - Đỏ)")]
    [SerializeField] private Transform attackPoint;
    [SerializeField] private float attackRange = 1.5f;
    [SerializeField] private int attackDamage = 1;
    [SerializeField] private float attackDelay = 0.2f;    // Thời gian vung đòn trước khi trúng
    [SerializeField] private float attackDuration = 0.6f; // Tổng thời gian 1 đòn đánh
    [SerializeField] private float attackCooldown = 1f;   // Thời gian nghỉ sau khi đánh

    [Header("Speed Scaling (Tăng tốc đánh theo tốc độ Player)")]
    [Tooltip("Tự động tăng tốc độ vung kiếm, animation đánh và cooldown khi tốc độ chạy của Player tăng lên.")]
    [SerializeField] private bool scaleAttackWithPlayerSpeed = true;
    [Tooltip("Hệ số tốc độ đánh tối đa khi Player đạt maxSpeed (áp dụng cho thu đòn, cooldown và làm trần cho pha vung đòn).")]
    [SerializeField, Range(1f, 3f)] private float maxAttackSpeedMultiplier = 1.6f;
    [Tooltip("Khoảng đệm an toàn (giây) cộng thêm vào thời gian vung kiếm (windup) của Player để đảm bảo Player luôn kịp chém.")]
    [SerializeField, Range(0f, 0.15f)] private float playerSlashSafetyBuffer = 0.005f;
    [Tooltip("Giới hạn mở rộng thêm tầm phát hiện (units) khi Player chạy nhanh để Enemy ra đòn sớm hơn đúng nhịp và Player kịp quan sát vung kiếm.")]
    [SerializeField, Range(0f, 3f)] private float maxExtraDetectionLead = 1.6f;

    [Header("Hit Reaction (Phản ứng khi bị Player chém)")]
    [SerializeField] private float hurtDuration = 0.18f;

    private SpriteRenderer sr;
    private Rigidbody2D rb;
    private Collider2D col;
    private Vector3 initialLocalPosition;
    private Color baseSpriteColor = Color.white;
    private bool hasIsAttackingParam;
    private bool hasIsDeadParam;

    public Animator Anim { get; private set; }
    public EnemyHealth Health { get; private set; }
    public DamageInfo LastDamageInfo { get; private set; }

    public float AttackDelay => attackDelay;
    public float AttackDuration => attackDuration;
    public float AttackCooldown => attackCooldown;
    public float HurtDuration => hurtDuration;

    #region State Machine
    public EnemyStateMachine StateMachine { get; private set; }

    public EnemyIdleState IdleState { get; private set; }
    public EnemyAttackState AttackState { get; private set; }
    public EnemyCooldownState CooldownState { get; private set; }
    public EnemyHurtState HurtState { get; private set; }
    public EnemyDeadState DeadState { get; private set; }
    #endregion

    private void Awake()
    {
        Anim = GetComponent<Animator>();
        sr = GetComponent<SpriteRenderer>();
        rb = GetComponent<Rigidbody2D>();
        col = GetComponent<Collider2D>();

        initialLocalPosition = transform.localPosition;
        if (sr != null)
        {
            baseSpriteColor = sr.color;
        }

        // Tự động đảm bảo Enemy luôn có EnemyHealth ngay trong Awake (trước khi LevelGenerator quét IPoolable)
        Health = TryGetComponent(out EnemyHealth existingHealth)
            ? existingHealth
            : gameObject.AddComponent<EnemyHealth>();

        CacheAnimatorParameterAvailability();
        AutoAssignReferences();
        ConfigureLayerCollisionOnce();

        StateMachine = new EnemyStateMachine();
        IdleState = new EnemyIdleState(this, StateMachine);
        AttackState = new EnemyAttackState(this, StateMachine);
        CooldownState = new EnemyCooldownState(this, StateMachine);
        HurtState = new EnemyHurtState(this, StateMachine);
        DeadState = new EnemyDeadState(this, StateMachine);
    }

    private void OnEnable()
    {
        if (Health != null)
        {
            Health.Damaged += HandleDamaged;
            Health.Died += HandleDied;
        }
    }

    private void OnDisable()
    {
        if (Health != null)
        {
            Health.Damaged -= HandleDamaged;
            Health.Died -= HandleDied;
        }
    }

    private static void ConfigureLayerCollisionOnce()
    {
        if (isLayerCollisionConfigured) return;

        int playerLayerIndex = LayerMask.NameToLayer("Player");
        int enemyLayerIndex = LayerMask.NameToLayer("Enemy");
        if (playerLayerIndex >= 0 && enemyLayerIndex >= 0)
        {
            Physics2D.IgnoreLayerCollision(playerLayerIndex, enemyLayerIndex, true);
        }

        isLayerCollisionConfigured = true;
    }

    private void CacheAnimatorParameterAvailability()
    {
        hasIsAttackingParam = false;
        hasIsDeadParam = false;
        if (Anim == null || Anim.runtimeAnimatorController == null) return;

        AnimatorControllerParameter[] parameters = Anim.parameters;
        for (int i = 0; i < parameters.Length; i++)
        {
            if (parameters[i].nameHash == IsAttackingHash)
            {
                hasIsAttackingParam = true;
            }
            else if (parameters[i].nameHash == IsDeadHash)
            {
                hasIsDeadParam = true;
            }
        }
    }

    private void OnValidate()
    {
        AutoAssignReferences();
    }

    private void AutoAssignReferences()
    {
        if (detectionPoint == null)
        {
            detectionPoint = transform.Find("DetectionPoint");
        }

        if (attackPoint == null)
        {
            attackPoint = transform.Find("AttackPoint");
        }

        if (playerLayer.value == 0)
        {
            playerLayer = LayerMask.GetMask("Player");
        }
    }

    private void Start()
    {
        if (StateMachine.CurrentState == null)
        {
            StateMachine.Initialize(IdleState);
        }
    }

    public void OnSpawnFromPool()
    {
        if (StateMachine == null) return;

        transform.localPosition = initialLocalPosition;
        Health?.ResetHealth();

        SetVisualAndPhysicsActive(true);
        SetColliderActive(true);
        SetHitFlash(false);
        SetDeadAnimation(false);
        SetAttackingAnimation(false);
        ResetAnimatorSpeed();

        StateMachine.Initialize(IdleState);
    }

    private void Update()
    {
        StateMachine.Update();
    }

    #region Combat & Hit Reaction Helpers
    private void HandleDamaged(DamageInfo info)
    {
        LastDamageInfo = info;
        StateMachine.ChangeState(HurtState);
    }

    private void HandleDied(DamageInfo info)
    {
        LastDamageInfo = info;
        StateMachine.ChangeState(DeadState);
    }

    public bool DetectPlayer()
    {
        if (Health != null && !Health.IsAlive) return false;

        Vector2 position = detectionPoint != null
            ? (Vector2)detectionPoint.position
            : (Vector2)transform.position;

        float effectiveDetectionRange = GetEffectiveDetectionRange();

        // Cắt sớm (Off-screen Culling): Bỏ qua truy vấn vật lý OverlapCircle khi Player còn ở rất xa quái vật
        if (Player.Instance != null)
        {
            Vector2 playerPos = Player.Instance.transform.position;
            float maxCheckDist = effectiveDetectionRange + 2f;
            if ((playerPos - position).sqrMagnitude > maxCheckDist * maxCheckDist)
            {
                return false;
            }
        }

        return Physics2D.OverlapCircle(position, effectiveDetectionRange, playerLayer) != null;
    }

    /// <summary>
    /// Tính hệ số tốc độ đánh theo tốc độ hiện tại của Player:
    /// - recoverySpeedMultiplier tăng mượt theo tiến độ tăng tốc của Player (tối đa maxAttackSpeedMultiplier).
    /// - windupSpeedMultiplier bị chặn trần động theo PlayerCombat.CurrentAttackWindup + playerSlashSafetyBuffer
    ///   để thời gian vung đòn của Enemy không bao giờ nhanh hơn thời gian Player kịp vung kiếm chém.
    /// </summary>
    public void GetAttackSpeedMultipliers(out float windupSpeedMultiplier, out float recoverySpeedMultiplier)
    {
        windupSpeedMultiplier = 1f;
        recoverySpeedMultiplier = 1f;

        if (!scaleAttackWithPlayerSpeed || Player.Instance == null)
        {
            return;
        }

        float speedRatio = Player.Instance.SpeedScaleRatio;
        if (speedRatio <= 1.0001f)
        {
            return;
        }

        float clampedMaxMult = Mathf.Max(1f, maxAttackSpeedMultiplier);
        float progress = Player.Instance.MaxSpeed > Player.Instance.DefaultSpeed + 0.001f
            ? Player.Instance.SpeedProgress01
            : Mathf.Clamp01(speedRatio - 1f);

        recoverySpeedMultiplier = Mathf.Lerp(1f, clampedMaxMult, progress);

        float playerWindup = Player.Instance.Combat != null
            ? Player.Instance.Combat.CurrentAttackWindup
            : 0.167f;

        // Trần công bằng cho pha vung đòn: đảm bảo effectiveAttackDelay >= playerWindup + buffer (không làm chậm hơn attackDelay gốc)
        float minSafeAttackDelay = Mathf.Min(attackDelay, playerWindup + Mathf.Max(0f, playerSlashSafetyBuffer));
        float fairMaxWindupMultiplier = minSafeAttackDelay > 0.001f
            ? Mathf.Max(1f, attackDelay / minSafeAttackDelay)
            : 1f;

        float targetMaxWindupMultiplier = Mathf.Min(clampedMaxMult, fairMaxWindupMultiplier);
        windupSpeedMultiplier = Mathf.Lerp(1f, targetMaxWindupMultiplier, progress);
    }

    /// <summary>
    /// Trả về thời gian vung đòn, thời gian thu đòn và tốc độ Animator tương ứng để Frame 4 luôn trùng khớp thời điểm PerformAttack().
    /// </summary>
    public void GetEffectiveAttackTiming(
        out float effectiveDelay,
        out float effectiveRecovery,
        out float windupAnimSpeed,
        out float recoveryAnimSpeed)
    {
        GetAttackSpeedMultipliers(out windupAnimSpeed, out recoveryAnimSpeed);

        float baseDelay = Mathf.Max(0f, attackDelay);
        float baseRecovery = Mathf.Max(0f, attackDuration - baseDelay);

        effectiveDelay = baseDelay / windupAnimSpeed;
        effectiveRecovery = baseRecovery / recoveryAnimSpeed;
    }

    public float GetEffectiveAttackCooldown()
    {
        GetAttackSpeedMultipliers(out _, out float recoverySpeedMultiplier);
        return Mathf.Max(0f, attackCooldown) / recoverySpeedMultiplier;
    }

    /// <summary>
    /// Mở rộng tầm phát hiện bù theo quãng đường Player chạy được trong pha vung đòn khi tăng tốc,
    /// giúp Enemy ra đòn đúng nhịp đón đầu và Player có đủ khoảng trống quan sát + vung kiếm chém.
    /// </summary>
    public float GetEffectiveDetectionRange()
    {
        if (!scaleAttackWithPlayerSpeed || maxExtraDetectionLead <= 0f || Player.Instance == null)
        {
            return detectionRange;
        }

        if (Player.Instance.SpeedScaleRatio <= 1.0001f)
        {
            return detectionRange;
        }

        GetAttackSpeedMultipliers(out float windupSpeedMultiplier, out _);
        float effectiveDelay = Mathf.Max(0f, attackDelay) / windupSpeedMultiplier;

        float baseTravelDuringWindup = Player.Instance.DefaultSpeed * Mathf.Max(0f, attackDelay);
        float currentTravelDuringWindup = Player.Instance.MoveSpeed * effectiveDelay;
        float extraLead = Mathf.Clamp(currentTravelDuringWindup - baseTravelDuringWindup, 0f, maxExtraDetectionLead);

        return detectionRange + extraLead;
    }

    public void SetAnimatorSpeed(float speed)
    {
        if (Anim != null)
        {
            Anim.speed = Mathf.Max(0.01f, speed);
        }
    }

    public void ResetAnimatorSpeed()
    {
        if (Anim != null)
        {
            Anim.speed = 1f;
        }
    }

    // Kiểm tra vùng đánh và gây sát thương lên Player thông qua giao diện IDamageable chung
    public void PerformAttack()
    {
        if (Health != null && !Health.IsAlive) return;

        Vector2 position = attackPoint != null
            ? (Vector2)attackPoint.position
            : (Vector2)transform.position;

        Collider2D hitCollider = Physics2D.OverlapCircle(position, attackRange, playerLayer);
        if (hitCollider == null) return;

        if (hitCollider.TryGetComponent(out IDamageable damageable))
        {
            DamageInfo info = new DamageInfo(attackDamage, Vector2.zero, hitCollider.ClosestPoint(position), gameObject);
            damageable.TakeDamage(in info);
        }
        else if (hitCollider.TryGetComponent(out Player player))
        {
            player.KnockBack(attackDamage);
        }
    }

    public void SetAttackingAnimation(bool value)
    {
        if (hasIsAttackingParam && Anim != null && Anim.runtimeAnimatorController != null)
        {
            Anim.SetBool(IsAttackingHash, value);
        }
    }

    public void SetDeadAnimation(bool value)
    {
        if (hasIsDeadParam && Anim != null && Anim.runtimeAnimatorController != null)
        {
            Anim.SetBool(IsDeadHash, value);
        }
    }

    public void SetHitFlash(bool active)
    {
        if (sr == null) return;
        sr.color = active ? HitFlashColor : baseSpriteColor;
    }

    public void ApplyKnockback(Vector2 knockback)
    {
        if (rb == null || !rb.simulated) return;
        if (knockback.sqrMagnitude > 0.001f)
        {
            rb.linearVelocity = knockback;
        }
    }

    public void SetColliderActive(bool active)
    {
        if (col != null)
        {
            col.enabled = active;
        }
    }

    public void SetVisualAndPhysicsActive(bool active)
    {
        if (sr != null)
        {
            sr.enabled = active;
        }

        if (rb != null)
        {
            if (active)
            {
                rb.simulated = true;
                rb.linearVelocity = Vector2.zero;
            }
            else
            {
                rb.linearVelocity = Vector2.zero;
                rb.simulated = false;
            }
        }
    }
    #endregion

    private void OnDrawGizmosSelected()
    {
        Vector3 detectPos = detectionPoint != null
            ? detectionPoint.position
            : transform.position;

        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(detectPos, detectionRange);

        if (Application.isPlaying && scaleAttackWithPlayerSpeed)
        {
            float effectiveDetect = GetEffectiveDetectionRange();
            if (effectiveDetect > detectionRange + 0.01f)
            {
                Gizmos.color = new Color(1f, 0.65f, 0f, 0.8f);
                Gizmos.DrawWireSphere(detectPos, effectiveDetect);
            }
        }

        Gizmos.color = Color.red;
        Vector3 attackPos = attackPoint != null
            ? attackPoint.position
            : transform.position;
        Gizmos.DrawWireSphere(attackPos, attackRange);
    }
}
