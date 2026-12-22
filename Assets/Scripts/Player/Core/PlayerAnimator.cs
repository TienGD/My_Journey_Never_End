using System;
using UnityEngine;

/// <summary>
/// Facade duy nhất giao tiếp với Animator 2 Layer của Player:
/// - Layer 0 (Base Layer): điều khiển child "Body" (chân + thân + đầu).
/// - Layer 1 (Combat Layer - Override, Weight = 1): điều khiển child "ArmWeapon" (tay + kiếm).
/// Nhờ tách 2 Layer trên 2 SpriteRenderer con độc lập, nhân vật vừa chạy/nhảy vừa chém mượt mà không ngắt nhịp chân.
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(Animator))]
public class PlayerAnimator : MonoBehaviour
{
    #region Layers & Hashes (Zero GC Alloc)
    public const int LocomotionLayer = 0;
    public const int CombatLayer = 1;
    public const int VfxLayer = 2;

    private static readonly int IsRunningHash = Animator.StringToHash("isRunning");
    private static readonly int IsGroundedHash = Animator.StringToHash("isGrounded");
    private static readonly int YVelocityHash = Animator.StringToHash("yVelocity");
    private static readonly int IsSlidingHash = Animator.StringToHash("isSliding");
    private static readonly int IsAttackingHash = Animator.StringToHash("isAttacking");
    private static readonly int IsKnockedHash = Animator.StringToHash("isKnocked");

    private static readonly int BodyRunStateHash = Animator.StringToHash("Body_Run");
    private static readonly int ArmRunStateHash = Animator.StringToHash("Arm_Run");
    private static readonly int BodyJumpStateHash = Animator.StringToHash("Body_Jump");
    private static readonly int ArmJumpStateHash = Animator.StringToHash("Arm_Jump");
    private static readonly int LightFlashStateHash = Animator.StringToHash("Light_Flash");
    #endregion

    #region Animation Events (Dùng cho clip chém ở Layer 1)
    public event Action AttackHitTriggered;
    public event Action AttackEndTriggered;
    #endregion

    #region Fields & Properties
    private Animator anim;

    /// <summary>Animator gốc - chỉ dùng khi thật sự cần (debug, đọc state).</summary>
    public Animator Animator
    {
        get
        {
            EnsureAnimator();
            return anim;
        }
    }

    private bool IsReady
    {
        get
        {
            EnsureAnimator();
            return anim != null && anim.runtimeAnimatorController != null;
        }
    }
    #endregion

    #region Unity Lifecycle
    private void Awake()
    {
        EnsureAnimator();
        EnsureCombatLayerWeight();
    }
    #endregion

    #region Helpers
    public static PlayerAnimator GetOrAdd(GameObject owner)
    {
        if (owner.TryGetComponent(out PlayerAnimator playerAnimator))
        {
            return playerAnimator;
        }
        return owner.AddComponent<PlayerAnimator>();
    }

    private void EnsureAnimator()
    {
        if (anim == null)
        {
            anim = GetComponent<Animator>();
        }
    }

    private void EnsureCombatLayerWeight()
    {
        if (!IsReady) return;
        if (anim.layerCount > CombatLayer)
        {
            anim.SetLayerWeight(CombatLayer, 1f);
        }
        if (anim.layerCount > VfxLayer)
        {
            anim.SetLayerWeight(VfxLayer, 1f);
        }
    }
    #endregion

    #region Locomotion API (Đồng bộ cả Layer 0 Body & Layer 1 ArmWeapon khi không chém)
    public void SetRunning(bool value)
    {
        if (!IsReady) return;
        anim.SetBool(IsRunningHash, value);
    }

    public void SetGrounded(bool value)
    {
        if (!IsReady) return;
        anim.SetBool(IsGroundedHash, value);
    }

    public void SetYVelocity(float value)
    {
        if (!IsReady) return;
        anim.SetFloat(YVelocityHash, value);
    }

    public void SetSliding(bool value)
    {
        if (!IsReady) return;
        anim.SetBool(IsSlidingHash, value);
    }

    public void SetKnocked(bool value)
    {
        if (!IsReady) return;
        anim.SetBool(IsKnockedHash, value);
    }

    public void PlayLightFlash()
    {
        if (!IsReady || anim.layerCount <= VfxLayer) return;
        anim.Play(LightFlashStateHash, VfxLayer, 0f);
    }

    /// <summary>
    /// Kích hoạt phát ngay từ frame 0 cho cả Nhảy đơn lẫn Nhảy đôi (Double Jump).
    /// Nếu đang vung kiếm chém (isAttacking == true), chỉ phát lại chân ở Layer 0 để không ngắt đòn chém ở Layer 1.
    /// </summary>
    public void PlayJump()
    {
        if (!IsReady) return;

        anim.Play(BodyJumpStateHash, LocomotionLayer, 0f);

        if (anim.layerCount > CombatLayer && !anim.GetBool(IsAttackingHash))
        {
            anim.Play(ArmJumpStateHash, CombatLayer, 0f);
        }
    }
    #endregion

    #region Combat Layer API (Layer 1 - ArmWeapon)
    public void SetAttacking(bool value)
    {
        if (!IsReady) return;
        anim.SetBool(IsAttackingHash, value);

        // Khi vừa kết thúc đòn chém lúc đang chạy -> đồng bộ lại đúng frame nhịp chân của Body_Run để tay không lệch nhịp
        // (không đồng bộ nếu đang bị knock/dead để tránh giật về Arm_Run)
        if (!value && anim.layerCount > CombatLayer && !anim.GetBool(IsKnockedHash))
        {
            SyncArmRunPhaseWithBody();
        }
    }

    public void PlayCombatAction(int stateHash)
    {
        if (!IsReady || anim.layerCount <= CombatLayer) return;
        anim.SetBool(IsAttackingHash, true);
        anim.Play(stateHash, CombatLayer, 0f);
    }

    /// <summary>
    /// Đồng bộ pha thời gian (normalizedTime) của Arm_Run khớp 100% với Body_Run sau khi chém xong.
    /// </summary>
    public void SyncArmRunPhaseWithBody()
    {
        if (!IsReady || anim.layerCount <= CombatLayer) return;

        AnimatorStateInfo bodyState = anim.GetCurrentAnimatorStateInfo(LocomotionLayer);
        if (bodyState.shortNameHash == BodyRunStateHash)
        {
            float phase = bodyState.normalizedTime % 1f;
            anim.Play(ArmRunStateHash, CombatLayer, phase);
        }
    }

    // Các hàm nhận Animation Event gắn trực tiếp trên clip chém (Arm_Slash1, Arm_Slash2...)
    public void AnimEvent_Hit()
    {
        AttackHitTriggered?.Invoke();
    }

    public void AnimEvent_End()
    {
        AttackEndTriggered?.Invoke();
    }
    #endregion
}
