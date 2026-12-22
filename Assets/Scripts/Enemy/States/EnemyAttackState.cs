using UnityEngine;

public class EnemyAttackState : EnemyState
{
    private float damageTimer;
    private float recoveryTimer;
    private float recoveryAnimSpeed;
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

        enemy.GetEffectiveAttackTiming(
            out damageTimer,
            out recoveryTimer,
            out float windupAnimSpeed,
            out recoveryAnimSpeed);
        hasDealtDamage = false;

        enemy.SetAnimatorSpeed(windupAnimSpeed);
        enemy.SetAttackingAnimation(true);
    }

    public override void Update()
    {
        base.Update();

        if (!hasDealtDamage)
        {
            damageTimer -= Time.deltaTime;

            // Đủ thời gian vung đòn và chưa gây sát thương trong lượt này -> Đánh!
            if (damageTimer <= 0f)
            {
                float overshoot = -damageTimer;
                recoveryTimer -= overshoot;

                hasDealtDamage = true;
                enemy.SetAnimatorSpeed(recoveryAnimSpeed);
                enemy.PerformAttack();
                if (stateMachine.CurrentState != this) return;
            }
        }
        else
        {
            recoveryTimer -= Time.deltaTime;
        }

        // Hết tổng thời gian đòn đánh -> Chuyển sang Cooldown
        if (hasDealtDamage && recoveryTimer <= 0f)
        {
            stateMachine.ChangeState(enemy.CooldownState);
        }
    }

    public override void Exit()
    {
        base.Exit();
        enemy.SetAttackingAnimation(false);
        enemy.ResetAnimatorSpeed();
    }
}
