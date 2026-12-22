using UnityEngine;

/// <summary>
/// Trạng thái bị đánh văng (Knockout -> Light biến mất -> Dịch chuyển về StartPoint + Light xuất hiện -> Nhấp nháy bất tử -> Tự chạy tiếp).
/// Zero GC Alloc.
/// </summary>
public sealed class PlayerKnockedState : PlayerLocomotionState
{
    private enum KnockPhase
    {
        Knockout,
        LightVanish,
        LightAppear,
        InvincibleFlash
    }

    private const float KnockoutDuration = 0.35f;
    private const float LightFlashDuration = 0.375f; // 9 frames @ 24fps
    private const float LightCoverRevealDelay = 0.045f; // Giữ nhân vật ẩn qua frame đầu tiên của Light1 để ánh sáng che khuất hoàn toàn

    private static readonly float[] FlashDurations = { 0.1f, 0.1f, 0.25f, 0.25f, 0.35f, 0.3f };

    private KnockPhase phase;
    private int flashStep;
    private float phaseTimer;
    private float revealTimer;
    private bool revealedAfterAppear;

    public PlayerKnockedState(Player player, PlayerLocomotionMachine stateMachine)
        : base(player, stateMachine)
    {
    }

    public override string StateName => "Knocked";

    public override bool AllowsAttack => false;

    public override void Enter()
    {
        player.SetKnockFlags(knocked: true, canBeKnocked: false);
        player.SetVelocity(player.KnockbackDirection);
        player.Animator?.SetKnocked(true);
        player.SetFlashDimmed(true);

        phase = KnockPhase.Knockout;
        phaseTimer = KnockoutDuration;
        flashStep = 0;
        revealedAfterAppear = true;
    }

    public override void Tick()
    {
        float dt = Time.deltaTime;

        switch (phase)
        {
            case KnockPhase.Knockout:
                phaseTimer -= dt;
                if (phaseTimer <= 0f)
                {
                    EnterLightVanish();
                }
                break;

            case KnockPhase.LightVanish:
                phaseTimer -= dt;
                if (phaseTimer <= 0f)
                {
                    EnterTeleportAndLightAppear();
                }
                break;

            case KnockPhase.LightAppear:
                if (!revealedAfterAppear)
                {
                    revealTimer -= dt;
                    if (revealTimer <= 0f)
                    {
                        revealedAfterAppear = true;
                        player.SetBodyVisualVisible(true);
                    }
                }

                phaseTimer -= dt;
                if (phaseTimer <= 0f)
                {
                    EnterInvincibleFlash();
                }
                break;

            case KnockPhase.InvincibleFlash:
                TickInvincibleFlash(dt);
                break;
        }
    }

    private void EnterLightVanish()
    {
        phase = KnockPhase.LightVanish;
        phaseTimer = LightFlashDuration;

        player.SetFlashDimmed(false);
        player.SetPhysicsFrozenForTeleport(true);
        player.SetBodyVisualVisible(false);
        player.Animator?.PlayLightFlash();
    }

    private void EnterTeleportAndLightAppear()
    {
        phase = KnockPhase.LightAppear;
        phaseTimer = LightFlashDuration;
        revealTimer = LightCoverRevealDelay;
        revealedAfterAppear = false;

        player.TeleportToLevelStartPoint();
        player.SetBodyVisualVisible(false);
        player.Animator?.SetRunning(false);
        player.Animator?.SetKnocked(false);
        player.Animator?.PlayLightFlash();
    }

    private void EnterInvincibleFlash()
    {
        phase = KnockPhase.InvincibleFlash;

        player.SetBodyVisualVisible(true);
        player.SetPhysicsFrozenForTeleport(false);

        flashStep = 0;
        phaseTimer = FlashDurations[0];
        player.SetFlashDimmed(true);
    }

    private void TickInvincibleFlash(float dt)
    {
        phaseTimer -= dt;
        if (phaseTimer > 0f) return;

        flashStep++;
        if (flashStep < FlashDurations.Length)
        {
            phaseTimer = FlashDurations[flashStep];
            // Các bước chẵn (0, 2, 4) làm mờ alpha 0.5; các bước lẻ (1, 3, 5) trả về màu gốc
            player.SetFlashDimmed((flashStep & 1) == 0);
            return;
        }

        // Hoàn tất chuỗi nhấp nháy bất tử -> tự động chạy tiếp
        player.WallDetected = false;
        player.SetKnockFlags(knocked: false, canBeKnocked: true);
        player.SetFlashDimmed(false);

        if (!player.IsRunBegun)
        {
            stateMachine.ChangeState(player.IdleState);
        }
        else if (player.IsGrounded)
        {
            stateMachine.ChangeState(player.RunState);
        }
        else
        {
            stateMachine.ChangeState(player.AirState);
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
