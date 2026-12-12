/// <summary>
/// Lớp cơ sở cho mọi trạng thái chuyển động (trục chân / thân dưới) của Player.
/// Tách độc lập với trục Combat (tay / vũ khí) để sau này nhân vật có thể vừa chạy/nhảy vừa chém
/// mà không bị ngắt animation chạy.
/// </summary>
public abstract class PlayerLocomotionState
{
    protected readonly Player player;
    protected readonly PlayerLocomotionMachine stateMachine;

    protected PlayerLocomotionState(Player player, PlayerLocomotionMachine stateMachine)
    {
        this.player = player;
        this.stateMachine = stateMachine;
    }

    /// <summary>Tên trạng thái hiển thị trên Inspector để theo dõi debug.</summary>
    public abstract string StateName { get; }

    /// <summary>Cho Combat FSM (Giai đoạn 6) hỏi trạng thái hiện tại có cho phép ra đòn hay không.</summary>
    public virtual bool AllowsAttack => false;

    public virtual void Enter() { }

    public virtual void Tick() { }

    public virtual void FixedTick() { }

    public virtual void Exit() { }
}
