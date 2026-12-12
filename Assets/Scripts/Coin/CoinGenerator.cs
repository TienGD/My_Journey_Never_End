using UnityEngine;

public class CoinGenerator : MonoBehaviour, IPoolable
{
    [SerializeField] private GameObject coinPrefab;
    [SerializeField] private int minCoins = 3;
    [SerializeField] private int maxCoins = 12;
    [Tooltip("Khoảng cách giữa tâm 2 đồng xu liền kề (units).")]
    [SerializeField, Min(0.1f)] private float coinSpacing = 2f;
    [SerializeField] private SpriteRenderer[] coinImg;

    private GameObject[] pooledCoins;
    private Transform[] pooledCoinTransforms;
    private bool isPoolInitialized;
    private bool spawnedViaPool;

    private void Awake()
    {
        InitializePoolIfNeeded();
    }

    private void Start()
    {
        // Hỗ trợ trường hợp CoinGenerator được đặt trực tiếp ngoài Scene thay vì sinh qua LevelGenerator
        if (!spawnedViaPool)
        {
            RefreshCoins();
        }
    }

    public void OnSpawnFromPool()
    {
        spawnedViaPool = true;
        InitializePoolIfNeeded();
        RefreshCoins();
    }

    private void InitializePoolIfNeeded()
    {
        if (isPoolInitialized) return;
        isPoolInitialized = true;

        // Tắt hẳn các object preview dùng trong Editor thay vì chỉ gán sprite = null
        if (coinImg != null)
        {
            for (int i = 0; i < coinImg.Length; i++)
            {
                if (coinImg[i] != null)
                {
                    coinImg[i].gameObject.SetActive(false);
                }
            }
        }

        if (coinPrefab == null)
        {
            pooledCoins = System.Array.Empty<GameObject>();
            pooledCoinTransforms = System.Array.Empty<Transform>();
            return;
        }

        int poolCapacity = Mathf.Max(0, Mathf.Max(minCoins, maxCoins));
        pooledCoins = new GameObject[poolCapacity];
        pooledCoinTransforms = new Transform[poolCapacity];

        for (int i = 0; i < poolCapacity; i++)
        {
            GameObject coinObj = Instantiate(coinPrefab, transform);
            if (coinObj.TryGetComponent(out Coin coin))
            {
                coin.MarkAsGeneratorCoin();
            }

            coinObj.SetActive(false);
            pooledCoins[i] = coinObj;
            pooledCoinTransforms[i] = coinObj.transform;
        }
    }

    private void RefreshCoins()
    {
        if (pooledCoins == null || pooledCoins.Length == 0) return;

        int low = Mathf.Clamp(Mathf.Min(minCoins, maxCoins), 0, pooledCoins.Length);
        int high = Mathf.Clamp(Mathf.Max(minCoins, maxCoins), low, pooledCoins.Length);
        int amountOfCoins = Random.Range(low, high);
        float centerOffset = (amountOfCoins - 1) * 0.5f;

        for (int i = 0; i < pooledCoins.Length; i++)
        {
            if (i < amountOfCoins)
            {
                float xPos = (i - centerOffset) * coinSpacing;
                pooledCoinTransforms[i].localPosition = new Vector3(xPos, 0f, 0f);
                pooledCoins[i].SetActive(true);
            }
            else if (pooledCoins[i].activeSelf)
            {
                pooledCoins[i].SetActive(false);
            }
        }
    }
}
