using UnityEngine;

/// <summary>
/// Cuộn nền vô tận có hiệu ứng Parallax với số tấm tự động co giãn theo bề rộng Camera (O(1) wrap, Zero Destroy).
/// DefaultExecutionOrder(1000) đảm bảo LateUpdate luôn chạy SAU CinemachineBrain để không bị trễ 1 frame.
/// </summary>
[DefaultExecutionOrder(1000)]
public class EndlessBackground : MonoBehaviour
{
    private const float MinSupportedAspect = 2.4f; // Bao phủ mượt tới cả màn hình điện thoại siêu rộng > 21:9

    [Tooltip("0 = gắn chặt với thế giới, 1 = đi theo camera hoàn toàn. Giá trị từ 0..1 tạo chiều sâu Parallax.")]
    [SerializeField] private float parallaxSpeed = 0f;

    private Camera camComponent;
    private Transform cam;
    private Vector3 lastCamPos;
    private Transform[] backgrounds;
    private float width;
    private int tileCount;
    private float wrapSpan;
    private float halfSpan;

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
        camComponent = Camera.main;
        if (camComponent == null)
        {
            Debug.LogError("EndlessBackground requires a Main Camera in the scene.");
            return;
        }

        SpriteRenderer sr = GetComponent<SpriteRenderer>();
        if (sr == null)
        {
            Debug.LogError("EndlessBackground requires a SpriteRenderer.");
            return;
        }

        width = sr.bounds.size.x;
        if (width <= 0.001f)
        {
            Debug.LogWarning($"[EndlessBackground] SpriteRenderer trên '{name}' có chiều rộng không hợp lệ ({width}).");
            return;
        }

        cam = camComponent.transform;
        lastCamPos = cam.position;

        // Tự động tính số lượng tấm nền cần thiết để che kín toàn bộ khung hình Camera ở mọi tỉ lệ màn hình
        float viewHeight = camComponent.orthographic ? camComponent.orthographicSize * 2f : 30f;
        float maxViewWidth = viewHeight * Mathf.Max(camComponent.aspect, MinSupportedAspect);
        tileCount = Mathf.Max(3, Mathf.CeilToInt(maxViewWidth / width) + 2);

        wrapSpan = width * tileCount;
        halfSpan = wrapSpan * 0.5f;

        backgrounds = new Transform[tileCount];
        int centerIndex = tileCount / 2;
        float startX = transform.position.x;

        for (int i = 0; i < tileCount; i++)
        {
            if (i == centerIndex)
            {
                backgrounds[i] = transform;
            }
            else
            {
                float tileX = startX + ((i - centerIndex) * width);
                backgrounds[i] = CreateTileClone(sr, tileX, i);
            }
        }

        // Căn chỉnh ngay lập tức các tấm phủ kín quanh vị trí Camera ở frame đầu tiên
        WrapTilesAroundCamera(0f);
    }

    private Transform CreateTileClone(SpriteRenderer source, float posX, int index)
    {
        GameObject tileObj = new GameObject($"{gameObject.name}_Tile_{index}");
        Transform tileTransform = tileObj.transform;
        tileTransform.SetParent(transform.parent, false);
        tileTransform.localScale = transform.localScale;
        tileTransform.localRotation = transform.localRotation;
        tileTransform.position = new Vector3(posX, transform.position.y, transform.position.z);

        SpriteRenderer cloneRenderer = tileObj.AddComponent<SpriteRenderer>();
        cloneRenderer.sprite = source.sprite;
        cloneRenderer.sharedMaterial = source.sharedMaterial;
        cloneRenderer.color = source.color;
        cloneRenderer.flipX = source.flipX;
        cloneRenderer.flipY = source.flipY;
        cloneRenderer.sortingLayerID = source.sortingLayerID;
        cloneRenderer.sortingOrder = source.sortingOrder;
        cloneRenderer.renderingLayerMask = source.renderingLayerMask;
        cloneRenderer.drawMode = source.drawMode;
        if (source.drawMode != SpriteDrawMode.Simple)
        {
            cloneRenderer.size = source.size;
            cloneRenderer.tileMode = source.tileMode;
            cloneRenderer.adaptiveModeThreshold = source.adaptiveModeThreshold;
        }
        cloneRenderer.maskInteraction = source.maskInteraction;
        cloneRenderer.spriteSortPoint = source.spriteSortPoint;

        return tileTransform;
    }

    private void LateUpdate()
    {
        if (cam == null || backgrounds == null) return;

        float deltaCamX = cam.position.x - lastCamPos.x;
        lastCamPos = cam.position;

        float parallaxOffsetX = deltaCamX * parallaxSpeed;
        WrapTilesAroundCamera(parallaxOffsetX);
    }

    private void WrapTilesAroundCamera(float parallaxOffsetX)
    {
        float camX = cam.position.x;

        for (int i = 0; i < tileCount; i++)
        {
            Transform bgTransform = backgrounds[i];
            if (bgTransform == null) continue;

            Vector3 pos = bgTransform.position;
            pos.x += parallaxOffsetX;

            float diffX = camX - pos.x;
            if (Mathf.Abs(diffX) > halfSpan)
            {
                pos.x += Mathf.Round(diffX / wrapSpan) * wrapSpan;
            }

            bgTransform.position = pos;
        }
    }

    private void HandleWorldOriginShifted(float deltaX)
    {
        lastCamPos.x += deltaX;

        if (backgrounds == null) return;

        Vector3 shift = new Vector3(deltaX, 0f, 0f);
        for (int i = 0; i < backgrounds.Length; i++)
        {
            if (backgrounds[i] != null)
            {
                backgrounds[i].position += shift;
            }
        }
    }
}
