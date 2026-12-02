using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Modul 19B: Penyempurnaan Level2_Zona2_Pinggiran.unity secara utuh dan idempoten:
/// mengutuhkan area hijau utara + menggeser Gate_Zone2_To_Zone3 ke (0, 0, 50.5) & Exit_To_Zona3 ke (0, 1.5, 54.0),
/// menghapus Trash_Samples, merapikan 24 titik spawn SP15_Z2_* + menambah 8 titik SP19B_Z2_North_01..08 (32 titik),
/// mengonfigurasi TrashSpawnerManager murni Zona 2, menonaktifkan Zone2_IntroTrigger redundan,
/// serta menyetel HUD target 750, ShopManager (sellRenovasi=false), dan GameManager (allowBalaiDesaVictory=false).
/// </summary>
public static class Phase19BFixTool
{
    private const string Level1Path = "Assets/Scenes/Level1_Zona1_Pinggiran.unity";
    private const string Level2Path = "Assets/Scenes/Level2_Zona2_Pinggiran.unity";
    private const string GateMaterialPath = "Assets/Materials/Story/M_GateWood.mat";

    private static readonly string[] OrganicPrefabPaths =
    {
        "Assets/Prefabs/Trash/Trash_Organik.prefab"
    };

    private static readonly string[] AnorganicPrefabPaths =
    {
        "Assets/Prefabs/Trash/Trash_Anorganik_Botol.prefab",
        "Assets/Prefabs/Trash/Trash_Anorganik_Kaleng.prefab",
        "Assets/Prefabs/Trash/Trash_Anorganik_Kardus.prefab"
    };

    private static readonly string[] B3PrefabPaths =
    {
        "Assets/Prefabs/Trash/Trash_B3_Baterai.prefab",
        "Assets/Prefabs/Trash/Trash_B3_Bohlam.prefab",
        "Assets/Prefabs/Trash/Trash_B3_Jerigen.prefab"
    };

    private struct SpawnPreset
    {
        public string name;
        public Vector3 pos;

        public SpawnPreset(string name, float x, float z)
        {
            this.name = name;
            this.pos = new Vector3(x, 0f, z);
        }
    }

    // 24 titik SP15_Z2_* dirapikan tersebar alami di Selatan & Bantaran Utara (menghindari sungai Z[-2.8..10.0], jembatan |X|<4, dan spawn Kades).
    private static readonly SpawnPreset[] TidiedLegacyPresets =
    {
        new SpawnPreset("SP15_Z2_S_01",  27.5f, -15.5f),
        new SpawnPreset("SP15_Z2_S_02",   6.5f, -10.5f),
        new SpawnPreset("SP15_Z2_S_03", -23.0f, -10.0f),
        new SpawnPreset("SP15_Z2_S_04",  13.5f, -15.0f),
        new SpawnPreset("SP15_Z2_S_05",  18.0f,  -8.0f),
        new SpawnPreset("SP15_Z2_S_06",   8.5f, -21.0f),
        new SpawnPreset("SP15_Z2_S_07",  23.5f, -22.5f),
        new SpawnPreset("SP15_Z2_S_08",  25.5f,  -6.5f),
        new SpawnPreset("SP15_Z2_S_09", -28.0f, -18.5f),
        new SpawnPreset("SP15_Z2_S_10",  15.0f, -27.5f),
        new SpawnPreset("SP15_Z2_S_11", -17.5f, -24.0f),
        new SpawnPreset("SP15_Z2_S_12", -12.5f, -13.5f),

        new SpawnPreset("SP15_Z2_N_01",  16.5f,  17.5f),
        new SpawnPreset("SP15_Z2_N_02", -18.0f,  12.0f),
        new SpawnPreset("SP15_Z2_N_03", -25.5f,  16.5f),
        new SpawnPreset("SP15_Z2_N_04", -11.5f,  11.5f),
        new SpawnPreset("SP15_Z2_N_05",   9.5f,  16.5f),
        new SpawnPreset("SP15_Z2_N_06",  25.5f,  13.5f),
        new SpawnPreset("SP15_Z2_N_07",  -8.0f,  18.5f),
        new SpawnPreset("SP15_Z2_N_08", -28.5f,  11.5f),
        new SpawnPreset("SP15_Z2_N_09",  29.5f,  19.0f),
        new SpawnPreset("SP15_Z2_N_10",  -3.5f,  20.0f),
        new SpawnPreset("SP15_Z2_N_11",   6.5f,  12.5f),
        new SpawnPreset("SP15_Z2_N_12",  21.5f,  19.5f)
    };

    // 8 titik tambahan di area hijau utara (Z in [24..44], tersebar kiri & kanan, jarak antar titik >= 5m).
    private static readonly SpawnPreset[] NewNorthGreenPresets =
    {
        new SpawnPreset("SP19B_Z2_North_01", -24.0f, 25.5f),
        new SpawnPreset("SP19B_Z2_North_02",  -9.5f, 27.0f),
        new SpawnPreset("SP19B_Z2_North_03",  11.5f, 26.5f),
        new SpawnPreset("SP19B_Z2_North_04",  25.5f, 28.0f),
        new SpawnPreset("SP19B_Z2_North_05", -21.0f, 36.5f),
        new SpawnPreset("SP19B_Z2_North_06",  -7.5f, 40.5f),
        new SpawnPreset("SP19B_Z2_North_07",  10.5f, 37.5f),
        new SpawnPreset("SP19B_Z2_North_08",  23.5f, 42.5f)
    };

    [MenuItem("YeVillage/19B - Polish Level 2 Zona 2 (Full Map, Spawner, HUD & Shop)")]
    public static void ApplyAllFixes()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
        {
            Debug.LogWarning("[Phase19B] Eksekusi dibatalkan oleh pengguna karena scene memiliki perubahan belum tersimpan.");
            return;
        }

        Scene originalScene = SceneManager.GetActiveScene();
        string originalScenePath = originalScene.IsValid() ? originalScene.path : string.Empty;

        try
        {
            GuardLevel1GameManagerIfPresent();
            FixLevel2Scene();

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[Phase19B] Seluruh penyempurnaan Modul 19B pada Level2_Zona2_Pinggiran berhasil diterapkan.");
        }
        finally
        {
            if (!string.IsNullOrEmpty(originalScenePath) && File.Exists(originalScenePath))
            {
                EditorSceneManager.OpenScene(originalScenePath, OpenSceneMode.Single);
            }
        }
    }

    private static void GuardLevel1GameManagerIfPresent()
    {
        if (!File.Exists(Level1Path)) return;

        Scene scene1 = EditorSceneManager.OpenScene(Level1Path, OpenSceneMode.Single);
        GameManager gm = FindFirstInScene<GameManager>(scene1);
        if (gm != null && gm.allowBalaiDesaVictory)
        {
            gm.allowBalaiDesaVictory = false;
            EditorUtility.SetDirty(gm);
            EditorSceneManager.MarkSceneDirty(scene1);
            EditorSceneManager.SaveScene(scene1);
            Debug.Log("[Phase19B] GameManager.allowBalaiDesaVictory di Level 1 disetel false.");
        }
    }

    private static void FixLevel2Scene()
    {
        if (!File.Exists(Level2Path))
        {
            Debug.LogError("[Phase19B] Scene tidak ditemukan: " + Level2Path);
            return;
        }

        Scene scene = EditorSceneManager.OpenScene(Level2Path, OpenSceneMode.Single);

        CleanupLeftoverZone3Objects(scene);
        RelocateNorthGateAndExits(scene);
        RemoveStaticSampleTrash(scene);

        Physics.SyncTransforms();

        List<Transform> allZona2Points = TidyAndExpandZona2SpawnPoints(scene);
        ConfigureTrashSpawner(scene, allZona2Points);
        ConfigureHudShopAndGameManager(scene);
        VerifyKeyZona2Features(scene);

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log("[Phase19B] Level2_Zona2_Pinggiran.unity tersimpan dengan " + allZona2Points.Count + " titik spawn Zona 2.");
    }

    // ================================================================
    // 1. HAPUS SISA OBJEK ZONA 3 & RAPATKAN GERBANG/PORTAL UTARA
    // ================================================================

    private static void CleanupLeftoverZone3Objects(Scene scene)
    {
        string[] forbiddenNames =
        {
            "Zona3_BalaiDesa",
            "BalaiDesa_Rusak",
            "BalaiDesa_Megah",
            "Zona3_BalaiDesa_Area",
            "Zone3_IntroTrigger"
        };

        int removed = 0;
        for (int i = 0; i < forbiddenNames.Length; i++)
        {
            GameObject found = FindByName(scene, forbiddenNames[i]);
            while (found != null)
            {
                UnityEngine.Object.DestroyImmediate(found);
                removed++;
                found = FindByName(scene, forbiddenNames[i]);
            }
        }

        if (removed > 0)
        {
            Debug.Log("[Phase19B] Menghapus " + removed + " sisa objek Zona 3 dari Level 2.");
        }
    }

    private static void RelocateNorthGateAndExits(Scene scene)
    {
        Transform storyRoot = FindOrCreateRoot(scene, "--- STORY / GATE ---");
        int obstacleLayer = ResolveLayer("Obstacle", 9);

        // 1. Geser Gate_Zone2_To_Zone3 ke ujung utara (0, 0, 50.5) & rapikan lebar barrier.
        GameObject gateObj = FindByName(scene, "Gate_Zone2_To_Zone3");
        if (gateObj == null)
        {
            gateObj = new GameObject("Gate_Zone2_To_Zone3");
        }
        gateObj.transform.SetParent(storyRoot, false);
        gateObj.transform.position = new Vector3(0f, 0f, 50.5f);
        gateObj.transform.rotation = Quaternion.identity;

        BoxCollider gateTrigger = gateObj.GetComponent<BoxCollider>();
        if (gateTrigger == null) gateTrigger = gateObj.AddComponent<BoxCollider>();
        gateTrigger.isTrigger = true;
        gateTrigger.center = new Vector3(0f, 2f, 0f);
        gateTrigger.size = new Vector3(18f, 4f, 4f);

        ZoneGate zoneGate = gateObj.GetComponent<ZoneGate>();
        if (zoneGate == null) zoneGate = gateObj.AddComponent<ZoneGate>();
        zoneGate.gateId = "Zone3";
        zoneGate.zoneLabel = "Zona 3";
        zoneGate.price = 300;
        zoneGate.targetSceneName = "Level3_Zona3_BalaiDesa";

        Material gateWood = LoadGateWoodMaterial();
        zoneGate.barrier = RebuildGateBarrier(gateObj.transform, 14f, gateWood, obstacleLayer);

        if (zoneGate.lockedSign != null)
        {
            zoneGate.lockedSign.transform.localPosition = new Vector3(0f, 3.6f, 0f);
        }
        if (zoneGate.unlockedSign != null)
        {
            zoneGate.unlockedSign.transform.localPosition = new Vector3(0f, 3.6f, 0f);
        }
        EditorUtility.SetDirty(zoneGate);

        // Pagar sayap kiri/kanan di Z = 50.5 menghubungkan gerbang 14m ke Boundary_West (-36.5) & Boundary_East (36.5)
        // sehingga pemain tetap tidak dapat memutar melewati gerbang terkunci sebelum membayar 300 poin.
        RebuildSideApproachFence(storyRoot, "NorthGate_SideFence_West", new Vector3(-21.5f, 0f, 50.5f), 29f, gateWood, obstacleLayer);
        RebuildSideApproachFence(storyRoot, "NorthGate_SideFence_East", new Vector3(21.5f, 0f, 50.5f), 29f, gateWood, obstacleLayer);

        // 2. Pindahkan Exit_To_Zona3 di balik gerbang utara: (0, 1.5, 54.0) (masih di atas Ground_North Z<=72 dan di dalam Boundary_North Z=58.5).
        GameObject exitToZone3 = FindByName(scene, "Exit_To_Zona3");
        if (exitToZone3 == null)
        {
            exitToZone3 = new GameObject("Exit_To_Zona3");
        }
        exitToZone3.transform.SetParent(storyRoot, false);
        exitToZone3.transform.position = new Vector3(0f, 1.5f, 54.0f);
        exitToZone3.transform.rotation = Quaternion.identity;

        BoxCollider exitCol = exitToZone3.GetComponent<BoxCollider>();
        if (exitCol == null) exitCol = exitToZone3.AddComponent<BoxCollider>();
        exitCol.isTrigger = true;
        exitCol.center = Vector3.zero;
        exitCol.size = new Vector3(12f, 4f, 3f);

        ZoneExitMarker exitMarker3 = exitToZone3.GetComponent<ZoneExitMarker>();
        if (exitMarker3 == null) exitMarker3 = exitToZone3.AddComponent<ZoneExitMarker>();
        exitMarker3.targetSceneName = "Level3_Zona3_BalaiDesa";
        exitMarker3.portalLabel = "Lanjut ke Zona 3";
        exitMarker3.requireZoneAccess = true;
        exitMarker3.requiredGateId = "Zone3";
        exitMarker3.loadOnEnter = false;
        exitMarker3.requireTargetScore = false;
        EditorUtility.SetDirty(exitMarker3);

        // 3. Verifikasi Exit_Back_To_Zone1 di (0, 1.5, -47).
        GameObject exitBack1 = FindByName(scene, "Exit_Back_To_Zone1");
        if (exitBack1 != null)
        {
            exitBack1.transform.position = new Vector3(0f, 1.5f, -47f);
            ZoneExitMarker backMarker = exitBack1.GetComponent<ZoneExitMarker>();
            if (backMarker != null)
            {
                backMarker.targetSceneName = "Level1_Zona1_Pinggiran";
                backMarker.portalLabel = "Kembali ke Zona 1";
                backMarker.requireZoneAccess = false;
                backMarker.loadOnEnter = false;
                EditorUtility.SetDirty(backMarker);
            }

            Text labelText = exitBack1.GetComponentInChildren<Text>(true);
            if (labelText != null)
            {
                labelText.text = "KEMBALI KE ZONA 1";
                EditorUtility.SetDirty(labelText);
            }
            else
            {
                WorldLabelBillboard.CreateLabel(exitBack1.transform, "KEMBALI KE ZONA 1",
                    new Color(0.12f, 0.34f, 0.22f), new Vector3(0f, 3.6f, 0f));
            }
        }

        // 4. Nonaktifkan Zone2_IntroTrigger redundan dan pindahkan ke titik spawn (0, 1, -38) karena StoryFlow sudah memutar Zona2 saat Start().
        GameObject introTrigger = FindByName(scene, "Zone2_IntroTrigger");
        if (introTrigger != null)
        {
            introTrigger.transform.position = new Vector3(0f, 1f, -38f);
            introTrigger.SetActive(false);
            EditorUtility.SetDirty(introTrigger);
        }
    }

    private static GameObject RebuildGateBarrier(Transform gateTransform, float width, Material woodMat, int obstacleLayer)
    {
        Transform existing = gateTransform.Find("Barrier");
        if (existing != null)
        {
            UnityEngine.Object.DestroyImmediate(existing.gameObject);
        }

        GameObject barrier = BuildWoodenFenceRun(gateTransform, "Barrier", new Vector3(0f, 1.35f, 0f), width, woodMat, obstacleLayer, includeSolidCollider: true);
        return barrier;
    }

    private static void RebuildSideApproachFence(Transform parent, string name, Vector3 worldPos, float width, Material woodMat, int obstacleLayer)
    {
        Transform existing = parent.Find(name);
        if (existing != null)
        {
            UnityEngine.Object.DestroyImmediate(existing.gameObject);
        }

        GameObject fence = BuildWoodenFenceRun(parent, name, Vector3.zero, width, woodMat, obstacleLayer, includeSolidCollider: true);
        fence.transform.position = new Vector3(worldPos.x, 1.35f, worldPos.z);
    }

    private static GameObject BuildWoodenFenceRun(
        Transform parent,
        string objectName,
        Vector3 localPos,
        float width,
        Material woodMat,
        int obstacleLayer,
        bool includeSolidCollider)
    {
        GameObject root = new GameObject(objectName);
        root.transform.SetParent(parent, false);
        root.transform.localPosition = localPos;
        root.layer = obstacleLayer;

        CreateWoodPiece(root.transform, "TopBeam", new Vector3(0f, 0.8f, 0f), new Vector3(width, 0.28f, 0.35f), woodMat, obstacleLayer);
        CreateWoodPiece(root.transform, "LowerBeam", new Vector3(0f, -0.5f, 0f), new Vector3(width, 0.28f, 0.35f), woodMat, obstacleLayer);

        int posts = Mathf.Max(2, Mathf.RoundToInt(width / 4.5f));
        for (int i = 0; i <= posts; i++)
        {
            float x = -width * 0.5f + width * i / posts;
            CreateWoodPiece(root.transform, "Post_" + i, new Vector3(x, 0f, 0f), new Vector3(0.24f, 2.7f, 0.35f), woodMat, obstacleLayer);
        }

        if (includeSolidCollider)
        {
            GameObject solid = new GameObject("SolidCollider");
            solid.transform.SetParent(root.transform, false);
            solid.layer = obstacleLayer;
            BoxCollider col = solid.AddComponent<BoxCollider>();
            col.center = Vector3.zero;
            col.size = new Vector3(width, 2.7f, 0.45f);
            col.isTrigger = false;
        }

        EditorUtility.SetDirty(root);
        return root;
    }

    private static void CreateWoodPiece(Transform parent, string name, Vector3 localPos, Vector3 scale, Material woodMat, int layer)
    {
        GameObject cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
        cube.name = name;
        cube.transform.SetParent(parent, false);
        cube.transform.localPosition = localPos;
        cube.transform.localScale = scale;
        cube.layer = layer;

        Collider col = cube.GetComponent<Collider>();
        if (col != null) UnityEngine.Object.DestroyImmediate(col);

        Renderer rend = cube.GetComponent<Renderer>();
        if (rend != null && woodMat != null) rend.sharedMaterial = woodMat;
    }

    private static Material LoadGateWoodMaterial()
    {
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(GateMaterialPath);
        if (mat != null) return mat;

        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null) shader = Shader.Find("Standard");
        mat = new Material(shader) { name = "M_GateWood" };
        mat.color = new Color(0.42f, 0.26f, 0.13f);
        Directory.CreateDirectory(Path.GetDirectoryName(GateMaterialPath));
        AssetDatabase.CreateAsset(mat, GateMaterialPath);
        return mat;
    }

    // ================================================================
    // 2. HAPUS TRASH_SAMPLES & RAPIKAN TITIK SPAWN ZONA 2 + SPAWNER
    // ================================================================

    private static void RemoveStaticSampleTrash(Scene scene)
    {
        GameObject samples = FindByName(scene, "Trash_Samples");
        if (samples != null)
        {
            UnityEngine.Object.DestroyImmediate(samples);
            Debug.Log("[Phase19B] GameObject Trash_Samples dihapus.");
        }

        // Bersihkan sampah statis nyasar di scene yang bukan bagian dari TrashSpawner runtime.
        List<TrashItem> looseItems = FindAllInScene<TrashItem>(scene);
        int removedLoose = 0;
        for (int i = 0; i < looseItems.Count; i++)
        {
            TrashItem item = looseItems[i];
            if (item == null) continue;
            if (item.GetComponentInParent<TrashBin>() != null) continue;
            UnityEngine.Object.DestroyImmediate(item.gameObject);
            removedLoose++;
        }

        if (removedLoose > 0)
        {
            Debug.Log("[Phase19B] Menghapus " + removedLoose + " objek TrashItem statis nyasar di scene.");
        }
    }

    private static List<Transform> TidyAndExpandZona2SpawnPoints(Scene scene)
    {
        GameObject expandedRoot = FindByName(scene, "SpawnPoints_Expanded");
        if (expandedRoot == null)
        {
            expandedRoot = new GameObject("SpawnPoints_Expanded");
            SceneManager.MoveGameObjectToScene(expandedRoot, scene);
        }

        Transform riverbank = expandedRoot.transform.Find("Zona2_Riverbank");
        if (riverbank == null)
        {
            GameObject rbObj = new GameObject("Zona2_Riverbank");
            rbObj.transform.SetParent(expandedRoot.transform, false);
            riverbank = rbObj.transform;
        }

        // Bersihkan titik SP19B_Z2_North_* lama agar selalu idempoten saat dijalankan berulang.
        for (int i = riverbank.childCount - 1; i >= 0; i--)
        {
            Transform child = riverbank.GetChild(i);
            if (child.name.StartsWith("SP19B_Z2_North_", StringComparison.Ordinal))
            {
                UnityEngine.Object.DestroyImmediate(child.gameObject);
            }
        }

        List<Transform> placedPoints = new List<Transform>();
        ApplySpawnPresetGroup(riverbank, TidiedLegacyPresets, 3.8f, placedPoints);
        ApplySpawnPresetGroup(riverbank, NewNorthGreenPresets, 4.8f, placedPoints);

        // Urutkan agar daftar inspector rapi & deterministik.
        placedPoints.Sort((a, b) => string.CompareOrdinal(a.name, b.name));
        for (int i = 0; i < placedPoints.Count; i++)
        {
            placedPoints[i].SetSiblingIndex(i);
        }

        return placedPoints;
    }

    private static void ApplySpawnPresetGroup(
        Transform parent,
        SpawnPreset[] presets,
        float minNeighborSpacing,
        List<Transform> placedPoints)
    {
        for (int i = 0; i < presets.Length; i++)
        {
            SpawnPreset preset = presets[i];
            Transform point = parent.Find(preset.name);
            if (point == null)
            {
                GameObject go = new GameObject(preset.name);
                go.transform.SetParent(parent, false);
                point = go.transform;
            }

            Vector3 safePos = ResolveObstacleFreeGroundPoint(preset.pos, minNeighborSpacing, placedPoints);
            point.position = safePos;
            point.rotation = Quaternion.identity;
            point.localScale = Vector3.one;
            EditorUtility.SetDirty(point);
            placedPoints.Add(point);
        }
    }

    private static Vector3 ResolveObstacleFreeGroundPoint(Vector3 desired, float minNeighborSpacing, List<Transform> existing)
    {
        Vector3 candidate = desired;
        if (IsCandidateValid(candidate, minNeighborSpacing, existing))
        {
            return SnapYToGround(candidate);
        }

        // Cari titik aman terdekat bila lokasi default bersentuhan dengan pohon/batu/tetangga.
        for (float radius = 1.2f; radius <= 7.5f; radius += 1.2f)
        {
            for (int step = 0; step < 12; step++)
            {
                float rad = step * (Mathf.PI * 2f / 12f);
                Vector3 test = new Vector3(
                    Mathf.Clamp(desired.x + Mathf.Cos(rad) * radius, -32f, 32f),
                    desired.y,
                    Mathf.Clamp(desired.z + Mathf.Sin(rad) * radius, -33f, 46.5f));

                if (IsCandidateValid(test, minNeighborSpacing, existing))
                {
                    return SnapYToGround(test);
                }
            }
        }

        return SnapYToGround(desired);
    }

    private static bool IsCandidateValid(Vector3 pos, float minSpacing, List<Transform> existing)
    {
        // Hindari sungai & jembatan Zona 2.
        if (pos.z > -3.2f && pos.z < 10.2f) return false;
        if (Mathf.Abs(pos.x) < 4.0f && pos.z > -4.5f && pos.z < 11.5f) return false;

        // Hindari area langsung di depan spawn Kades (0, 0.1, -38).
        if (Vector2.Distance(new Vector2(pos.x, pos.z), new Vector2(0f, -38f)) < 5.5f) return false;

        float minSq = minSpacing * minSpacing;
        for (int i = 0; i < existing.Count; i++)
        {
            Vector3 ep = existing[i].position;
            float dx = ep.x - pos.x;
            float dz = ep.z - pos.z;
            if ((dx * dx + dz * dz) < minSq)
            {
                return false;
            }
        }

        int groundLayer = LayerMask.NameToLayer("Ground");
        int ignoreRaycast = LayerMask.NameToLayer("Ignore Raycast");
        int obstacleMask = ~0;
        if (groundLayer >= 0) obstacleMask &= ~(1 << groundLayer);
        if (ignoreRaycast >= 0) obstacleMask &= ~(1 << ignoreRaycast);

        Collider[] hits = Physics.OverlapSphere(pos + Vector3.up * 0.65f, 0.9f, obstacleMask, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < hits.Length; i++)
        {
            if (hits[i] != null && hits[i].name.IndexOf("Ground", StringComparison.OrdinalIgnoreCase) < 0)
            {
                return false;
            }
        }

        return true;
    }

    private static Vector3 SnapYToGround(Vector3 pos)
    {
        if (Physics.Raycast(new Vector3(pos.x, 8f, pos.z), Vector3.down, out RaycastHit hit, 20f, ~0, QueryTriggerInteraction.Ignore))
        {
            if (hit.collider != null && hit.collider.name.IndexOf("Ground", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                pos.y = hit.point.y;
                return pos;
            }
        }
        return new Vector3(pos.x, 0f, pos.z);
    }

    private static void ConfigureTrashSpawner(Scene scene, List<Transform> zona2Points)
    {
        TrashSpawner spawner = FindFirstInScene<TrashSpawner>(scene);
        if (spawner == null)
        {
            Debug.LogWarning("[Phase19B] TrashSpawner tidak ditemukan di Level 2.");
            return;
        }

        spawner.mode = TrashSpawner.SpawnerMode.ZonaQuota;
        spawner.zona1Target = 0;
        spawner.zona2Target = 16;
        spawner.zona3Target = 0;
        spawner.initialSpawnCount = 16;
        spawner.maxActiveTrash = 24;
        spawner.maxTrashOnMap = 24;
        spawner.occupiedRadius = 2.8f;
        spawner.minDistanceBetweenTrash = 2.8f;

        int groundLayer = LayerMask.NameToLayer("Ground");
        if (groundLayer >= 0) spawner.groundLayer = 1 << groundLayer;
        int obstacleLayer = LayerMask.NameToLayer("Obstacle");
        if (obstacleLayer >= 0) spawner.blockingLayers = 1 << obstacleLayer;

        SerializedObject so = new SerializedObject(spawner);
        SetTransformArrayProperty(so, "spawnPoints", Array.Empty<Transform>());
        SetTransformArrayProperty(so, "zona1SpawnPoints", Array.Empty<Transform>());
        SetTransformArrayProperty(so, "zona2SpawnPoints", zona2Points.ToArray());
        SetTransformArrayProperty(so, "zona3SpawnPoints", Array.Empty<Transform>());

        EnsurePrefabArrayIfEmpty(so, "organicPrefabs", OrganicPrefabPaths);
        EnsurePrefabArrayIfEmpty(so, "anorganicPrefabs", AnorganicPrefabPaths);
        EnsurePrefabArrayIfEmpty(so, "b3Prefabs", B3PrefabPaths);

        so.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(spawner);
    }

    private static void EnsurePrefabArrayIfEmpty(SerializedObject so, string propName, string[] paths)
    {
        SerializedProperty prop = so.FindProperty(propName);
        if (prop == null) return;

        bool hasValid = false;
        for (int i = 0; i < prop.arraySize; i++)
        {
            if (prop.GetArrayElementAtIndex(i).objectReferenceValue != null)
            {
                hasValid = true;
                break;
            }
        }
        if (hasValid) return;

        List<GameObject> loaded = new List<GameObject>();
        for (int i = 0; i < paths.Length; i++)
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(paths[i]);
            if (prefab != null) loaded.Add(prefab);
        }

        prop.arraySize = loaded.Count;
        for (int i = 0; i < loaded.Count; i++)
        {
            prop.GetArrayElementAtIndex(i).objectReferenceValue = loaded[i];
        }
    }

    private static void SetTransformArrayProperty(SerializedObject so, string propName, Transform[] items)
    {
        SerializedProperty prop = so.FindProperty(propName);
        if (prop == null) return;

        prop.arraySize = items.Length;
        for (int i = 0; i < items.Length; i++)
        {
            prop.GetArrayElementAtIndex(i).objectReferenceValue = items[i];
        }
    }

    // ================================================================
    // 3. HUD, SHOPMANAGER, GAMEMANAGER & VERIFIKASI FITUR ZONA 2
    // ================================================================

    private static void ConfigureHudShopAndGameManager(Scene scene)
    {
        // HUD target 750
        UIManager ui = FindFirstInScene<UIManager>(scene);
        if (ui != null)
        {
            ui.targetPoin = 750;
            ui.showTotalGoal = true;
            ui.targetReachedHint = "Target Zona 2 Tercapai! Buka Gerbang Utara [E] (300 Poin)";
            EditorUtility.SetDirty(ui);
        }

        // Player Kades & GerobakVisual
        GameObject kades = FindByName(scene, "Kades");
        if (kades == null) kades = FindByName(scene, "PF_Player_Kades");

        Transform gerobak = null;
        if (kades != null)
        {
            gerobak = FindDescendant(kades.transform, "GerobakVisual");

            B3DebuffVisualEffect b3Effect = kades.GetComponent<B3DebuffVisualEffect>();
            if (b3Effect == null) b3Effect = kades.AddComponent<B3DebuffVisualEffect>();
            TrashInventory inv = kades.GetComponent<TrashInventory>();
            if (inv != null)
            {
                SerializedObject soB3 = new SerializedObject(b3Effect);
                SerializedProperty invProp = soB3.FindProperty("inventory");
                if (invProp != null && invProp.objectReferenceValue == null)
                {
                    invProp.objectReferenceValue = inv;
                    soB3.ApplyModifiedPropertiesWithoutUndo();
                }
            }
            EditorUtility.SetDirty(b3Effect);
        }

        // TetuaDesa ShopManager: item Zona 1 & 2 aktif, sellRenovasi = false!
        ShopManager shop = FindFirstInScene<ShopManager>(scene);
        if (shop != null)
        {
            shop.sellKantong = true;
            shop.sellBoots = true;
            shop.sellSarungTangan = true;
            shop.sellGerobak = true;
            shop.sellMesinKompos = true;
            shop.sellMesinPress = true;
            shop.sellRenovasi = false;

            if (gerobak != null)
            {
                shop.gerobakVisual = gerobak.gameObject;
            }
            EditorUtility.SetDirty(shop);
        }

        // GameManager Level 2: allowBalaiDesaVictory = false
        GameManager gm = FindFirstInScene<GameManager>(scene);
        if (gm != null)
        {
            gm.allowBalaiDesaVictory = false;
            gm.balaiDesaRusak = null;
            gm.balaiDesaMegah = null;
            if (gm.trashSpawner == null)
            {
                gm.trashSpawner = FindFirstInScene<TrashSpawner>(scene);
            }
            EditorUtility.SetDirty(gm);
        }
    }

    private static void VerifyKeyZona2Features(Scene scene)
    {
        GameObject riverWater = FindByName(scene, "Zona2_RiverWater");
        if (riverWater != null)
        {
            riverWater.SetActive(true);
            Zona2WaterVisual visual = riverWater.GetComponent<Zona2WaterVisual>();
            Zona2WaterPurificationController ctrl = riverWater.GetComponent<Zona2WaterPurificationController>();
            if (ctrl != null && visual != null)
            {
                SerializedObject so = new SerializedObject(ctrl);
                SerializedProperty waterVisProp = so.FindProperty("waterVisual");
                if (waterVisProp != null && waterVisProp.objectReferenceValue == null)
                {
                    waterVisProp.objectReferenceValue = visual;
                    so.ApplyModifiedPropertiesWithoutUndo();
                }
            }
            EditorUtility.SetDirty(riverWater);
        }
        else
        {
            Debug.LogWarning("[Phase19B] Zona2_RiverWater tidak ditemukan di Level 2.");
        }

        GameObject blockers = FindByName(scene, "RiverWaterBlockers");
        if (blockers != null)
        {
            blockers.SetActive(true);
            EditorUtility.SetDirty(blockers);
        }
        else
        {
            Debug.LogWarning("[Phase19B] RiverWaterBlockers tidak ditemukan di Level 2.");
        }

        List<TrashBin> bins = FindAllInScene<TrashBin>(scene);
        for (int i = 0; i < bins.Count; i++)
        {
            TrashBin bin = bins[i];
            if (bin == null) continue;
            bin.gameObject.SetActive(true);

            bool hasSolidCollider = false;
            Collider[] cols = bin.GetComponentsInChildren<Collider>(true);
            for (int c = 0; c < cols.Length; c++)
            {
                if (!cols[c].isTrigger)
                {
                    hasSolidCollider = true;
                    break;
                }
            }

            if (!hasSolidCollider)
            {
                GameObject solid = new GameObject("SolidBodyCollider");
                solid.transform.SetParent(bin.transform, false);
                solid.transform.localPosition = new Vector3(0f, 0.575f, 0f);
                CapsuleCollider cap = solid.AddComponent<CapsuleCollider>();
                cap.direction = 1;
                cap.radius = 0.42f;
                cap.height = 1.15f;
                cap.isTrigger = false;
                EditorUtility.SetDirty(bin.gameObject);
            }
        }
    }

    // ================================================================
    // SCENE QUERY HELPERS
    // ================================================================

    private static Transform FindOrCreateRoot(Scene scene, string name)
    {
        GameObject existing = FindByName(scene, name);
        if (existing != null) return existing.transform;

        GameObject go = new GameObject(name);
        SceneManager.MoveGameObjectToScene(go, scene);
        return go.transform;
    }

    private static GameObject FindByName(Scene scene, string name)
    {
        GameObject[] roots = scene.GetRootGameObjects();
        for (int i = 0; i < roots.Length; i++)
        {
            Transform found = FindDescendant(roots[i].transform, name);
            if (found != null) return found.gameObject;
        }
        return null;
    }

    private static Transform FindDescendant(Transform root, string targetName)
    {
        if (root == null) return null;
        if (root.name == targetName) return root;

        for (int i = 0; i < root.childCount; i++)
        {
            Transform found = FindDescendant(root.GetChild(i), targetName);
            if (found != null) return found;
        }

        return null;
    }

    private static T FindFirstInScene<T>(Scene scene) where T : Component
    {
        GameObject[] roots = scene.GetRootGameObjects();
        for (int i = 0; i < roots.Length; i++)
        {
            T found = roots[i].GetComponentInChildren<T>(true);
            if (found != null) return found;
        }
        return null;
    }

    private static List<T> FindAllInScene<T>(Scene scene) where T : Component
    {
        List<T> list = new List<T>();
        GameObject[] roots = scene.GetRootGameObjects();
        for (int i = 0; i < roots.Length; i++)
        {
            list.AddRange(roots[i].GetComponentsInChildren<T>(true));
        }
        return list;
    }

    private static int ResolveLayer(string layerName, int fallbackIndex)
    {
        int layer = LayerMask.NameToLayer(layerName);
        return layer >= 0 ? layer : fallbackIndex;
    }
}
