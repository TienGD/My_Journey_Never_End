#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Tự động kiểm tra và dựng cấu trúc Hierarchy + Combat chuẩn cho Player & Enemy:
/// - Player: Body (Order 10), ArmWeapon (Order 11), AttackPoint, PlayerCombat (gán sẵn Slash1.asset).
/// - Enemy.prefab: gắn sẵn EnemyHealth để chỉnh máu trực tiếp trên Inspector.
/// Có thể gọi lại bất kỳ lúc nào qua menu Tools/Player/Setup Body & ArmWeapon Hierarchy.
/// </summary>
[InitializeOnLoad]
public static class PlayerHierarchySetupEditor
{
    private const string ControllerPath = "Assets/Animations/PlayerIDE/PlayerIDE1_0.controller";
    private const string DefaultBodySpritePath = "Assets/Sprites/TruePlayer/Body/Body1.png";
    private const string DefaultArmSpritePath = "Assets/Sprites/TruePlayer/Arm_weapon/aảrm1.png";
    private const string Slash1AssetDir = "Assets/Data/Attacks";
    private const string Slash1AssetPath = "Assets/Data/Attacks/Slash1.asset";
    private const string EnemyPrefabPath = "Assets/Prefabs/Enemy.prefab";

    static PlayerHierarchySetupEditor()
    {
        EditorApplication.delayCall += AutoSetupIfNeeded;
    }

    private static void AutoSetupIfNeeded()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;

        EnsureSlash1AttackAsset();
        EnsureEnemyPrefabHasHealth();

        Player player = Object.FindAnyObjectByType<Player>();
        if (player == null) return;

        bool missingBody = player.transform.Find("Body") == null;
        bool missingArm = player.transform.Find("ArmWeapon") == null;
        bool missingAttackPoint = player.transform.Find("AttackPoint") == null;
        bool hasRootRenderer = player.GetComponent<SpriteRenderer>() != null;
        bool missingCombat = player.GetComponent<PlayerCombat>() == null;

        if (missingBody || missingArm || missingAttackPoint || hasRootRenderer || missingCombat)
        {
            SetupPlayerHierarchy(player);
        }
    }

    [MenuItem("Tools/Player/Setup Body & ArmWeapon Hierarchy")]
    public static void SetupActiveScenePlayer()
    {
        EnsureSlash1AttackAsset();
        EnsureEnemyPrefabHasHealth();

        Player player = Object.FindAnyObjectByType<Player>();
        if (player == null)
        {
            Debug.LogWarning("[PlayerSetup] Không tìm thấy Player trong Scene hiện tại.");
            return;
        }

        SetupPlayerHierarchy(player);
    }

    private static AttackData EnsureSlash1AttackAsset()
    {
        AttackData asset = AssetDatabase.LoadAssetAtPath<AttackData>(Slash1AssetPath);
        if (asset != null) return asset;

        if (!Directory.Exists(Slash1AssetDir))
        {
            Directory.CreateDirectory(Slash1AssetDir);
        }

        asset = ScriptableObject.CreateInstance<AttackData>();
        asset.animStateName = ""; // Để trống lúc chưa có clip chém — khi có clip chỉ cần điền 'Arm_Slash1'
        asset.damage = 1;
        asset.windupDuration = 0.02f;
        asset.activeDuration = 0.15f;
        asset.recoveryDuration = 0.15f;
        asset.hitboxOffset = new Vector2(0.7f, 0.1f);
        asset.hitboxSize = new Vector2(2.4f, 2.4f);
        asset.knockback = new Vector2(6f, 2.5f);
        asset.compensateRunSpeed = true;
        asset.allowInAir = true;

        AssetDatabase.CreateAsset(asset, Slash1AssetPath);
        AssetDatabase.SaveAssets();
        Debug.Log($"[PlayerSetup] Đã tạo file cấu hình đòn chém mặc định tại '{Slash1AssetPath}'.");
        return asset;
    }

    private static void EnsureEnemyPrefabHasHealth()
    {
        GameObject enemyPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(EnemyPrefabPath);
        if (enemyPrefab == null || enemyPrefab.GetComponent<EnemyHealth>() != null)
        {
            return;
        }

        using (PrefabUtility.EditPrefabContentsScope scope = new PrefabUtility.EditPrefabContentsScope(EnemyPrefabPath))
        {
            if (scope.prefabContentsRoot.GetComponent<EnemyHealth>() == null)
            {
                scope.prefabContentsRoot.AddComponent<EnemyHealth>();
                Debug.Log("[PlayerSetup] Đã gắn sẵn EnemyHealth lên Assets/Prefabs/Enemy.prefab!");
            }
        }
    }

    private static void SetupPlayerHierarchy(Player player)
    {
        GameObject root = player.gameObject;
        Undo.RegisterFullObjectHierarchyUndo(root, "Setup Player Hierarchy & Combat");

        Material sharedMat = null;
        Color tintColor = Color.white;
        int sortingLayerId = 0;
        int baseOrder = 10;

        SpriteRenderer rootSr = root.GetComponent<SpriteRenderer>();
        if (rootSr != null)
        {
            sharedMat = rootSr.sharedMaterial;
            tintColor = rootSr.color;
            sortingLayerId = rootSr.sortingLayerID;
            baseOrder = rootSr.sortingOrder;
        }
        else
        {
            Transform existingBody = root.transform.Find("Body");
            if (existingBody != null && existingBody.TryGetComponent(out SpriteRenderer existingBodySr))
            {
                sharedMat = existingBodySr.sharedMaterial;
                tintColor = existingBodySr.color;
                sortingLayerId = existingBodySr.sortingLayerID;
                baseOrder = existingBodySr.sortingOrder;
            }
        }

        // 1. Tạo / cập nhật child Body (Order: 10)
        Sprite bodySprite = AssetDatabase.LoadAssetAtPath<Sprite>(DefaultBodySpritePath);
        SpriteRenderer bodySr = EnsureVisualChild(root.transform, "Body", baseOrder, sortingLayerId, sharedMat, tintColor, bodySprite);

        // 2. Tạo / cập nhật child ArmWeapon (Order: 11)
        Sprite armSprite = AssetDatabase.LoadAssetAtPath<Sprite>(DefaultArmSpritePath);
        EnsureVisualChild(root.transform, "ArmWeapon", baseOrder + 1, sortingLayerId, sharedMat, tintColor, armSprite);

        // 3. Tạo / cập nhật child AttackPoint
        Transform attackPoint = root.transform.Find("AttackPoint");
        if (attackPoint == null)
        {
            GameObject apObj = new GameObject("AttackPoint");
            attackPoint = apObj.transform;
            attackPoint.SetParent(root.transform, false);
            attackPoint.localPosition = new Vector3(1.6f, 1.5f, 0f);
        }

        // 4. Xoá SpriteRenderer cũ trên root Player và trỏ tham chiếu sr sang Body
        SerializedObject playerSo = new SerializedObject(player);
        SerializedProperty srProp = playerSo.FindProperty("sr");
        if (srProp != null)
        {
            srProp.objectReferenceValue = bodySr;
            playerSo.ApplyModifiedPropertiesWithoutUndo();
        }

        if (rootSr != null)
        {
            Object.DestroyImmediate(rootSr);
        }

        // 5. Gán Animator Controller 2 Layer chuẩn lên Animator của Player
        if (root.TryGetComponent(out Animator anim))
        {
            RuntimeAnimatorController controller = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(ControllerPath);
            if (controller != null)
            {
                anim.runtimeAnimatorController = controller;
                anim.Rebind();
            }
        }

        // 6. Gắn PlayerCombat và gán sẵn Slash1.asset + AttackPoint
        if (!root.TryGetComponent(out PlayerCombat combat))
        {
            combat = root.AddComponent<PlayerCombat>();
        }

        AttackData slash1 = EnsureSlash1AttackAsset();
        SerializedObject combatSo = new SerializedObject(combat);
        SerializedProperty groundAttackProp = combatSo.FindProperty("groundAttack");
        if (groundAttackProp != null && groundAttackProp.objectReferenceValue == null)
        {
            groundAttackProp.objectReferenceValue = slash1;
        }
        SerializedProperty attackPointProp = combatSo.FindProperty("attackPoint");
        if (attackPointProp != null && attackPointProp.objectReferenceValue == null)
        {
            attackPointProp.objectReferenceValue = attackPoint;
        }
        SerializedProperty hittableProp = combatSo.FindProperty("hittableLayers");
        if (hittableProp != null && hittableProp.intValue == 0)
        {
            hittableProp.intValue = LayerMask.GetMask("Enemy");
        }
        combatSo.ApplyModifiedPropertiesWithoutUndo();

        EditorUtility.SetDirty(root);
        if (root.scene.IsValid())
        {
            EditorSceneManager.MarkSceneDirty(root.scene);
        }

        Debug.Log("[PlayerSetup] Đã kết nối hoàn chỉnh PlayerCombat (phím J) + Slash1.asset + AttackPoint!");
    }

    private static SpriteRenderer EnsureVisualChild(
        Transform parent,
        string childName,
        int sortingOrder,
        int sortingLayerId,
        Material sharedMat,
        Color color,
        Sprite defaultSprite)
    {
        Transform child = parent.Find(childName);
        if (child == null)
        {
            GameObject childObj = new GameObject(childName);
            child = childObj.transform;
            child.SetParent(parent, false);
        }

        child.localPosition = Vector3.zero;
        child.localRotation = Quaternion.identity;
        child.localScale = Vector3.one;

        if (!child.TryGetComponent(out SpriteRenderer sr))
        {
            sr = child.gameObject.AddComponent<SpriteRenderer>();
        }

        if (sharedMat != null)
        {
            sr.sharedMaterial = sharedMat;
        }
        sr.color = color;
        sr.sortingLayerID = sortingLayerId;
        sr.sortingOrder = sortingOrder;
        if (defaultSprite != null)
        {
            sr.sprite = defaultSprite;
        }

        return sr;
    }
}
#endif
