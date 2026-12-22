/// <summary>
/// Máy trạng thái quản lý chuyển động của Player (Idle, Run, Air, Slide, Climb, Knocked, Dead).
/// </summary>
public sealed class PlayerLocomotionMachine
{
    public PlayerLocomotionState CurrentState { get; private set; }

    public string CurrentStateName => CurrentState != null ? CurrentState.StateName : "None";

    public bool AllowsAttack => CurrentState != null && CurrentState.AllowsAttack;

    public void Initialize(PlayerLocomotionState startState)
    {
        CurrentState = startState;
        CurrentState?.Enter();
    }

    public void ChangeState(PlayerLocomotionState newState)
    {
        if (newState == null || CurrentState == newState) return;

        CurrentState?.Exit();
        CurrentState = newState;
        CurrentState.Enter();
    }

    public void Tick()
    {
        CurrentState?.Tick();
    }

    public void FixedTick()
    {
        CurrentState?.FixedTick();
    }
}
