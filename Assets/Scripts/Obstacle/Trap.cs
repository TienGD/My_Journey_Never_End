using UnityEngine;

public class Trap : MonoBehaviour
{
    [SerializeField] protected float chanceToSpawn =60;
    protected private int damage = 1;
    protected virtual void Start()
    {
        bool canSpawn = chanceToSpawn >= Random.Range(0, 100);
        if (!canSpawn)
        {
            Destroy(gameObject);
        }
    }
    protected virtual void OnTriggerEnter2D(Collider2D collision)
    {
        if (collision.TryGetComponent(out Player player))
        {
            player.KnockBack(damage);
        }
    }
}
