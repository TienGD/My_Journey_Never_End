using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Quản lý spawn và despawn chướng ngại vật ngẫu nhiên bằng Object Pool, Zero-GC Raycast và đồng bộ mặt đất với LevelGenerator.
/// </summary>
public class ObstacleSpawner : MonoBehaviour
{
    #region Nested Types
    private sealed class PooledObstacle
    {
        public int PrefabIndex;
        public GameObject GameObject;
        public Transform Transform;
        public Obstacle ObstacleComponent;
    }
    #endregion

    #region Constants
    private const float RayLength = 50f;
    private const float GroundSafetyMarginX = 2f;
    private const float AbyssSkipStepX = 4f;
    private const int MaxPlacementAttemptsPerFrame = 6;
    #endregion

    #region Fields
    [Header("References")]
    [SerializeField] private Transform player;
    [Tooltip("Camera chính của game — dùng để xác định cạnh màn hình")]
    [SerializeField] private Camera cam;
    [Tooltip("Tham chiếu LevelGenerator (để trống sẽ tự nhận diện) giúp không bao giờ sinh vật cản trước khi có mặt đất")]
    [SerializeField] private LevelGenerator levelGenerator;

    [Header("Obstacle Prefabs")]
    [Tooltip("Danh sách prefab chướng ngại vật. Mỗi prefab nên có component Obstacle.")]
    [SerializeField] private GameObject[] obstaclePrefabs;

    [Header("Spawn Settings")]
    [Tooltip("Khoảng cách tối thiểu giữa 2 obstacle liên tiếp (units)")]
    [SerializeField] private float minSpawnGap = 20f;
    [Tooltip("Khoảng cách tối đa giữa 2 obstacle liên tiếp (units)")]
    [SerializeField] private float maxSpawnGap = 40f;
    [Tooltip("Khoảng cách buffer ngoài cạnh phải camera — obstacle luôn spawn sau vị trí này (units)")]
    [SerializeField] private float spawnBuffer = 3f;
    [Tooltip("Số obstacle tối đa đang active cùng lúc")]
    [SerializeField, Range(2, 5)] private int maxActiveObstacles = 3;
    [Tooltip("Khoảng cách phía sau camera trái để thu hồi obstacle về Pool")]
    [SerializeField] private float despawnBehindCamera = 5f;

    [Header("Obstacle Height Settings")]
    [Tooltip("Độ cao đáy obstacle tính từ mặt đất (units)")]
    [SerializeField] private float playerHeight = 3.6f;

    private Queue<PooledObstacle>[] obstaclePools;
    private readonly List<PooledObstacle> activeObstacles = new List<PooledObstacle>(8);
    private readonly List<int> validPrefabIndices = new List<int>();
    private readonly RaycastHit2D[] raycastHitsBuffer = new RaycastHit2D[8];

    private Transform poolContainer;
    private ContactFilter2D fallbackGroundFilter;
    private float nextSpawnX;
    private int groundLayerMask;
    private int lastSpawnedPrefabIndex = -1;
    #endregion

    #region Unity Lifecycle
    private void Awake()
    {
        groundLayerMask = LayerMask.GetMask("Ground");
        InitializePools();
    }

    private void OnEnable()
    {
        LevelGenerator.OnWorldOriginShifted += HandleWorldOriginShifted;
    }

    private void OnDisable()
    {
        LevelGenerator.OnWorldOriginShifted -= HandleWorldOriginShifted;
    }

    private void Start()
    {
        if (cam == null)
        {
            cam = Camera.main;
        }

        if (player == null && Player.Instance != null)
        {
            player = Player.Instance.transform;
        }

        if (levelGenerator == null)
        {
            levelGenerator = LevelGenerator.Instance;
        }

        ConfigureFallbackFilter();
        nextSpawnX = GetCameraRightEdge() + spawnBuffer;
    }

    private void Update()
    {
        if (player == null) return;

        DespawnObstaclesBehind();
        SpawnObstaclesAhead();
    }
    #endregion

    #region Pooling
    private void InitializePools()
    {
        if (obstaclePrefabs == null || obstaclePrefabs.Length == 0)
        {
            obstaclePools = Array.Empty<Queue<PooledObstacle>>();
            return;
        }

        GameObject containerObj = new GameObject("PooledObstacles");
        containerObj.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
        poolContainer = containerObj.transform;

        obstaclePools = new Queue<PooledObstacle>[obstaclePrefabs.Length];
        validPrefabIndices.Clear();

        int copiesPerPrefab = Mathf.Max(2, maxActiveObstacles);

        for (int i = 0; i < obstaclePrefabs.Length; i++)
        {
            obstaclePools[i] = new Queue<PooledObstacle>(copiesPerPrefab);
            if (obstaclePrefabs[i] == null) continue;

            validPrefabIndices.Add(i);

            for (int copy = 0; copy < copiesPerPrefab; copy++)
            {
                PooledObstacle instance = CreatePooledObstacle(i);
                instance.GameObject.SetActive(false);
                obstaclePools[i].Enqueue(instance);
            }
        }
    }

    private PooledObstacle CreatePooledObstacle(int prefabIndex)
    {
        GameObject obj = Instantiate(obstaclePrefabs[prefabIndex], Vector3.zero, Quaternion.identity, poolContainer);
        obj.TryGetComponent(out Obstacle obs);

        return new PooledObstacle
        {
            PrefabIndex = prefabIndex,
            GameObject = obj,
            Transform = obj.transform,
            ObstacleComponent = obs
        };
    }

    private PooledObstacle GetFromPool(int prefabIndex)
    {
        Queue<PooledObstacle> pool = obstaclePools[prefabIndex];
        if (pool.Count > 0)
        {
            return pool.Dequeue();
        }
        return CreatePooledObstacle(prefabIndex);
    }

    private void ReturnToPool(PooledObstacle item)
    {
        if (item == null || item.GameObject == null) return;
        item.GameObject.SetActive(false);
        obstaclePools[item.PrefabIndex].Enqueue(item);
    }

    private int ChooseRandomPrefabIndex()
    {
        if (validPrefabIndices.Count == 0) return -1;
        if (validPrefabIndices.Count == 1) return validPrefabIndices[0];

        int pick = validPrefabIndices[UnityEngine.Random.Range(0, validPrefabIndices.Count)];
        if (pick == lastSpawnedPrefabIndex)
        {
            pick = validPrefabIndices[UnityEngine.Random.Range(0, validPrefabIndices.Count)];
        }
        lastSpawnedPrefabIndex = pick;
        return pick;
    }
    #endregion

    #region Spawn & Despawn Logic
    private void SpawnObstaclesAhead()
    {
        if (activeObstacles.Count >= maxActiveObstacles || validPrefabIndices.Count == 0) return;

        if (levelGenerator == null)
        {
            levelGenerator = LevelGenerator.Instance;
        }

        float safeSpawnX = GetCameraRightEdge() + spawnBuffer;
        if (nextSpawnX < safeSpawnX)
        {
            nextSpawnX = safeSpawnX;
        }

        int attempts = 0;
        while (activeObstacles.Count < maxActiveObstacles && attempts < MaxPlacementAttemptsPerFrame)
        {
            attempts++;

            // Đồng bộ với LevelGenerator: Không sinh vật cản ở vùng phía trước khi LevelGenerator chưa kịp đặt nền đất
            if (levelGenerator != null && levelGenerator.HasActiveParts &&
                nextSpawnX > levelGenerator.FurthestGeneratedX - GroundSafetyMarginX)
            {
                break;
            }

            // Nếu toạ độ X rơi đúng vào khe hố vực giữa 2 nền -> nhích qua hố vực thay vì đặt vật cản lơ lửng
            if (!TryGetGroundY(nextSpawnX, out float groundY))
            {
                nextSpawnX += AbyssSkipStepX;
                continue;
            }

            int prefabIndex = ChooseRandomPrefabIndex();
            if (prefabIndex < 0) break;

            PooledObstacle pooled = GetFromPool(prefabIndex);
            float bottomY = groundY + playerHeight;

            pooled.Transform.SetPositionAndRotation(new Vector3(nextSpawnX, bottomY, 0f), Quaternion.identity);
            pooled.GameObject.SetActive(true);

            if (pooled.ObstacleComponent != null)
            {
                pooled.ObstacleComponent.AlignToGround(bottomY);
            }

            activeObstacles.Add(pooled);
            nextSpawnX += UnityEngine.Random.Range(minSpawnGap, maxSpawnGap);
        }
    }

    private void DespawnObstaclesBehind()
    {
        float despawnX = GetCameraLeftEdge() - despawnBehindCamera;

        for (int i = activeObstacles.Count - 1; i >= 0; i--)
        {
            PooledObstacle item = activeObstacles[i];
            if (item == null || item.GameObject == null)
            {
                activeObstacles.RemoveAt(i);
                continue;
            }

            if (item.Transform.position.x < despawnX)
            {
                ReturnToPool(item);
                activeObstacles.RemoveAt(i);
            }
        }
    }

    private void HandleWorldOriginShifted(float deltaX)
    {
        nextSpawnX += deltaX;
        Vector3 shift = new Vector3(deltaX, 0f, 0f);

        for (int i = 0; i < activeObstacles.Count; i++)
        {
            if (activeObstacles[i]?.Transform != null)
            {
                activeObstacles[i].Transform.position += shift;
            }
        }
    }
    #endregion

    #region Camera & Zero-GC Ground Helpers
    private void ConfigureFallbackFilter()
    {
        int mask = player != null ? ~(1 << player.gameObject.layer) : Physics2D.AllLayers;
        fallbackGroundFilter = new ContactFilter2D();
        fallbackGroundFilter.SetLayerMask(mask);
        fallbackGroundFilter.useTriggers = false;
    }

    private float GetCameraHalfWidth()
    {
        if (cam == null) return 20f;
        if (cam.orthographic)
        {
            return cam.orthographicSize * cam.aspect;
        }
        return Mathf.Abs(cam.transform.position.z) * Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad) * cam.aspect;
    }

    private float GetCameraRightEdge()
    {
        if (cam == null) return player != null ? player.position.x + 20f : 20f;
        return cam.transform.position.x + GetCameraHalfWidth();
    }

    private float GetCameraLeftEdge()
    {
        if (cam == null) return player != null ? player.position.x - 20f : -20f;
        return cam.transform.position.x - GetCameraHalfWidth();
    }

    private bool TryGetGroundY(float posX, out float groundY)
    {
        Vector2 rayOrigin = new Vector2(posX, player.position.y + 15f);

        // Tầng 1: Raycast đơn trên layer "Ground" (Zero GC)
        if (groundLayerMask != 0)
        {
            RaycastHit2D hit = Physics2D.Raycast(rayOrigin, Vector2.down, RayLength, groundLayerMask);
            if (hit.collider != null)
            {
                groundY = hit.point.y;
                return true;
            }
        }

        // Tầng 2: Raycast Non-Alloc với bộ đệm tĩnh (thay thế hoàn toàn Physics2D.RaycastAll gây rác bộ nhớ)
        int hitCount = Physics2D.Raycast(rayOrigin, Vector2.down, fallbackGroundFilter, raycastHitsBuffer, RayLength);
        for (int i = 0; i < hitCount; i++)
        {
            Collider2D col = raycastHitsBuffer[i].collider;
            if (col != null && col.gameObject != gameObject)
            {
                // Ưu tiên mặt nền có pháp tuyến hướng lên trên
                if (raycastHitsBuffer[i].normal.y > 0.5f)
                {
                    groundY = raycastHitsBuffer[i].point.y;
                    return true;
                }
            }
        }

        groundY = 0f;
        return false;
    }
    #endregion

    #region Gizmos
#if UNITY_EDITOR
    private void OnDrawGizmosSelected()
    {
        if (player == null) return;

        Gizmos.color = Color.green;
        float rightEdge = Application.isPlaying ? GetCameraRightEdge() : player.position.x + 15f;
        Gizmos.DrawLine(
            new Vector3(rightEdge + spawnBuffer, player.position.y - 5f, 0f),
            new Vector3(rightEdge + spawnBuffer, player.position.y + 5f, 0f)
        );

        Gizmos.color = Color.red;
        float leftEdge = Application.isPlaying ? GetCameraLeftEdge() : player.position.x - 15f;
        Gizmos.DrawLine(
            new Vector3(leftEdge - despawnBehindCamera, player.position.y - 5f, 0f),
            new Vector3(leftEdge - despawnBehindCamera, player.position.y + 5f, 0f)
        );
    }
#endif
    #endregion
}
