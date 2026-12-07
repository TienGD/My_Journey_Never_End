public class EnemyIdleState : EnemyState
{
    public EnemyIdleState(
        Enemy enemy,
        EnemyStateMachine stateMachine)
        : base(enemy, stateMachine)
    {
    }

    public override void Enter()
    {
        base.Enter();
    }

    public override void Update()
    {
        base.Update();

        if (enemy.DetectPlayer())
        {
            stateMachine.ChangeState(enemy.AttackState);
        }
    }

    public override void Exit()
    {
        base.Exit();
    }
}