/// <summary>
/// Giao diện chung cho mọi thực thể có thể nhận sát thương (Player, Enemy, Vật cản phá huỷ được...).
/// </summary>
public interface IDamageable
{
    /// <summary>Thực thể còn sống / còn có thể bị đánh trúng hay không.</summary>
    bool IsAlive { get; }

    /// <summary>Nhận sát thương. Trả về true nếu đòn đánh thực sự gây tác dụng.</summary>
    bool TakeDamage(in DamageInfo damageInfo);
}
