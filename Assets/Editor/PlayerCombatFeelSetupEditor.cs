#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Trình cài đặt cơ chế Đòn Trên Không (AirSlash.asset) + Cảm giác đánh (Combat Feel) thuần cơ chế lên Player.
/// - Không tạo hoặc phát bất kỳ animation đánh / vệt kiếm giả nào (chờ tới khi bổ sung sprite đánh thật).
/// - Tự động dọn sạch Missing Script / SlashArcVFX nếu từng gắn trước đó.
/// </summary>
[InitializeOnLoad]
public static class PlayerCombatFeelSetupEditor
{
    private const string AttacksDir = "Assets/Data/Attacks";
    private const string AirSlashAssetPath = "Assets/Data/Attacks/AirSlash.asset";

    static PlayerCombatFeelSetupEditor()
    {
        EditorApplication.delayCall += AutoSetupIfNeeded;
    }

    private static void AutoSetupIfNeeded()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;

        AttackData airSlash = EnsureAirSlashAsset();

        Player player = Object.FindAnyObjectByType<Player>();
        if (player == null) return;

        bool hasMissingScript = GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(player.gameObject) > 0;
        bool hasLegacySlashArc = player.transform.Find("SlashArcVFX") != null;
        bool missingAirCtrl = player.GetComponent<PlayerAirSlashController>() == null;
        bool missingFeel = player.GetComponent<PlayerCombatFeel>() == null;
        bool missingAirAssetRef = false;

        if (player.TryGetComponent(out PlayerCombat combat))
        {
            SerializedObject combatSo = new SerializedObject(combat);
            SerializedProperty airProp = combatSo.FindProperty("airAttack");
            missingAirAssetRef = airProp != null && airProp.objectReferenceValue == null;
        }

        if (hasMissingScript || hasLegacySlashArc || missingAirCtrl || missingFeel || missingAirAssetRef)
        {
            ApplyAirSlashAndCombatFeel(player, airSlash);
        }
    }

    [MenuItem("Tools/Player/Setup Air Attack & Combat Feel")]
    public static void SetupMenuCommand()
    {
        AttackData airSlash = EnsureAirSlashAsset();

        Player player = Object.FindAnyObjectByType<Player>();
        if (player == null)
        {
            Debug.LogWarning("[CombatFeelSetup] Không tìm thấy Player trong Scene hiện tại.");
            return;
        }

        ApplyAirSlashAndCombatFeel(player, airSlash);
    }

    private static AttackData EnsureAirSlashAsset()
    {
        AttackData asset = AssetDatabase.LoadAssetAtPath<AttackData>(AirSlashAssetPath);
        if (asset != null)
        {
            return asset;
        }

        if (!Directory.Exists(AttacksDir))
        {
            Directory.CreateDirectory(AttacksDir);
        }

        asset = ScriptableObject.CreateInstance<AttackData>();
        asset.animStateName = ""; // Để trống hoàn toàn — chỉ điền tên state khi bạn cung cấp sprite đánh sau này
        asset.damage = 1;
        asset.windupDuration = 0.015f;
        asset.activeDuration = 0.16f;
        asset.recoveryDuration = 0.14f;
        asset.hitboxOffset = new Vector2(0.55f, -0.15f);
        asset.hitboxSize = new Vector2(2.7f, 2.8f);
        asset.knockback = new Vector2(7f, 3.5f);
        asset.compensateRunSpeed = true;
        asset.allowInAir = true;

        AssetDatabase.CreateAsset(asset, AirSlashAssetPath);
        AssetDatabase.SaveAssets();
        Debug.Log($"[CombatFeelSetup] Đã tạo cấu hình cơ chế Đòn Trên Không tại '{AirSlashAssetPath}'.");
        return asset;
    }

    private static void ApplyAirSlashAndCombatFeel(Player player, AttackData airSlash)
    {
        GameObject root = player.gameObject;
        Undo.RegisterFullObjectHierarchyUndo(root, "Setup Air Attack & Combat Feel (Mechanics Only)");

        // Dọn sạch script vệt kiếm giả / object SlashArcVFX nếu có
        GameObjectUtility.RemoveMonoBehavioursWithMissingScript(root);
        Transform legacySlashArc = root.transform.Find("SlashArcVFX");
        if (legacySlashArc != null)
        {
            Object.DestroyImmediate(legacySlashArc.gameObject);
        }

        // Khôi phục ArmWeapon về chuẩn (0,0,0) scale (1,1,1)
        Transform armWeapon = root.transform.Find("ArmWeapon");
        if (armWeapon != null)
        {
            armWeapon.localPosition = Vector3.zero;
            armWeapon.localRotation = Quaternion.identity;
            armWeapon.localScale = Vector3.one;
        }

        if (!root.TryGetComponent(out PlayerAirSlashController _))
        {
            root.AddComponent<PlayerAirSlashController>();
        }

        if (!root.TryGetComponent(out PlayerCombatFeel _))
        {
            root.AddComponent<PlayerCombatFeel>();
        }

        if (root.TryGetComponent(out PlayerCombat combat))
        {
            SerializedObject combatSo = new SerializedObject(combat);
            SerializedProperty airProp = combatSo.FindProperty("airAttack");
            if (airProp != null && airProp.objectReferenceValue == null)
            {
                airProp.objectReferenceValue = airSlash;
                combatSo.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        EditorUtility.SetDirty(root);
        if (root.scene.IsValid())
        {
            EditorSceneManager.MarkSceneDirty(root.scene);
        }

        Debug.Log("[CombatFeelSetup] Đã thiết lập thuần cơ chế Đòn Trên Không + Cảm giác đánh (0 animation đánh giả)!");
    }
}
#endif
