using System;
using UnityEngine;

/// <summary>
/// Quản lý máu và nhận sát thương của Enemy.
/// Tương thích hoàn toàn với Object Pool (IPoolable) của LevelGenerator: khi chết không Destroy
/// mà phát sự kiện cho Enemy chuyển sang EnemyDeadState, và tự hồi đầy máu khi tái sử dụng mảnh map.
/// </summary>
[DisallowMultipleComponent]
public class EnemyHealth : MonoBehaviour, IDamageable, IPoolable
{
    #region Serialized Fields
    [Header("Enemy Health Settings")]
    [Tooltip("Máu tối đa của quái vật (1 = chém 1 nhát hạ gục ngay khi chạy lướt qua; >= 2 = có trạng thái bị choáng Hurt).")]
    [SerializeField, Min(1)] private int maxHealth = 1;

    [Tooltip("Máu hiện tại (hiển thị trên Inspector để theo dõi).")]
    [SerializeField] private int currentHealth;
    #endregion

    #region Events & Properties
    public event Action<DamageInfo> Damaged;
    public event Action<DamageInfo> Died;

    public int MaxHealth => maxHealth;
    public int CurrentHealth => currentHealth;
    public bool IsAlive => currentHealth > 0;
    #endregion

    #region Unity Lifecycle & Pooling
    private void Awake()
    {
        currentHealth = maxHealth;
    }

    public void OnSpawnFromPool()
    {
        ResetHealth();
    }

    public void ResetHealth()
    {
        currentHealth = maxHealth;
    }
    #endregion

    #region IDamageable Implementation
    public bool TakeDamage(in DamageInfo damageInfo)
    {
        if (!IsAlive || damageInfo.Amount <= 0)
        {
            return false;
        }

        currentHealth = Mathf.Max(0, currentHealth - damageInfo.Amount);
        Debug.Log($"[EnemyHealth] '{name}' nhận {damageInfo.Amount} sát thương! Máu còn: {currentHealth}/{maxHealth}");

        if (currentHealth <= 0)
        {
            Died?.Invoke(damageInfo);
        }
        else
        {
            Damaged?.Invoke(damageInfo);
        }

        return true;
    }
    #endregion
}
