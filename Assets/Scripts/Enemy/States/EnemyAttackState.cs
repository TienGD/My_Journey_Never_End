using UnityEngine;

public class EnemyAttackState : EnemyState
{
    private float attackTimer;
    private float damageTimer;
    private bool hasDealtDamage;

    public EnemyAttackState(
        Enemy enemy,
        EnemyStateMachine stateMachine)
        : base(enemy, stateMachine)
    {
    }

    public override void Enter()
    {
        base.Enter();

        attackTimer = enemy.AttackDuration;
        damageTimer = enemy.AttackDelay;
        hasDealtDamage = false;

        if (enemy.Anim.runtimeAnimatorController != null)
        {
            enemy.Anim.SetBool("isAttacking", true);
        }
    }

    public override void Update()
    {
        base.Update();

        attackTimer -= Time.deltaTime;
        damageTimer -= Time.deltaTime;

        // Đủ thời gian vung đòn và chưa gây sát thương trong lượt này -> Đánh!
        if (!hasDealtDamage && damageTimer <= 0f)
        {
            enemy.PerformAttack();
            hasDealtDamage = true;
        }

        // Hết tổng thời gian đòn đánh -> Chuyển sang Cooldown
        if (attackTimer <= 0f)
        {
            stateMachine.ChangeState(enemy.CooldownState);
        }
    }

    public override void Exit()
    {
        base.Exit();

        if (enemy.Anim.runtimeAnimatorController != null)
        {
            enemy.Anim.SetBool("isAttacking", false);
        }
    }
}
