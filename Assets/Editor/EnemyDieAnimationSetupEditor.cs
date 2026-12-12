#if UNITY_EDITOR
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.U2D.Sprites;
using UnityEngine;

/// <summary>
/// Đồng bộ import settings + custom pivot cho 8 sprite EnemyDie1..8 khớp với EnemyIDE,
/// tạo clip Assets/Animations/EnemyDie.anim (8 frames @ 16 FPS = 0.50s, Loop = false),
/// và nối state EnemyDie + parameter isDead trên enemy1_0.controller.
/// </summary>
public static class EnemyDieAnimationSetupEditor
{
    private const string ReferenceIdleSpritePath = "Assets/Sprites/EnemyIDE/enemy1.png";
    private const string DieClipPath = "Assets/Animations/EnemyDie.anim";
    private const string ControllerPath = "Assets/Animations/enemy1_0.controller";

    private const string IdleStateName = "EnemyIDE";
    private const string AttackStateName = "EnemyAttack";
    private const string DieStateName = "EnemyDie";
    private const string IsDeadParam = "isDead";

    private const float ReferencePpuFallback = 28f;
    // Căn X khớp tâm bàn chân với EnemyIDE (EnemyIDE feet_mid=68.5, anchor=77.5 -> +9px; EnemyDie1 feet_mid=63.0 -> +9px = 72.0), Y=11.0 cùng hàng đáy chân.
    private static readonly Vector2 DieCanvasAnchor = new Vector2(72f, 11f);

    private static readonly string[] DieSpritePaths =
    {
        "Assets/Sprites/EnemyDie/EnemyDie1.png",
        "Assets/Sprites/EnemyDie/EnemyDie2.png",
        "Assets/Sprites/EnemyDie/EnemyDie3.png",
        "Assets/Sprites/EnemyDie/EnemyDie4.png",
        "Assets/Sprites/EnemyDie/EnemyDie5.png",
        "Assets/Sprites/EnemyDie/EnemyDie6.png",
        "Assets/Sprites/EnemyDie/EnemyDie7.png",
        "Assets/Sprites/EnemyDie/EnemyDie8.png"
    };

    [MenuItem("Tools/Enemy/Setup Die Animation")]
    public static void SetupEnemyDieAnimation()
    {
        GetReferenceIdleSettings(
            out float targetPpu,
            out FilterMode targetFilterMode,
            out TextureImporterCompression targetCompression);

        int configured = ConfigureDieSpriteImporters(targetPpu, targetFilterMode, targetCompression, DieCanvasAnchor);
        if (configured < DieSpritePaths.Length)
        {
            Debug.LogError($"[EnemyDieSetup] Chỉ cấu hình được {configured}/{DieSpritePaths.Length} sprite trong Assets/Sprites/EnemyDie!");
            return;
        }

        AssetDatabase.Refresh();

        Sprite[] dieSprites = DieSpritePaths.Select(LoadFirstSprite).ToArray();
        if (dieSprites.Any(s => s == null))
        {
            Debug.LogError("[EnemyDieSetup] Không load được đầy đủ 8 Sprite từ Assets/Sprites/EnemyDie!");
            return;
        }

        AnimationClip dieClip = CreateOrUpdateDieClip(dieSprites);
        EnsureAnimatorControllerWiring(dieClip);

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        Debug.Log($"[EnemyDieSetup] Hoàn tất! Đã tạo {DieClipPath} (8 frames @ 16 FPS = 0.50s) và nối state {DieStateName} vào {ControllerPath}.");
    }

    private static void GetReferenceIdleSettings(
        out float ppu,
        out FilterMode filterMode,
        out TextureImporterCompression compression)
    {
        ppu = ReferencePpuFallback;
        filterMode = FilterMode.Point;
        compression = TextureImporterCompression.Uncompressed;

        TextureImporter refImporter = AssetImporter.GetAtPath(ReferenceIdleSpritePath) as TextureImporter;
        if (refImporter == null) return;

        ppu = refImporter.spritePixelsPerUnit;
        filterMode = refImporter.filterMode;
        compression = refImporter.textureCompression;
    }

    private static int ConfigureDieSpriteImporters(
        float targetPpu,
        FilterMode targetFilterMode,
        TextureImporterCompression targetCompression,
        Vector2 canvasAnchor)
    {
        SpriteDataProviderFactories factory = new SpriteDataProviderFactories();
        factory.Init();

        int configured = 0;

        foreach (string path in DieSpritePaths)
        {
            TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null) continue;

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
                            (canvasAnchor.x - r.x) / r.width,
                            (canvasAnchor.y - r.y) / r.height);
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

    private static AnimationClip CreateOrUpdateDieClip(Sprite[] sprites)
    {
        AnimationClip clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(DieClipPath);
        bool isNew = clip == null;
        if (isNew)
        {
            clip = new AnimationClip { name = DieStateName };
        }
        else
        {
            clip.ClearCurves();
        }

        const float fps = 16f;
        clip.frameRate = fps;

        EditorCurveBinding spriteBinding = EditorCurveBinding.PPtrCurve(string.Empty, typeof(SpriteRenderer), "m_Sprite");
        ObjectReferenceKeyframe[] keys = new ObjectReferenceKeyframe[sprites.Length];
        for (int i = 0; i < sprites.Length; i++)
        {
            keys[i] = new ObjectReferenceKeyframe
            {
                time = i / fps,
                value = sprites[i]
            };
        }

        AnimationUtility.SetObjectReferenceCurve(clip, spriteBinding, keys);

        AnimationClipSettings settings = AnimationUtility.GetAnimationClipSettings(clip);
        settings.loopTime = false;
        AnimationUtility.SetAnimationClipSettings(clip, settings);

        if (isNew)
        {
            AssetDatabase.CreateAsset(clip, DieClipPath);
        }
        else
        {
            EditorUtility.SetDirty(clip);
        }

        return clip;
    }

    private static void EnsureAnimatorControllerWiring(AnimationClip dieClip)
    {
        AnimatorController controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
        if (controller == null)
        {
            Debug.LogError($"[EnemyDieSetup] Không tìm thấy AnimatorController tại: {ControllerPath}");
            return;
        }

        if (!controller.parameters.Any(p => p.name == IsDeadParam && p.type == AnimatorControllerParameterType.Bool))
        {
            controller.AddParameter(IsDeadParam, AnimatorControllerParameterType.Bool);
        }

        AnimatorStateMachine sm = controller.layers[0].stateMachine;
        AnimatorState idleState = FindState(sm, IdleStateName) ?? sm.defaultState;
        AnimatorState attackState = FindState(sm, AttackStateName);
        AnimatorState dieState = FindState(sm, DieStateName);

        if (dieState == null)
        {
            dieState = sm.AddState(DieStateName, new Vector3(380f, 180f, 0f));
        }

        dieState.motion = dieClip;
        dieState.speed = 1f;

        // AnyState -> EnemyDie khi isDead == true
        AnimatorStateTransition anyToDie = sm.anyStateTransitions.FirstOrDefault(t => t.destinationState == dieState);
        if (anyToDie == null)
        {
            anyToDie = sm.AddAnyStateTransition(dieState);
        }
        anyToDie.hasExitTime = false;
        anyToDie.hasFixedDuration = true;
        anyToDie.duration = 0f;
        anyToDie.canTransitionToSelf = false;
        anyToDie.conditions = new[]
        {
            new AnimatorCondition { mode = AnimatorConditionMode.If, parameter = IsDeadParam }
        };

        // EnemyDie -> EnemyIDE khi isDead == false (khi tái sử dụng từ Object Pool)
        if (idleState != null)
        {
            AnimatorStateTransition dieToIdle = dieState.transitions.FirstOrDefault(t => t.destinationState == idleState);
            if (dieToIdle == null)
            {
                dieToIdle = dieState.AddTransition(idleState);
            }
            dieToIdle.hasExitTime = false;
            dieToIdle.hasFixedDuration = true;
            dieToIdle.duration = 0f;
            dieToIdle.canTransitionToSelf = false;
            dieToIdle.conditions = new[]
            {
                new AnimatorCondition { mode = AnimatorConditionMode.IfNot, parameter = IsDeadParam }
            };

            // Đảm bảo EnemyIDE -> EnemyAttack chỉ chạy khi isDead == false
            foreach (AnimatorStateTransition t in idleState.transitions)
            {
                if (t.destinationState == attackState && !t.conditions.Any(c => c.parameter == IsDeadParam))
                {
                    t.AddCondition(AnimatorConditionMode.IfNot, 0f, IsDeadParam);
                }
            }
            EditorUtility.SetDirty(idleState);
        }

        EditorUtility.SetDirty(dieState);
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
}
#endif
