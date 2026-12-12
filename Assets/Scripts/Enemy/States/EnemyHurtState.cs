using UnityEngine;

/// <summary>
/// Trạng thái Enemy bị thương (khi maxHealth >= 2 và chưa chết):
/// Ngắt ngay đòn đánh đang vung của quái, nháy đỏ + đẩy lùi nhẹ rồi chuyển sang Cooldown.
/// </summary>
public sealed class EnemyHurtState : EnemyState
{
    private float hurtTimer;

    public EnemyHurtState(Enemy enemy, EnemyStateMachine stateMachine)
        : base(enemy, stateMachine)
    {
    }

    public override void Enter()
    {
        base.Enter();

        hurtTimer = enemy.HurtDuration;
        enemy.SetAttackingAnimation(false);
        enemy.SetHitFlash(true);
        enemy.ApplyKnockback(enemy.LastDamageInfo.Knockback);
    }

    public override void Update()
    {
        base.Update();

        hurtTimer -= Time.deltaTime;
        if (hurtTimer <= 0f)
        {
            stateMachine.ChangeState(enemy.CooldownState);
        }
    }

    public override void Exit()
    {
        base.Exit();
        enemy.SetHitFlash(false);
    }
}
