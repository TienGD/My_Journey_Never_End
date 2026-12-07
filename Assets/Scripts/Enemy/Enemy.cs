using UnityEngine;

[RequireComponent(typeof(Animator))]
public class Enemy : MonoBehaviour
{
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

    public Animator Anim { get; private set; }

    public float AttackDelay => attackDelay;
    public float AttackDuration => attackDuration;
    public float AttackCooldown => attackCooldown;

    #region State Machine

    public EnemyStateMachine StateMachine { get; private set; }

    public EnemyIdleState IdleState { get; private set; }
    public EnemyAttackState AttackState { get; private set; }
    public EnemyCooldownState CooldownState { get; private set; }

    #endregion

    private void Awake()
    {
        Anim = GetComponent<Animator>();
        AutoAssignReferences();

        int playerLayerIndex = LayerMask.NameToLayer("Player");
        int enemyLayerIndex = LayerMask.NameToLayer("Enemy");
        if (playerLayerIndex >= 0 && enemyLayerIndex >= 0)
        {
            Physics2D.IgnoreLayerCollision(playerLayerIndex, enemyLayerIndex, true);
        }

        StateMachine = new EnemyStateMachine();

        IdleState = new EnemyIdleState(this, StateMachine);
        AttackState = new EnemyAttackState(this, StateMachine);
        CooldownState = new EnemyCooldownState(this, StateMachine);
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
        StateMachine.Initialize(IdleState);
    }

    private void Update()
    {
        StateMachine.Update();
    }

    public bool DetectPlayer()
    {
        Vector2 position = detectionPoint != null
            ? detectionPoint.position
            : transform.position;

        return Physics2D.OverlapCircle(
            position,
            detectionRange,
            playerLayer
        ) != null;
    }

    // Kiểm tra vùng đánh và gây sát thương lên Player
    public void PerformAttack()
    {
        Vector2 position = attackPoint != null
            ? attackPoint.position
            : transform.position;

        Collider2D hitCollider = Physics2D.OverlapCircle(position, attackRange, playerLayer);

        if (hitCollider != null && hitCollider.TryGetComponent(out Player player))
        {
            player.KnockBack(attackDamage);
        }
    }

    private void OnDrawGizmosSelected()
    {
        // Vòng vàng: Phạm vi phát hiện
        Gizmos.color = Color.yellow;
        Vector3 detectPos = detectionPoint != null
            ? detectionPoint.position
            : transform.position;
        Gizmos.DrawWireSphere(detectPos, detectionRange);

        // Vòng đỏ: Phạm vi gây sát thương
        Gizmos.color = Color.red;
        Vector3 attackPos = attackPoint != null
            ? attackPoint.position
            : transform.position;
        Gizmos.DrawWireSphere(attackPos, attackRange);
    }
}
