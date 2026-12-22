using UnityEngine;

public class Trap : MonoBehaviour, IPoolable
{
    [SerializeField] protected float chanceToSpawn = 60f;
    protected int damage = 1;

    private bool spawnedViaPool;

    protected virtual void Start()
    {
        // Hỗ trợ trường hợp Trap đặt lẻ trực tiếp trong Scene (không qua LevelGenerator)
        if (!spawnedViaPool)
        {
            ResetTrapState();
        }
    }

    public virtual void OnSpawnFromPool()
    {
        spawnedViaPool = true;
        ResetTrapState();
    }

    protected virtual void ResetTrapState()
    {
        bool canSpawn = chanceToSpawn >= Random.Range(0f, 100f);
        gameObject.SetActive(canSpawn);
    }

    protected virtual void OnTriggerEnter2D(Collider2D collision)
    {
        TryDamagePlayer(collision);
    }

    protected virtual void OnTriggerStay2D(Collider2D collision)
    {
        TryDamagePlayer(collision);
    }

    private void TryDamagePlayer(Collider2D collision)
    {
        if (collision == null) return;

        Player player = collision.GetComponent<Player>() ?? collision.GetComponentInParent<Player>();
        if (player != null)
        {
            player.KnockBack(damage);
        }
    }
}
