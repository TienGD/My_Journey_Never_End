using UnityEngine;

/// <summary>
/// Trạng thái leo mép tường tự động (Ledge Climb).
/// Trong thời gian leo (0.18s), nhường toàn quyền nội suy vị trí cho PlayerLedgeClimb và tạm khoá Attack/Jump/Slide.
/// </summary>
public sealed class PlayerClimbState : PlayerLocomotionState
{
    public PlayerClimbState(Player player, PlayerLocomotionMachine stateMachine)
        : base(player, stateMachine)
    {
    }

    public override string StateName => "Climb";

    public override bool AllowsAttack => false;

    public override void Enter()
    {
        player.WallDetected = false;
    }

    public override void Tick()
    {
        if (player.LedgeClimb == null || !player.LedgeClimb.TickClimb(Time.deltaTime))
        {
            player.Jump?.CheckGround();
            stateMachine.ChangeState(player.IsRunBegun ? player.RunState : player.IdleState);
        }
    }

    public override void Exit()
    {
        if (player.LedgeClimb != null && player.LedgeClimb.IsClimbing)
        {
            player.LedgeClimb.CancelClimb();
        }
    }
}
