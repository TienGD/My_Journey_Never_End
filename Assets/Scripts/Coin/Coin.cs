using UnityEngine;

public class Coin : MonoBehaviour, IPoolable
{
    private bool managedByCoinGenerator;

    /// <summary>
    /// Đánh dấu đồng xu này thuộc quyền bật/tắt của CoinGenerator.
    /// </summary>
    public void MarkAsGeneratorCoin()
    {
        managedByCoinGenerator = true;
    }

    public void OnSpawnFromPool()
    {
        // Đồng xu đặt lẻ trực tiếp trong LevelPart (không qua CoinGenerator) sẽ tự bật lại khi tái sử dụng mảnh map
        if (!managedByCoinGenerator)
        {
            gameObject.SetActive(true);
        }
    }

    private void OnTriggerEnter2D(Collider2D collision)
    {
        if (!collision.CompareTag("Player") && !collision.TryGetComponent<Player>(out _))
        {
            return;
        }

        if (GameManager.instance != null)
        {
            GameManager.instance.AddCoin(1);
        }

        // Tắt thay vì Destroy để tái sử dụng trong Object Pool (Zero GC Alloc)
        gameObject.SetActive(false);
    }
}
