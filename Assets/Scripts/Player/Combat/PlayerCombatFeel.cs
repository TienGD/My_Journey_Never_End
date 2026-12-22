using System.Reflection;
using Unity.Cinemachine;
using UnityEngine;

/// <summary>
/// Bộ cơ chế "Cảm giác đánh" (Combat Game Feel) thuần gameplay cho Player:
/// - KHÔNG tạo animation đánh giả, KHÔNG vẽ vệt kiếm giả và KHÔNG dịch chuyển ArmWeapon (giữ nguyên 100% animation chạy/nhảy hiện tại cho tới khi bạn thêm sprite đánh thật).
/// - Chỉ xử lý phản hồi lực va chạm thuần cơ chế:
///   1. Hit-Stop (Freeze-Frame): khựng khung hình cực ngắn (~0.045s - 0.055s) đúng khoảnh khắc chém trúng Enemy.
///   2. Camera Shake: rung nhẹ Cinemachine 3 (CinemachinePositionComposer) khi đòn đánh trúng mục tiêu.
///   3. Tia va chạm tại mục tiêu (Hit-Sparks, có thể bật/tắt) & khe cắm âm thanh (SFX Hooks).
/// </summary>
[DisallowMultipleComponent]
public class PlayerCombatFeel : MonoBehaviour
{
    private static Material cachedSparkMaterial;

    #region Serialized Fields
    [Header("1. Hit-Stop (Khựng lực khi chém trúng)")]
    [SerializeField] private bool enableHitStop = true;
    [SerializeField, Range(0.01f, 0.15f)] private float groundHitStopDuration = 0.045f;
    [SerializeField, Range(0.01f, 0.18f)] private float airHitStopDuration = 0.055f;
    [SerializeField, Range(0.01f, 0.3f)] private float hitStopTimeScale = 0.05f;

    [Header("2. Cinemachine Camera Shake (Rung khung hình khi trúng đòn)")]
    [SerializeField] private bool enableCameraShake = true;
    [SerializeField, Range(0.02f, 0.6f)] private float groundShakeIntensity = 0.20f;
    [SerializeField, Range(0.02f, 0.8f)] private float airShakeIntensity = 0.28f;
    [SerializeField, Range(0.04f, 0.35f)] private float shakeDuration = 0.12f;

    [Header("3. Impact Sparks (Phản hồi điểm va chạm trên mục tiêu)")]
    [SerializeField] private bool enableHitSparks = true;
    [SerializeField, Range(4, 28)] private int sparkBurstCount = 12;
    [SerializeField] private int sparkSortingOrder = 13;

    [Header("4. Optional Combat SFX")]
    [SerializeField] private AudioSource audioSource;
    [SerializeField] private AudioClip groundSwingClip;
    [SerializeField] private AudioClip airSwingClip;
    [SerializeField] private AudioClip hitImpactClip;
    #endregion

    #region Private Runtime State
    private Player player;
    private PlayerCombat combat;
    private Transform attackPoint;
    private CinemachinePositionComposer cameraComposer;
    private ParticleSystem hitSparkSystem;

    private AttackData lastSwingData;
    private bool lastSwingInAir;

    // Hit-stop state
    private bool isHitStopping;
    private float hitStopRemaining;

    // Camera shake state
    private bool isShaking;
    private float shakeElapsed;
    private float activeShakeDuration;
    private float activeShakeIntensity;
    private Vector3 baseTargetOffset;
    #endregion

    #region Runtime Auto-Bootstrap (Tự gắn cơ chế nếu vào Play ngay mà không sửa Player.cs)
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void AutoBootstrapOnPlay()
    {
        Player activePlayer = Player.Instance != null ? Player.Instance : Object.FindAnyObjectByType<Player>();
        if (activePlayer == null) return;

        GameObject root = activePlayer.gameObject;

        if (!root.TryGetComponent(out PlayerAirSlashController _))
        {
            root.AddComponent<PlayerAirSlashController>();
        }

        if (!root.TryGetComponent(out PlayerCombatFeel _))
        {
            root.AddComponent<PlayerCombatFeel>();
        }

        if (root.TryGetComponent(out PlayerCombat playerCombat))
        {
            EnsureRuntimeAirAttackAssigned(playerCombat);
        }
    }

    private static void EnsureRuntimeAirAttackAssigned(PlayerCombat playerCombat)
    {
        FieldInfo airAttackField = typeof(PlayerCombat).GetField(
            "airAttack",
            BindingFlags.Instance | BindingFlags.NonPublic);

        if (airAttackField == null) return;

        AttackData existingAir = airAttackField.GetValue(playerCombat) as AttackData;
        if (existingAir != null) return;

        AttackData runtimeAir = ScriptableObject.CreateInstance<AttackData>();
        runtimeAir.name = "RuntimeAirSlash";
        runtimeAir.animStateName = ""; // Thuần cơ chế — chưa phát bất kỳ animation đánh nào
        runtimeAir.damage = 1;
        runtimeAir.windupDuration = 0.015f;
        runtimeAir.activeDuration = 0.16f;
        runtimeAir.recoveryDuration = 0.14f;
        runtimeAir.hitboxOffset = new Vector2(0.55f, -0.15f);
        runtimeAir.hitboxSize = new Vector2(2.7f, 2.8f);
        runtimeAir.knockback = new Vector2(7f, 3.5f);
        runtimeAir.compensateRunSpeed = true;
        runtimeAir.allowInAir = true;

        airAttackField.SetValue(playerCombat, runtimeAir);
    }
    #endregion

    #region Unity Lifecycle
    private void Awake()
    {
        player = GetComponent<Player>();
        combat = GetComponent<PlayerCombat>();
        attackPoint = transform.Find("AttackPoint");
        cameraComposer = Object.FindAnyObjectByType<CinemachinePositionComposer>();

        // Dọn object vệt kiếm giả nếu từng sinh ra trước đó
        Transform legacySlashArc = transform.Find("SlashArcVFX");
        if (legacySlashArc != null)
        {
            Destroy(legacySlashArc.gameObject);
        }

        EnsureHitSparkSystem();
    }

    private void OnEnable()
    {
        if (combat == null) combat = GetComponent<PlayerCombat>();
        if (combat != null)
        {
            combat.AttackStarted += HandleAttackStarted;
            combat.TargetsHit += HandleTargetsHit;
        }
    }

    private void OnDisable()
    {
        if (combat != null)
        {
            combat.AttackStarted -= HandleAttackStarted;
            combat.TargetsHit -= HandleTargetsHit;
        }

        RestoreTimeScaleSafe();
        RestoreCameraOffsetSafe();
    }

    private void OnDestroy()
    {
        RestoreTimeScaleSafe();
        RestoreCameraOffsetSafe();
    }

    private void Update()
    {
        float unscaledDt = Time.unscaledDeltaTime;

        TickHitStop(unscaledDt);
        TickCameraShake(unscaledDt);
    }
    #endregion

    #region Combat Event Handlers
    private void HandleAttackStarted(AttackData data)
    {
        lastSwingData = data;
        lastSwingInAir = player != null && !player.IsGrounded;

        // Không can thiệp bất kỳ animation hay transform nào của Body / ArmWeapon
        PlayClipWithPitchVariation(lastSwingInAir && airSwingClip != null ? airSwingClip : groundSwingClip);
    }

    private void HandleTargetsHit(int hitCount)
    {
        if (hitCount <= 0) return;

        bool inAir = (player != null && !player.IsGrounded) || lastSwingInAir;

        if (enableHitStop)
        {
            TriggerHitStop(inAir ? airHitStopDuration : groundHitStopDuration);
        }

        if (enableCameraShake)
        {
            TriggerCameraShake(inAir ? airShakeIntensity : groundShakeIntensity, shakeDuration);
        }

        if (enableHitSparks)
        {
            EmitHitSparks(GetCurrentSlashWorldCenter(lastSwingData));
        }

        PlayClipWithPitchVariation(hitImpactClip);
    }
    #endregion

    #region Hit-Stop & Camera Shake Ticks
    private void TriggerHitStop(float duration)
    {
        if (!isHitStopping && Time.timeScale <= 0.0001f)
        {
            return;
        }

        isHitStopping = true;
        hitStopRemaining = Mathf.Max(hitStopRemaining, duration);
        Time.timeScale = hitStopTimeScale;
    }

    private void TickHitStop(float unscaledDt)
    {
        if (!isHitStopping) return;

        hitStopRemaining -= unscaledDt;
        if (hitStopRemaining <= 0f)
        {
            RestoreTimeScaleSafe();
        }
    }

    private void RestoreTimeScaleSafe()
    {
        if (!isHitStopping) return;
        isHitStopping = false;
        hitStopRemaining = 0f;
        Time.timeScale = 1f;
    }

    private void TriggerCameraShake(float intensity, float duration)
    {
        if (cameraComposer == null)
        {
            cameraComposer = Object.FindAnyObjectByType<CinemachinePositionComposer>();
            if (cameraComposer == null) return;
        }

        if (!isShaking)
        {
            baseTargetOffset = cameraComposer.TargetOffset;
        }

        isShaking = true;
        shakeElapsed = 0f;
        activeShakeDuration = Mathf.Max(0.02f, duration);
        activeShakeIntensity = Mathf.Max(activeShakeIntensity, intensity);
    }

    private void TickCameraShake(float unscaledDt)
    {
        if (!isShaking) return;
        if (cameraComposer == null)
        {
            isShaking = false;
            activeShakeIntensity = 0f;
            return;
        }

        shakeElapsed += unscaledDt;
        float t = Mathf.Clamp01(shakeElapsed / activeShakeDuration);
        if (t >= 1f)
        {
            RestoreCameraOffsetSafe();
            return;
        }

        float damper = (1f - t) * (1f - t);
        float phase = shakeElapsed * 75f;
        float offsetX = Mathf.Sin(phase) * activeShakeIntensity * damper;
        float offsetY = Mathf.Cos(phase * 1.37f) * activeShakeIntensity * 0.75f * damper;

        cameraComposer.TargetOffset = baseTargetOffset + new Vector3(offsetX, offsetY, 0f);
    }

    private void RestoreCameraOffsetSafe()
    {
        if (!isShaking) return;
        if (cameraComposer != null)
        {
            cameraComposer.TargetOffset = baseTargetOffset;
        }
        isShaking = false;
        shakeElapsed = 0f;
        activeShakeIntensity = 0f;
    }
    #endregion

    #region Hit-Sparks & Audio Helpers
    private Vector2 GetCurrentSlashWorldCenter(AttackData data)
    {
        if (attackPoint == null)
        {
            attackPoint = transform.Find("AttackPoint");
        }

        Vector2 origin = attackPoint != null
            ? (Vector2)attackPoint.position
            : (Vector2)transform.position + new Vector2(1.6f, 1.5f);

        Vector2 offset = data != null ? data.hitboxOffset : new Vector2(0.7f, 0.1f);
        return origin + offset;
    }

    private void EmitHitSparks(Vector2 worldImpactPos)
    {
        EnsureHitSparkSystem();
        if (hitSparkSystem == null) return;

        hitSparkSystem.transform.position = new Vector3(worldImpactPos.x, worldImpactPos.y, 0f);
        hitSparkSystem.Emit(sparkBurstCount);
    }

    private void EnsureHitSparkSystem()
    {
        if (hitSparkSystem != null) return;

        Transform existing = transform.Find("HitSparksVFX");
        GameObject sparkObj;
        if (existing == null)
        {
            sparkObj = new GameObject("HitSparksVFX");
            sparkObj.transform.SetParent(transform, false);
        }
        else
        {
            sparkObj = existing.gameObject;
        }

        if (!sparkObj.TryGetComponent(out hitSparkSystem))
        {
            hitSparkSystem = sparkObj.AddComponent<ParticleSystem>();
        }

        hitSparkSystem.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        ParticleSystem.MainModule main = hitSparkSystem.main;
        main.playOnAwake = false;
        main.loop = false;
        main.duration = 0.25f;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.useUnscaledTime = true;
        main.maxParticles = 48;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.10f, 0.22f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(6f, 13f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.09f, 0.18f);
        main.gravityModifier = 1.6f;
        main.startColor = new ParticleSystem.MinMaxGradient(
            new Color(1f, 0.98f, 0.75f, 1f),
            new Color(1f, 0.65f, 0.15f, 1f));

        ParticleSystem.EmissionModule emission = hitSparkSystem.emission;
        emission.enabled = false;

        ParticleSystem.ShapeModule shape = hitSparkSystem.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = 0.15f;

        ParticleSystem.SizeOverLifetimeModule sizeOverLifetime = hitSparkSystem.sizeOverLifetime;
        sizeOverLifetime.enabled = true;
        sizeOverLifetime.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0f));

        if (sparkObj.TryGetComponent(out ParticleSystemRenderer psr))
        {
            psr.sharedMaterial = GetOrCreatePixelSparkMaterial();
            Transform body = transform.Find("Body");
            if (body != null && body.TryGetComponent(out SpriteRenderer bodySr))
            {
                psr.sortingLayerID = bodySr.sortingLayerID;
            }
            psr.sortingOrder = sparkSortingOrder;
        }
    }

    private static Material GetOrCreatePixelSparkMaterial()
    {
        if (cachedSparkMaterial != null) return cachedSparkMaterial;

        Shader spriteShader = Shader.Find("Sprites/Default");
        if (spriteShader == null)
        {
            spriteShader = Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default");
        }

        Texture2D pixelTex = new Texture2D(2, 2, TextureFormat.RGBA32, false)
        {
            filterMode = FilterMode.Point,
            wrapMode = TextureWrapMode.Clamp,
            name = "HitSparkPixelTex"
        };
        pixelTex.SetPixels32(new[]
        {
            new Color32(255, 255, 255, 255),
            new Color32(255, 255, 255, 255),
            new Color32(255, 255, 255, 255),
            new Color32(255, 255, 255, 255)
        });
        pixelTex.Apply(false, true);

        cachedSparkMaterial = new Material(spriteShader)
        {
            name = "ProceduralHitSparkMat",
            mainTexture = pixelTex
        };
        return cachedSparkMaterial;
    }

    private void PlayClipWithPitchVariation(AudioClip clip)
    {
        if (clip == null || audioSource == null) return;

        audioSource.pitch = Random.Range(0.94f, 1.06f);
        audioSource.PlayOneShot(clip);
    }
    #endregion
}
