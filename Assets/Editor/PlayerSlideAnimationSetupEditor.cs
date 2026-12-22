#if UNITY_EDITOR
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.U2D.Sprites;
using UnityEngine;

/// <summary>
/// Đồng bộ import settings + custom pivot cho bộ sprite TruePlayerSlide (body + ledge) khớp chuẩn TruePlayer (PPU=31, Point, Uncompressed, cùng cao độ mặt đất),
/// cập nhật trực tiếp Assets/Animations/playerSlide/bodySlide.anim (path: Body -> ledgeSlide1..3)
/// và Assets/Animations/playerSlide/armSlide.anim (path: ArmWeapon -> bodySlide1..3)
/// để khi bấm Shift trượt, cả thân trên + tay + chân + vệt bụi hiển thị khớp tuyệt đối trên PlayerIDE1_0.controller.
/// </summary>
public static class PlayerSlideAnimationSetupEditor
{
    private const string ReferenceBodySpritePath = "Assets/Sprites/TruePlayerRun/Body/body1.png";
    private const string BodySlideClipPath = "Assets/Animations/playerSlide/bodySlide.anim";
    private const string ArmSlideClipPath = "Assets/Animations/playerSlide/armSlide.anim";
    private const string ControllerPath = "Assets/Animations/PlayerIDE/PlayerIDE1_0.controller";

    private const float ReferencePpuFallback = 31f;
    // TruePlayerRun/Body đáy bàn chân ở 13px từ đáy canvas 128x128; TruePlayerSlide/ledge đáy ở 51px từ đáy -> bù Y = 51 - 13 = 38px để chạm đất chuẩn xác.
    private static readonly Vector2 SlideCanvasAnchor = new Vector2(64f, 38f);

    private static readonly string[] LedgeSlideSpritePaths =
    {
        "Assets/Sprites/TruePlayerSlide/ledge/ledgeSlide1.png",
        "Assets/Sprites/TruePlayerSlide/ledge/ledgeSlide2.png",
        "Assets/Sprites/TruePlayerSlide/ledge/ledgeSlide3.png"
    };

    private static readonly string[] BodySlideSpritePaths =
    {
        "Assets/Sprites/TruePlayerSlide/body/bodySlide1.png",
        "Assets/Sprites/TruePlayerSlide/body/bodySlide2.png",
        "Assets/Sprites/TruePlayerSlide/body/bodySlide3.png"
    };

    [MenuItem("Tools/Player/Setup TruePlayer Slide Animation")]
    public static void SetupTruePlayerSlideAnimation()
    {
        GetReferenceSettings(
            out float targetPpu,
            out FilterMode targetFilterMode,
            out TextureImporterCompression targetCompression);

        int configuredLedge = ConfigureSpriteImporters(LedgeSlideSpritePaths, targetPpu, targetFilterMode, targetCompression, SlideCanvasAnchor);
        int configuredBody = ConfigureSpriteImporters(BodySlideSpritePaths, targetPpu, targetFilterMode, targetCompression, SlideCanvasAnchor);

        if (configuredLedge < LedgeSlideSpritePaths.Length || configuredBody < BodySlideSpritePaths.Length)
        {
            Debug.LogError(
                $"[PlayerSlideSetup] Thiếu sprite trong TruePlayerSlide! " +
                $"ledge={configuredLedge}/{LedgeSlideSpritePaths.Length}, body={configuredBody}/{BodySlideSpritePaths.Length}");
            return;
        }

        AssetDatabase.Refresh();

        Sprite[] ledgeSprites = LedgeSlideSpritePaths.Select(LoadFirstSprite).ToArray();
        Sprite[] bodySprites = BodySlideSpritePaths.Select(LoadFirstSprite).ToArray();

        if (ledgeSprites.Any(s => s == null) || bodySprites.Any(s => s == null))
        {
            Debug.LogError("[PlayerSlideSetup] Không load được đầy đủ sub-sprite từ Assets/Sprites/TruePlayerSlide!");
            return;
        }

        AnimationClip bodyClip = UpdateSlideClip(BodySlideClipPath, "bodySlide", "Body", ledgeSprites);
        AnimationClip armClip = UpdateSlideClip(ArmSlideClipPath, "armSlide", "ArmWeapon", bodySprites);

        EnsureControllerSlideMotions(bodyClip, armClip);

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        Debug.Log(
            $"[PlayerSlideSetup] Hoàn tất! Đã đồng bộ 6 sprite TruePlayerSlide (PPU={targetPpu}, Filter={targetFilterMode}, Anchor={SlideCanvasAnchor}), " +
            $"cập nhật {BodySlideClipPath} (Body <- ledgeSlide1..3) và {ArmSlideClipPath} (ArmWeapon <- bodySlide1..3).");
    }

    private static void GetReferenceSettings(
        out float ppu,
        out FilterMode filterMode,
        out TextureImporterCompression compression)
    {
        ppu = ReferencePpuFallback;
        filterMode = FilterMode.Point;
        compression = TextureImporterCompression.Uncompressed;

        TextureImporter refImporter = AssetImporter.GetAtPath(ReferenceBodySpritePath) as TextureImporter;
        if (refImporter == null) return;

        ppu = refImporter.spritePixelsToUnits;
        filterMode = refImporter.filterMode;
        compression = refImporter.textureCompression;
    }

    private static int ConfigureSpriteImporters(
        string[] paths,
        float targetPpu,
        FilterMode targetFilterMode,
        TextureImporterCompression targetCompression,
        Vector2 canvasAnchor)
    {
        SpriteDataProviderFactories factory = new SpriteDataProviderFactories();
        factory.Init();

        int configured = 0;

        foreach (string path in paths)
        {
            TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null)
            {
                Debug.LogError($"[PlayerSlideSetup] Không tìm thấy TextureImporter tại: {path}");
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

    private static AnimationClip UpdateSlideClip(string clipPath, string clipName, string childPath, Sprite[] sprites)
    {
        AnimationClip clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(clipPath);
        bool isNew = clip == null;
        if (isNew)
        {
            clip = new AnimationClip { name = clipName };
        }
        else
        {
            clip.ClearCurves();
        }

        const float fps = 10f;
        clip.frameRate = fps;

        EditorCurveBinding spriteBinding = EditorCurveBinding.PPtrCurve(childPath, typeof(SpriteRenderer), "m_Sprite");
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
        settings.loopTime = true;
        AnimationUtility.SetAnimationClipSettings(clip, settings);

        if (isNew)
        {
            AssetDatabase.CreateAsset(clip, clipPath);
        }
        else
        {
            EditorUtility.SetDirty(clip);
        }

        return clip;
    }

    private static void EnsureControllerSlideMotions(AnimationClip bodyClip, AnimationClip armClip)
    {
        AnimatorController controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
        if (controller == null) return;

        AnimatorControllerLayer[] layers = controller.layers;
        if (layers.Length > 0)
        {
            AnimatorState bodySlide = FindState(layers[0].stateMachine, "Body_Slide");
            if (bodySlide != null)
            {
                bodySlide.motion = bodyClip;
                EditorUtility.SetDirty(bodySlide);
            }
        }

        if (layers.Length > 1)
        {
            AnimatorState armSlide = FindState(layers[1].stateMachine, "Arm_Slide");
            if (armSlide != null)
            {
                armSlide.motion = armClip;
                EditorUtility.SetDirty(armSlide);
            }
        }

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
