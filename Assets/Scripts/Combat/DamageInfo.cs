using UnityEngine;

/// <summary>
/// Gói dữ liệu sát thương dùng chung cho toàn bộ game (Player, Enemy, Bẫy, Vật cản phá được).
/// Dùng readonly struct để truyền qua tham chiếu 'in' hoàn toàn không cấp phát bộ nhớ (Zero GC Alloc).
/// </summary>
public readonly struct DamageInfo
{
    public readonly int Amount;
    public readonly Vector2 Knockback;
    public readonly Vector2 HitPoint;
    public readonly GameObject Source;

    public DamageInfo(int amount, Vector2 knockback, Vector2 hitPoint, GameObject source)
    {
        Amount = amount;
        Knockback = knockback;
        HitPoint = hitPoint;
        Source = source;
    }
}
