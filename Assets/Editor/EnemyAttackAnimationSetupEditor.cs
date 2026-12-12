#if UNITY_EDITOR
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.U2D.Sprites;
using UnityEngine;

/// <summary>
/// Đồng bộ import settings + custom pivot cho 6 sprite EnemyAttack1..6 khớp với EnemyIDE,
/// cập nhật clip Assets/Animations/EnemyAttack.anim (tổng 0.60s, frame 4 nổ đúng mốc attackDelay = 0.20s)
/// và xác nhận liên kết với enemy1_0.controller + Enemy.prefab.
/// </summary>
public static class EnemyAttackAnimationSetupEditor
{
    private const string ReferenceIdleSpritePath = "Assets/Sprites/EnemyIDE/enemy1.png";
    private const string AttackClipPath = "Assets/Animations/EnemyAttack.anim";
    private const string ControllerPath = "Assets/Animations/enemy1_0.controller";
    private const string EnemyPrefabPath = "Assets/Prefabs/Enemy.prefab";

    private const string IdleStateName = "EnemyIDE";
    private const string AttackStateName = "EnemyAttack";
    private const string IsAttackingParam = "isAttacking";

    private const float ReferencePpuFallback = 28f;
    private static readonly Vector2 ReferenceCanvasPivotFallback = new Vector2(77.5f, 11f);

    private static readonly string[] AttackSpritePaths =
    {
        "Assets/Sprites/EnemyAttack/EnemyAttack1.png",
        "Assets/Sprites/EnemyAttack/EnemyAttack2.png",
        "Assets/Sprites/EnemyAttack/EnemyAttack3.png",
        "Assets/Sprites/EnemyAttack/EnemyAttack4.png",
        "Assets/Sprites/EnemyAttack/EnemyAttack5.png",
        "Assets/Sprites/EnemyAttack/EnemyAttack6.png"
    };

    [MenuItem("Tools/Enemy/Setup Attack Animation")]
    public static void SetupEnemyAttackAnimation()
    {
        // 1. Lấy chuẩn PPU, FilterMode, Compression và điểm neo canvas từ EnemyIDE/enemy1.png
        GetReferenceIdleSettings(
            out float targetPpu,
            out FilterMode targetFilterMode,
            out TextureImporterCompression targetCompression,
            out Vector2 refCanvasPivot);

        // 2. Đồng bộ Import Settings + Custom Pivot cho toàn bộ EnemyAttack1..6.png
        int configuredCount = ConfigureAttackSpriteImporters(
            targetPpu,
            targetFilterMode,
            targetCompression,
            refCanvasPivot);

        if (configuredCount < AttackSpritePaths.Length)
        {
            Debug.LogError($"[EnemyAttackSetup] Chỉ cấu hình được {configuredCount}/{AttackSpritePaths.Length} sprite trong Assets/Sprites/EnemyAttack!");
            return;
        }

        AssetDatabase.Refresh();

        // 3. Load 6 sub-sprite sau khi reimport
        Sprite[] attackSprites = AttackSpritePaths.Select(LoadFirstSprite).ToArray();
        if (attackSprites.Any(s => s == null))
        {
            Debug.LogError("[EnemyAttackSetup] Không load được đầy đủ 6 Sprite từ Assets/Sprites/EnemyAttack!");
            return;
        }

        // 4. Cập nhật trực tiếp EnemyAttack.anim (giữ nguyên GUID)
        AnimationClip attackClip = CreateOrUpdateAttackClip(attackSprites);

        // 5. Xác nhận Animator Controller nối đúng state + transition + parameter
        EnsureAnimatorControllerWiring(attackClip);

        // 6. Xác nhận Enemy.prefab gắn đúng Animator Controller
        EnsureEnemyPrefabWiring();

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        Debug.Log(
            $"[EnemyAttackSetup] Hoàn tất! Đã đồng bộ 6 sprite (PPU={targetPpu}, Filter={targetFilterMode}, Anchor={refCanvasPivot}), " +
            $"cập nhật {AttackClipPath} (0.60s, impact frame 4 @ 0.20s) và xác nhận {ControllerPath} + {EnemyPrefabPath}.");
    }

    private static void GetReferenceIdleSettings(
        out float ppu,
        out FilterMode filterMode,
        out TextureImporterCompression compression,
        out Vector2 canvasPivot)
    {
        ppu = ReferencePpuFallback;
        filterMode = FilterMode.Point;
        compression = TextureImporterCompression.Uncompressed;
        canvasPivot = ReferenceCanvasPivotFallback;

        TextureImporter refImporter = AssetImporter.GetAtPath(ReferenceIdleSpritePath) as TextureImporter;
        if (refImporter == null) return;

        ppu = refImporter.spritePixelsToUnits;
        filterMode = refImporter.filterMode;
        compression = refImporter.textureCompression;

        SpriteDataProviderFactories factory = new SpriteDataProviderFactories();
        factory.Init();
        ISpriteEditorDataProvider dataProvider = factory.GetSpriteEditorDataProviderFromObject(refImporter);
        if (dataProvider == null) return;

        dataProvider.InitSpriteEditorDataProvider();
        SpriteRect[] rects = dataProvider.GetSpriteRects();
        if (rects == null || rects.Length == 0) return;

        SpriteRect first = rects[0];
        Vector2 resolvedPivot = ResolveNormalizedPivot(first.alignment, first.pivot);
        canvasPivot = new Vector2(
            first.rect.x + first.rect.width * resolvedPivot.x,
            first.rect.y + first.rect.height * resolvedPivot.y);
    }

    private static Vector2 ResolveNormalizedPivot(SpriteAlignment alignment, Vector2 customPivot)
    {
        return alignment switch
        {
            SpriteAlignment.Center => new Vector2(0.5f, 0.5f),
            SpriteAlignment.TopLeft => new Vector2(0f, 1f),
            SpriteAlignment.TopCenter => new Vector2(0.5f, 1f),
            SpriteAlignment.TopRight => new Vector2(1f, 1f),
            SpriteAlignment.LeftCenter => new Vector2(0f, 0.5f),
            SpriteAlignment.RightCenter => new Vector2(1f, 0.5f),
            SpriteAlignment.BottomLeft => new Vector2(0f, 0f),
            SpriteAlignment.BottomCenter => new Vector2(0.5f, 0f),
            SpriteAlignment.BottomRight => new Vector2(1f, 0f),
            _ => customPivot
        };
    }

    private static int ConfigureAttackSpriteImporters(
        float targetPpu,
        FilterMode targetFilterMode,
        TextureImporterCompression targetCompression,
        Vector2 refCanvasPivot)
    {
        SpriteDataProviderFactories factory = new SpriteDataProviderFactories();
        factory.Init();

        int configured = 0;

        foreach (string path in AttackSpritePaths)
        {
            TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null)
            {
                Debug.LogError($"[EnemyAttackSetup] Không tìm thấy TextureImporter tại: {path}");
                continue;
            }

            importer.textureType = TextureImporterType.Sprite;
            importer.spritePixelsToUnits = targetPpu;
            importer.filterMode = targetFilterMode;
            importer.mipmapEnabled = false;
            importer.textureCompression = targetCompression;
            importer.alphaIsTransparency = true;

            ISpriteEditorDataProvider dataProvider = factory.GetSpriteEditorDataProviderFromObject(importer);
            if (dataProvider != null)
            {
                dataProvider.InitSpriteEditorDataProvider();
                SpriteRect[] rects = dataProvider.GetSpriteRects();
                if (rects != null && rects.Length > 0)
                {
                    for (int i = 0; i < rects.Length; i++)
                    {
                        Rect r = rects[i].rect;
                        if (r.width <= 0f || r.height <= 0f) continue;

                        rects[i].alignment = SpriteAlignment.Custom;
                        rects[i].pivot = new Vector2(
                            (refCanvasPivot.x - r.x) / r.width,
                            (refCanvasPivot.y - r.y) / r.height);
                    }

                    dataProvider.SetSpriteRects(rects);
                    dataProvider.Apply();
                }
            }

            importer.SaveAndReimport();
            configured++;
        }

        return configured;
    }

    private static Sprite LoadFirstSprite(string assetPath)
    {
        Sprite direct = AssetDatabase.LoadAssetAtPath<Sprite>(assetPath);
        if (direct != null) return direct;

        return AssetDatabase.LoadAllAssetsAtPath(assetPath).OfType<Sprite>().FirstOrDefault();
    }

    private static AnimationClip CreateOrUpdateAttackClip(Sprite[] sprites)
    {
        AnimationClip clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(AttackClipPath);
        bool isNew = clip == null;
        if (isNew)
        {
            clip = new AnimationClip { name = AttackStateName };
        }
        else
        {
            clip.ClearCurves();
            AnimationUtility.SetAnimationEvents(clip, System.Array.Empty<AnimationEvent>());
        }

        // Tổng thời lượng 0.60s khớp Enemy.attackDuration = 0.6f.
        // Frame 4 (bùng vệt chém) nổ đúng mốc 12/60 = 0.20s khớp Enemy.attackDelay = 0.2f.
        const float fps = 60f;
        clip.frameRate = fps;

        EditorCurveBinding spriteBinding = EditorCurveBinding.PPtrCurve(string.Empty, typeof(SpriteRenderer), "m_Sprite");
        ObjectReferenceKeyframe[] keys =
        {
            new ObjectReferenceKeyframe { time = 0f / fps,  value = sprites[0] }, // 0.000s: Chuẩn bị giơ kiếm
            new ObjectReferenceKeyframe { time = 4f / fps,  value = sprites[1] }, // 0.067s: Giơ kiếm cao ra sau
            new ObjectReferenceKeyframe { time = 8f / fps,  value = sprites[2] }, // 0.133s: Bắt đầu vung xuống
            new ObjectReferenceKeyframe { time = 12f / fps, value = sprites[3] }, // 0.200s: Impact - bùng vệt chém (attackDelay)
            new ObjectReferenceKeyframe { time = 19f / fps, value = sprites[4] }, // 0.317s: Quét tiếp vệt chém
            new ObjectReferenceKeyframe { time = 27f / fps, value = sprites[5] }, // 0.450s: Thu kiếm, vệt chém tan
            new ObjectReferenceKeyframe { time = 36f / fps, value = sprites[5] }  // 0.600s: Kết thúc (attackDuration)
        };
        AnimationUtility.SetObjectReferenceCurve(clip, spriteBinding, keys);

        AnimationClipSettings settings = AnimationUtility.GetAnimationClipSettings(clip);
        settings.loopTime = false;
        AnimationUtility.SetAnimationClipSettings(clip, settings);

        if (isNew)
        {
            AssetDatabase.CreateAsset(clip, AttackClipPath);
        }
        else
        {
            EditorUtility.SetDirty(clip);
        }

        return clip;
    }

    private static void EnsureAnimatorControllerWiring(AnimationClip attackClip)
    {
        AnimatorController controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
        if (controller == null)
        {
            Debug.LogError($"[EnemyAttackSetup] Không tìm thấy AnimatorController tại: {ControllerPath}");
            return;
        }

        if (!controller.parameters.Any(p => p.name == IsAttackingParam && p.type == AnimatorControllerParameterType.Bool))
        {
            controller.AddParameter(IsAttackingParam, AnimatorControllerParameterType.Bool);
        }

        AnimatorStateMachine sm = controller.layers[0].stateMachine;
        AnimatorState idleState = FindState(sm, IdleStateName) ?? sm.defaultState;
        AnimatorState attackState = FindState(sm, AttackStateName);

        if (attackState == null)
        {
            attackState = sm.AddState(AttackStateName, new Vector3(520f, 60f, 0f));
        }

        attackState.motion = attackClip;
        attackState.speed = 1f;

        if (idleState != null)
        {
            EnsureBoolTransition(idleState, attackState, IsAttackingParam, true);
            EnsureBoolTransition(attackState, idleState, IsAttackingParam, false);
            EditorUtility.SetDirty(idleState);
        }

        EditorUtility.SetDirty(attackState);
        EditorUtility.SetDirty(controller);
    }

    private static AnimatorState FindState(AnimatorStateMachine sm, string stateName)
    {
        foreach (ChildAnimatorState child in sm.states)
        {
            if (child.state != null && child.state.name == stateName)
            {
                return child.state;
            }
        }
        return null;
    }

    private static void EnsureBoolTransition(AnimatorState from, AnimatorState to, string paramName, bool expectedValue)
    {
        AnimatorConditionMode mode = expectedValue ? AnimatorConditionMode.If : AnimatorConditionMode.IfNot;
        AnimatorStateTransition existing = null;

        foreach (AnimatorStateTransition t in from.transitions)
        {
            if (t.destinationState == to)
            {
                existing = t;
                break;
            }
        }

        if (existing == null)
        {
            existing = from.AddTransition(to);
        }

        existing.hasExitTime = false;
        existing.hasFixedDuration = true;
        existing.duration = 0f;
        existing.exitTime = 0f;
        existing.canTransitionToSelf = false;

        bool hasCondition = existing.conditions.Any(c => c.parameter == paramName && c.mode == mode);
        if (!hasCondition)
        {
            List<AnimatorCondition> keep = existing.conditions.Where(c => c.parameter != paramName).ToList();
            existing.conditions = keep.ToArray();
            existing.AddCondition(mode, 0f, paramName);
        }
    }

    private static void EnsureEnemyPrefabWiring()
    {
        GameObject prefabRoot = PrefabUtility.LoadPrefabContents(EnemyPrefabPath);
        if (prefabRoot == null) return;

        try
        {
            AnimatorController controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
            Animator anim = prefabRoot.GetComponent<Animator>();
            if (anim != null && controller != null && anim.runtimeAnimatorController != controller)
            {
                anim.runtimeAnimatorController = controller;
                PrefabUtility.SaveAsPrefabAsset(prefabRoot, EnemyPrefabPath);
            }
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(prefabRoot);
        }
    }
}
#endif
