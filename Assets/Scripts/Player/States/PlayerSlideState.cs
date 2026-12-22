using UnityEngine;

/// <summary>
/// Trạng thái trượt (Slide): thu nhỏ Collider đi qua khe thấp, tăng tốc lướt,
/// tự động giữ tư thế trượt nếu phía trên đầu vẫn còn trần chắn.
/// </summary>
public sealed class PlayerSlideState : PlayerLocomotionState
{
    private float slideTimer;

    public PlayerSlideState(Player player, PlayerLocomotionMachine stateMachine)
        : base(player, stateMachine)
    {
    }

    public override string StateName => "Slide";

    public override bool AllowsAttack => player.AllowAttackWhileSliding;

    public override void Enter()
    {
        slideTimer = player.Slide != null ? player.Slide.SlideDuration : 0.3f;
        player.Slide?.BeginSlide();
        player.Animator?.SetSliding(true);
        player.ApplyRunningVelocity();
    }

    public override void Tick()
    {
        // 1. Kiểm tra đâm tường (dùng hộp Collider đã thu nhỏ của tư thế trượt)
        if (player.CheckWallCollision())
        {
            player.ResetSpeed();
            player.KnockBack();
            return;
        }

        // 2. Nếu đang trượt trên nền One-Way mà bấm S / vuốt xuống -> đứng dậy và rớt xuyên nền
        if (player.Input != null && player.Input.HasDropBuffered)
        {
            if (player.DropPlatform != null
                && player.DropPlatform.HasValidOneWayBelow()
                && (player.Slide == null || player.Slide.TryEndSlide()))
            {
                if (player.DropPlatform.TryDropThroughOneWay())
                {
                    player.Input.ConsumeDrop();
                    stateMachine.ChangeState(player.AirState);
                    return;
                }
            }
            else if (player.IsGrounded)
            {
                player.Input.ConsumeDrop();
            }
        }

        // 3. Đếm thời gian trượt; hết giờ và phía trên đầu không vướng trần mới đứng dậy
        slideTimer -= Time.deltaTime;
        if (slideTimer <= 0f && (player.Slide == null || player.Slide.TryEndSlide()))
        {
            stateMachine.ChangeState(player.IsGrounded ? player.RunState : player.AirState);
            return;
        }

        // 4. Tăng tốc theo mốc quãng đường
        player.UpdateSpeedMilestone();
    }

    public override void FixedTick()
    {
        if (!player.WallDetected)
        {
            player.ApplyRunningVelocity();
        }
    }

    public override void Exit()
    {
        player.Slide?.ForceEndSlide();
        player.Animator?.SetSliding(false);

        if (player.IsRunBegun && !player.IsKnocked && !player.IsDead)
        {
            player.ApplyRunningVelocity();
        }
    }
}
