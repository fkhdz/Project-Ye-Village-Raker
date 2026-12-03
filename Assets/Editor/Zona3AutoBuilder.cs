using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

/// <summary>
/// Polish akhir Zona 3 "Balai Desa" sesuai GDD "Ye Village Raker":
/// 1. Hutan dan permukiman luar yang rapat mengikuti pagar Zona 3, ditambah
///    barisan pepohonan Quaternius yang rapi dan jalur masuk dari Zona 2 tetap terbuka.
/// 2. Sampah awal dengan bentuk 3D yang benar untuk Organik, Anorganik, dan B3,
///    plus 48 titik spawn seimbang di alun-alun dan halaman Balai Desa.
/// 3. Taman bunga khusus versi Balai Desa megah + partikel kilau renovasi yang
///    otomatis menyala saat bangunan megah diaktifkan.
/// 4. Menempatkan stasiun interaksi tiga tong Zona 3 di atas batu yang sudah ada
///    di sisi kiri jalan setapak samping kolam, sebelum gapura "BALAI DESA".
/// 5. Simpan otomatis ke prefab Zona3_BalaiDesa dan scene SampleScene.
///
/// Menu: YeVillage > Build Zona 3 Infinity &amp; Sampah Padat
/// Idempotent: grup hasil build sebelumnya dihapus lebih dulu.
/// </summary>
public static class Zona3AutoBuilder
{
    private const string ScenePath = "Assets/Scenes/SampleScene.unity";
    private const string PrefabPath = "Assets/Prefabs/Zona3_BalaiDesa.prefab";
    private const string RootName = "Zona3_BalaiDesa";
    private const string GroundName = "Ground";
    private const string Q = "Assets/ThirdParty/Quaternius";
    private const string SkyMaterialPath = "Assets/Materials/Ye_Village/M_Zona3_ClearSky.mat";
    private const string EdgeGroup = "PinggiranInfinity";
    private const string VillageGroup = "PermukimanWarga";
    private const string SpawnGroup = "SpawnPoints_Zona3";
    private const string InitialTrashGroup = "SampahAwal";
    private const string MegahGardenGroup = "TamanBunga_GDD";
    private const string MegahVfxName = "KilauRenovasi";
    private const string Zona3BinStationName = "TrashBins_Zona3";

    private const float AreaScale = 1.35f;      // perluasan perimeter/lantai Zona 3 (+35%)
    private const float BuildingScale = 1.4f;   // pembesaran Balai Desa (Rusak & Megah)
    private const int SpawnCount = 48;
    private const int MaxTrashOnMap = 56;
    private const float SpawnInterval = 3f;
    private const int SpawnClusterCount = 8;
    private const int SpawnsPerCluster = SpawnCount / SpawnClusterCount;

    [MenuItem("YeVillage/Build Zona 3 Infinity & Sampah Padat")]
    public static void Build()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            Debug.LogWarning("[Zona3AutoBuilder] Hentikan Play Mode sebelum membangun Zona 3.");
            return;
        }

        // Pastikan SampleScene terbuka lebih dulu agar prefab dan scene tetap sinkron.
        Scene scene = SceneManager.GetSceneByPath(ScenePath);
        if (!scene.IsValid() || !scene.isLoaded)
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        }
        SceneManager.SetActiveScene(scene);

        GameObject sceneRoot = FindNamedObject(scene, RootName);
        GameObject sceneGround = FindNamedObject(scene, GroundName);
        GameObject cameraObject = FindNamedObject(scene, "Main Camera");
        TrashSpawner sceneSpawner = FindTrashSpawner(scene);
        GameManager sceneGameManager = FindGameManager(scene);
        if (sceneRoot == null)
        {
            Debug.LogError("[Zona3AutoBuilder] Instance '" + RootName + "' tidak ada di SampleScene.");
            return;
        }

        if (sceneGround == null)
        {
            Debug.LogError("[Zona3AutoBuilder] Ground tidak ditemukan di SampleScene.");
            return;
        }

        Camera sceneCamera = cameraObject != null ? cameraObject.GetComponent<Camera>() : null;
        if (sceneCamera == null)
        {
            Debug.LogError("[Zona3AutoBuilder] Main Camera tidak ditemukan di SampleScene.");
            return;
        }

        if (sceneSpawner == null)
        {
            Debug.LogError("[Zona3AutoBuilder] TrashSpawnerManager/TrashSpawner tidak ditemukan di SampleScene.");
            return;
        }

        if (sceneGameManager == null)
        {
            Debug.LogError("[Zona3AutoBuilder] GameManager tidak ditemukan di SampleScene; renovasi tidak dapat menghentikan spawner.");
            return;
        }

        if (AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath) == null)
        {
            Debug.LogError("[Zona3AutoBuilder] Prefab tidak ditemukan: " + PrefabPath);
            return;
        }

        if (!ValidateBackdropModels())
        {
            return;
        }

        string[] trashPrefabPaths =
        {
            "Assets/Prefabs/Trash/Trash_Organik.prefab",
            "Assets/Prefabs/Trash/Trash_Anorganik.prefab",
            "Assets/Prefabs/Trash/Trash_B3.prefab"
        };
        if (!UpdateTrashPrefabVisuals(trashPrefabPaths))
        {
            return;
        }

        GameObject[] trashPrefabAssets = new GameObject[trashPrefabPaths.Length];
        for (int i = 0; i < trashPrefabPaths.Length; i++)
        {
            trashPrefabAssets[i] = AssetDatabase.LoadAssetAtPath<GameObject>(trashPrefabPaths[i]);
            if (trashPrefabAssets[i] == null)
            {
                Debug.LogError("[Zona3AutoBuilder] Prefab sampah tidak ditemukan: " + trashPrefabPaths[i]);
                return;
            }
        }

        // Tiga tong Zona 3 harus berdiri di atas batu yang sudah ada di sisi kiri
        // jalan setapak samping kolam, di luar gapura "BALAI DESA" (GDD 5.1).
        if (!TryFindPondSideBinStones(scene, out BinStonePlacement[] binStones))
        {
            return;
        }

        // ---------------------------------------------------------- prefab
        GameObject contents = PrefabUtility.LoadPrefabContents(PrefabPath);
        if (contents == null)
        {
            Debug.LogError("[Zona3AutoBuilder] Prefab tidak ditemukan: " + PrefabPath);
            return;
        }

        int spawnPoints;
        int initialTrash;
        int decorationObjects;

        try
        {
            RemoveChild(contents.transform, EdgeGroup);
            RemoveChild(contents.transform, VillageGroup);
            RemoveChild(contents.transform, InitialTrashGroup);
            RemoveChild(contents.transform, SpawnGroup);
            Transform megah = contents.transform.Find("Bangunan/BalaiDesa_Megah");
            if (megah == null)
            {
                throw new System.InvalidOperationException(
                    "[Zona3AutoBuilder] Bangunan/BalaiDesa_Megah tidak ditemukan di prefab.");
            }

            // Area diperluas +35%: lantai diperbesar dan kedua versi Balai Desa
            // diskalakan 1,4x lalu diratakan ke tanah sebelum spawn dihitung ulang.
            Transform rusak = contents.transform.Find("Bangunan/BalaiDesa_Rusak");
            ScaleBuilding(rusak);
            ScaleBuilding(megah);
            ExpandZona3Floor(contents.transform);

            RemoveChild(megah, MegahGardenGroup);
            RemoveChild(megah, MegahVfxName);
            RemoveExistingZona3SpawnPoints(contents.transform);

            Transform edge = BuildInfinityBackdrop(contents.transform);
            Transform village = BuildVillage(contents.transform);
            BuildMegahFlowerGarden(megah);
            BuildMegahVfx(megah);
            ConfigureGateSign(contents.transform);
            if (!BuildZona3TrashStation(contents.transform, binStones))
            {
                return;
            }
            Transform spawns = BuildSpawnPoints(contents.transform, megah);
            Transform trash = BuildInitialTrash(contents.transform, spawns);

            spawnPoints = spawns.childCount;
            initialTrash = trash.childCount;
            decorationObjects = edge.GetComponentsInChildren<Transform>(true).Length - 1
                              + village.GetComponentsInChildren<Transform>(true).Length - 1;
            if (decorationObjects < 80 || decorationObjects > 700)
            {
                throw new System.InvalidOperationException(
                    "[Zona3AutoBuilder] Jumlah dekorasi batas/desa harus 80-700; hasil saat ini " +
                    decorationObjects + ".");
            }

            GameObject saved = PrefabUtility.SaveAsPrefabAsset(contents, PrefabPath);
            if (saved == null)
            {
                Debug.LogError("[Zona3AutoBuilder] Gagal menyimpan prefab: " + PrefabPath);
                return;
            }
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(contents);
        }

        AssetDatabase.SaveAssets();
        AssetDatabase.ImportAsset(PrefabPath, ImportAssetOptions.ForceUpdate);
        AssetDatabase.Refresh();

        // ---------------------------------------------------------- scene
        if (PrefabUtility.IsPartOfPrefabInstance(sceneRoot))
        {
            PrefabUtility.RevertPrefabInstance(sceneRoot, InteractionMode.AutomatedAction);
            sceneRoot = FindNamedObject(scene, RootName);
            if (sceneRoot == null)
            {
                Debug.LogError("[Zona3AutoBuilder] Instance Zona 3 tidak ditemukan setelah override scene dibersihkan.");
                return;
            }
        }

        if (!RewireScene(scene, trashPrefabAssets))
        {
            return;
        }

        ExpandSceneGround(sceneGround);
        ConfigureClearSky(sceneCamera);
        EditorSceneManager.MarkSceneDirty(scene);
        if (!EditorSceneManager.SaveScene(scene))
        {
            Debug.LogError("[Zona3AutoBuilder] Gagal menyimpan scene: " + ScenePath);
            return;
        }
        AssetDatabase.SaveAssets();

        Debug.Log("[Zona3AutoBuilder] Selesai. Prefab: " + PrefabPath +
                  " | spawn Zona3=" + spawnPoints +
                  " | sampah awal=" + initialTrash +
                  " | objek dekorasi=" + decorationObjects);
    }

    // ------------------------------------------------------------------ pinggiran

    private static Transform BuildInfinityBackdrop(Transform root)
    {
        Transform edge = Group(root, EdgeGroup);
        System.Random rng = new System.Random(2026);
        BuildBoundaryFence(edge);
        BuildBoundaryRocks(edge, rng);
        BuildBoundaryVegetation(edge, rng);
        BuildOuterLandforms(edge, rng);
        return edge;
    }

    private static bool ValidateBackdropModels()
    {
        string[] paths =
        {
            Q + "/Environment/MedievalVillage/Props/Fence.fbx",
            Q + "/Environment/Nature/Rock_1.fbx",
            Q + "/Environment/Nature/Rock_2.fbx",
            Q + "/Environment/Nature/Rock_3.fbx",
            Q + "/Environment/Nature/Rock_Moss_1.fbx",
            Q + "/Environment/Nature/CommonTree_1.fbx",
            Q + "/Environment/Nature/CommonTree_2.fbx",
            Q + "/Environment/Nature/CommonTree_3.fbx",
            Q + "/Environment/Nature/Willow_1.fbx",
            Q + "/Environment/Nature/Willow_2.fbx",
            Q + "/Environment/Nature/Willow_3.fbx",
            Q + "/Environment/Nature/Bush_1.fbx",
            Q + "/Environment/Nature/Bush_2.fbx",
            Q + "/Environment/Nature/BushBerries_1.fbx",
            Q + "/Environment/Nature/Plant_1.fbx",
            Q + "/Environment/Nature/Plant_2.fbx",
            Q + "/Environment/Nature/Plant_3.fbx"
        };

        for (int i = 0; i < paths.Length; i++)
        {
            if (AssetDatabase.LoadAssetAtPath<GameObject>(paths[i]) == null)
            {
                Debug.LogError("[Zona3AutoBuilder] Aset backdrop tidak ditemukan: " + paths[i]);
                return false;
            }
        }

        return true;
    }

    private static void BuildBoundaryFence(Transform parent)
    {
        const float sideX = 15f * AreaScale;
        int index = 0;
        for (float z = -10.8f; z <= 19.4f; z += 3.05f)
        {
            Model(parent, "PagarBatas_Kiri_" + index.ToString("00"),
                "Environment/MedievalVillage/Props/Fence",
                new Vector3(-sideX, 0f, z), 90f, 2.5f);
            Model(parent, "PagarBatas_Kanan_" + index.ToString("00"),
                "Environment/MedievalVillage/Props/Fence",
                new Vector3(sideX, 0f, z), 90f, 2.5f);
            index++;
        }

        const float backZ = 15.5f * AreaScale;
        index = 0;
        for (float x = -18.9f; x <= 18.9f; x += 3.15f)
        {
            Model(parent, "PagarBatas_Belakang_" + index.ToString("00"),
                "Environment/MedievalVillage/Props/Fence",
                new Vector3(x, 0f, backZ), 0f, 2.5f);
            index++;
        }
    }

    private static void BuildBoundaryRocks(Transform parent, System.Random rng)
    {
        string[] rockModels =
        {
            "Environment/Nature/Rock_1",
            "Environment/Nature/Rock_2",
            "Environment/Nature/Rock_3",
            "Environment/Nature/Rock_Moss_1"
        };
        Vector3[] positions =
        {
            new Vector3(-14.1f * AreaScale, 0f, -10f * AreaScale),
            new Vector3(14.1f * AreaScale, 0f, -6f * AreaScale),
            new Vector3(-14.1f * AreaScale, 0f, 1f * AreaScale),
            new Vector3(14.1f * AreaScale, 0f, 7f * AreaScale),
            new Vector3(-11f * AreaScale, 0f, 15.1f * AreaScale),
            new Vector3(11f * AreaScale, 0f, 15.1f * AreaScale)
        };
        for (int i = 0; i < positions.Length; i++)
        {
            Vector3 scale = new Vector3(
                Rand(rng, 0.9f, 1.25f),
                Rand(rng, 0.55f, 0.8f),
                Rand(rng, 0.85f, 1.2f));
            Model(parent, "BatuBatas_" + i.ToString("00"),
                rockModels[rng.Next(0, rockModels.Length)],
                positions[i], Rand(rng, 0f, 360f), scale);
        }
    }

    private static void BuildBoundaryVegetation(Transform parent, System.Random rng)
    {
        BuildBoundaryTreeRow(parent, rng);
        BuildBoundaryBushRow(parent, rng);
    }

    private static void BuildBoundaryTreeRow(Transform parent, System.Random rng)
    {
        Vector3[] positions =
        {
            new Vector3(-13.7f, 0f, -7f),
            new Vector3(13.7f, 0f, -1f),
            new Vector3(-13.7f, 0f, 5f),
            new Vector3(13.7f, 0f, 11f),
            new Vector3(-9f, 0f, 14.5f),
            new Vector3(9f, 0f, 14.5f),
            new Vector3(-3f, 0f, 14.5f),
            new Vector3(3f, 0f, 14.5f)
        };
        for (int i = 0; i < positions.Length; i++)
        {
            float scale = Rand(rng, 0.9f, 1.2f);
            Model(parent, "PohonBatas_" + i.ToString("00"), RandomTree(rng),
                positions[i], Rand(rng, 0f, 360f), scale);
        }
    }

    private static void BuildBoundaryBushRow(Transform parent, System.Random rng)
    {
        string[] bushModels =
        {
            "Environment/Nature/Bush_1",
            "Environment/Nature/Bush_2"
        };
        Vector3[] positions =
        {
            new Vector3(-13.2f, 0f, -9f),
            new Vector3(13.2f, 0f, -8f),
            new Vector3(-13.2f, 0f, -3f),
            new Vector3(13.2f, 0f, 2f),
            new Vector3(-13.2f, 0f, 4f),
            new Vector3(13.2f, 0f, 9f),
            new Vector3(-10f, 0f, 14.6f),
            new Vector3(-7f, 0f, 14.6f),
            new Vector3(-4f, 0f, 14.6f),
            new Vector3(4f, 0f, 14.6f),
            new Vector3(7f, 0f, 14.6f),
            new Vector3(10f, 0f, 14.6f)
        };
        for (int i = 0; i < positions.Length; i++)
        {
            float scale = Rand(rng, 0.75f, 1.05f);
            Vector3 modelScale = new Vector3(scale * Rand(rng, 0.85f, 1.2f),
                scale * Rand(rng, 0.75f, 1.05f), scale * Rand(rng, 0.85f, 1.2f));
            Model(parent, "SemakBatas_" + i.ToString("00"),
                bushModels[rng.Next(0, bushModels.Length)],
                positions[i], Rand(rng, 0f, 360f), modelScale);
        }
    }

    private static void BuildOuterLandforms(Transform parent, System.Random rng)
    {
        string[] rockModels =
        {
            "Environment/Nature/Rock_1",
            "Environment/Nature/Rock_2",
            "Environment/Nature/Rock_3",
            "Environment/Nature/Rock_Moss_1"
        };
        Vector3[] rockPositions =
        {
            new Vector3(-23f, 0f, -15f),
            new Vector3(24f, 0f, -12f),
            new Vector3(-25f, 0f, 1f),
            new Vector3(26f, 0f, 8f),
            new Vector3(-22f, 0f, 23f),
            new Vector3(23f, 0f, 25f),
            new Vector3(-13f, 0f, 35f),
            new Vector3(14f, 0f, 36f)
        };

        for (int i = 0; i < rockPositions.Length; i++)
        {
            Vector3 scale = new Vector3(
                Rand(rng, 1.6f, 2.3f),
                Rand(rng, 0.3f, 0.5f),
                Rand(rng, 1.1f, 1.8f));
            Model(parent, "BatuHutan_" + i.ToString("00"),
                rockModels[rng.Next(0, rockModels.Length)],
                rockPositions[i], Rand(rng, 0f, 360f), scale);
        }

        string[] treeModels =
        {
            "Environment/Nature/CommonTree_1", "Environment/Nature/CommonTree_2",
            "Environment/Nature/CommonTree_3", "Environment/Nature/Willow_1",
            "Environment/Nature/Willow_2", "Environment/Nature/Willow_3",
            "Environment/Nature/CommonTree_2", "Environment/Nature/CommonTree_1",
            "Environment/Nature/CommonTree_3", "Environment/Nature/Willow_2",
            "Environment/Nature/CommonTree_1", "Environment/Nature/CommonTree_3",
            "Environment/Nature/Willow_1", "Environment/Nature/CommonTree_2",
            "Environment/Nature/Willow_3", "Environment/Nature/CommonTree_1",
            "Environment/Nature/CommonTree_3", "Environment/Nature/Willow_2",
            "Environment/Nature/CommonTree_2", "Environment/Nature/CommonTree_1",
            "Environment/Nature/Willow_1", "Environment/Nature/CommonTree_3",
            "Environment/Nature/CommonTree_2", "Environment/Nature/Willow_2",
            "Environment/Nature/CommonTree_1", "Environment/Nature/CommonTree_3",
            "Environment/Nature/Willow_3", "Environment/Nature/CommonTree_2",
            "Environment/Nature/CommonTree_1", "Environment/Nature/Willow_1"
        };
        Vector3[] treeLocations =
        {
            new Vector3(-24.5f, 0f, -15f), new Vector3(-24.5f, 0f, -10f),
            new Vector3(-24.5f, 0f, -5f), new Vector3(-24.5f, 0f, 0f),
            new Vector3(-24.5f, 0f, 5f), new Vector3(-24.5f, 0f, 10f),
            new Vector3(-24.5f, 0f, 15f), new Vector3(-24.5f, 0f, 20f),
            new Vector3(24.5f, 0f, -15f), new Vector3(24.5f, 0f, -10f),
            new Vector3(24.5f, 0f, -5f), new Vector3(24.5f, 0f, 0f),
            new Vector3(24.5f, 0f, 5f), new Vector3(24.5f, 0f, 10f),
            new Vector3(24.5f, 0f, 15f), new Vector3(24.5f, 0f, 20f),
            new Vector3(-20f, 0f, 35f), new Vector3(-15f, 0f, 35f),
            new Vector3(-10f, 0f, 35f), new Vector3(-5f, 0f, 35f),
            new Vector3(0f, 0f, 35f), new Vector3(5f, 0f, 35f),
            new Vector3(10f, 0f, 35f), new Vector3(15f, 0f, 35f),
            new Vector3(-15f, 0f, -20f), new Vector3(-10f, 0f, -20f),
            new Vector3(-5f, 0f, -20f), new Vector3(5f, 0f, -20f),
            new Vector3(10f, 0f, -20f), new Vector3(15f, 0f, -20f)
        };
        for (int i = 0; i < treeLocations.Length; i++)
        {
            Model(parent, "PohonCakrawala_" + i.ToString("00"), treeModels[i],
                treeLocations[i], Rand(rng, 0f, 360f), Rand(rng, 0.78f, 1.02f));
        }

        Vector3[] secondTreeRow =
        {
            new Vector3(-34f, 0f, -17f), new Vector3(-34f, 0f, -8f),
            new Vector3(-34f, 0f, 1f), new Vector3(-34f, 0f, 10f),
            new Vector3(-34f, 0f, 19f),
            new Vector3(34f, 0f, -17f), new Vector3(34f, 0f, -8f),
            new Vector3(34f, 0f, 1f), new Vector3(34f, 0f, 10f),
            new Vector3(34f, 0f, 19f),
            new Vector3(-24f, 0f, 40f), new Vector3(-16f, 0f, 40f),
            new Vector3(-8f, 0f, 40f), new Vector3(0f, 0f, 40f),
            new Vector3(8f, 0f, 40f), new Vector3(16f, 0f, 40f),
            new Vector3(24f, 0f, 40f),
            new Vector3(-18f, 0f, -30f), new Vector3(18f, 0f, -30f)
        };
        for (int i = 0; i < secondTreeRow.Length; i++)
        {
            float scale = Rand(rng, 0.82f, 1.12f);
            Model(parent, "PohonHutanLapisKedua_" + i.ToString("00"),
                RandomTree(rng), secondTreeRow[i], Rand(rng, 0f, 360f), scale);
        }

        string[] bushModels =
        {
            "Environment/Nature/Bush_1",
            "Environment/Nature/Bush_2"
        };
        Vector3[] bushLocations =
        {
            new Vector3(-24.5f, 0f, -17f), new Vector3(-24.5f, 0f, -8f),
            new Vector3(-24.5f, 0f, 2f), new Vector3(-24.5f, 0f, 12f),
            new Vector3(24.5f, 0f, -14f), new Vector3(24.5f, 0f, -4f),
            new Vector3(24.5f, 0f, 6f), new Vector3(24.5f, 0f, 16f),
            new Vector3(-15f, 0f, 35f), new Vector3(-5f, 0f, 35f),
            new Vector3(5f, 0f, 35f), new Vector3(15f, 0f, 35f)
        };
        for (int i = 0; i < bushLocations.Length; i++)
        {
            float scale = Rand(rng, 0.8f, 1.1f);
            Model(parent, "SemakCakrawala_" + i.ToString("00"),
                bushModels[rng.Next(0, bushModels.Length)],
                bushLocations[i], Rand(rng, 0f, 360f), scale);
        }

        Vector3[] secondBushRow =
        {
            new Vector3(-31f, 0f, -17f), new Vector3(-31f, 0f, -9f),
            new Vector3(-31f, 0f, -1f), new Vector3(-31f, 0f, 7f),
            new Vector3(-31f, 0f, 15f), new Vector3(-31f, 0f, 23f),
            new Vector3(31f, 0f, -17f), new Vector3(31f, 0f, -9f),
            new Vector3(31f, 0f, -1f), new Vector3(31f, 0f, 7f),
            new Vector3(31f, 0f, 15f), new Vector3(31f, 0f, 23f),
            new Vector3(-18f, 0f, 38f), new Vector3(-9f, 0f, 38f),
            new Vector3(0f, 0f, 38f), new Vector3(9f, 0f, 38f),
            new Vector3(18f, 0f, 38f)
        };
        for (int i = 0; i < secondBushRow.Length; i++)
        {
            float scale = Rand(rng, 0.82f, 1.18f);
            Vector3 modelScale = new Vector3(scale * Rand(rng, 0.9f, 1.2f),
                scale * Rand(rng, 0.75f, 1.05f), scale * Rand(rng, 0.9f, 1.2f));
            Model(parent, "SemakHutanLapisKedua_" + i.ToString("00"),
                bushModels[rng.Next(0, bushModels.Length)],
                secondBushRow[i], Rand(rng, 0f, 360f), modelScale);
        }

    }

    private static void BuildOuterVillageHomes(Transform parent, System.Random rng)
    {
        string[] houseModels =
        {
            "Environment/MedievalVillage/Buildings/House_1",
            "Environment/MedievalVillage/Buildings/House_2",
            "Environment/MedievalVillage/Buildings/House_3",
            "Environment/MedievalVillage/Buildings/House_4"
        };
        Vector3[] positions =
        {
            new Vector3(-29f, 0f, -9f),
            new Vector3(29f, 0f, -9f),
            new Vector3(-29f, 0f, 21f),
            new Vector3(29f, 0f, 21f)
        };

        for (int i = 0; i < positions.Length; i++)
        {
            GameObject house = Model(parent, "RumahPinggiran_" + i.ToString("00"),
                houseModels[i], positions[i],
                YawTowardCenter(positions[i]) + Rand(rng, -10f, 10f), 0.78f);
            AddHouseCollider(house);
            AddHouseYard(parent, positions[i], positions[i].x < 0f ? -1f : 1f, i + 10);
        }
    }

    private static void ExpandSceneGround(GameObject ground)
    {
        Undo.RecordObject(ground.transform, "Expand Zona 3 Ground");
        Vector3 scale = ground.transform.localScale;
        ground.transform.localScale = new Vector3(25f * AreaScale, scale.y, 25f * AreaScale);
        EditorUtility.SetDirty(ground.transform);
    }

    /// <summary>
    /// Memperbesar lantai alun-alun dan jalur masuk agar menutup area yang diperluas
    /// (tidak menyisakan celah tanah kosong di dalam pagar perimeter).
    /// </summary>
    private static void ExpandZona3Floor(Transform root)
    {
        Transform alun = root.Find("AlunAlun");
        if (alun == null) return;

        string[] floorNames = { "Lantai", "JalurMasuk" };
        for (int i = 0; i < floorNames.Length; i++)
        {
            Transform floor = alun.Find(floorNames[i]);
            if (floor == null) continue;
            Vector3 s = floor.localScale;
            floor.localScale = new Vector3(s.x * AreaScale, s.y, s.z * AreaScale);
            EditorUtility.SetDirty(floor);
        }
    }

    /// <summary>
    /// Memperbesar bangunan Balai Desa dan menurunkan/menaikkannya agar alas bangunan
    /// tetap menempel di tanah. Collider ikut terskala bersama transform sehingga tetap pas.
    /// </summary>
    private static void ScaleBuilding(Transform building)
    {
        if (building == null) return;

        // Idempotent: lewati bila skala sudah pernah diperbesar (hindari 1,4x berulang).
        if (building.localScale.x > 1.25f)
        {
            Debug.Log("[Zona3AutoBuilder] Bangunan " + building.name +
                      " sudah diperbesar (scale " + building.localScale.x.ToString("0.00") + "), dilewati.");
            return;
        }

        Bounds before = MeasureMeshBounds(building);
        building.localScale = building.localScale * BuildingScale;
        Bounds after = MeasureMeshBounds(building);

        if (before.size.y > 0.001f && after.size.y > 0.001f)
        {
            building.position += new Vector3(0f, before.min.y - after.min.y, 0f);
        }

        EditorUtility.SetDirty(building);
        Debug.Log("[Zona3AutoBuilder] Bangunan " + building.name + " diskalakan x" +
                  BuildingScale + " dan diratakan ke tanah (y=" +
                  building.position.y.ToString("0.000") + ").");
    }

    private static Bounds MeasureMeshBounds(Transform target)
    {
        MeshFilter[] filters = target.GetComponentsInChildren<MeshFilter>(true);
        bool hasBounds = false;
        Bounds bounds = new Bounds(target.position, Vector3.zero);
        for (int i = 0; i < filters.Length; i++)
        {
            Mesh mesh = filters[i].sharedMesh;
            if (mesh == null) continue;

            Transform t = filters[i].transform;
            Vector3 center = t.TransformPoint(mesh.bounds.center);
            Vector3 extents = t.TransformVector(mesh.bounds.extents);
            extents = new Vector3(Mathf.Abs(extents.x), Mathf.Abs(extents.y), Mathf.Abs(extents.z));
            Bounds world = new Bounds(center, extents * 2f);

            if (!hasBounds)
            {
                bounds = world;
                hasBounds = true;
            }
            else
            {
                bounds.Encapsulate(world);
            }
        }
        return bounds;
    }

    private static void ConfigureClearSky(Camera camera)
    {
        Color skyBlue = new Color(0.38f, 0.68f, 0.98f);
        Shader proceduralSky = Shader.Find("Skybox/Procedural");
        if (proceduralSky != null)
        {
            EnsureAssetFolder("Assets/Materials/Ye_Village");
            Material skybox = AssetDatabase.LoadAssetAtPath<Material>(SkyMaterialPath);
            if (skybox == null)
            {
                skybox = new Material(proceduralSky)
                {
                    name = "M_Zona3_ClearSky"
                };
                AssetDatabase.CreateAsset(skybox, SkyMaterialPath);
            }

            if (skybox.HasProperty("_SkyTint"))
                skybox.SetColor("_SkyTint", new Color(0.55f, 0.77f, 1f));
            if (skybox.HasProperty("_GroundColor"))
                skybox.SetColor("_GroundColor", new Color(0.5f, 0.68f, 0.82f));
            if (skybox.HasProperty("_AtmosphereThickness"))
                skybox.SetFloat("_AtmosphereThickness", 0.65f);
            if (skybox.HasProperty("_Exposure"))
                skybox.SetFloat("_Exposure", 1.2f);
            if (skybox.HasProperty("_SunSize"))
                skybox.SetFloat("_SunSize", 0.015f);
            EditorUtility.SetDirty(skybox);
            RenderSettings.skybox = skybox;
            camera.clearFlags = CameraClearFlags.Skybox;
        }
        else
        {
            Debug.LogWarning(
                "[Zona3AutoBuilder] Shader Skybox/Procedural tidak tersedia; memakai background biru solid.");
            camera.clearFlags = CameraClearFlags.SolidColor;
        }

        camera.backgroundColor = skyBlue;
        EditorUtility.SetDirty(camera);

        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = new Color(0.58f, 0.78f, 1f);
        RenderSettings.ambientEquatorColor = new Color(0.68f, 0.8f, 0.92f);
        RenderSettings.ambientGroundColor = new Color(0.38f, 0.48f, 0.34f);
        RenderSettings.ambientIntensity = 1.2f;

        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.Linear;
        RenderSettings.fogColor = new Color(0.58f, 0.77f, 0.94f);
        RenderSettings.fogStartDistance = 90f;
        RenderSettings.fogEndDistance = 220f;
        AssetDatabase.SaveAssets();
    }

    private static void EnsureAssetFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        string parent = System.IO.Path.GetDirectoryName(path).Replace('\\', '/');
        string folderName = System.IO.Path.GetFileName(path);
        if (!AssetDatabase.IsValidFolder(parent))
        {
            EnsureAssetFolder(parent);
        }
        AssetDatabase.CreateFolder(parent, folderName);
    }

    // ------------------------------------------------------------------ village

    private static Transform BuildVillage(Transform root)
    {
        Transform village = Group(root, VillageGroup);
        string[] houseModels =
        {
            "Environment/MedievalVillage/Buildings/House_1",
            "Environment/MedievalVillage/Buildings/House_2",
            "Environment/MedievalVillage/Buildings/House_3",
            "Environment/MedievalVillage/Buildings/House_4"
        };
        float[] houseRows = { -10f, -3f, 4f };
        float[] houseScales = { 0.82f, 0.86f, 0.84f };
        System.Random rng = new System.Random(3501);

        for (int sideIndex = 0; sideIndex < 2; sideIndex++)
        {
            float side = sideIndex == 0 ? -1f : 1f;
            for (int row = 0; row < houseRows.Length; row++)
            {
                Vector3 position = new Vector3(
                    side * (12.6f + Rand(rng, -0.3f, 0.3f)),
                    0f,
                    houseRows[row] + Rand(rng, -0.6f, 0.6f));
                string model = houseModels[(row + sideIndex) % houseModels.Length];
                float yaw = YawTowardCenter(position) + Rand(rng, -12f, 12f);
                GameObject house = Model(village, "RumahWarga_" + sideIndex + "_" + row,
                    model, position, yaw, houseScales[row]);
                AddHouseCollider(house);
                AddHouseYard(village, position, side, row);
            }
        }

        Vector3 blacksmithPosition = new Vector3(-12.9f, 0f, 10.4f);
        GameObject blacksmith = Model(village, "PandaiBesi",
            "Environment/MedievalVillage/Buildings/Blacksmith",
            blacksmithPosition, YawTowardCenter(blacksmithPosition) - 8f, 0.82f);
        AddHouseCollider(blacksmith);

        Vector3 innPosition = new Vector3(12.9f, 0f, 10.4f);
        GameObject inn = Model(village, "PenginapanDesa",
            "Environment/MedievalVillage/Buildings/Inn",
            innPosition, YawTowardCenter(innPosition) + 10f, 0.82f);
        AddHouseCollider(inn);

        Model(village, "Pasar_Kiri", "Environment/MedievalVillage/Props/MarketStand_1",
            new Vector3(-8.5f, 0f, -11.2f), 12f, 0.95f);
        Model(village, "Pasar_Kanan", "Environment/MedievalVillage/Props/MarketStand_2",
            new Vector3(8.5f, 0f, -11.2f), -10f, 0.95f);

        BuildOuterVillageHomes(village, rng);
        return village;
    }

    private static void BuildMegahFlowerGarden(Transform megah)
    {
        Transform garden = Group(megah, MegahGardenGroup);
        string[] flowers =
        {
            "Environment/Nature/Plant_1",
            "Environment/Nature/Plant_2",
            "Environment/Nature/Plant_3"
        };
        Vector3[] positions =
        {
            new Vector3(-3.1f, 0f, 4.2f), new Vector3(-2.7f, 0f, 4.8f),
            new Vector3(-3.5f, 0f, 5.2f), new Vector3(-2.9f, 0f, 5.6f),
            new Vector3(3.1f, 0f, 4.2f), new Vector3(2.7f, 0f, 4.8f),
            new Vector3(3.5f, 0f, 5.2f), new Vector3(2.9f, 0f, 5.6f)
        };
        for (int i = 0; i < positions.Length; i++)
        {
            Model(garden, "BungaRenovasi_" + i.ToString("00"),
                flowers[i % flowers.Length], positions[i],
                (i * 47f) % 360f, i % 2 == 0 ? 1.05f : 0.9f);
        }

        Model(garden, "SemakBungaRenovasi_Kiri",
            "Environment/Nature/BushBerries_1",
            new Vector3(-4.2f, 0f, 4.7f), 18f, 0.82f);
        Model(garden, "SemakBungaRenovasi_Kanan",
            "Environment/Nature/BushBerries_1",
            new Vector3(4.2f, 0f, 4.7f), 198f, 0.82f);

        // Rumpun rumput hias agar halaman megah terasa hijau dan asri (GDD 5.3).
        Vector3[] grassSpots =
        {
            new Vector3(-2.2f, 0f, 4.35f), new Vector3(2.2f, 0f, 4.35f),
            new Vector3(-3.8f, 0f, 5.35f), new Vector3(3.8f, 0f, 5.35f),
            new Vector3(-1.4f, 0f, 5.55f), new Vector3(1.4f, 0f, 5.55f)
        };
        string[] grassModels =
        {
            "Environment/Nature/Grass", "Environment/Nature/Grass_2",
            "Environment/Nature/Grass_Short"
        };
        for (int i = 0; i < grassSpots.Length; i++)
        {
            Model(garden, "RumputHias_" + i.ToString("00"),
                grassModels[i % grassModels.Length], grassSpots[i],
                (i * 63f) % 360f, 1.6f + (i % 3) * 0.25f);
        }
    }

    /// <summary>
    /// Partikel kilau bintang / kepulan putih bersih di atas Balai Desa megah.
    /// playOnAwake aktif sehingga otomatis terpicu saat BalaiDesa_Megah
    /// di-SetActive(true) pada transisi renovasi 1.500 poin.
    /// </summary>
    private static void BuildMegahVfx(Transform megah)
    {
        GameObject go = new GameObject(MegahVfxName);
        go.transform.SetParent(megah, false);
        go.transform.localPosition = new Vector3(0f, 6.5f, 0f);

        ParticleSystem particles = go.AddComponent<ParticleSystem>();
        ParticleSystem.MainModule main = particles.main;
        main.duration = 4f;
        main.loop = false;
        main.playOnAwake = true;
        main.startLifetime = 2.6f;
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.4f, 1.9f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.26f);
        main.startColor = new ParticleSystem.MinMaxGradient(
            new Color(1f, 0.98f, 0.86f, 0.95f),
            new Color(0.85f, 0.95f, 1f, 0.95f));
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        main.gravityModifier = -0.015f;
        main.maxParticles = 420;
        main.simulationSpace = ParticleSystemSimulationSpace.World;

        ParticleSystem.EmissionModule emission = particles.emission;
        emission.rateOverTime = 70f;
        emission.SetBursts(new[]
        {
            new ParticleSystem.Burst(0f, (short)150),
            new ParticleSystem.Burst(1.2f, (short)90)
        });

        ParticleSystem.ShapeModule shape = particles.shape;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = new Vector3(14f, 6f, 10f);

        ParticleSystem.ColorOverLifetimeModule colorOverLifetime = particles.colorOverLifetime;
        colorOverLifetime.enabled = true;
        Gradient gradient = new Gradient();
        gradient.SetKeys(
            new[]
            {
                new GradientColorKey(Color.white, 0f),
                new GradientColorKey(new Color(1f, 0.94f, 0.72f), 1f)
            },
            new[]
            {
                new GradientAlphaKey(1f, 0f),
                new GradientAlphaKey(0.9f, 0.45f),
                new GradientAlphaKey(0f, 1f)
            });
        colorOverLifetime.color = gradient;

        ParticleSystem.SizeOverLifetimeModule sizeOverLifetime = particles.sizeOverLifetime;
        sizeOverLifetime.enabled = true;
        sizeOverLifetime.size = new ParticleSystem.MinMaxCurve(
            1f, AnimationCurve.EaseInOut(0f, 1f, 1f, 0f));

        ParticleSystemRenderer particleRenderer = go.GetComponent<ParticleSystemRenderer>();
        Material sparkle = AssetDatabase.LoadAssetAtPath<Material>(
            "Assets/VFX/Materials/VFX_Renovation.mat");
        if (sparkle != null) particleRenderer.sharedMaterial = sparkle;
        particleRenderer.renderMode = ParticleSystemRenderMode.Billboard;
        particleRenderer.shadowCastingMode = ShadowCastingMode.Off;
        particleRenderer.receiveShadows = false;
    }

    private static void AddHouseYard(Transform parent, Vector3 housePosition, float side, int row)
    {
        GameObject fence = Model(parent, "PagarRumah_" + side + "_" + row,
            "Environment/MedievalVillage/Props/Fence",
            new Vector3(housePosition.x + side * 2.2f, 0f, housePosition.z + 1.8f),
            90f, 1.1f);
        AddHouseCollider(fence);
    }

    private static float YawTowardCenter(Vector3 position)
    {
        Vector3 direction = new Vector3(-position.x, 0f, 6f - position.z);
        return Mathf.Atan2(direction.x, direction.z) * Mathf.Rad2Deg;
    }

    private static void AddHouseCollider(GameObject house)
    {
        if (house == null) return;
        Renderer[] renderers = house.GetComponentsInChildren<Renderer>(true);
        if (renderers.Length == 0)
        {
            Debug.LogWarning("[Zona3AutoBuilder] Tidak ada renderer untuk collider rumah " + house.name);
            return;
        }

        Bounds bounds = renderers[0].bounds;
        for (int i = 1; i < renderers.Length; i++)
        {
            bounds.Encapsulate(renderers[i].bounds);
        }

        BoxCollider collider = house.GetComponent<BoxCollider>();
        if (collider == null) collider = house.AddComponent<BoxCollider>();
        collider.center = house.transform.InverseTransformPoint(bounds.center);
        Vector3 size = house.transform.InverseTransformVector(bounds.size);
        collider.size = new Vector3(Mathf.Abs(size.x), Mathf.Abs(size.y), Mathf.Abs(size.z));
        collider.isTrigger = false;
    }

    // ------------------------------------------------------------------ sampah

    private static bool UpdateTrashPrefabVisuals(string[] prefabPaths)
    {
        Mesh appleCore = AssetDatabase.LoadAssetAtPath<Mesh>("Assets/Models/Trash/AppleCore.asset");
        Mesh battery = AssetDatabase.LoadAssetAtPath<Mesh>("Assets/Models/Trash/Battery.asset");
        Mesh plasticBottle = AssetDatabase.LoadAssetAtPath<Mesh>("Assets/Models/Trash/PlasticBottle.asset");
        Material organic = LoadMaterialAsset("M_Trash_Organik");
        Material inorganic = LoadMaterialAsset("M_Trash_Anorganik");
        Material rustyMetal = AssetDatabase.LoadAssetAtPath<Material>(
            "Assets/Materials/Quaternius/Q_Brown2_5C4E32.mat");
        Material darkMetal = AssetDatabase.LoadAssetAtPath<Material>(
            "Assets/Materials/Quaternius/Q_DarkMetal_47494E.mat");
        Material yellow = LoadMaterialAsset("M_Tong_Kuning");
        Material red = LoadMaterialAsset("M_Tong_Merah");
        Material green = LoadMaterialAsset("M_Tong_Hijau");
        Material white = LoadMaterialAsset("M_Bendera_Putih");
        Material cardboard = LoadMaterialAsset("M_Trunk");
        Material dryLeaves = LoadMaterialAsset("M_LeafYellow");

        if (appleCore == null || battery == null || plasticBottle == null ||
            organic == null || inorganic == null || rustyMetal == null || darkMetal == null ||
            yellow == null || red == null || green == null || white == null ||
            cardboard == null || dryLeaves == null)
        {
            Debug.LogError("[Zona3AutoBuilder] Mesh atau material variasi sampah tidak lengkap. " +
                           "Prefab sampah tidak diubah.");
            return false;
        }

        for (int i = 0; i < prefabPaths.Length; i++)
        {
            if (AssetDatabase.LoadAssetAtPath<GameObject>(prefabPaths[i]) == null)
            {
                Debug.LogError("[Zona3AutoBuilder] Prefab sampah tidak ditemukan: " + prefabPaths[i]);
                return false;
            }
        }

        if (!BuildTrashPrefabVisual(prefabPaths[0], appleCore, organic, BuildOrganicTrashVariants) ||
            !BuildTrashPrefabVisual(prefabPaths[1], plasticBottle, inorganic, root =>
                BuildInorganicTrashVariants(root, red)) ||
            !BuildTrashPrefabVisual(prefabPaths[2], battery, rustyMetal, root =>
                BuildHazardousTrashVariants(root, green, white, darkMetal), darkMetal))
        {
            return false;
        }

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        return true;
    }

    private static Material LoadMaterialAsset(string materialName)
    {
        return AssetDatabase.LoadAssetAtPath<Material>(
            "Assets/Materials/Ye_Village/" + materialName + ".mat");
    }

    private static bool BuildTrashPrefabVisual(string path, Mesh mainMesh, Material mainMaterial,
        System.Action<Transform> buildVariants, Material secondaryMaterial = null)
    {
        GameObject contents = PrefabUtility.LoadPrefabContents(path);
        if (contents == null)
        {
            Debug.LogError("[Zona3AutoBuilder] Gagal memuat prefab sampah: " + path);
            return false;
        }

        try
        {
            MeshFilter filter = contents.GetComponent<MeshFilter>();
            MeshRenderer renderer = contents.GetComponent<MeshRenderer>();
            if (filter == null || renderer == null)
            {
                Debug.LogError("[Zona3AutoBuilder] Prefab harus memiliki MeshFilter dan MeshRenderer: " + path);
                return false;
            }

            RemoveChild(contents.transform, "TrashVisualVariants");
            filter.sharedMesh = mainMesh;
            int subMeshCount = Mathf.Max(1, mainMesh.subMeshCount);
            Material[] materials = new Material[subMeshCount];
            for (int i = 0; i < materials.Length; i++)
                materials[i] = i == 1 && secondaryMaterial != null ? secondaryMaterial : mainMaterial;
            renderer.sharedMaterials = materials;

            // Interaksi [E] memakai SphereCollider Is Trigger agar area tekan responsif
            // dari segala arah dan tidak bergantung pada rotasi prefab.
            Collider[] oldColliders = contents.GetComponents<Collider>();
            for (int c = 0; c < oldColliders.Length; c++)
                Object.DestroyImmediate(oldColliders[c]);

            SphereCollider trigger = contents.AddComponent<SphereCollider>();
            trigger.isTrigger = true;
            trigger.center = new Vector3(0f, 0.16f, 0f);
            trigger.radius = 0.4f;

            Transform variants = Group(contents.transform, "TrashVisualVariants");
            buildVariants(variants);

            GameObject saved = PrefabUtility.SaveAsPrefabAsset(contents, path);
            if (saved == null)
            {
                Debug.LogError("[Zona3AutoBuilder] Gagal menyimpan variasi prefab sampah: " + path);
                return false;
            }
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(contents);
        }

        return true;
    }

    private static void BuildOrganicTrashVariants(Transform parent)
    {
        Material yellow = LoadMaterialAsset("M_Tong_Kuning");
        Material white = LoadMaterialAsset("M_Bendera_Putih");
        Material leaves = LoadMaterialAsset("M_LeafYellow");
        Material trunk = LoadMaterialAsset("M_Trunk");

        AddTrashPrimitive(parent, "KulitPisang_1", PrimitiveType.Capsule, yellow,
            new Vector3(0.15f, 0.08f, 0.02f), new Vector3(90f, 0f, 18f), new Vector3(0.035f, 0.07f, 0.035f));
        AddTrashPrimitive(parent, "KulitPisang_2", PrimitiveType.Capsule, yellow,
            new Vector3(0.18f, 0.08f, 0.07f), new Vector3(90f, 0f, -24f), new Vector3(0.035f, 0.065f, 0.035f));
        AddTrashPrimitive(parent, "KulitPisang_3", PrimitiveType.Capsule, yellow,
            new Vector3(0.11f, 0.08f, 0.08f), new Vector3(90f, 0f, 35f), new Vector3(0.03f, 0.06f, 0.03f));

        AddTrashPrimitive(parent, "TulangIkan_Badan", PrimitiveType.Cylinder, white,
            new Vector3(-0.15f, 0.08f, -0.02f), new Vector3(90f, 0f, 0f), new Vector3(0.018f, 0.07f, 0.018f));
        for (int i = 0; i < 3; i++)
        {
            AddTrashPrimitive(parent, "TulangIkan_Rusuk_" + i, PrimitiveType.Cylinder, white,
                new Vector3(-0.15f, 0.08f, -0.1f + i * 0.07f),
                new Vector3(90f, 0f, i % 2 == 0 ? 55f : -55f),
                new Vector3(0.012f, 0.04f, 0.012f));
        }

        AddTrashPrimitive(parent, "DaunKering_1", PrimitiveType.Sphere, leaves,
            new Vector3(-0.14f, 0.035f, 0.14f), new Vector3(0f, 25f, 18f), new Vector3(0.13f, 0.025f, 0.07f));
        AddTrashPrimitive(parent, "DaunKering_2", PrimitiveType.Sphere, trunk,
            new Vector3(-0.04f, 0.04f, 0.17f), new Vector3(0f, 72f, -20f), new Vector3(0.11f, 0.025f, 0.06f));
    }

    private static void BuildInorganicTrashVariants(Transform parent, Material canColor)
    {
        Material cardboard = LoadMaterialAsset("M_Trunk");
        Material tape = LoadMaterialAsset("M_Bendera_Putih");

        AddTrashPrimitive(parent, "KalengSodaRemuk", PrimitiveType.Cylinder, canColor,
            new Vector3(0.16f, 0.08f, 0.02f), new Vector3(90f, 0f, 22f), new Vector3(0.055f, 0.075f, 0.055f));
        AddTrashPrimitive(parent, "KardusBekas", PrimitiveType.Cube, cardboard,
            new Vector3(-0.15f, 0.07f, 0.08f), new Vector3(0f, -18f, 8f), new Vector3(0.12f, 0.12f, 0.1f));
        AddTrashPrimitive(parent, "KardusLakban", PrimitiveType.Cube, tape,
            new Vector3(-0.15f, 0.132f, 0.08f), new Vector3(0f, -18f, 8f), new Vector3(0.028f, 0.003f, 0.102f));
    }

    private static void BuildHazardousTrashVariants(Transform parent, Material green,
        Material white, Material darkMetal)
    {
        AddTrashPrimitive(parent, "JerigenKimia", PrimitiveType.Cube, green,
            new Vector3(0.16f, 0.11f, 0.04f), new Vector3(0f, -12f, 0f), new Vector3(0.105f, 0.14f, 0.09f));
        AddTrashPrimitive(parent, "TutupJerigen", PrimitiveType.Cylinder, darkMetal,
            new Vector3(0.16f, 0.255f, 0.04f), Vector3.zero, new Vector3(0.032f, 0.018f, 0.032f));
        AddTrashPrimitive(parent, "BohlamPecah", PrimitiveType.Sphere, white,
            new Vector3(-0.16f, 0.1f, 0.07f), new Vector3(0f, 0f, 12f), new Vector3(0.075f, 0.085f, 0.075f));
        AddTrashPrimitive(parent, "DudukanBohlam", PrimitiveType.Cylinder, darkMetal,
            new Vector3(-0.16f, 0.025f, 0.07f), Vector3.zero, new Vector3(0.04f, 0.025f, 0.04f));
        AddTrashPrimitive(parent, "PecahanKaca_1", PrimitiveType.Cube, white,
            new Vector3(-0.24f, 0.025f, 0.16f), new Vector3(0f, 30f, 18f), new Vector3(0.07f, 0.008f, 0.025f));
        AddTrashPrimitive(parent, "PecahanKaca_2", PrimitiveType.Cube, white,
            new Vector3(-0.08f, 0.025f, 0.18f), new Vector3(0f, -22f, -12f), new Vector3(0.06f, 0.008f, 0.025f));
    }

    private static void AddTrashPrimitive(Transform parent, string name, PrimitiveType type,
        Material material, Vector3 position, Vector3 rotation, Vector3 scale)
    {
        GameObject item = GameObject.CreatePrimitive(type);
        item.name = name;
        item.transform.SetParent(parent, false);
        item.transform.localPosition = position;
        item.transform.localRotation = Quaternion.Euler(rotation);
        item.transform.localScale = scale;

        Collider collider = item.GetComponent<Collider>();
        if (collider != null) Object.DestroyImmediate(collider);
        MeshRenderer renderer = item.GetComponent<MeshRenderer>();
        if (renderer != null) renderer.sharedMaterial = material;
    }

    /// <summary>
    /// Menyebar 48 titik secara merata ke seluruh area Zona 3 yang sudah diperluas
    /// memakai farthest-point sampling dari kisi 0,6 m yang lolos validasi collider
    /// (bangunan, pagar perimeter, pagar rumah, gapura, dan area tong).
    /// </summary>
    private static Transform BuildSpawnPoints(Transform root, Transform megah)
    {
        Transform group = Group(root, SpawnGroup);
        Bounds building = MeasureBuildingBounds(root, megah);
        Collider[] colliders = root.GetComponentsInChildren<Collider>(true);

        const float minX = -18.8f;
        const float maxX = 18.8f;
        const float minZ = -10.6f;
        const float maxZ = 19.2f;
        const float cell = 0.6f;

        List<Vector3> candidates = new List<Vector3>(4096);
        for (float z = minZ; z <= maxZ; z += cell)
        {
            for (float x = minX; x <= maxX; x += cell)
            {
                Vector3 p = new Vector3(x, 0.04f, z);
                if (IsValidSpawnPosition(root, colliders, building, p))
                {
                    candidates.Add(p);
                }
            }
        }

        List<Vector3> chosen = new List<Vector3>(SpawnCount);
        if (candidates.Count >= SpawnCount)
        {
            // Seed: kandidat terjauh dari pusat alun-alun agar sebaran tidak menumpuk.
            Vector3 focus = new Vector3(0f, 0f, 6f);
            Vector3 seed = candidates[0];
            float bestSeed = -1f;
            for (int i = 0; i < candidates.Count; i++)
            {
                float d = (candidates[i] - focus).sqrMagnitude;
                if (d > bestSeed)
                {
                    bestSeed = d;
                    seed = candidates[i];
                }
            }

            chosen.Add(seed);
            float[] minDistance = new float[candidates.Count];
            for (int i = 0; i < candidates.Count; i++)
            {
                minDistance[i] = FlatDistance(candidates[i], seed);
            }

            while (chosen.Count < SpawnCount)
            {
                int bestIndex = -1;
                float bestDistance = -1f;
                for (int i = 0; i < candidates.Count; i++)
                {
                    if (minDistance[i] > bestDistance)
                    {
                        bestDistance = minDistance[i];
                        bestIndex = i;
                    }
                }
                if (bestIndex < 0) break;

                Vector3 point = candidates[bestIndex];
                chosen.Add(point);
                for (int i = 0; i < candidates.Count; i++)
                {
                    float d = FlatDistance(candidates[i], point);
                    if (d < minDistance[i]) minDistance[i] = d;
                }
            }
        }

        if (chosen.Count < SpawnCount)
        {
            Debug.LogError("[Zona3AutoBuilder] Hanya " + chosen.Count + " dari " +
                           SpawnCount + " titik spawn yang valid di area perluasan.");
            return group;
        }

        chosen.Sort((a, b) =>
        {
            int byZ = a.z.CompareTo(b.z);
            return byZ != 0 ? byZ : a.x.CompareTo(b.x);
        });

        for (int i = 0; i < chosen.Count; i++)
        {
            GameObject point = new GameObject("SP_Zona3_" + (i + 1).ToString("00"));
            point.transform.SetParent(group, false);
            point.transform.localPosition = chosen[i];
        }

        float closestSpawnDistance = float.MaxValue;
        for (int i = 0; i < chosen.Count; i++)
        {
            for (int j = i + 1; j < chosen.Count; j++)
            {
                closestSpawnDistance = Mathf.Min(closestSpawnDistance,
                    FlatDistance(chosen[i], chosen[j]));
            }
        }

        Debug.Log("[Zona3AutoBuilder] Spawn Zona 3: " + chosen.Count + " titik pada area " +
                  (maxX - minX).ToString("0.0") + " x " + (maxZ - minZ).ToString("0.0") +
                  " m dari " + candidates.Count + " kandidat; jarak minimum=" +
                  closestSpawnDistance.ToString("0.00") + " m.");
        return group;
    }

    private static float FlatDistance(Vector3 a, Vector3 b)
    {
        return Mathf.Sqrt((a.x - b.x) * (a.x - b.x) + (a.z - b.z) * (a.z - b.z));
    }

    private static bool IsValidSpawnPosition(Transform root, Collider[] colliders,
        Bounds building, Vector3 position)
    {
        if (position.x < -18.8f || position.x > 18.8f ||
            position.z < -10.6f || position.z > 19.2f ||
            InsideFootprint(building, position.x, position.z, 0.8f))
        {
            return false;
        }

        Vector2 point = new Vector2(position.x, position.z);
        Vector2[] blockedAreas =
        {
            new Vector2(2.2f, -1.8f),
            new Vector2(-2.6f, -7f),
            new Vector2(0f, -7f),
            new Vector2(2.6f, -7f)
        };
        float[] blockedRadii = { 2.1f, 0.8f, 0.8f, 0.8f };
        for (int i = 0; i < blockedAreas.Length; i++)
        {
            if ((point - blockedAreas[i]).sqrMagnitude < blockedRadii[i] * blockedRadii[i])
            {
                return false;
            }
        }

        return !OverlapsSpawnCollider(root, colliders, position);
    }

    private static bool OverlapsSpawnCollider(Transform root, Collider[] colliders,
        Vector3 localPosition)
    {
        Vector3 worldPosition = root.TransformPoint(localPosition);
        for (int i = 0; i < colliders.Length; i++)
        {
            Collider collider = colliders[i];
            if (collider == null || !collider.enabled || collider.isTrigger ||
                !collider.gameObject.activeInHierarchy)
            {
                continue;
            }

            Transform topLevel = collider.transform;
            while (topLevel.parent != null && topLevel.parent != root)
            {
                topLevel = topLevel.parent;
            }
            if (topLevel.parent != root ||
                (topLevel.name != "Bangunan" &&
                 topLevel.name != VillageGroup &&
                 topLevel.name != EdgeGroup &&
                 topLevel.name != "Gapura" &&
                 topLevel.name != Zona3BinStationName))
            {
                continue;
            }

            Bounds bounds = collider.bounds;
            if (bounds.size.x > 30f || bounds.size.z > 30f || bounds.size.y < 0.25f)
            {
                continue;
            }

            bounds.Expand(new Vector3(0.5f, 0f, 0.5f));
            if (worldPosition.x >= bounds.min.x && worldPosition.x <= bounds.max.x &&
                worldPosition.z >= bounds.min.z && worldPosition.z <= bounds.max.z &&
                bounds.max.y >= worldPosition.y && bounds.min.y <= worldPosition.y + 1.5f)
            {
                return true;
            }
        }

        return false;
    }

    private static Bounds MeasureBuildingBounds(Transform root, Transform megah)
    {
        Transform bangunan = root.Find("Bangunan");
        bool hasBounds = false;
        Bounds bounds = new Bounds(Vector3.zero, Vector3.zero);

        if (bangunan != null)
        {
            // Pakai bounds mesh (bukan Renderer.bounds) karena isi prefab yang
            // belum di-instantiate bisa memberi bounds nol pada renderer nonaktif.
            MeshFilter[] filters = bangunan.GetComponentsInChildren<MeshFilter>(true);
            for (int i = 0; i < filters.Length; i++)
            {
                Mesh mesh = filters[i].sharedMesh;
                if (mesh == null) continue;

                Transform t = filters[i].transform;
                Vector3 center = t.TransformPoint(mesh.bounds.center);
                Vector3 extents = t.TransformVector(mesh.bounds.extents);
                extents = new Vector3(Mathf.Abs(extents.x), Mathf.Abs(extents.y), Mathf.Abs(extents.z));
                Bounds world = new Bounds(center, extents * 2f);

                if (!hasBounds)
                {
                    bounds = world;
                    hasBounds = true;
                }
                else
                {
                    bounds.Encapsulate(world);
                }
            }
        }

        if (!hasBounds)
        {
            Debug.LogWarning("[Zona3AutoBuilder] Bounds bangunan tidak terukur; memakai batas aman z=6.4.");
            return new Bounds(new Vector3(0f, 5f, 12.5f), new Vector3(12f, 10f, 8f));
        }

        Debug.Log("[Zona3AutoBuilder] Footprint bangunan: x[" + bounds.min.x.ToString("0.0") +
                  ".." + bounds.max.x.ToString("0.0") + "] z[" + bounds.min.z.ToString("0.0") +
                  ".." + bounds.max.z.ToString("0.0") + "].");
        return bounds;
    }

    private static bool InsideFootprint(Bounds bounds, float x, float z, float margin)
    {
        return x > bounds.min.x - margin && x < bounds.max.x + margin &&
               z > bounds.min.z - margin && z < bounds.max.z + margin;
    }

    /// <summary>
    /// Sampah awal yang langsung terlihat penuh dan seimbang: siklus
    /// Organik - Anorganik - B3 di seluruh titik spawn.
    /// </summary>
    private static Transform BuildInitialTrash(Transform root, Transform spawns)
    {
        Transform group = Group(root, InitialTrashGroup);
        string[] prefabs = { "Trash_Organik", "Trash_Anorganik", "Trash_B3" };
        System.Random rng = new System.Random(7);

        int i = 0;
        foreach (Transform point in spawns)
        {
            string prefabName = prefabs[i % prefabs.Length];

            TrashPrefab(prefabName, group, "SampahAwal_" + (i + 1).ToString("00"),
                point.localPosition, Rand(rng, 0f, 360f), Rand(rng, 1.05f, 1.25f));
            i++;
        }

        return group;
    }

    // ------------------------------------------------------------------ gate & scene cleanup

    private static void ConfigureGateSign(Transform zonaRoot)
    {
        Transform gate = FindDescendant(zonaRoot, "Gapura");
        Transform signText = gate != null ? FindDescendant(gate, "TeksNama") : null;
        TextMesh textMesh = signText != null ? signText.GetComponent<TextMesh>() : null;
        if (textMesh == null || textMesh.text != "BALAI DESA")
        {
            throw new System.InvalidOperationException(
                "[Zona3AutoBuilder] Teks 'BALAI DESA' pada Gapura tidak ditemukan.");
        }

        signText.localRotation = Quaternion.identity;
    }

    private static Transform FindDescendant(Transform parent, string name)
    {
        if (parent == null) return null;
        if (parent.name == name) return parent;

        for (int i = 0; i < parent.childCount; i++)
        {
            Transform found = FindDescendant(parent.GetChild(i), name);
            if (found != null) return found;
        }

        return null;
    }

    private struct BinStonePlacement
    {
        public string stoneName;
        public Vector3 rootLocalPosition; // pusat ubin, y = permukaan atas ubin
        public float yaw;
    }

    /// <summary>
    /// Mengambil tiga ubin Path_Square yang sudah ada di baris luar gapura.
    /// </summary>
    private static bool TryFindPondSideBinStones(Scene scene, out BinStonePlacement[] placements)
    {
        placements = null;

        GameObject zona3Root = FindNamedObject(scene, RootName);
        if (zona3Root == null)
        {
            Debug.LogError("[Zona3AutoBuilder] Zona3_BalaiDesa tidak ditemukan di SampleScene.");
            return false;
        }

        const float targetZ = -7f;
        const float zTolerance = 0.8f;
        List<BinStonePlacement> candidates = new List<BinStonePlacement>(3);
        foreach (GameObject sceneRoot in scene.GetRootGameObjects())
        {
            Transform[] descendants = sceneRoot.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < descendants.Length; i++)
            {
                Transform tile = descendants[i];
                if (tile.name != "Path_Square") continue;

                Vector3 tileLocalPosition =
                    zona3Root.transform.InverseTransformPoint(tile.position);
                if (Mathf.Abs(tileLocalPosition.x) > 6f ||
                    Mathf.Abs(tileLocalPosition.z - targetZ) > zTolerance)
                {
                    continue;
                }

                Renderer tileRenderer = tile.GetComponent<Renderer>();
                if (tileRenderer == null)
                {
                    Debug.LogWarning("[Zona3AutoBuilder] Path_Square tanpa Renderer dilewati: " +
                                     tile.name + ".");
                    continue;
                }

                Vector3 surfaceWorldPosition = new Vector3(
                    tile.position.x, tileRenderer.bounds.max.y, tile.position.z);
                candidates.Add(new BinStonePlacement
                {
                    stoneName = tile.name,
                    rootLocalPosition =
                        zona3Root.transform.InverseTransformPoint(surfaceWorldPosition),
                    yaw = 0f
                });
            }
        }

        candidates.Sort((a, b) =>
            a.rootLocalPosition.x.CompareTo(b.rootLocalPosition.x));
        if (candidates.Count < 3)
        {
            Debug.LogError("[Zona3AutoBuilder] Hanya menemukan " + candidates.Count +
                           " Path_Square di sisi kiri jalan dengan Z sekitar -7; dibutuhkan 3.");
            return false;
        }

        // Ambil tiga batu yang paling sejajar dengan x = -2,6 / 0 / 2,6 agar tong
        // tetap berjajar rapi seperti layout final (Anorganik, Organik, B3).
        float[] targetXs = { -2.6f, 0f, 2.6f };
        List<BinStonePlacement> picked = new List<BinStonePlacement>(3);
        for (int t = 0; t < targetXs.Length; t++)
        {
            int bestIndex = -1;
            float bestDelta = float.MaxValue;
            for (int i = 0; i < candidates.Count; i++)
            {
                if (picked.Contains(candidates[i])) continue;
                float delta = Mathf.Abs(candidates[i].rootLocalPosition.x - targetXs[t]);
                if (delta < bestDelta)
                {
                    bestDelta = delta;
                    bestIndex = i;
                }
            }
            if (bestIndex < 0)
            {
                Debug.LogError("[Zona3AutoBuilder] Batu tong tidak lengkap untuk x=" + targetXs[t] + ".");
                return false;
            }
            picked.Add(candidates[bestIndex]);
        }

        placements = picked.ToArray();
        return true;
    }

    private static bool BuildZona3TrashStation(Transform zona3Root, BinStonePlacement[] stones)
    {
        Material green = LoadMaterialAsset("M_Tong_Hijau");
        Material yellow = LoadMaterialAsset("M_Tong_Kuning");
        Material red = LoadMaterialAsset("M_Tong_Merah");
        if (green == null || yellow == null || red == null)
        {
            Debug.LogError("[Zona3AutoBuilder] Material tong Zona 3 tidak lengkap. Stasiun tidak dibuat.");
            return false;
        }

        for (int i = zona3Root.childCount - 1; i >= 0; i--)
        {
            Transform child = zona3Root.GetChild(i);
            if (child.name == Zona3BinStationName)
            {
                Object.DestroyImmediate(child.gameObject);
            }
        }

        if (stones == null || stones.Length != 3)
        {
            Debug.LogError("[Zona3AutoBuilder] Butuh tepat tiga alas batu untuk stasiun tong Zona 3.");
            return false;
        }

        Transform station = Group(zona3Root, Zona3BinStationName);
        string[] names = { "Bin_Anorganik", "Bin_Organik", "Bin_B3" };
        string[] acceptedTags = { "Anorganik", "Organik", "B3" };
        Material[] materials = { yellow, green, red };

        for (int i = 0; i < names.Length; i++)
        {
            GameObject bin = new GameObject(names[i]);
            bin.transform.SetParent(station, false);
            bin.transform.localPosition = stones[i].rootLocalPosition;
            bin.transform.localRotation = Quaternion.Euler(0f, stones[i].yaw, 0f);

            Primitive(bin.transform, "Badan", PrimitiveType.Cylinder,
                new Vector3(0f, 0.47f, 0f), new Vector3(0.34f, 0.47f, 0.34f), materials[i]);
            Primitive(bin.transform, "Bibir", PrimitiveType.Cylinder,
                new Vector3(0f, 0.96f, 0f), new Vector3(0.39f, 0.06f, 0.39f), materials[i]);
            Primitive(bin.transform, "Tutup", PrimitiveType.Cylinder,
                new Vector3(0f, 1.05f, 0f), new Vector3(0.35f, 0.035f, 0.35f), materials[i]);

            TrashBin trashBin = bin.AddComponent<TrashBin>();
            trashBin.acceptedTrashTag = acceptedTags[i];
            SphereCollider trigger = bin.AddComponent<SphereCollider>();
            trigger.center = new Vector3(0f, 0.65f, 0f);
            trigger.radius = 0.62f;
            trigger.isTrigger = true;

            Debug.Log("[Zona3AutoBuilder] " + names[i] + " ditempatkan di atas batu '" +
                      stones[i].stoneName + "' pada posisi " + stones[i].rootLocalPosition +
                      " (yaw " + stones[i].yaw + ").");
        }

        Debug.Log("[Zona3AutoBuilder] Stasiun tong Zona 3 ditempatkan pada tiga Path_Square " +
                  "terdekat di sisi kiri jalan dengan Z sekitar -7, menghadap ke arah +Z.");
        return true;
    }

    // ------------------------------------------------------------------ scene

    private static bool RewireScene(Scene scene, GameObject[] trashPrefabAssets)
    {
        GameObject root = FindNamedObject(scene, RootName);
        if (root == null)
        {
            Debug.LogError("[Zona3AutoBuilder] Instance '" + RootName + "' tidak ada di scene.");
            return false;
        }

        TrashSpawner spawner = FindTrashSpawner(scene);
        if (spawner == null)
        {
            Debug.LogError("[Zona3AutoBuilder] TrashSpawner tidak ditemukan di scene.");
            return false;
        }

        GameManager gameManager = FindGameManager(scene);
        if (gameManager == null)
        {
            Debug.LogError("[Zona3AutoBuilder] GameManager tidak ditemukan di scene.");
            return false;
        }

        List<Transform> zonaPoints = new List<Transform>();
        foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
        {
            if (t.name.StartsWith("SP_Zona3_")) zonaPoints.Add(t);
        }

        zonaPoints.Sort((a, b) => string.CompareOrdinal(a.name, b.name));
        if (zonaPoints.Count != SpawnCount)
        {
            Debug.LogError("[Zona3AutoBuilder] Titik Zona3 ditemukan " + zonaPoints.Count +
                           ", seharusnya " + SpawnCount + ". Scene tidak disimpan.");
            return false;
        }

        // Pertahankan titik zona lain, ganti seluruh titik Zona 3.
        List<Transform> points = new List<Transform>();
        if (spawner.spawnPoints != null)
        {
            foreach (Transform point in spawner.spawnPoints)
            {
                if (point == null) continue;
                if (point.name.StartsWith("SP_Zona3_")) continue;
                points.Add(point);
            }
        }
        points.AddRange(zonaPoints);

        Undo.RecordObject(spawner, "Build Zona 3 Trash Spawner");
        spawner.trashPrefabs = trashPrefabAssets;
        spawner.spawnPoints = points.ToArray();
        spawner.maxTrashOnMap = MaxTrashOnMap;
        spawner.spawnInterval = SpawnInterval;
        EditorUtility.SetDirty(spawner);
        PrefabUtility.RecordPrefabInstancePropertyModifications(spawner);

        if (gameManager.trashSpawner != spawner)
        {
            Undo.RecordObject(gameManager, "Connect Zona 3 Trash Spawner");
            gameManager.trashSpawner = spawner;
            EditorUtility.SetDirty(gameManager);
            PrefabUtility.RecordPrefabInstancePropertyModifications(gameManager);
        }

        Debug.Log("[Zona3AutoBuilder] Spawner: total titik=" + spawner.spawnPoints.Length +
                  " (Zona3=" + zonaPoints.Count + "), max sampah=" + spawner.maxTrashOnMap +
                  ", interval=" + spawner.spawnInterval + " dtk.");
        return true;
    }

    // ------------------------------------------------------------------ helper

    private static GameObject FindNamedObject(Scene scene, string name)
    {
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            if (root.name == name) return root;

            Transform[] descendants = root.GetComponentsInChildren<Transform>(true);
            foreach (Transform descendant in descendants)
            {
                if (descendant.name == name) return descendant.gameObject;
            }
        }

        return null;
    }

    private static TrashSpawner FindTrashSpawner(Scene scene)
    {
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            TrashSpawner spawner = root.GetComponentInChildren<TrashSpawner>(true);
            if (spawner != null) return spawner;
        }

        return null;
    }

    private static GameManager FindGameManager(Scene scene)
    {
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            GameManager gameManager = root.GetComponentInChildren<GameManager>(true);
            if (gameManager != null) return gameManager;
        }

        return null;
    }

    private static void RemoveExistingZona3SpawnPoints(Transform parent)
    {
        for (int i = parent.childCount - 1; i >= 0; i--)
        {
            Transform child = parent.GetChild(i);
            if (child.name.StartsWith("SP_Zona3_"))
            {
                Object.DestroyImmediate(child.gameObject);
                continue;
            }

            RemoveExistingZona3SpawnPoints(child);
        }
    }

    private static GameObject Primitive(Transform parent, string name, PrimitiveType type,
        Vector3 localPosition, Vector3 localScale, Material material)
    {
        return Primitive(parent, name, type, localPosition, localScale, material, Quaternion.identity);
    }

    private static GameObject Primitive(Transform parent, string name, PrimitiveType type,
        Vector3 localPosition, Vector3 localScale, Material material, Quaternion rotation)
    {
        GameObject go = GameObject.CreatePrimitive(type);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPosition;
        go.transform.localRotation = rotation;
        go.transform.localScale = localScale;

        Collider collider = go.GetComponent<Collider>();
        if (collider != null) Object.DestroyImmediate(collider);

        Renderer renderer = go.GetComponent<Renderer>();
        if (renderer != null && material != null) renderer.sharedMaterial = material;

        return go;
    }

    private static Transform Group(Transform parent, string name)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        return go.transform;
    }

    private static void RemoveChild(Transform parent, string name)
    {
        Transform child = parent.Find(name);
        if (child != null) Object.DestroyImmediate(child.gameObject);
    }

    private static string RandomTree(System.Random rng)
    {
        string[] trees =
        {
            "Environment/Nature/CommonTree_1",
            "Environment/Nature/CommonTree_2",
            "Environment/Nature/CommonTree_3",
            "Environment/Nature/Willow_1",
            "Environment/Nature/Willow_2",
            "Environment/Nature/Willow_3"
        };
        return trees[rng.Next(0, trees.Length)];
    }

    private static float Rand(System.Random rng, float min, float max)
    {
        return min + (float)rng.NextDouble() * (max - min);
    }

    private static GameObject Model(Transform parent, string name, string rel,
        Vector3 localPosition, float rotY, float scale)
    {
        return Model(parent, name, rel, localPosition, rotY, Vector3.one * scale);
    }

    private static GameObject Model(Transform parent, string name, string rel,
        Vector3 localPosition, float rotY, Vector3 scale)
    {
        string path = Q + "/" + rel + ".fbx";
        GameObject asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (asset == null)
        {
            Debug.LogWarning("[Zona3AutoBuilder] Model tidak ditemukan: " + path);
            return null;
        }

        GameObject go = (GameObject)Object.Instantiate(asset, parent);
        go.name = name;
        go.transform.localPosition = localPosition;
        go.transform.localRotation = Quaternion.Euler(0f, rotY, 0f) * go.transform.localRotation;
        go.transform.localScale = Vector3.Scale(go.transform.localScale, scale);
        return go;
    }

    private static GameObject TrashPrefab(string prefabName, Transform parent, string objectName,
        Vector3 localPosition, float rotY, float scale)
    {
        string path = "Assets/Prefabs/Trash/" + prefabName + ".prefab";
        GameObject asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (asset == null)
        {
            Debug.LogWarning("[Zona3AutoBuilder] Prefab sampah tidak ditemukan: " + path);
            return null;
        }

        GameObject go = (GameObject)Object.Instantiate(asset, parent);
        go.name = objectName;
        go.transform.localPosition = localPosition;
        go.transform.localRotation = Quaternion.Euler(0f, rotY, 0f) * go.transform.localRotation;
        go.transform.localScale = Vector3.Scale(go.transform.localScale, Vector3.one * scale);
        return go;
    }

}
