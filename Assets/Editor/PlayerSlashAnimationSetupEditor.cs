#if UNITY_EDITOR
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Tự động tạo clip chém hoàn chỉnh Arm_Slash1.anim đủ 9 frame (PlayerCombat1 -> PlayerCombat9),
/// trong đó vết cắt Slade (Slade1 -> Slade2 -> Slade3) bắt đầu nổ ra chính xác từ Frame 6 (PlayerCombat6),
/// đồng bộ thời gian Hitbox Active của Slash1.asset & AirSlash.asset mà KHÔNG sửa bất kỳ dòng code gameplay cũ nào
/// và KHÔNG ghi đè Scale / Position mà người dùng đã tự căn trên Player/SlashVFX.
/// </summary>
[InitializeOnLoad]
public static class PlayerSlashAnimationSetupEditor
{
    private const string AnimDir = "Assets/Animations/PlayerCombat";
    private const string SlashClipPath = "Assets/Animations/PlayerCombat/Arm_Slash1.anim";
    private const string LegacyAirSlashClipPath = "Assets/Animations/PlayerCombat/Arm_AirSlash.anim";
    private const string ControllerPath = "Assets/Animations/PlayerIDE/PlayerIDE1_0.controller";
    private const string Slash1AssetPath = "Assets/Data/Attacks/Slash1.asset";
    private const string AirSlashAssetPath = "Assets/Data/Attacks/AirSlash.asset";
    private const string TargetStateName = "Arm_Slash1";
    private const string LegacyAirStateName = "Arm_AirSlash";

    private static readonly string[] ArmSpritePaths =
    {
        "Assets/Sprites/PlayerCombat/Arm/PlayerCombat1.png",
        "Assets/Sprites/PlayerCombat/Arm/PlayerCombat2.png",
        "Assets/Sprites/PlayerCombat/Arm/PlayerCombat3.png",
        "Assets/Sprites/PlayerCombat/Arm/PlayerCombat4.png",
        "Assets/Sprites/PlayerCombat/Arm/PlayerCombat5.png",
        "Assets/Sprites/PlayerCombat/Arm/PlayerCombat6.png",
        "Assets/Sprites/PlayerCombat/Arm/PlayerCombat7.png",
        "Assets/Sprites/PlayerCombat/Arm/PlayerCombat8.png",
        "Assets/Sprites/PlayerCombat/Arm/PlayerCombat9.png"
    };

    private static readonly string[] SladeSpritePaths =
    {
        "Assets/Sprites/PlayerCombat/Slade/Slade1.png",
        "Assets/Sprites/PlayerCombat/Slade/Slade3.png".Replace("Slade3", "Slade2"),
        "Assets/Sprites/PlayerCombat/Slade/Slade3.png"
    };

    private static readonly Vector3 DefaultSlashLocalOffset = new Vector3(0.85f, 0.16f, 0f);

    static PlayerSlashAnimationSetupEditor()
    {
        EditorApplication.delayCall += AutoEnsureSetupIfNeeded;
    }

    private static void AutoEnsureSetupIfNeeded()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;

        AnimationClip clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(SlashClipPath);
        Player player = Object.FindAnyObjectByType<Player>();
        bool missingSlashVfxChild = player != null && player.transform.Find("SlashVFX") == null;

        AttackData slash1 = AssetDatabase.LoadAssetAtPath<AttackData>(Slash1AssetPath);
        bool missingAnimName = slash1 != null && string.IsNullOrWhiteSpace(slash1.animStateName);

        if (clip == null || missingSlashVfxChild || missingAnimName)
        {
            SetupCompleteSlashAnimation();
        }
    }

    [MenuItem("Tools/Player/Setup Slash Animation (Arm + Slade)")]
    public static void SetupCompleteSlashAnimation()
    {
        Sprite[] armSprites = ArmSpritePaths.Select(LoadFirstSprite).ToArray();
        Sprite[] sladeSprites = SladeSpritePaths.Select(LoadFirstSprite).ToArray();

        if (armSprites.Length < 9 || armSprites.Any(s => s == null) || sladeSprites.Any(s => s == null))
        {
            Debug.LogError("[SlashAnimSetup] Không tìm thấy đủ 9 sprite trong Assets/Sprites/PlayerCombat/Arm hoặc 3 sprite trong Slade!");
            return;
        }

        // 1. Dọn sạch clip Arm_AirSlash.anim nếu tồn tại để khôi phục nguyên trạng
        if (AssetDatabase.LoadAssetAtPath<AnimationClip>(LegacyAirSlashClipPath) != null)
        {
            AssetDatabase.DeleteAsset(LegacyAirSlashClipPath);
        }

        // 2. Tạo / cập nhật clip Arm_Slash1.anim đủ 9 frame (vết cắt Slade bắt đầu từ Frame 6)
        AnimationClip slashClip = CreateOrUpdateSlashClip(armSprites, sladeSprites);

        // 3. Gắn clip vào state Arm_Slash1 trên Layer 1 và gỡ state Arm_AirSlash nếu có
        BindClipToAnimatorController(slashClip);

        // 4. Trả cả Slash1.asset và AirSlash.asset về dùng chung Arm_Slash1
        ConfigureAttackAssets();

        // 5. Đảm bảo ArmWeapon ở (0,0,0), giữ nguyên Scale & Position của SlashVFX người dùng đã căn và Rebind Animator
        Player player = Object.FindAnyObjectByType<Player>();
        if (player != null)
        {
            SetupPlayerSlashVFXChild(player);
        }

        AssetDatabase.SaveAssets();
        Debug.Log("[SlashAnimSetup] Đã khôi phục hoàn chỉnh trạng thái dùng chung Arm_Slash1 (đã gỡ Arm_AirSlash)!");
    }

    private static Sprite LoadFirstSprite(string assetPath)
    {
        Sprite direct = AssetDatabase.LoadAssetAtPath<Sprite>(assetPath);
        if (direct != null) return direct;

        return AssetDatabase.LoadAllAssetsAtPath(assetPath).OfType<Sprite>().FirstOrDefault();
    }

    private static AnimationClip CreateOrUpdateSlashClip(Sprite[] arm, Sprite[] slade)
    {
        if (!Directory.Exists(AnimDir))
        {
            Directory.CreateDirectory(AnimDir);
        }

        AnimationClip clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(SlashClipPath);
        bool isNew = clip == null;
        if (isNew)
        {
            clip = new AnimationClip { name = TargetStateName };
        }
        else
        {
            clip.ClearCurves();
        }

        const float fps = 60f;
        clip.frameRate = fps;

        EditorCurveBinding armSpriteBinding = EditorCurveBinding.PPtrCurve("ArmWeapon", typeof(SpriteRenderer), "m_Sprite");
        ObjectReferenceKeyframe[] armKeys =
        {
            new ObjectReferenceKeyframe { time = 0f / fps,  value = arm[0] },
            new ObjectReferenceKeyframe { time = 2f / fps,  value = arm[1] },
            new ObjectReferenceKeyframe { time = 4f / fps,  value = arm[2] },
            new ObjectReferenceKeyframe { time = 6f / fps,  value = arm[3] },
            new ObjectReferenceKeyframe { time = 8f / fps,  value = arm[4] },
            new ObjectReferenceKeyframe { time = 10f / fps, value = arm[5] },
            new ObjectReferenceKeyframe { time = 13f / fps, value = arm[6] },
            new ObjectReferenceKeyframe { time = 16f / fps, value = arm[7] },
            new ObjectReferenceKeyframe { time = 19f / fps, value = arm[8] },
            new ObjectReferenceKeyframe { time = 21f / fps, value = arm[8] }
        };
        AnimationUtility.SetObjectReferenceCurve(clip, armSpriteBinding, armKeys);

        EditorCurveBinding slashSpriteBinding = EditorCurveBinding.PPtrCurve("SlashVFX", typeof(SpriteRenderer), "m_Sprite");
        ObjectReferenceKeyframe[] slashSpriteKeys =
        {
            new ObjectReferenceKeyframe { time = 0f / fps,  value = null },
            new ObjectReferenceKeyframe { time = 10f / fps, value = slade[0] },
            new ObjectReferenceKeyframe { time = 13f / fps, value = slade[1] },
            new ObjectReferenceKeyframe { time = 16f / fps, value = slade[2] },
            new ObjectReferenceKeyframe { time = 19f / fps, value = null }
        };
        AnimationUtility.SetObjectReferenceCurve(clip, slashSpriteBinding, slashSpriteKeys);

        EditorCurveBinding slashEnabledBinding = EditorCurveBinding.FloatCurve("SlashVFX", typeof(SpriteRenderer), "m_Enabled");
        AnimationCurve enabledCurve = new AnimationCurve(
            new Keyframe(0f / fps, 0f),
            new Keyframe(10f / fps, 1f),
            new Keyframe(19f / fps, 0f),
            new Keyframe(21f / fps, 0f)
        );
        for (int i = 0; i < enabledCurve.length; i++)
        {
            AnimationUtility.SetKeyLeftTangentMode(enabledCurve, i, AnimationUtility.TangentMode.Constant);
            AnimationUtility.SetKeyRightTangentMode(enabledCurve, i, AnimationUtility.TangentMode.Constant);
        }
        AnimationUtility.SetEditorCurve(clip, slashEnabledBinding, enabledCurve);

        AnimationClipSettings settings = AnimationUtility.GetAnimationClipSettings(clip);
        settings.loopTime = false;
        AnimationUtility.SetAnimationClipSettings(clip, settings);

        AnimationEvent hitEvent = new AnimationEvent
        {
            time = 10f / fps,
            functionName = "AnimEvent_Hit"
        };
        AnimationUtility.SetAnimationEvents(clip, new[] { hitEvent });

        if (isNew)
        {
            AssetDatabase.CreateAsset(clip, SlashClipPath);
        }
        else
        {
            EditorUtility.SetDirty(clip);
        }

        return clip;
    }

    private static void BindClipToAnimatorController(AnimationClip slashClip)
    {
        AnimatorController controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
        if (controller == null) return;

        AnimatorControllerLayer[] layers = controller.layers;
        if (layers.Length <= 1) return;

        AnimatorStateMachine combatSm = layers[1].stateMachine;
        AnimatorState targetState = null;
        AnimatorState legacyAirState = null;

        foreach (ChildAnimatorState child in combatSm.states)
        {
            if (child.state == null) continue;
            if (child.state.name == TargetStateName)
            {
                targetState = child.state;
            }
            else if (child.state.name == LegacyAirStateName)
            {
                legacyAirState = child.state;
            }
        }

        if (legacyAirState != null)
        {
            combatSm.RemoveState(legacyAirState);
        }

        if (targetState == null)
        {
            targetState = combatSm.AddState(TargetStateName, new Vector3(600f, 110f, 0f));
        }

        targetState.motion = slashClip;
        targetState.speed = 1f;

        EditorUtility.SetDirty(targetState);
        EditorUtility.SetDirty(controller);
    }

    private static void ConfigureAttackAssets()
    {
        const float windupToFrame6 = 10f / 60f;
        const float activeSladeDuration = 9f / 60f;
        const float recoveryFrame9 = 0.045f;

        AttackData slash1 = AssetDatabase.LoadAssetAtPath<AttackData>(Slash1AssetPath);
        if (slash1 != null)
        {
            slash1.animStateName = TargetStateName;
            slash1.windupDuration = windupToFrame6;
            slash1.activeDuration = activeSladeDuration;
            slash1.recoveryDuration = recoveryFrame9;
            EditorUtility.SetDirty(slash1);
        }

        AttackData airSlash = AssetDatabase.LoadAssetAtPath<AttackData>(AirSlashAssetPath);
        if (airSlash != null)
        {
            airSlash.animStateName = TargetStateName;
            airSlash.windupDuration = windupToFrame6;
            airSlash.activeDuration = activeSladeDuration;
            airSlash.recoveryDuration = recoveryFrame9;
            EditorUtility.SetDirty(airSlash);
        }
    }

    private static void SetupPlayerSlashVFXChild(Player player)
    {
        GameObject root = player.gameObject;
        Undo.RegisterFullObjectHierarchyUndo(root, "Restore Player SlashVFX Child");

        Transform armTr = root.transform.Find("ArmWeapon");
        if (armTr != null)
        {
            armTr.localPosition = Vector3.zero;
        }

        Material sharedMat = null;
        int sortingLayerId = 0;
        int slashSortingOrder = 12;

        Transform body = root.transform.Find("Body");
        if (body != null && body.TryGetComponent(out SpriteRenderer bodySr))
        {
            sharedMat = bodySr.sharedMaterial;
            sortingLayerId = bodySr.sortingLayerID;
            slashSortingOrder = bodySr.sortingOrder + 2;
        }

        Transform slashVfx = root.transform.Find("SlashVFX");
        bool createdNew = false;
        if (slashVfx == null)
        {
            GameObject vfxObj = new GameObject("SlashVFX");
            slashVfx = vfxObj.transform;
            slashVfx.SetParent(root.transform, false);
            slashVfx.localPosition = DefaultSlashLocalOffset;
            slashVfx.localRotation = Quaternion.identity;
            slashVfx.localScale = Vector3.one;
            createdNew = true;
        }

        if (!slashVfx.TryGetComponent(out SpriteRenderer vfxSr))
        {
            vfxSr = slashVfx.gameObject.AddComponent<SpriteRenderer>();
        }

        if (createdNew && sharedMat != null)
        {
            vfxSr.sharedMaterial = sharedMat;
        }
        vfxSr.sortingLayerID = sortingLayerId;
        vfxSr.sortingOrder = slashSortingOrder;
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
