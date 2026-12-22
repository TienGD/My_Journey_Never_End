#if UNITY_EDITOR
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEditor.U2D.Sprites;
using UnityEngine;

/// <summary>
/// Đồng bộ import settings + custom pivot cho bộ sprite Knockout (Body/Ledge) và Light (Light1..9),
/// tạo các AnimationClip (Body_Knockout, Arm_Knockout, Light_Flash),
/// nối state & parameter isKnocked + VFX Layer trên PlayerIDE1_0.controller
/// và gắn sẵn child LightVFX chính giữa nhân vật trên Player.
/// </summary>
public static class PlayerKnockoutLightSetupEditor
{
    private const string AnimDir = "Assets/Animations/TruePlayerKnockout";
    private const string BodyKnockClipPath = "Assets/Animations/TruePlayerKnockout/Body_Knockout.anim";
    private const string ArmKnockClipPath = "Assets/Animations/TruePlayerKnockout/Arm_Knockout.anim";
    private const string LightFlashClipPath = "Assets/Animations/TruePlayerKnockout/Light_Flash.anim";
    private const string ControllerPath = "Assets/Animations/PlayerIDE/PlayerIDE1_0.controller";

    private const float ReferencePpu = 31f;
    private static readonly Vector2 KnockoutCanvasAnchor = new Vector2(64f, 0f);
    private static readonly Vector2 LightStarCanvasCenter = new Vector2(64f, 59f);

    private static readonly string[] LedgeKnockPaths =
    {
        "Assets/Sprites/Knockout/Ledge/LedgeKnock1.png",
        "Assets/Sprites/Knockout/Ledge/LedgeKnock2.png"
    };

    private static readonly string[] BodyKnockPaths =
    {
        "Assets/Sprites/Knockout/Body/BodyKnock1.png",
        "Assets/Sprites/Knockout/Body/BodyKnock2.png"
    };

    private static readonly string[] LightPaths =
    {
        "Assets/Sprites/Light/Light1.png",
        "Assets/Sprites/Light/Light2.png",
        "Assets/Sprites/Light/Light3.png",
        "Assets/Sprites/Light/Light4.png",
        "Assets/Sprites/Light/Light5.png",
        "Assets/Sprites/Light/Light6.png",
        "Assets/Sprites/Light/Light7.png",
        "Assets/Sprites/Light/Light8.png",
        "Assets/Sprites/Light/Light9.png"
    };

    [MenuItem("Tools/Player/Setup Knockout & Light Animation")]
    public static void SetupKnockoutAndLight()
    {
        int cLedge = ConfigureSprites(LedgeKnockPaths, ReferencePpu, KnockoutCanvasAnchor);
        int cBody = ConfigureSprites(BodyKnockPaths, ReferencePpu, KnockoutCanvasAnchor);
        int cLight = ConfigureSprites(LightPaths, ReferencePpu, LightStarCanvasCenter);

        if (cLedge < LedgeKnockPaths.Length || cBody < BodyKnockPaths.Length || cLight < LightPaths.Length)
        {
            Debug.LogError("[KnockoutLightSetup] Không tìm thấy đủ sprite trong Assets/Sprites/Knockout hoặc Assets/Sprites/Light!");
            return;
        }

        AssetDatabase.Refresh();

        Sprite[] ledgeSprites = LedgeKnockPaths.Select(LoadFirstSprite).ToArray();
        Sprite[] bodySprites = BodyKnockPaths.Select(LoadFirstSprite).ToArray();
        Sprite[] lightSprites = LightPaths.Select(LoadFirstSprite).ToArray();

        if (ledgeSprites.Any(s => s == null) || bodySprites.Any(s => s == null) || lightSprites.Any(s => s == null))
        {
            Debug.LogError("[KnockoutLightSetup] Không load được đầy đủ Sprite sau khi reimport!");
            return;
        }

        if (!Directory.Exists(AnimDir))
        {
            Directory.CreateDirectory(AnimDir);
        }

        AnimationClip bodyKnockClip = CreateOrUpdateSpriteClip(BodyKnockClipPath, "Body_Knockout", "Body", ledgeSprites, 8f, false);
        AnimationClip armKnockClip = CreateOrUpdateSpriteClip(ArmKnockClipPath, "Arm_Knockout", "ArmWeapon", bodySprites, 8f, false);
        AnimationClip lightFlashClip = CreateOrUpdateLightFlashClip(lightSprites);

        WireAnimatorController(bodyKnockClip, armKnockClip, lightFlashClip);

        Player player = Object.FindAnyObjectByType<Player>();
        if (player != null)
        {
            EnsurePlayerLightVfxChild(player);
        }

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        Debug.Log("[KnockoutLightSetup] Hoàn tất tạo Body_Knockout, Arm_Knockout, Light_Flash và gắn LightVFX vào Player!");
    }

    private static int ConfigureSprites(string[] paths, float ppu, Vector2 canvasAnchor)
    {
        SpriteDataProviderFactories factory = new SpriteDataProviderFactories();
        factory.Init();

        int count = 0;
        foreach (string path in paths)
        {
            TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null) continue;

            importer.textureType = TextureImporterType.Sprite;
            importer.spritePixelsToUnits = ppu;
            importer.filterMode = FilterMode.Point;
            importer.mipmapEnabled = false;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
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
            count++;
        }

        return count;
    }

    private static Sprite LoadFirstSprite(string assetPath)
    {
        Sprite direct = AssetDatabase.LoadAssetAtPath<Sprite>(assetPath);
        if (direct != null) return direct;

        return AssetDatabase.LoadAllAssetsAtPath(assetPath).OfType<Sprite>().FirstOrDefault();
    }

    private static AnimationClip CreateOrUpdateSpriteClip(
        string clipPath,
        string clipName,
        string childPath,
        Sprite[] sprites,
        float fps,
        bool loopTime)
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
        settings.loopTime = loopTime;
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

    private static AnimationClip CreateOrUpdateLightFlashClip(Sprite[] lightSprites)
    {
        AnimationClip clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(LightFlashClipPath);
        bool isNew = clip == null;
        if (isNew)
        {
            clip = new AnimationClip { name = "Light_Flash" };
        }
        else
        {
            clip.ClearCurves();
        }

        // 9 frames @ 24fps = 0.375s; frame 0 là Light1 lớn nhất che khuất toàn bộ nhân vật rồi thu nhỏ dần đến Light9
        const float fps = 24f;
        clip.frameRate = fps;

        EditorCurveBinding spriteBinding = EditorCurveBinding.PPtrCurve("LightVFX", typeof(SpriteRenderer), "m_Sprite");
        ObjectReferenceKeyframe[] spriteKeys = new ObjectReferenceKeyframe[lightSprites.Length + 1];
        for (int i = 0; i < lightSprites.Length; i++)
        {
            spriteKeys[i] = new ObjectReferenceKeyframe
            {
                time = i / fps,
                value = lightSprites[i]
            };
        }
        spriteKeys[lightSprites.Length] = new ObjectReferenceKeyframe
        {
            time = lightSprites.Length / fps,
            value = null
        };
        AnimationUtility.SetObjectReferenceCurve(clip, spriteBinding, spriteKeys);

        EditorCurveBinding enabledBinding = EditorCurveBinding.FloatCurve("LightVFX", typeof(SpriteRenderer), "m_Enabled");
        AnimationCurve enabledCurve = new AnimationCurve(
            new Keyframe(0f, 1f),
            new Keyframe(lightSprites.Length / fps, 0f)
        );
        for (int i = 0; i < enabledCurve.length; i++)
        {
            AnimationUtility.SetKeyLeftTangentMode(enabledCurve, i, AnimationUtility.TangentMode.Constant);
            AnimationUtility.SetKeyRightTangentMode(enabledCurve, i, AnimationUtility.TangentMode.Constant);
        }
        AnimationUtility.SetEditorCurve(clip, enabledBinding, enabledCurve);

        AnimationClipSettings settings = AnimationUtility.GetAnimationClipSettings(clip);
        settings.loopTime = false;
        AnimationUtility.SetAnimationClipSettings(clip, settings);

        if (isNew)
        {
            AssetDatabase.CreateAsset(clip, LightFlashClipPath);
        }
        else
        {
            EditorUtility.SetDirty(clip);
        }

        return clip;
    }

    private static void WireAnimatorController(AnimationClip bodyKnockClip, AnimationClip armKnockClip, AnimationClip lightFlashClip)
    {
        AnimatorController controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
        if (controller == null) return;

        if (!controller.parameters.Any(p => p.name == "isKnocked" && p.type == AnimatorControllerParameterType.Bool))
        {
            controller.AddParameter("isKnocked", AnimatorControllerParameterType.Bool);
        }

        AnimatorControllerLayer[] layers = controller.layers;
        if (layers.Length >= 1)
        {
            WireKnockoutLayer(layers[0].stateMachine, "Body_Knockout", bodyKnockClip, "Body_IDE", "Body_Run", "Body_Fall", new Vector3(820f, -110f, 0f));
        }

        if (layers.Length >= 2)
        {
            WireKnockoutLayer(layers[1].stateMachine, "Arm_Knockout", armKnockClip, "Arm_IDE", "Arm_Run", "Arm_Fall", new Vector3(820f, -110f, 0f));
        }

        // Layer 2: VFX Layer (Override, Weight = 1) điều khiển LightVFX độc lập
        int vfxLayerIndex = System.Array.FindIndex(layers, l => l.name == "VFX Layer");
        if (vfxLayerIndex < 0)
        {
            controller.AddLayer("VFX Layer");
            layers = controller.layers;
            vfxLayerIndex = layers.Length - 1;
        }

        AnimatorControllerLayer vfxLayer = layers[vfxLayerIndex];
        vfxLayer.defaultWeight = 1f;
        vfxLayer.blendingMode = AnimatorLayerBlendingMode.Override;
        layers[vfxLayerIndex] = vfxLayer;
        controller.layers = layers;

        AnimatorStateMachine vfxSm = vfxLayer.stateMachine;
        AnimatorState vfxIdle = FindState(vfxSm, "VFX_Idle");
        if (vfxIdle == null)
        {
            vfxIdle = vfxSm.AddState("VFX_Idle", new Vector3(260f, 110f, 0f));
        }
        vfxSm.defaultState = vfxIdle;

        AnimatorState lightState = FindState(vfxSm, "Light_Flash");
        if (lightState == null)
        {
            lightState = vfxSm.AddState("Light_Flash", new Vector3(540f, 110f, 0f));
        }
        lightState.motion = lightFlashClip;
        lightState.speed = 1f;

        EnsureReturnToState(lightState, vfxIdle, true, 1f);

        EditorUtility.SetDirty(vfxIdle);
        EditorUtility.SetDirty(lightState);
        EditorUtility.SetDirty(controller);
    }

    private static void WireKnockoutLayer(
        AnimatorStateMachine sm,
        string knockStateName,
        AnimationClip knockClip,
        string idleName,
        string runName,
        string fallName,
        Vector3 statePos)
    {
        AnimatorState knockState = FindState(sm, knockStateName);
        if (knockState == null)
        {
            knockState = sm.AddState(knockStateName, statePos);
        }
        knockState.motion = knockClip;
        knockState.speed = 1f;

        // Chặn các AnyState transition khác (Jump / Fall) không được cướp quyền khi isKnocked == true
        foreach (AnimatorStateTransition otherAny in sm.anyStateTransitions)
        {
            if (otherAny == null || otherAny.destinationState == knockState) continue;
            if (!otherAny.conditions.Any(c => c.parameter == "isKnocked"))
            {
                otherAny.AddCondition(AnimatorConditionMode.IfNot, 0f, "isKnocked");
            }
        }

        // AnyState -> Knockout khi isKnocked == true
        AnimatorStateTransition anyToKnock = sm.anyStateTransitions.FirstOrDefault(t => t.destinationState == knockState);
        if (anyToKnock == null)
        {
            anyToKnock = sm.AddAnyStateTransition(knockState);
        }
        anyToKnock.hasExitTime = false;
        anyToKnock.hasFixedDuration = true;
        anyToKnock.duration = 0f;
        anyToKnock.canTransitionToSelf = false;
        anyToKnock.conditions = new[]
        {
            new AnimatorCondition { mode = AnimatorConditionMode.If, parameter = "isKnocked", threshold = 0f }
        };

        // Knockout -> Idle / Run / Fall khi isKnocked == false
        AnimatorState idleState = FindState(sm, idleName);
        AnimatorState runState = FindState(sm, runName);
        AnimatorState fallState = FindState(sm, fallName);

        if (runState != null)
        {
            EnsureExitCondition(knockState, runState, new[]
            {
                new AnimatorCondition { mode = AnimatorConditionMode.IfNot, parameter = "isKnocked" },
                new AnimatorCondition { mode = AnimatorConditionMode.If, parameter = "isGrounded" },
                new AnimatorCondition { mode = AnimatorConditionMode.If, parameter = "isRunning" }
            });
        }

        if (idleState != null)
        {
            EnsureExitCondition(knockState, idleState, new[]
            {
                new AnimatorCondition { mode = AnimatorConditionMode.IfNot, parameter = "isKnocked" },
                new AnimatorCondition { mode = AnimatorConditionMode.If, parameter = "isGrounded" },
                new AnimatorCondition { mode = AnimatorConditionMode.IfNot, parameter = "isRunning" }
            });
        }

        if (fallState != null)
        {
            EnsureExitCondition(knockState, fallState, new[]
            {
                new AnimatorCondition { mode = AnimatorConditionMode.IfNot, parameter = "isKnocked" },
                new AnimatorCondition { mode = AnimatorConditionMode.IfNot, parameter = "isGrounded" }
            });
        }

        EditorUtility.SetDirty(knockState);
    }

    private static void EnsureExitCondition(AnimatorState from, AnimatorState to, AnimatorCondition[] conditions)
    {
        AnimatorStateTransition t = from.transitions.FirstOrDefault(tr => tr.destinationState == to);
        if (t == null)
        {
            t = from.AddTransition(to);
        }

        t.hasExitTime = false;
        t.hasFixedDuration = true;
        t.duration = 0f;
        t.exitTime = 0f;
        t.canTransitionToSelf = false;
        t.conditions = conditions;
    }

    private static void EnsureReturnToState(AnimatorState from, AnimatorState to, bool hasExitTime, float exitTime)
    {
        AnimatorStateTransition t = from.transitions.FirstOrDefault(tr => tr.destinationState == to);
        if (t == null)
        {
            t = from.AddTransition(to);
        }

        t.hasExitTime = hasExitTime;
        t.exitTime = exitTime;
        t.hasFixedDuration = true;
        t.duration = 0f;
        t.canTransitionToSelf = false;
        t.conditions = System.Array.Empty<AnimatorCondition>();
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

    private static void EnsurePlayerLightVfxChild(Player player)
    {
        GameObject root = player.gameObject;
        Undo.RegisterFullObjectHierarchyUndo(root, "Setup Player LightVFX Child");

        Material sharedMat = null;
        int sortingLayerId = 0;
        int sortingOrder = 13;

        Transform body = root.transform.Find("Body");
        if (body != null && body.TryGetComponent(out SpriteRenderer bodySr))
        {
            sharedMat = bodySr.sharedMaterial;
            sortingLayerId = bodySr.sortingLayerID;
            sortingOrder = bodySr.sortingOrder + 3;
        }

        Transform lightVfx = root.transform.Find("LightVFX");
        if (lightVfx == null)
        {
            GameObject vfxObj = new GameObject("LightVFX");
            lightVfx = vfxObj.transform;
            lightVfx.SetParent(root.transform, false);
        }

        lightVfx.localPosition = new Vector3(0f, 1.15f, 0f);
        lightVfx.localRotation = Quaternion.identity;
        lightVfx.localScale = new Vector3(1.6f, 1.6f, 1f);

        if (!lightVfx.TryGetComponent(out SpriteRenderer vfxSr))
        {
            vfxSr = lightVfx.gameObject.AddComponent<SpriteRenderer>();
        }

        if (sharedMat != null)
        {
            vfxSr.sharedMaterial = sharedMat;
        }
        vfxSr.sortingLayerID = sortingLayerId;
        vfxSr.sortingOrder = sortingOrder;
        vfxSr.sprite = null;
        vfxSr.enabled = false;

        if (root.TryGetComponent(out Animator anim))
        {
            anim.Rebind();
        }

        EditorUtility.SetDirty(root);
        if (root.scene.IsValid())
        {
            EditorSceneManager.MarkSceneDirty(root.scene);
        }
    }
}
#endif
