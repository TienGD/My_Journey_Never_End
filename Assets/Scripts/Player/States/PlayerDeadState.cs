using UnityEngine;

/// <summary>
/// Trạng thái tử vong khi máu về 0:
/// 1. Phát animation Knockout + văng theo KnockbackDirection.
/// 2. Lập tức phát animation Light che khuất và làm biến mất nhân vật.
/// 3. Khởi động lại màn chơi mới (kèm cờ PendingLightAppear để ánh sáng mang Player quay trở lại).
/// </summary>
public sealed class PlayerDeadState : PlayerLocomotionState
{
    private enum DeadPhase
    {
        Knockout,
        LightVanish,
        Restarting
    }

    private const float KnockoutDuration = 0.35f;
    private const float LightVanishDuration = 0.375f; // 9 frames @ 24fps

    private DeadPhase phase;
    private float phaseTimer;

    public PlayerDeadState(Player player, PlayerLocomotionMachine stateMachine)
        : base(player, stateMachine)
    {
    }

    public override string StateName => "Dead";

    public override bool AllowsAttack => false;

    public override void Enter()
    {
        player.SetDeadFlag(true);
        player.SetKnockFlags(knocked: true, canBeKnocked: false);
        player.SetVelocity(player.KnockbackDirection);
        player.Animator?.SetKnocked(true);
        player.SetFlashDimmed(true);

        phase = DeadPhase.Knockout;
        phaseTimer = KnockoutDuration;
    }

    public override void Tick()
    {
        phaseTimer -= Time.deltaTime;
        if (phaseTimer > 0f) return;

        if (phase == DeadPhase.Knockout)
        {
            phase = DeadPhase.LightVanish;
            phaseTimer = LightVanishDuration;

            player.SetFlashDimmed(false);
            player.SetPhysicsFrozenForTeleport(true);
            player.SetBodyVisualVisible(false);
            player.Animator?.PlayLightFlash();
        }
        else if (phase == DeadPhase.LightVanish)
        {
            phase = DeadPhase.Restarting;
            player.CompleteDeathAndRestart();
        }
    }

    public override void Exit()
    {
        player.Animator?.SetKnocked(false);
        player.SetPhysicsFrozenForTeleport(false);
        player.SetBodyVisualVisible(true);
        player.SetFlashDimmed(false);
    }
}
