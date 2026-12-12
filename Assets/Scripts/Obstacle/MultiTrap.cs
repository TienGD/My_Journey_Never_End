using UnityEngine;

/// <summary>
/// Bẫy độc lập (không kế thừa Trap khác):
/// Player chỉ cần chạm vào là chết ngay lập tức (kích hoạt PlayerDeadState: Knockout -> Light biến mất -> Màn mới).
/// Hỗ trợ cả Trigger lẫn Collision và tự đảm bảo có Collider2D khi gắn lên bất kỳ GameObject nào.
/// </summary>
public class MultiTrap : MonoBehaviour, IPoolable
{
    [Header("MultiTrap Settings")]
    [Tooltip("Tự động chuyển Collider2D thành Trigger trong Awake để Player không bị vấp khựng trước khi chết.")]
    [SerializeField] private bool forceTriggerCollider = true;

    [Tooltip("Vẫn tiêu diệt Player ngay cả khi Player đang trong trạng thái nhấp nháy bất tử sau khi bị knock.")]
    [SerializeField] private bool bypassInvincibility = true;

    [Tooltip("Xác suất xuất hiện (%) nếu đặt trong LevelPart của Object Pool (100 = luôn xuất hiện).")]
    [SerializeField, Range(0f, 100f)] private float spawnChance = 100f;

    private bool spawnedViaPool;
    private bool hasTriggeredThisSpawn;

    private void Reset()
    {
        EnsureColliderExists();
    }

    private void Awake()
    {
        EnsureColliderExists();
    }

    private void Start()
    {
        if (!spawnedViaPool)
        {
            ResetTrapState();
        }
    }

    public void OnSpawnFromPool()
    {
        spawnedViaPool = true;
        ResetTrapState();
    }

    private void ResetTrapState()
    {
        hasTriggeredThisSpawn = false;
        bool shouldActive = spawnChance >= 100f || spawnChance >= Random.Range(0f, 100f);
        gameObject.SetActive(shouldActive);
    }

    private void EnsureColliderExists()
    {
        Collider2D[] colliders = GetComponentsInChildren<Collider2D>(true);
        if (colliders == null || colliders.Length == 0)
        {
            BoxCollider2D added = gameObject.AddComponent<BoxCollider2D>();
            added.isTrigger = forceTriggerCollider;
            return;
        }

        if (forceTriggerCollider)
        {
            for (int i = 0; i < colliders.Length; i++)
            {
                if (colliders[i] != null)
                {
                    colliders[i].isTrigger = true;
                }
            }
        }
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        TryKillPlayer(other);
    }

    private void OnTriggerStay2D(Collider2D other)
    {
        TryKillPlayer(other);
    }

    private void OnCollisionEnter2D(Collision2D collision)
    {
        TryKillPlayer(collision.collider);
    }

    private void OnCollisionStay2D(Collision2D collision)
    {
        TryKillPlayer(collision.collider);
    }

    private void TryKillPlayer(Collider2D hitCollider)
    {
        if (hitCollider == null || hasTriggeredThisSpawn) return;

        Player player = hitCollider.GetComponent<Player>() ?? hitCollider.GetComponentInParent<Player>();
        if (player == null) return;
        if (player.IsDead) return;

        hasTriggeredThisSpawn = true;

        if (bypassInvincibility)
        {
            player.SetKnockFlags(knocked: false, canBeKnocked: true);
        }

        int lethalDamage = player.Health != null
            ? Mathf.Max(1, player.Health.CurrentHealth)
            : 9999;

        player.KnockBack(lethalDamage);

        // Phòng trường hợp Player không gắn PlayerHealth (hoặc canBeKnocked bị chặn), ép thẳng vào DeadState
        if (!player.IsDead && player.Locomotion != null && player.DeadState != null)
        {
            player.Locomotion.ChangeState(player.DeadState);
        }
    }
}
