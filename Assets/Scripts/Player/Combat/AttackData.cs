using UnityEngine;

/// <summary>
/// Cấu hình dữ liệu cho từng đòn tấn công của Player (Ground Slash, Combo 2, Air Slash...).
/// Tách thành ScriptableObject giúp tinh chỉnh tầm chém, sát thương, thời gian pha và gắn animation sau này mà không cần sửa code.
/// </summary>
[CreateAssetMenu(fileName = "NewAttackData", menuName = "Combat/Player Attack Data")]
public class AttackData : ScriptableObject
{
    [Header("Animation (Để trống nếu chưa cần phát animation đánh)")]
    [Tooltip("Tên State trên Layer 1 (Combat) của Animator, ví dụ 'Arm_Slash1'. Khi để trống sẽ giữ nguyên animation chạy hiện tại.")]
    public string animStateName = "";

    [Header("Damage & Knockback")]
    [Min(1)] public int damage = 1;
    [Tooltip("Lực đẩy văng tác động lên Enemy khi chém trúng.")]
    public Vector2 knockback = new Vector2(6f, 2.5f);

    [Header("Attack Phases Timing (Giây)")]
    [Tooltip("Pha vung kiếm trước khi bật vùng gây sát thương.")]
    [Min(0f)] public float windupDuration = 0.02f;
    [Tooltip("Pha bật vùng sát thương liên tục (quét nhiều frame để chạy tốc độ cao không bao giờ chém trượt quái).")]
    [Min(0.02f)] public float activeDuration = 0.15f;
    [Tooltip("Pha thu kiếm hồi đòn trước khi có thể chém nhát tiếp theo.")]
    [Min(0.02f)] public float recoveryDuration = 0.15f;

    [Header("Hitbox Geometry (Tính từ AttackPoint)")]
    public Vector2 hitboxOffset = new Vector2(0.7f, 0.1f);
    public Vector2 hitboxSize = new Vector2(2.4f, 2.4f);
    [Tooltip("Tự động cộng bù quãng đường nhân vật chạy trong 1 frame vào chiều rộng Hitbox để ở maxSpeed vẫn không lọt quái.")]
    public bool compensateRunSpeed = true;

    [Header("Air & Combo Rules")]
    public bool allowInAir = true;
    [Tooltip("Đòn combo kế tiếp nếu người chơi bấm J tiếp trong cửa sổ combo (Giai đoạn 7).")]
    public AttackData nextCombo;
    [Min(0f)] public float comboInputWindow = 0.2f;

    private int cachedAnimHash;
    private string cachedHashSource;

    public bool HasAnimation => !string.IsNullOrWhiteSpace(animStateName);

    public int AnimHash
    {
        get
        {
            if (!HasAnimation) return 0;
            if (cachedHashSource != animStateName)
            {
                cachedHashSource = animStateName;
                cachedAnimHash = Animator.StringToHash(animStateName);
            }
            return cachedAnimHash;
        }
    }

    private void OnValidate()
    {
        cachedHashSource = animStateName;
        cachedAnimHash = HasAnimation ? Animator.StringToHash(animStateName) : 0;
    }

    /// <summary>Tạo bản cấu hình mặc định lúc runtime phòng trường hợp chưa gán file .asset trên Inspector.</summary>
    public static AttackData CreateRuntimeDefault()
    {
        AttackData instance = CreateInstance<AttackData>();
        instance.name = "DefaultRuntimeSlash";
        return instance;
    }
}
