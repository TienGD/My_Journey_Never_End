/// <summary>
/// Trạng thái đang chạy trên mặt đất. Cho phép Nhảy, Trượt, Rớt xuyên nền One-Way và Tấn công.
/// </summary>
public sealed class PlayerRunState : PlayerLocomotionState
{
    public PlayerRunState(Player player, PlayerLocomotionMachine stateMachine)
        : base(player, stateMachine)
    {
    }

    public override string StateName => "Run";

    public override bool AllowsAttack => true;

    public override void Tick()
    {
        // 1. Kiểm tra đâm tường chắn trước mặt
        if (player.CheckWallCollision())
        {
            player.ResetSpeed();
            player.KnockBack();
            return;
        }

        // 2. Rời khỏi mặt đất (chạy ra khỏi mép nền) -> chuyển sang Air
        if (!player.IsGrounded)
        {
            stateMachine.ChangeState(player.AirState);
            return;
        }

        // 3. Xử lý các lệnh điều khiển trên mặt đất từ Input Buffer
        if (player.Input != null)
        {
            if (player.Input.HasJumpBuffered && player.Jump != null && player.Jump.TryJump())
            {
                player.Input.ConsumeJump();
                player.Animator?.PlayJump();
                stateMachine.ChangeState(player.AirState);
                return;
            }

            if (player.Input.HasDropBuffered)
            {
                if (player.DropPlatform != null && player.DropPlatform.TryDropThroughOneWay())
                {
                    player.Input.ConsumeDrop();
                    stateMachine.ChangeState(player.AirState);
                    return;
                }

                // Đang đứng trên nền đất chính không rớt được -> huỷ ngay buffer Drop để không treo sang frame sau
                player.Input.ConsumeDrop();
            }

            if (player.Input.HasSlideBuffered && player.Slide != null)
            {
                player.Input.ConsumeSlide();
                stateMachine.ChangeState(player.SlideState);
                return;
            }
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
}
