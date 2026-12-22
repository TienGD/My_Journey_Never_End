#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Tạo Prefab thử thách Assets/Prefabs/LevelPart_6.prefab (Bamboo Gauntlet) dùng đúng các nested prefab sẵn có
/// (Ground, groundBehind, Enemy, Trap, TrapMove, Multitrap, CoinGenerator) và tự động đăng ký vào LevelGenerator của Scene hiện tại.
/// </summary>
public static class LevelPart6BuilderEditor
{
    private const string OutputPrefabPath = "Assets/Prefabs/LevelPart_6.prefab";

    private const string GroundPrefabPath = "Assets/Prefabs/Ground.prefab";
    private const string GroundBehindPrefabPath = "Assets/Prefabs/groundBehind.prefab";
    private const string EnemyPrefabPath = "Assets/Prefabs/Enemy.prefab";
    private const string TrapPrefabPath = "Assets/Prefabs/Trap.prefab";
    private const string TrapMovePrefabPath = "Assets/Prefabs/TrapMove.prefab";
    private const string MultiTrapPrefabPath = "Assets/Prefabs/Multitrap.prefab";
    private const string CoinGenPrefabPath = "Assets/Prefabs/CoinGenerator.prefab";

    [MenuItem("Tools/Level/Create LevelPart_6 (Challenge)")]
    public static void CreateLevelPart6()
    {
        GameObject groundPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(GroundPrefabPath);
        GameObject groundBehindPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(GroundBehindPrefabPath);
        GameObject enemyPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(EnemyPrefabPath);
        GameObject trapPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(TrapPrefabPath);
        GameObject trapMovePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(TrapMovePrefabPath);
        GameObject multiTrapPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(MultiTrapPrefabPath);
        GameObject coinGenPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(CoinGenPrefabPath);

        if (groundPrefab == null || groundBehindPrefab == null || enemyPrefab == null
            || trapPrefab == null || trapMovePrefab == null || multiTrapPrefab == null || coinGenPrefab == null)
        {
            Debug.LogError("[LevelPart6Builder] Thiếu một trong các prefab cơ sở trong Assets/Prefabs!");
            return;
        }

        GameObject root = new GameObject("LevelPart_6");
        root.layer = LayerMask.NameToLayer("Ground") >= 0 ? LayerMask.NameToLayer("Ground") : 7;
        root.tag = "Ground";

        try
        {
            // 1. Điểm mốc StartPoint, EndPoint, Limiter & component LimiterGizmor
            Transform startPoint = CreateMarker("StartPoint", root.transform, new Vector3(-50f, 2.89f, 0f), root.layer);
            Transform endPoint = CreateMarker("EndPoint", root.transform, new Vector3(62f, 1.41f, 0f), root.layer);
            Transform limiter = CreateMarker("Limiter", root.transform, new Vector3(20.4f, -1.5f, 0f), root.layer);

            LimiterGizmor gizmor = root.AddComponent<LimiterGizmor>();
            SerializedObject gizmorSo = new SerializedObject(gizmor);
            gizmorSo.FindProperty("start").objectReferenceValue = startPoint;
            gizmorSo.FindProperty("end").objectReferenceValue = endPoint;
            gizmorSo.FindProperty("groundLevel").objectReferenceValue = limiter;
            gizmorSo.ApplyModifiedPropertiesWithoutUndo();

            // =========================================================================
            // CHẶNG 1: Đường băng vào -> Cổng trượt (Slide Gate) -> Enemy phục kích
            // Ground_1 trải từ x = -50.0 đến x = -14.0 (mặt đất y = 2.46)
            // =========================================================================
            SpawnNested(groundPrefab, root.transform, "Ground_Entry", new Vector3(-32f, 0f, 0f), new Vector3(37.3f, 37.178062f, 1f));

            // Cổng gai treo ngược buộc người chơi bấm Shift trượt qua (đáy gai ~y=4.25: đứng cao 5.26 sẽ trúng, trượt cao 3.86 lọt êm)
            GameObject slideGateTrap = SpawnNested(trapPrefab, root.transform, "Trap_SlideGate", new Vector3(-35.5f, 5.45f, 0f), new Vector3(5.0f, -3.2f, 1f));
            SetTrapChance(slideGateTrap, 100f);

            // Dải xu thấp dẫn hướng trượt
            GameObject coinSlide = SpawnNested(coinGenPrefab, root.transform, "CoinGenerator_Slide", new Vector3(-35.5f, 3.25f, 0f), Vector3.one);
            SetCoinGenerator(coinSlide, 4, 6, 1.8f);

            // Enemy phục kích sau cổng trượt buộc đứng dậy chém J
            SpawnNested(enemyPrefab, root.transform, "Enemy_EntryGuard", new Vector3(-23f, 2.52f, 0f), null);

            // =========================================================================
            // CHẶNG 2: Hẻm vực 2 tầng (Tầng giữa -> Phân nhánh Tầng cao giàu xu / Tầng thấp bẫy cưa)
            // =========================================================================
            // Bệ bước tầng giữa: spans [-10.0 .. +5.0], mặt nền y = 7.20
            SpawnNested(groundBehindPrefab, root.transform, "Platform_MidStep", new Vector3(-2.5f, 6.2f, 0f), new Vector3(21f, 24f, 1f));
            SpawnNested(enemyPrefab, root.transform, "Enemy_MidGuard", new Vector3(1.5f, 7.25f, 0f), null);
            GameObject coinMid = SpawnNested(coinGenPrefab, root.transform, "CoinGenerator_Mid", new Vector3(-4.5f, 8.4f, 0f), Vector3.one);
            SetCoinGenerator(coinMid, 3, 5, 1.8f);

            // Nhánh trên (Thử thách cao + nhiều xu): spans [+7.35 .. +21.65], mặt nền y = 11.20 (nằm gọn trong khung camera)
            SpawnNested(groundBehindPrefab, root.transform, "Platform_HighReward", new Vector3(14.5f, 10.2f, 0f), new Vector3(20f, 24f, 1f));
            GameObject highTrap = SpawnNested(trapPrefab, root.transform, "Trap_HighSpike", new Vector3(10.8f, 12.15f, 0f), new Vector3(4.2f, 3.3f, 1f));
            SetTrapChance(highTrap, 100f);
            SpawnNested(enemyPrefab, root.transform, "Enemy_HighGuard", new Vector3(18.5f, 11.25f, 0f), null);
            GameObject coinHigh = SpawnNested(coinGenPrefab, root.transform, "CoinGenerator_HighJackpot", new Vector3(14.5f, 12.8f, 0f), Vector3.one);
            SetCoinGenerator(coinHigh, 5, 7, 1.8f);

            // Nhánh dưới (Rớt nền S / dự phòng): spans [+5.15 .. +20.85], mặt nền y = 3.60, có cưa di động tuần tra
            SpawnNested(groundBehindPrefab, root.transform, "Platform_LowRoute", new Vector3(13f, 2.6f, 0f), new Vector3(22f, 24f, 1f));
            GameObject lowSaw = SpawnNested(trapMovePrefab, root.transform, "TrapMove_LowSaw", new Vector3(11.5f, 8.35f, 0f), Vector3.one);
            SetTrapChance(lowSaw, 100f);

            // Bẫy MultiTrap (chết ngay) đặt dưới khe vực
            SpawnNested(multiTrapPrefab, root.transform, "Multitrap_Gap1", new Vector3(-11.5f, -3.2f, 0f), new Vector3(5.46f, 7.54f, 1f));
            SpawnNested(multiTrapPrefab, root.transform, "Multitrap_Gap2", new Vector3(23.5f, -3.2f, 0f), new Vector3(5.46f, 7.54f, 1f));

            // =========================================================================
            // CHẶNG 3: Nước rút cuối (Cưa di động -> Enemy -> Gai cuối + Xu vòng cung -> Ra cổng an toàn)
            // Ground_Exit trải từ x = +26.0 đến x = +62.0 (mặt đất y = 2.46)
            // =========================================================================
            SpawnNested(groundPrefab, root.transform, "Ground_Exit", new Vector3(44f, 0f, 0f), new Vector3(37.3f, 37.178062f, 1f));

            GameObject exitSaw = SpawnNested(trapMovePrefab, root.transform, "TrapMove_ExitSaw", new Vector3(33f, 7.2f, 0f), Vector3.one);
            SetTrapChance(exitSaw, 100f);

            SpawnNested(enemyPrefab, root.transform, "Enemy_FinalGuard", new Vector3(45f, 2.52f, 0f), null);

            GameObject finalTrap = SpawnNested(trapPrefab, root.transform, "Trap_FinalSpike", new Vector3(53.5f, 3.65f, 0f), new Vector3(4.6f, 3.6f, 1f));
            SetTrapChance(finalTrap, 100f);

            GameObject coinFinal = SpawnNested(coinGenPrefab, root.transform, "CoinGenerator_Final", new Vector3(53.5f, 7.3f, 0f), Vector3.one);
            SetCoinGenerator(coinFinal, 4, 6, 1.8f);

            // 2. Lưu thành Prefab tại Assets/Prefabs/LevelPart_6.prefab
            GameObject savedPrefab = PrefabUtility.SaveAsPrefabAsset(root, OutputPrefabPath);
            if (savedPrefab == null)
            {
                Debug.LogError($"[LevelPart6Builder] Không thể lưu prefab tại {OutputPrefabPath}!");
                return;
            }

            // 3. Tự động thêm LevelPart_6 vào danh sách levelPart của LevelGenerator trong Scene hiện tại
            RegisterInActiveLevelGenerator(savedPrefab.transform);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log($"[LevelPart6Builder] Đã tạo thành công {OutputPrefabPath} và đăng ký vào LevelGenerator!");
        }
        finally
        {
            Object.DestroyImmediate(root);
        }
    }

    private static Transform CreateMarker(string name, Transform parent, Vector3 localPos, int layer)
    {
        GameObject obj = new GameObject(name);
        obj.layer = layer;
        obj.transform.SetParent(parent, false);
        obj.transform.localPosition = localPos;
        return obj.transform;
    }

    private static GameObject SpawnNested(GameObject prefab, Transform parent, string name, Vector3 localPos, Vector3? localScale)
    {
        GameObject inst = PrefabUtility.InstantiatePrefab(prefab, parent) as GameObject;
        if (inst == null) return null;

        inst.name = name;
        inst.transform.localPosition = localPos;
        inst.transform.localRotation = Quaternion.identity;
        if (localScale.HasValue)
        {
            inst.transform.localScale = localScale.Value;
        }
        return inst;
    }

    private static void SetTrapChance(GameObject trapRoot, float chance)
    {
        if (trapRoot == null) return;
        Trap[] traps = trapRoot.GetComponentsInChildren<Trap>(true);
        foreach (Trap t in traps)
        {
            SerializedObject so = new SerializedObject(t);
            SerializedProperty prop = so.FindProperty("chanceToSpawn");
            if (prop != null)
            {
                prop.floatValue = chance;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
        }
    }

    private static void SetCoinGenerator(GameObject coinGenObj, int min, int max, float spacing)
    {
        if (coinGenObj == null || !coinGenObj.TryGetComponent(out CoinGenerator cg)) return;

        SerializedObject so = new SerializedObject(cg);
        SerializedProperty minProp = so.FindProperty("minCoins");
        SerializedProperty maxProp = so.FindProperty("maxCoins");
        SerializedProperty spacingProp = so.FindProperty("coinSpacing");

        if (minProp != null) minProp.intValue = min;
        if (maxProp != null) maxProp.intValue = max;
        if (spacingProp != null) spacingProp.floatValue = spacing;

        so.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void RegisterInActiveLevelGenerator(Transform newPartTransform)
    {
        LevelGenerator lg = Object.FindAnyObjectByType<LevelGenerator>();
        if (lg == null || newPartTransform == null) return;

        SerializedObject so = new SerializedObject(lg);
        SerializedProperty arrProp = so.FindProperty("levelPart");
        if (arrProp == null || !arrProp.isArray) return;

        for (int i = 0; i < arrProp.arraySize; i++)
        {
            if (arrProp.GetArrayElementAtIndex(i).objectReferenceValue == newPartTransform)
            {
                return;
            }
        }

        int newIdx = arrProp.arraySize;
        arrProp.InsertArrayElementAtIndex(newIdx);
        arrProp.GetArrayElementAtIndex(newIdx).objectReferenceValue = newPartTransform;
        so.ApplyModifiedPropertiesWithoutUndo();

        EditorUtility.SetDirty(lg);
        if (lg.gameObject.scene.IsValid())
        {
            EditorSceneManager.MarkSceneDirty(lg.gameObject.scene);
            EditorSceneManager.SaveScene(lg.gameObject.scene);
        }
    }
}
#endif
