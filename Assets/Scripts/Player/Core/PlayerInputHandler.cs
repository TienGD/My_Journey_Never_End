using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Trung tâm xử lý toàn bộ Input và cử chỉ cảm ứng (Tap / Swipe) của Player.
/// - Mọi phím bấm và cử chỉ vuốt được gom về một chỗ duy nhất để tránh xung đột:
///   + Chạm nhanh (Tap) / Phím Space: Nhảy
///   + Kéo sang phải (Swipe Right) / Phím Shift: Trượt (Slide)
///   + Kéo xuống dưới (Swipe Down) / Phím S, Mũi tên xuống: Rớt xuyên nền One-Way / Lao nhanh xuống (Fast-Fall)
///   + Phím J / Tay cầm / Nút UI trên màn hình: Tấn công (Attack)
/// - Mỗi hành động đều có bộ đệm thời gian (Input Buffer) giúp lệnh bấm sớm trước khi chạm đất / hết trượt
///   vẫn được ghi nhận mượt mà và Zero GC Alloc.
/// </summary>
[DisallowMultipleComponent]
[DefaultExecutionOrder(-100)]
public class PlayerInputHandler : MonoBehaviour
{
    #region Serialized Fields
    [Header("Input Buffer Settings")]
    [Tooltip("Thời gian lưu tạm lệnh bấm sớm (giây). Ví dụ bấm nhảy trước khi chạm đất 0.12s vẫn tự nhảy ngay khi tiếp đất.")]
    [SerializeField, Range(0.05f, 0.3f)] private float bufferDuration = 0.12f;

    [Header("Gameplay Input Actions")]
    [SerializeField] private InputAction runAction;
    [SerializeField] private InputAction jumpAction;
    [SerializeField] private InputAction slideAction;
    [SerializeField] private InputAction dropAction;
    [SerializeField] private InputAction attackAction;

    [Header("Swipe Gesture Settings (Mobile / Pointer)")]
    [Tooltip("Tuỳ chọn: Kéo thả Action SwipeDelta vào đây. Nếu để trống sẽ tự nhận diện trực tiếp từ Pointer/Touch.")]
    [SerializeField] private InputActionReference swipeAction;
    [Tooltip("Quãng đường vuốt tối thiểu (pixel) để tính là một cú vuốt (lọc nhiễu chạm nhẹ).")]
    [SerializeField, Min(5f)] private float swipeThreshold = 25.6f;
    [Tooltip("Bật/tắt kéo sang phải để Trượt (Slide).")]
    [SerializeField] private bool swipeRightToSlide = true;
    [Tooltip("Bật/tắt kéo xuống dưới để Rớt nền One-Way / Lao nhanh (Drop / Fast-Fall).")]
    [SerializeField] private bool swipeDownToDrop = true;
    #endregion

    #region Private Runtime State (Zero GC Alloc)
    private bool runPressedThisFrame;
    private float jumpBufferTimer;
    private float slideBufferTimer;
    private float dropBufferTimer;
    private float attackBufferTimer;

    private Vector2 pointerDownPos;
    private bool isPointerHeld;
    private bool swipedDuringCurrentPress;
    #endregion

    #region Public Buffer Queries
    /// <summary>Phím bắt đầu chạy vừa được nhấn trong frame này.</summary>
    public bool RunPressedThisFrame => runPressedThisFrame;

    /// <summary>Đang có lệnh Nhảy trong hàng đợi buffer.</summary>
    public bool HasJumpBuffered => jumpBufferTimer > 0f;

    /// <summary>Đang có lệnh Rớt xuyên nền / Fast-Fall (phím S/Xuống hoặc Kéo xuống) trong buffer.</summary>
    public bool HasDropBuffered => dropBufferTimer > 0f;

    /// <summary>Đang có lệnh Trượt (phím Shift hoặc Kéo sang phải) trong buffer.</summary>
    public bool HasSlideBuffered => slideBufferTimer > 0f;

    /// <summary>Đang có lệnh Tấn công (phím J / nút UI) trong buffer.</summary>
    public bool HasAttackBuffered => attackBufferTimer > 0f;

    public float BufferDuration => bufferDuration;
    #endregion

    #region Unity Lifecycle
    private void Reset()
    {
        EnsureDefaultBindings();
    }

    private void Awake()
    {
        EnsureDefaultBindings();
    }

    private void OnEnable()
    {
        runAction?.Enable();
        jumpAction?.Enable();
        slideAction?.Enable();
        dropAction?.Enable();
        attackAction?.Enable();

        if (swipeAction != null && swipeAction.action != null)
        {
            swipeAction.action.Enable();
            swipeAction.action.performed += OnSwipeActionPerformed;
        }
    }

    private void OnDisable()
    {
        runAction?.Disable();
        jumpAction?.Disable();
        slideAction?.Disable();
        dropAction?.Disable();
        attackAction?.Disable();

        if (swipeAction != null && swipeAction.action != null)
        {
            swipeAction.action.performed -= OnSwipeActionPerformed;
            swipeAction.action.Disable();
        }

        ClearAllBuffers();
        isPointerHeld = false;
        swipedDuringCurrentPress = false;
    }

    private void Update()
    {
        TickBufferTimers(Time.deltaTime);
        CheckPointerSwipe();
        ReadButtonActions();
    }
    #endregion

    #region Buffer Trigger & Consume API (Dùng được cho cả phím, vuốt và UI Button.onClick)
    public void BufferRun()
    {
        runPressedThisFrame = true;
    }

    public void BufferJump()
    {
        jumpBufferTimer = bufferDuration;
    }

    public void BufferSlide()
    {
        slideBufferTimer = bufferDuration;
    }

    public void BufferDrop()
    {
        dropBufferTimer = bufferDuration;
    }

    public void BufferAttack()
    {
        attackBufferTimer = bufferDuration;
    }

    public bool ConsumeRun()
    {
        if (!runPressedThisFrame) return false;
        runPressedThisFrame = false;
        return true;
    }

    public bool ConsumeJump()
    {
        if (jumpBufferTimer <= 0f) return false;
        jumpBufferTimer = 0f;
        return true;
    }

    public bool ConsumeDrop()
    {
        if (dropBufferTimer <= 0f) return false;
        dropBufferTimer = 0f;
        return true;
    }

    public bool ConsumeSlide()
    {
        if (slideBufferTimer <= 0f) return false;
        slideBufferTimer = 0f;
        return true;
    }

    public bool ConsumeAttack()
    {
        if (attackBufferTimer <= 0f) return false;
        attackBufferTimer = 0f;
        return true;
    }

    /// <summary>Xoá toàn bộ các lệnh đang lưu trong buffer (ví dụ khi vừa bắt đầu chạy hoặc bị knockback).</summary>
    public void ClearAllBuffers()
    {
        runPressedThisFrame = false;
        jumpBufferTimer = 0f;
        slideBufferTimer = 0f;
        dropBufferTimer = 0f;
        attackBufferTimer = 0f;
    }
    #endregion

    #region Internal Input & Gesture Processing
    private void TickBufferTimers(float dt)
    {
        runPressedThisFrame = false;

        if (jumpBufferTimer > 0f) jumpBufferTimer = Mathf.Max(0f, jumpBufferTimer - dt);
        if (slideBufferTimer > 0f) slideBufferTimer = Mathf.Max(0f, slideBufferTimer - dt);
        if (dropBufferTimer > 0f) dropBufferTimer = Mathf.Max(0f, dropBufferTimer - dt);
        if (attackBufferTimer > 0f) attackBufferTimer = Mathf.Max(0f, attackBufferTimer - dt);
    }

    private void ReadButtonActions()
    {
        if (runAction != null && runAction.WasPressedThisFrame())
        {
            BufferRun();
        }

        // WasPerformedThisFrame giúp phím Space trên PC ăn ngay khi nhấn xuống (0ms trễ),
        // đồng thời tôn trọng Interaction "Tap" trên cảm ứng (và bỏ qua Tap nếu ngón tay vừa thực hiện cú vuốt).
        if (jumpAction != null && jumpAction.WasPerformedThisFrame() && !swipedDuringCurrentPress)
        {
            BufferJump();
        }

        if (slideAction != null && slideAction.WasPressedThisFrame())
        {
            BufferSlide();
        }

        if (dropAction != null && dropAction.WasPressedThisFrame())
        {
            BufferDrop();
        }

        if (attackAction != null && attackAction.WasPressedThisFrame())
        {
            BufferAttack();
        }
    }

    private void CheckPointerSwipe()
    {
        Pointer pointer = Pointer.current;
        if (pointer == null) return;

        if (pointer.press.wasPressedThisFrame)
        {
            pointerDownPos = pointer.position.ReadValue();
            isPointerHeld = true;
            swipedDuringCurrentPress = false;
            return;
        }

        if (pointer.press.wasReleasedThisFrame)
        {
            isPointerHeld = false;
            return;
        }

        if (!isPointerHeld) return;

        Vector2 delta = pointer.position.ReadValue() - pointerDownPos;
        if (TryClassifySwipe(delta))
        {
            isPointerHeld = false;
            swipedDuringCurrentPress = true;
        }
    }

    private void OnSwipeActionPerformed(InputAction.CallbackContext context)
    {
        Vector2 delta = context.ReadValue<Vector2>();
        if (TryClassifySwipe(delta))
        {
            swipedDuringCurrentPress = true;
        }
    }

    /// <summary>
    /// Phân loại hướng vuốt theo trục ưu thế:
    /// - Kéo sang phải (Swipe Right): kích hoạt Slide (Trượt).
    /// - Kéo xuống dưới (Swipe Down): kích hoạt Drop (Rớt nền One-Way / Fast-Fall).
    /// </summary>
    private bool TryClassifySwipe(Vector2 delta)
    {
        float absX = Mathf.Abs(delta.x);
        float absY = Mathf.Abs(delta.y);

        if (absX >= absY)
        {
            if (swipeRightToSlide && delta.x > swipeThreshold)
            {
                BufferSlide();
                return true;
            }
        }
        else if (swipeDownToDrop && delta.y < -swipeThreshold)
        {
            BufferDrop();
            return true;
        }

        return false;
    }

    private void EnsureDefaultBindings()
    {
        if (runAction == null || runAction.bindings.Count == 0)
        {
            runAction = new InputAction("Run", InputActionType.Button);
            runAction.AddBinding("<Keyboard>/space");
            runAction.AddBinding("<Touchscreen>/Press");
        }

        if (jumpAction == null || jumpAction.bindings.Count == 0)
        {
            jumpAction = new InputAction("Jump", InputActionType.Button);
            jumpAction.AddBinding("<Keyboard>/space");
            jumpAction.AddBinding("<Touchscreen>/Press").WithInteraction("tap");
        }

        if (slideAction == null || slideAction.bindings.Count == 0)
        {
            slideAction = new InputAction("Slide", InputActionType.Button);
            slideAction.AddBinding("<Keyboard>/leftShift");
            slideAction.AddBinding("<Keyboard>/rightShift");
        }

        if (dropAction == null || dropAction.bindings.Count == 0)
        {
            dropAction = new InputAction("DropPlatform", InputActionType.Button);
            dropAction.AddBinding("<Keyboard>/s");
            dropAction.AddBinding("<Keyboard>/downArrow");
        }

        if (attackAction == null || attackAction.bindings.Count == 0)
        {
            attackAction = new InputAction("Attack", InputActionType.Button);
            attackAction.AddBinding("<Keyboard>/j");
            attackAction.AddBinding("<Gamepad>/buttonWest");
        }
    }
    #endregion
}
