using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Tiện ích quét vùng đánh (Hitbox) Zero GC Alloc dùng mảng dựng sẵn và bộ lọc trùng mục tiêu.
/// Đảm bảo một nhát chém kéo dài nhiều frame (Active Window) chỉ gây sát thương đúng 1 lần lên mỗi mục tiêu.
/// </summary>
public static class HitboxUtility
{
    public static int OverlapBoxAndDealDamage(
        Vector2 boxCenter,
        Vector2 boxSize,
        ContactFilter2D filter,
        Collider2D[] hitBuffer,
        HashSet<IDamageable> alreadyHitTargets,
        int damageAmount,
        Vector2 knockback,
        GameObject attacker)
    {
        int hitCount = Physics2D.OverlapBox(boxCenter, boxSize, 0f, filter, hitBuffer);
        int newlyDamagedCount = 0;

        for (int i = 0; i < hitCount; i++)
        {
            Collider2D col = hitBuffer[i];
            if (col == null) continue;
            if (attacker != null && col.gameObject == attacker) continue;

            if (!TryResolveDamageable(col, out IDamageable target)) continue;
            if (!target.IsAlive) continue;

            // Mỗi nhát vung kiếm chỉ trúng từng mục tiêu tối đa 1 lần
            if (alreadyHitTargets != null && !alreadyHitTargets.Add(target))
            {
                continue;
            }

            Vector2 hitPoint = col.ClosestPoint(boxCenter);
            DamageInfo info = new DamageInfo(damageAmount, knockback, hitPoint, attacker);
            if (target.TakeDamage(in info))
            {
                newlyDamagedCount++;
            }
        }

        return newlyDamagedCount;
    }

    private static bool TryResolveDamageable(Collider2D col, out IDamageable target)
    {
        if (col.TryGetComponent(out target))
        {
            return true;
        }

        target = col.GetComponentInParent<IDamageable>();
        return target != null;
    }
}
