using UnityEngine;

/// <summary>
/// Trạng thái Enemy bị hạ gục:
/// - Tắt ngay Collider2D để quái chết không thể đánh trả hay cản đường.
/// - Phát animation EnemyDie (8 frames @ 16 FPS = 0.50s), nháy đỏ 0.10s lúc mới trúng đòn rồi ẩn hình chờ Object Pool tái sử dụng.
/// - Tuyệt đối không Destroy(gameObject) vì Enemy nằm trong LevelPart của Object Pool.
/// </summary>
public sealed class EnemyDeadState : EnemyState
{
    private const float HitFlashDuration = 0.10f;
    private const float DeathAnimDuration = 0.50f; // 8 frames @ 16 FPS

    private float timer;
    private bool flashCleared;
    private bool hidden;

    public EnemyDeadState(Enemy enemy, EnemyStateMachine stateMachine)
        : base(enemy, stateMachine)
    {
    }

    public override void Enter()
    {
        base.Enter();

        timer = DeathAnimDuration;
        flashCleared = false;
        hidden = false;

        enemy.ResetAnimatorSpeed();
        enemy.SetAttackingAnimation(false);
        enemy.SetDeadAnimation(true);
        enemy.SetColliderActive(false);
        enemy.SetHitFlash(true);
        enemy.ApplyKnockback(enemy.LastDamageInfo.Knockback);

        if (GameManager.instance != null)
        {
            GameManager.instance.AddEnemyKillScore();
        }
    }

    public override void Update()
    {
        base.Update();

        if (hidden) return;

        timer -= Time.deltaTime;

        if (!flashCleared && timer <= DeathAnimDuration - HitFlashDuration)
        {
            flashCleared = true;
            enemy.SetHitFlash(false);
        }

        if (timer <= 0f)
        {
            hidden = true;
            enemy.SetHitFlash(false);
            enemy.SetVisualAndPhysicsActive(false);
        }
    }

    public override void Exit()
    {
        base.Exit();
        enemy.SetDeadAnimation(false);
        enemy.SetHitFlash(false);
    }
}
