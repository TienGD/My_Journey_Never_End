using System;
using System.Collections.Generic;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.Serialization;

public class LevelGenerator : MonoBehaviour
{
    #region Nested Types
    private sealed class PooledPart
    {
        public int PrefabIndex;
        public bool IsBossPart;
        public GameObject GameObject;
        public Transform Root;
        public Transform StartPoint;
        public Transform EndPoint;
        public IPoolable[] Poolables;
        public bool IsLeadInPart;
    }
    #endregion

    #region Constants & Events
    private const int MaxSpawnsPerFrame = 12;

    public static LevelGenerator Instance { get; private set; }

    /// <summary>
    /// Phát tín hiệu khi Floating Origin dịch chuyển toàn bộ thế giới về gần gốc toạ độ (deltaX âm).
    /// </summary>
    public static event Action<float> OnWorldOriginShifted;
    #endregion

    #region Serialized Fields
    [Header("Level Parts & References")]
    [SerializeField] private Transform[] levelPart;

    [FormerlySerializedAs("nextPartPosititon")]
    [SerializeField] private Vector3 nextPartPosition;

    [SerializeField] private float distanceToSpawn = 90f;
    [SerializeField] private float distanceToDelete = 80f;
    [SerializeField] private Transform player;

    [Header("Pooling & Endless Optimization")]
    [Tooltip("Số bản sao tạo sẵn trong Pool cho mỗi LevelPart ngay khi nạp màn chơi.")]
    [SerializeField, Min(1)] private int initialPoolCopiesPerPart = 2;

    [Tooltip("Khoảng đệm đường đi tối thiểu phía sau Player (units) để camera không bao giờ thấy mép hụt đầu trận.")]
    [SerializeField, Min(15f)] private float minBehindCameraBuffer = 35f;

    [Tooltip("Tự động dịch gốc toạ độ về gần 0 khi chạy quá xa để chống sai số dấu chấm động (Floating-Point Jitter).")]
    [SerializeField] private bool enableFloatingOrigin = true;

    [Tooltip("Ngưỡng toạ độ X kích hoạt dịch chuyển gốc toạ độ (units).")]
    [SerializeField, Min(500f)] private float floatingOriginThreshold = 5000f;

    [Header("Knockback Respawn Safety")]
    [Tooltip("Khoảng dịch tiến vào trong LevelPart tính từ StartPoint khi hồi sinh sau knock để tránh sát mép vực.")]
    [SerializeField, Min(0f)] private float knockbackRespawnOffsetFromStart = 4f;

    [Tooltip("Khoảng đệm mặt đất cứng tối thiểu ở cả bên trái & phải điểm hồi sinh để đảm bảo không gần mép vực.")]
    [SerializeField, Min(0.5f)] private float respawnEdgeSafetyMargin = 1.5f;

    [Header("Boss Spawn & Distance Tracking")]
    [Tooltip("Danh sách riêng chỉ chứa các LevelPart của Boss.")]
    [SerializeField] private List<Transform> bossLevelParts = new List<Transform>();

    [Tooltip("Khoảng cách tối đa (units) trước khi bắt buộc spawn ngẫu nhiên 1 màn Boss.")]
    [SerializeField, Min(50f)] private float maxDistanceBeforeBoss = 500f;

    [Tooltip("Nếu bật, sau mỗi khoảng maxDistanceBeforeBoss sẽ tiếp tục xuất hiện Boss.")]
    [SerializeField] private bool repeatBoss = true;

    [Header("Debug")]
    [SerializeField] private bool enableDistanceDebugLog = true;

    [Tooltip("Khoảng thời gian (giây) giữa mỗi lần in Debug.Log khoảng cách.")]
    [SerializeField, Min(0.2f)] private float debugLogInterval = 1f;

    [SerializeField] private int countDistance;
    #endregion

    #region Runtime State
    private Queue<PooledPart>[] partPools;
    private Queue<PooledPart>[] bossPartPools;

    private readonly Queue<PooledPart> activeParts = new Queue<PooledPart>();
    private readonly List<int> validPartIndices = new List<int>();
    private readonly List<int> shuffleBag = new List<int>();

    private readonly List<int> validBossIndices = new List<int>();
    private readonly List<int> bossShuffleBag = new List<int>();
    private int lastSpawnedBossIndex = -1;

    private readonly Collider2D[] respawnHazardHits = new Collider2D[16];
    private ContactFilter2D respawnHazardFilter;

    private Transform poolContainer;
    private Player playerController;
    private PlayerLedgeClimb playerLedgeClimb;
    private float baseSpawnY;
    private int lastSpawnedPartIndex = -1;

    private float startWorldX;
    private float accumulatedOriginShift;
    private float nextBossDistance;
    private bool bossSpawnedForMilestone;
    private float nextDebugLogTime;
    #endregion

    #region Properties
    public float FurthestGeneratedX => nextPartPosition.x;
    public bool HasActiveParts => activeParts.Count > 0;
    public float CurrentDistance =>
        Mathf.Max(0f, (player != null ? player.position.x : 0f) + accumulatedOriginShift - startWorldX);

    /// <summary>
    /// Tìm StartPoint an toàn của mảnh LevelPart hiện tại đang chứa toạ độ playerX (hoặc mảnh gần nhất phía sau).
    /// Tự động dò bề mặt đất bên dưới StartPoint (trả về toạ độ mặt đất qua groundSurfaceY) để đặt chân Player chạm đất chính xác.
    /// </summary>
    public bool TryGetCurrentPartStartPoint(float playerX, LayerMask groundLayer, out Vector3 safeStartPos, out bool foundGround, out float groundSurfaceY)
    {
        safeStartPos = Vector3.zero;
        foundGround = false;
        groundSurfaceY = 0f;
        if (activeParts.Count == 0)
        {
            return false;
        }

        PooledPart bestPart = null;
        float bestStartX = float.NegativeInfinity;

        foreach (PooledPart part in activeParts)
        {
            if (part == null || part.Root == null || part.StartPoint == null || part.IsLeadInPart) continue;

            float startX = part.StartPoint.position.x;
            float endX = part.EndPoint != null ? part.EndPoint.position.x : startX + 20f;

            if (playerX >= startX - 0.5f && playerX <= endX + 0.5f)
            {
                bestPart = part;
                break;
            }

            if (startX <= playerX && startX > bestStartX)
            {
                bestStartX = startX;
                bestPart = part;
            }
        }

        if (bestPart == null)
        {
            foreach (PooledPart part in activeParts)
            {
                if (part != null && part.Root != null && part.StartPoint != null && !part.IsLeadInPart)
                {
                    bestPart = part;
                    break;
                }
            }
        }

        if (bestPart == null || bestPart.StartPoint == null)
        {
            return false;
        }

        Vector3 startPos = bestPart.StartPoint.position;
        float partEndX = bestPart.EndPoint != null ? bestPart.EndPoint.position.x : startPos.x + 20f;
        float partLength = Mathf.Max(0f, partEndX - startPos.x);
        float maxAllowedOffset = Mathf.Max(0f, partLength - respawnEdgeSafetyMargin - 1f);
        float preferredOffset = Mathf.Min(knockbackRespawnOffsetFromStart, maxAllowedOffset);

        if (groundLayer.value != 0)
        {
            // Ưu tiên 1: Có nền cứng rộng (đủ đệm hai bên tránh vực) VÀ không chồng/sát bẫy hay quái
            if (TryFindSafeRespawnX(startPos.x, startPos.y, preferredOffset, maxAllowedOffset, groundLayer, true, out float safeX, out float safeGroundY))
            {
                foundGround = true;
                groundSurfaceY = safeGroundY;
                safeStartPos = new Vector3(safeX, safeGroundY, startPos.z);
                return true;
            }

            // Ưu tiên 2: Có nền cứng rộng tránh vực (nới lỏng kiểm tra bẫy vì Player có bất tử nhấp nháy ngay sau đó)
            if (TryFindSafeRespawnX(startPos.x, startPos.y, preferredOffset, maxAllowedOffset, groundLayer, false, out safeX, out safeGroundY))
            {
                foundGround = true;
                groundSurfaceY = safeGroundY;
                safeStartPos = new Vector3(safeX, safeGroundY, startPos.z);
                return true;
            }

            // Fallback cuối: dò thẳng xuống tại vị trí dịch trước, nếu không có thì về đúng StartPoint
            float fallbackX = startPos.x + preferredOffset;
            if (TryProbeSolidGround(fallbackX, startPos.y + 1.5f, 16f, groundLayer, out float fallbackY))
            {
                foundGround = true;
                groundSurfaceY = fallbackY;
                safeStartPos = new Vector3(fallbackX, fallbackY, startPos.z);
                return true;
            }

            if (TryProbeSolidGround(startPos.x, startPos.y + 1.5f, 16f, groundLayer, out fallbackY))
            {
                foundGround = true;
                groundSurfaceY = fallbackY;
                safeStartPos = new Vector3(startPos.x, fallbackY, startPos.z);
                return true;
            }
        }

        safeStartPos = new Vector3(startPos.x + preferredOffset, startPos.y, startPos.z);
        return true;
    }

    private bool TryFindSafeRespawnX(
        float startX,
        float startY,
        float preferredOffset,
        float maxAllowedOffset,
        LayerMask groundLayer,
        bool requireHazardClearance,
        out float resultX,
        out float resultGroundY)
    {
        // 1. Thử ngay vị trí mục tiêu cách StartPoint một đoạn an toàn
        if (IsRespawnSpotSafe(startX + preferredOffset, startY, groundLayer, requireHazardClearance, out resultGroundY))
        {
            resultX = startX + preferredOffset;
            return true;
        }

        // 2. Nếu sát bẫy ở đầu mảnh (ví dụ LevelPart_4), thử lùi nhẹ trong vùng vẫn đủ xa mép StartPoint
        float minSafeOffset = Mathf.Min(respawnEdgeSafetyMargin, preferredOffset);
        for (float offset = preferredOffset - 0.75f; offset >= minSafeOffset; offset -= 0.75f)
        {
            if (IsRespawnSpotSafe(startX + offset, startY, groundLayer, requireHazardClearance, out resultGroundY))
            {
                resultX = startX + offset;
                return true;
            }
        }

        // 3. Nếu đầu mảnh có vực gần StartPoint, quét tiến tiếp về phía trước tìm mặt đất cứng an toàn
        float maxForwardScan = Mathf.Min(maxAllowedOffset, preferredOffset + 12f);
        for (float offset = preferredOffset + 1f; offset <= maxForwardScan; offset += 1f)
        {
            if (IsRespawnSpotSafe(startX + offset, startY, groundLayer, requireHazardClearance, out resultGroundY))
            {
                resultX = startX + offset;
                return true;
            }
        }

        resultX = startX;
        resultGroundY = startY;
        return false;
    }

    private bool IsRespawnSpotSafe(
        float candidateX,
        float probeReferenceY,
        LayerMask groundLayer,
        bool requireHazardClearance,
        out float groundSurfaceY)
    {
        if (!TryProbeSolidGround(candidateX, probeReferenceY + 1.5f, 16f, groundLayer, out groundSurfaceY))
        {
            return false;
        }

        // Kiểm tra cả bên trái và bên phải điểm hồi sinh đều là mặt đất cứng cùng cao độ (không đứng sát mép vực)
        if (!TryProbeSolidGround(candidateX - respawnEdgeSafetyMargin, groundSurfaceY + 1.5f, 3.5f, groundLayer, out float leftY)
            || Mathf.Abs(leftY - groundSurfaceY) > 0.45f)
        {
            return false;
        }

        if (!TryProbeSolidGround(candidateX + respawnEdgeSafetyMargin, groundSurfaceY + 1.5f, 3.5f, groundLayer, out float rightY)
            || Mathf.Abs(rightY - groundSurfaceY) > 0.45f)
        {
            return false;
        }

        if (requireHazardClearance && HasHazardNearRespawn(candidateX, groundSurfaceY))
        {
            return false;
        }

        return true;
    }

    private static bool TryProbeSolidGround(float x, float originY, float distance, LayerMask groundLayer, out float groundY)
    {
        RaycastHit2D hit = Physics2D.Raycast(new Vector2(x, originY), Vector2.down, distance, groundLayer);
        if (hit.collider != null && !hit.collider.usedByEffector)
        {
            groundY = hit.point.y;
            return true;
        }

        groundY = 0f;
        return false;
    }

    private bool HasHazardNearRespawn(float candidateX, float groundSurfaceY)
    {
        Vector2 boxCenter = new Vector2(candidateX, groundSurfaceY + 1.4f);
        Vector2 boxSize = new Vector2(3.2f, 2.6f);

        int hitCount = Physics2D.OverlapBox(boxCenter, boxSize, 0f, respawnHazardFilter, respawnHazardHits);
        for (int i = 0; i < hitCount; i++)
        {
            Collider2D hit = respawnHazardHits[i];
            if (hit == null) continue;

            if (hit.GetComponentInParent<Trap>() != null
                || hit.GetComponentInParent<MultiTrap>() != null
                || hit.GetComponentInParent<Enemy>() != null)
            {
                return true;
            }
        }

        return false;
    }
    #endregion

    #region Unity Lifecycle
    private void Awake()
    {
        Instance = this;
        baseSpawnY = nextPartPosition.y;
        respawnHazardFilter = ContactFilter2D.noFilter;
        respawnHazardFilter.useTriggers = true;

        if (player != null)
        {
            CachePlayerComponents();
        }

        InitializePools();
    }

    private void Start()
    {
        if (player == null && Player.Instance != null)
        {
            player = Player.Instance.transform;
            CachePlayerComponents();
        }

        // Lấp đầy phía sau điểm xuất phát đầu trận và toàn bộ tầm nhìn phía trước ngay ở frame khởi tạo
        if (player != null)
        {
            startWorldX = player.position.x;
            accumulatedOriginShift = 0f;
            nextBossDistance = maxDistanceBeforeBoss;
            bossSpawnedForMilestone = false;
            countDistance = 0;
            nextDebugLogTime = 0f;

            EnsureBehindStartCoverage();
            GeneratePlatformsAhead();
        }
    }

    private void OnDestroy()
    {
        if (Instance == this)
        {
            Instance = null;
        }
    }

    private void Update()
    {
        if (player == null) return;

        CheckFloatingOrigin();
        UpdateDistanceAndDebugLog();
        DeleteOldPlatforms();
        GeneratePlatformsAhead();
    }

    private void UpdateDistanceAndDebugLog()
    {
        float dist = CurrentDistance;
        countDistance = Mathf.FloorToInt(dist);

        if (enableDistanceDebugLog && Time.time >= nextDebugLogTime)
        {
            nextDebugLogTime = Time.time + debugLogInterval;
            Debug.Log($"[LevelGenerator] Khoảng cách hiện tại: {dist:F1} / {nextBossDistance:F1} units | Số màn Boss trong list: {validBossIndices.Count}");
        }
    }
    #endregion

    #region Initialization & Object Pool
    private void CachePlayerComponents()
    {
        playerController = player.GetComponent<Player>();
        playerLedgeClimb = player.GetComponent<PlayerLedgeClimb>();
    }

    private void InitializePools()
    {
        GameObject containerObj = new GameObject("PooledLevelParts");
        containerObj.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
        poolContainer = containerObj.transform;

        // 1. Khởi tạo Pool cho các màn thường
        if (levelPart == null || levelPart.Length == 0)
        {
            partPools = Array.Empty<Queue<PooledPart>>();
        }
        else
        {
            partPools = new Queue<PooledPart>[levelPart.Length];
            validPartIndices.Clear();

            for (int i = 0; i < levelPart.Length; i++)
            {
                partPools[i] = new Queue<PooledPart>(initialPoolCopiesPerPart);
                if (levelPart[i] == null) continue;

                validPartIndices.Add(i);

                for (int copy = 0; copy < initialPoolCopiesPerPart; copy++)
                {
                    PooledPart created = CreatePooledInstance(levelPart[i], i, false);
                    created.GameObject.SetActive(false);
                    partPools[i].Enqueue(created);
                }
            }
        }

        // 2. Khởi tạo Pool riêng cho các màn Boss (mỗi màn tạo sẵn 1 bản sao cho tiết kiệm RAM)
        if (bossLevelParts == null || bossLevelParts.Count == 0)
        {
            bossPartPools = Array.Empty<Queue<PooledPart>>();
        }
        else
        {
            bossPartPools = new Queue<PooledPart>[bossLevelParts.Count];
            validBossIndices.Clear();

            for (int i = 0; i < bossLevelParts.Count; i++)
            {
                bossPartPools[i] = new Queue<PooledPart>(1);
                if (bossLevelParts[i] == null) continue;

                validBossIndices.Add(i);

                PooledPart created = CreatePooledInstance(bossLevelParts[i], i, true);
                created.GameObject.SetActive(false);
                bossPartPools[i].Enqueue(created);
            }
        }

        RefillShuffleBag();
        RefillBossShuffleBag();
    }

    private PooledPart CreatePooledInstance(Transform prefab, int prefabIndex, bool isBossPart)
    {
        Transform instanceRoot = Instantiate(prefab, Vector3.zero, Quaternion.identity, poolContainer);

        Transform startPoint = null;
        Transform endPoint = null;

        if (instanceRoot.TryGetComponent(out LimiterGizmor limiter))
        {
            startPoint = limiter.StartPoint;
            endPoint = limiter.EndPoint;
        }

        if (startPoint == null) startPoint = instanceRoot.Find("StartPoint");
        if (endPoint == null) endPoint = instanceRoot.Find("EndPoint");

        IPoolable[] poolables = instanceRoot.GetComponentsInChildren<IPoolable>(true);

        return new PooledPart
        {
            PrefabIndex = prefabIndex,
            IsBossPart = isBossPart,
            GameObject = instanceRoot.gameObject,
            Root = instanceRoot,
            StartPoint = startPoint,
            EndPoint = endPoint,
            Poolables = poolables
        };
    }

    private PooledPart GetFromPool(int prefabIndex, bool isBossPart)
    {
        Queue<PooledPart> pool = isBossPart ? bossPartPools[prefabIndex] : partPools[prefabIndex];
        if (pool.Count > 0)
        {
            return pool.Dequeue();
        }

        Transform prefab = isBossPart ? bossLevelParts[prefabIndex] : levelPart[prefabIndex];
        return CreatePooledInstance(prefab, prefabIndex, isBossPart);
    }

    private void ReturnToPool(PooledPart part)
    {
        if (part == null || part.GameObject == null) return;

        part.IsLeadInPart = false;
        part.GameObject.SetActive(false);

        if (part.IsBossPart)
        {
            bossPartPools[part.PrefabIndex].Enqueue(part);
        }
        else
        {
            partPools[part.PrefabIndex].Enqueue(part);
        }
    }

    /// <summary>
    /// Sinh sẵn một mảnh LevelPart nối liền phía sau điểm xuất phát đầu trận (EndPoint == nextPartPosition)
    /// để Camera không bao giờ nhìn thấy mép đường cụt phía sau, kể cả khi Player bị knock lùi ngay đầu trận.
    /// </summary>
    private void EnsureBehindStartCoverage()
    {
        if (validPartIndices.Count == 0 || player == null) return;

        float requiredLeftX = player.position.x - minBehindCameraBuffer;
        float currentStartX = nextPartPosition.x;
        if (currentStartX <= requiredLeftX) return;

        int prefabIndex = GetNextPartIndex();
        if (prefabIndex < 0) return;

        PooledPart leadPart = GetFromPool(prefabIndex, false);
        float endLocalX = leadPart.EndPoint != null
            ? leadPart.EndPoint.localPosition.x * leadPart.Root.localScale.x
            : 20f;

        Vector3 spawnPos = new Vector3(currentStartX - endLocalX, baseSpawnY, 0f);
        leadPart.Root.SetPositionAndRotation(spawnPos, Quaternion.identity);
        leadPart.GameObject.SetActive(true);
        leadPart.IsLeadInPart = true;

        IPoolable[] poolables = leadPart.Poolables;
        for (int i = 0; i < poolables.Length; i++)
        {
            poolables[i]?.OnSpawnFromPool();
        }

        activeParts.Enqueue(leadPart);
    }
    #endregion

    #region Shuffle Bag (Chống lặp Map liên tiếp)
    private int GetNextPartIndex()
    {
        if (validPartIndices.Count == 0) return -1;
        if (validPartIndices.Count == 1) return validPartIndices[0];

        if (shuffleBag.Count == 0)
        {
            RefillShuffleBag();
        }

        int lastIdx = shuffleBag.Count - 1;
        int chosen = shuffleBag[lastIdx];
        shuffleBag.RemoveAt(lastIdx);

        lastSpawnedPartIndex = chosen;
        return chosen;
    }

    private void RefillShuffleBag()
    {
        shuffleBag.Clear();
        shuffleBag.AddRange(validPartIndices);

        // Xáo bài Fisher-Yates
        for (int i = shuffleBag.Count - 1; i > 0; i--)
        {
            int swapIndex = UnityEngine.Random.Range(0, i + 1);
            (shuffleBag[i], shuffleBag[swapIndex]) = (shuffleBag[swapIndex], shuffleBag[i]);
        }

        // Đảm bảo phần tử rút ra đầu tiên của lượt túi mới không trùng với mảnh vừa sinh trước đó
        int topIndex = shuffleBag.Count - 1;
        if (shuffleBag.Count > 1 && shuffleBag[topIndex] == lastSpawnedPartIndex)
        {
            int swapWith = UnityEngine.Random.Range(0, topIndex);
            (shuffleBag[topIndex], shuffleBag[swapWith]) = (shuffleBag[swapWith], shuffleBag[topIndex]);
        }
    }

    private int GetNextBossPartIndex()
    {
        if (validBossIndices.Count == 0) return -1;
        if (validBossIndices.Count == 1) return validBossIndices[0];

        if (bossShuffleBag.Count == 0)
        {
            RefillBossShuffleBag();
        }

        int lastIdx = bossShuffleBag.Count - 1;
        int chosen = bossShuffleBag[lastIdx];
        bossShuffleBag.RemoveAt(lastIdx);

        lastSpawnedBossIndex = chosen;
        return chosen;
    }

    private void RefillBossShuffleBag()
    {
        bossShuffleBag.Clear();
        bossShuffleBag.AddRange(validBossIndices);

        for (int i = bossShuffleBag.Count - 1; i > 0; i--)
        {
            int swapIndex = UnityEngine.Random.Range(0, i + 1);
            (bossShuffleBag[i], bossShuffleBag[swapIndex]) = (bossShuffleBag[swapIndex], bossShuffleBag[i]);
        }

        int topIndex = bossShuffleBag.Count - 1;
        if (bossShuffleBag.Count > 1 && bossShuffleBag[topIndex] == lastSpawnedBossIndex)
        {
            int swapWith = UnityEngine.Random.Range(0, topIndex);
            (bossShuffleBag[topIndex], bossShuffleBag[swapWith]) = (bossShuffleBag[swapWith], bossShuffleBag[topIndex]);
        }
    }
    #endregion

    #region Spawn & Despawn Logic (1D Signed X-Axis)
    private void GeneratePlatformsAhead()
    {
        if (validPartIndices.Count == 0 && validBossIndices.Count == 0) return;

        int spawnedThisFrame = 0;
        while (nextPartPosition.x - player.position.x < distanceToSpawn && spawnedThisFrame < MaxSpawnsPerFrame)
        {
            if (!SpawnSinglePlatform())
            {
                break;
            }
            spawnedThisFrame++;
        }
    }

    private bool SpawnSinglePlatform()
    {
        float upcomingSpawnDistance = nextPartPosition.x + accumulatedOriginShift - startWorldX;
        bool shouldSpawnBoss = validBossIndices.Count > 0
            && !bossSpawnedForMilestone
            && upcomingSpawnDistance >= nextBossDistance;

        int prefabIndex;
        bool isBossPart = false;

        if (shouldSpawnBoss)
        {
            prefabIndex = GetNextBossPartIndex();
            isBossPart = true;
            Debug.Log($"[LevelGenerator] Đạt mốc {upcomingSpawnDistance:F1} units -> SPAWN BOSS: {bossLevelParts[prefabIndex].name}");

            if (repeatBoss)
            {
                nextBossDistance += maxDistanceBeforeBoss;
            }
            else
            {
                bossSpawnedForMilestone = true;
            }
        }
        else
        {
            prefabIndex = GetNextPartIndex();
        }

        if (prefabIndex < 0) return false;

        PooledPart part = GetFromPool(prefabIndex, isBossPart);

        // Dùng localPosition.x để không bị ảnh hưởng bởi toạ độ gốc lưu trong file Prefab
        float startLocalX = part.StartPoint != null
            ? part.StartPoint.localPosition.x * part.Root.localScale.x
            : 0f;

        Vector3 spawnPos = new Vector3(nextPartPosition.x - startLocalX, baseSpawnY, 0f);
        part.Root.SetPositionAndRotation(spawnPos, Quaternion.identity);
        part.GameObject.SetActive(true);

        // Khôi phục xu, bẫy, quái vật bên trong mảnh map mà không tốn GC Alloc
        IPoolable[] poolables = part.Poolables;
        for (int i = 0; i < poolables.Length; i++)
        {
            poolables[i]?.OnSpawnFromPool();
        }

        float previousX = nextPartPosition.x;
        float endWorldX = part.EndPoint != null
            ? part.EndPoint.position.x
            : spawnPos.x + 20f;

        // Chống vòng lặp vô hạn nếu Prefab bị đặt nhầm EndPoint nằm bên trái StartPoint
        if (endWorldX <= previousX + 0.1f)
        {
            Debug.LogWarning($"[LevelGenerator] EndPoint của '{part.GameObject.name}' không nằm phía trước StartPoint. Tự động cộng bù 20 units.");
            endWorldX = previousX + 20f;
        }

        nextPartPosition = new Vector3(endWorldX, baseSpawnY, 0f);
        activeParts.Enqueue(part);
        return true;
    }

    private void DeleteOldPlatforms()
    {
        float playerX = player.position.x;
        float safeDeleteDist = Mathf.Max(distanceToDelete, minBehindCameraBuffer);

        // Xác định mảnh hiện tại chứa Player để luôn giữ lại ít nhất 1 mảnh liền trước nó
        // (đảm bảo khi bị knock dịch chuyển về StartPoint của mảnh hiện tại vẫn có đường phía sau, không thấy mép cụt).
        PooledPart partBeforeCurrent = null;
        PooledPart previous = null;
        foreach (PooledPart part in activeParts)
        {
            if (part == null || part.Root == null) continue;

            float startX = part.StartPoint != null ? part.StartPoint.position.x : part.Root.position.x;
            float endX = part.EndPoint != null ? part.EndPoint.position.x : part.Root.position.x;

            if (playerX >= startX - 0.5f && playerX <= endX + 0.5f)
            {
                partBeforeCurrent = previous;
                break;
            }

            previous = part;
        }

        while (activeParts.Count > 0)
        {
            PooledPart oldest = activeParts.Peek();
            if (oldest == null || oldest.Root == null)
            {
                activeParts.Dequeue();
                continue;
            }

            if (oldest == partBeforeCurrent)
            {
                break;
            }

            // Đo khoảng cách có hướng tính từ mép cuối (EndPoint) thay vì tâm mảnh nền:
            // 1. Không bao giờ xoá nhầm nền ở phía trước mặt Player (khi đó playerX - partEndX < 0).
            // 2. Mảnh nền dài vẫn đi khuất hoàn toàn khỏi Camera rồi mới thu hồi về Pool.
            float partEndX = oldest.EndPoint != null
                ? oldest.EndPoint.position.x
                : oldest.Root.position.x;

            if (playerX - partEndX > safeDeleteDist)
            {
                activeParts.Dequeue();
                ReturnToPool(oldest);
            }
            else
            {
                break;
            }
        }
    }
    #endregion

    #region Floating Origin (Chống sai số dấu chấm động khi chạy vô tận)
    private void CheckFloatingOrigin()
    {
        if (!enableFloatingOrigin || player.position.x < floatingOriginThreshold)
        {
            return;
        }

        // Chờ nhân vật trèo xong mép tường (0.18s) rồi mới dịch gốc toạ độ để không lệch nội suy Coroutine
        if (playerLedgeClimb != null && playerLedgeClimb.IsClimbing)
        {
            return;
        }

        float shiftAmount = Mathf.Floor(player.position.x / floatingOriginThreshold) * floatingOriginThreshold;
        accumulatedOriginShift += shiftAmount;

        float deltaX = -shiftAmount;
        Vector3 deltaVec = new Vector3(deltaX, 0f, 0f);

        // 1. Dịch chuyển Player (kèm mốc tăng tốc speedMilestone)
        if (playerController != null)
        {
            playerController.ShiftWorldX(deltaX);
        }
        else
        {
            player.position += deltaVec;
        }

        // 2. Dịch chuyển toàn bộ các mảnh map đang active (các vật thể con tự dịch theo cha)
        foreach (PooledPart activePart in activeParts)
        {
            if (activePart?.Root != null)
            {
                activePart.Root.position += deltaVec;
            }
        }

        // 3. Dịch toạ độ nối mảnh tiếp theo
        nextPartPosition += deltaVec;

        // 4. Đồng bộ ngay cây BVH vật lý của Box2D trước khi các script khác bắn Raycast
        Physics2D.SyncTransforms();

        // 5. Báo cho Cinemachine dịch chuyển mượt mà không bị giật/kéo camera
        CinemachineCore.OnTargetObjectWarped(player, deltaVec);

        // 6. Phát sự kiện cho EndlessBackground và ObstacleSpawner cùng dịch theo
        OnWorldOriginShifted?.Invoke(deltaX);
    }
    #endregion
}
