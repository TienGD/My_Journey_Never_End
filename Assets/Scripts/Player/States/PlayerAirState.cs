/// <summary>
/// Trạng thái ở trên không (Nhảy, Nhảy đôi, Rơi, Lao nhanh Fast-Fall).
/// Ưu tiên kiểm tra bắt mép tường (Ledge Climb) trước kiểm tra đâm tường.
/// </summary>
public sealed class PlayerAirState : PlayerLocomotionState
{
    public PlayerAirState(Player player, PlayerLocomotionMachine stateMachine)
        : base(player, stateMachine)
    {
    }

    public override string StateName => "Air";

    public override bool AllowsAttack => true;

    public override void Tick()
    {
        // 1. Ưu tiên kiểm tra tóm mép tường trước khi kiểm tra đâm tường
        if (player.LedgeClimb != null && player.LedgeClimb.TryStartClimb())
        {
            stateMachine.ChangeState(player.ClimbState);
            return;
        }

        // 2. Kiểm tra va chạm mặt tường dựng đứng
        if (player.CheckWallCollision())
        {
            player.ResetSpeed();
            player.KnockBack();
            return;
        }

        // 3. Tiếp đất -> về lại Run (và xử lý ngay lệnh Jump/Slide đã bấm sớm trong buffer ở cùng frame tiếp đất)
        if (player.IsGrounded)
        {
            stateMachine.ChangeState(player.RunState);
            player.RunState.Tick();
            return;
        }

        // 4. Xử lý các thao tác trên không: Nhảy đôi (Double Jump) & Lao nhanh xuống đất (Fast-Fall)
        if (player.Input != null)
        {
            if (player.Input.HasJumpBuffered && player.Jump != null && player.Jump.TryJump())
            {
                player.Input.ConsumeJump();
                player.Animator?.PlayJump();
            }

            if (player.Input.HasDropBuffered && player.DropPlatform != null)
            {
                player.DropPlatform.TriggerFastFall();
                player.Input.ConsumeDrop();
            }
        }

        // 5. Tăng tốc theo mốc quãng đường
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
