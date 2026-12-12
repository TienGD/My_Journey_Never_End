using UnityEngine;

public class EnemyCooldownState : EnemyState
{
    private float cooldownTimer;

    public EnemyCooldownState(
        Enemy enemy,
        EnemyStateMachine stateMachine)
        : base(enemy, stateMachine)
    {
    }

    public override void Enter()
    {
        base.Enter();

        cooldownTimer = enemy.GetEffectiveAttackCooldown();
    }

    public override void Update()
    {
        base.Update();

        cooldownTimer -= Time.deltaTime;

        if (cooldownTimer <= 0)
        {
            if (enemy.DetectPlayer())
            {
                stateMachine.ChangeState(enemy.AttackState);
            }
            else
            {
                stateMachine.ChangeState(enemy.IdleState);
            }
        }
    }

    public override void Exit()
    {
        base.Exit();
    }
}