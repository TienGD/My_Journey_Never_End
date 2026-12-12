/// <summary>
/// Trạng thái đứng chờ trước khi người chơi bấm bắt đầu chạy (hoặc sau khi hồi sinh).
/// </summary>
public sealed class PlayerIdleState : PlayerLocomotionState
{
    public PlayerIdleState(Player player, PlayerLocomotionMachine stateMachine)
        : base(player, stateMachine)
    {
    }

    public override string StateName => "Idle";

    public override bool AllowsAttack => false;

    public override void Enter()
    {
        player.WallDetected = false;
    }

    public override void Tick()
    {
        if (GameUIManager.Instance != null && GameUIManager.Instance.IsBlockingRunInput)
        {
            player.Input?.ConsumeRun();
            return;
        }

        if (player.Input != null && player.Input.ConsumeRun())
        {
            player.BeginRun();
            stateMachine.ChangeState(player.IsGrounded ? player.RunState : player.AirState);
        }
    }
}
