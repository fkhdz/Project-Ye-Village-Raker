using System;
using System.Collections.Generic;
using System.IO;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Modul 19C: Penyempurnaan prefab Zona3_BalaiDesa.prefab, pembangunan ulang scene mandiri
/// Level3_Zona3_BalaiDesa.unity dengan sistem Hybrid Trash (12 TumpukanSampah + 22 dinamis),
/// verifikasi MainMenu &amp; Build Settings menggunakan Unity Editor API resmi dan idempoten.
/// </summary>
public static class Phase19CFixTool
{
    private const string MainMenuPath = "Assets/Scenes/MainMenu.unity";
    private const string Level1Path = "Assets/Scenes/Level1_Zona1_Pinggiran.unity";
    private const string Level2Path = "Assets/Scenes/Level2_Zona2_Pinggiran.unity";
    private const string Level3Path = "Assets/Scenes/Level3_Zona3_BalaiDesa.unity";

    private const string Zona3PrefabPath = "Assets/Prefabs/Zona3_BalaiDesa.prefab";
    private const string PlayerPrefabPath = "Assets/Prefabs/Shared/PF_Player_Kades.prefab";
    private const string CameraPrefabPath = "Assets/Prefabs/Shared/PF_MainCamera.prefab";
    private const string TetuaPrefabPath = "Assets/Prefabs/Shared/PF_TetuaDesa.prefab";
    private const string CompostPrefabPath = "Assets/Prefabs/Shared/PF_Mesin_Kompos.prefab";
    private const string PressPrefabPath = "Assets/Prefabs/Shared/PF_Mesin_Press.prefab";
    private const string AudioPrefabPath = "Assets/Prefabs/Shared/PF_AudioManager.prefab";
    private const string VfxPrefabPath = "Assets/Prefabs/Shared/PF_VFXManager.prefab";
    private const string ScorePrefabPath = "Assets/Prefabs/Shared/PF_ScoreManager.prefab";
    private const string CanvasHudPrefabPath = "Assets/Prefabs/Shared/PF_Canvas_HUD.prefab";

    private const string PlazaGrassMatPath = "Assets/Materials/Zona2_Environment/Mat_Zona2_PlazaGrass.mat";
    private const string DeepGrassMatPath = "Assets/Materials/Zona2_Environment/Mat_Zona2_GrassDeep.mat";
    private const string FallbackGrassMatPath = "Assets/Materials/Ye_Village/M_Grass.mat";
    private const string VolumeProfilePath = "Assets/Settings/SampleSceneProfile.asset";

    private const string OpeningDialoguePath = "Assets/Resources/Dialogue/Opening.asset";
    private const string Zona1DialoguePath = "Assets/Resources/Dialogue/Zona1.asset";
    private const string Zona2DialoguePath = "Assets/Resources/Dialogue/Zona2.asset";
    private const string Zona3DialoguePath = "Assets/Resources/Dialogue/Zona3.asset";
    private const string PortraitKadesPath = "Assets/Resources/Dialogue/SP_Kades.png";
    private const string PortraitTetuaPath = "Assets/Resources/Dialogue/SP_Tetua.png";
    private const string BubbleSpritePath = "Assets/Resources/Dialogue/SP_Bubble.png";
    private const string DialogueFontPath = "Assets/Resources/Dialogue/Alegreya-Bold SDF.asset";

    private const string OrganicPrefabPath = "Assets/Prefabs/Trash/Trash_Organik.prefab";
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

    [MenuItem("YeVillage/19C - Rebuild Standalone Level 3 Zona 3 & Verify Build")]
    public static void ApplyAllFixes()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
        {
            Debug.LogWarning("[Phase19C] Eksekusi dibatalkan oleh pengguna karena scene memiliki perubahan belum tersimpan.");
            return;
        }

        Scene originalScene = SceneManager.GetActiveScene();
        string originalScenePath = originalScene.IsValid() ? originalScene.path : string.Empty;

        try
        {
            UpgradeZona3Prefab();

            Material sharedSkybox = CaptureReferenceSkybox();
            RebuildStandaloneLevel3Scene(sharedSkybox);

            VerifyMainMenuScene();
            VerifyBuildSettings();

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[Phase19C] Seluruh pembaruan Modul 19C (Zona3_BalaiDesa.prefab, Level3 mandiri Hybrid Trash, MainMenu, & BuildSettings) selesai dengan sukses.");
        }
        finally
        {
            if (!string.IsNullOrEmpty(originalScenePath) && File.Exists(originalScenePath))
            {
                EditorSceneManager.OpenScene(originalScenePath, OpenSceneMode.Single);
            }
        }
    }

    // ================================================================
    // 1. PENYEMPURNAAN ZONA3_BALAIDESA.PREFAB
    // ================================================================

    private static void UpgradeZona3Prefab()
    {
        GameObject prefabAsset = AssetDatabase.LoadAssetAtPath<GameObject>(Zona3PrefabPath);
        if (prefabAsset == null)
        {
            Debug.LogError("[Phase19C] Prefab tidak ditemukan: " + Zona3PrefabPath);
            return;
        }

        GameObject templateHighlightPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(OrganicPrefabPath);
        Transform templateRing = templateHighlightPrefab != null ? templateHighlightPrefab.transform.Find("HighlightRing") : null;

        GameObject root = PrefabUtility.LoadPrefabContents(Zona3PrefabPath);
        try
        {
            int obstacleLayer = ResolveLayer("Obstacle", 9);

            // 1A. Tambahkan SolidBodyCollider pada 3 tong TrashBins_Zona3 agar Kades tidak menembus fisik tong.
            Transform binsRoot = FindDescendant(root.transform, "TrashBins_Zona3");
            int binsUpdated = 0;
            if (binsRoot != null)
            {
                TrashBin[] bins = binsRoot.GetComponentsInChildren<TrashBin>(true);
                for (int i = 0; i < bins.Length; i++)
                {
                    TrashBin bin = bins[i];
                    if (bin == null) continue;

                    SphereCollider triggerCol = bin.GetComponent<SphereCollider>();
                    if (triggerCol != null) triggerCol.isTrigger = true;

                    Transform solidChild = bin.transform.Find("SolidBodyCollider");
                    GameObject solidObj = solidChild != null ? solidChild.gameObject : new GameObject("SolidBodyCollider");
                    if (solidChild == null)
                    {
                        solidObj.transform.SetParent(bin.transform, false);
                    }

                    solidObj.transform.localPosition = new Vector3(0f, 0.50f, 0f);
                    solidObj.transform.localRotation = Quaternion.identity;
                    solidObj.transform.localScale = Vector3.one;
                    solidObj.layer = obstacleLayer;

                    CapsuleCollider cap = solidObj.GetComponent<CapsuleCollider>();
                    if (cap == null) cap = solidObj.AddComponent<CapsuleCollider>();
                    cap.direction = 1;
                    cap.radius = 0.38f;
                    cap.height = 1.0f;
                    cap.center = Vector3.zero;
                    cap.isTrigger = false;
                    binsUpdated++;
                }
            }
            else
            {
                Debug.LogWarning("[Phase19C] TrashBins_Zona3 tidak ditemukan di Zona3_BalaiDesa.prefab.");
            }

            // 1B. Aktifkan TrashItem (originZone=3) + TrashHighlightVisual (+ HighlightRing) pada 12 TumpukanSampah.
            Transform tumpukanRoot = FindDescendant(root.transform, "TumpukanSampah");
            int stackUpdated = 0;
            if (tumpukanRoot != null)
            {
                for (int i = 0; i < tumpukanRoot.childCount; i++)
                {
                    Transform itemTr = tumpukanRoot.GetChild(i);
                    GameObject itemGo = itemTr.gameObject;

                    Collider col = itemGo.GetComponent<Collider>();
                    if (col == null)
                    {
                        SphereCollider sc = itemGo.AddComponent<SphereCollider>();
                        sc.radius = 0.45f;
                        col = sc;
                    }
                    col.isTrigger = true;

                    TrashItem item = itemGo.GetComponent<TrashItem>();
                    if (item == null) item = itemGo.AddComponent<TrashItem>();
                    item.originZone = 3;

                    string tagCat = ResolveCategoryFromObject(itemGo);
                    item.category = tagCat;
                    if (string.IsNullOrEmpty(item.displayName))
                    {
                        item.displayName = ResolveFriendlyTrashName(itemGo.name, tagCat);
                    }

                    Transform ringChild = itemTr.Find("HighlightRing");
                    if (ringChild == null && templateRing != null)
                    {
                        GameObject clonedRing = UnityEngine.Object.Instantiate(templateRing.gameObject, itemTr, false);
                        clonedRing.name = "HighlightRing";
                        clonedRing.transform.localPosition = new Vector3(0f, 0.02f, 0f);
                        ringChild = clonedRing.transform;
                    }

                    TrashHighlightVisual highlight = itemGo.GetComponent<TrashHighlightVisual>();
                    if (highlight == null) highlight = itemGo.AddComponent<TrashHighlightVisual>();
                    if (ringChild != null)
                    {
                        SerializedObject soHl = new SerializedObject(highlight);
                        SerializedProperty ringProp = soHl.FindProperty("highlightRing");
                        if (ringProp != null)
                        {
                            ringProp.objectReferenceValue = ringChild;
                            soHl.ApplyModifiedPropertiesWithoutUndo();
                        }
                    }

                    stackUpdated++;
                }
            }
            else
            {
                Debug.LogWarning("[Phase19C] TumpukanSampah tidak ditemukan di Zona3_BalaiDesa.prefab.");
            }

            PrefabUtility.SaveAsPrefabAsset(root, Zona3PrefabPath);
            Debug.Log("[Phase19C] Zona3_BalaiDesa.prefab diperbarui (" + binsUpdated + " SolidBodyCollider tong, " + stackUpdated + " item TumpukanSampah, SampahAwal dibiarkan utuh di prefab).");
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    // ================================================================
    // 2. REBUILD SCENE MANDIRI LEVEL3_ZONAZONA3_BALAIDESA
    // ================================================================

    private static Material CaptureReferenceSkybox()
    {
        if (File.Exists(Level2Path))
        {
            Scene l2 = EditorSceneManager.OpenScene(Level2Path, OpenSceneMode.Single);
            if (RenderSettings.skybox != null)
            {
                return RenderSettings.skybox;
            }
        }
        return RenderSettings.skybox;
    }

    private static void RebuildStandaloneLevel3Scene(Material skyboxMat)
    {
        Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        int groundLayer = ResolveLayer("Ground", 8);
        int obstacleLayer = ResolveLayer("Obstacle", 9);

        // 2A. Lighting & Atmosfer Siang Desa Hijau
        BuildLightingSection(scene, skyboxMat);

        // 2B. Environment: Ground bercollider, Outer Horizon, Zona3_BalaiDesa prefab, MapBoundary_Walls
        GameObject zona3Instance = BuildEnvironmentSection(scene, groundLayer, obstacleLayer);

        Physics.SyncTransforms();

        // 2C. Gameplay, NPC, Mesin, Manajer, Story & Hybrid TrashSpawner
        BuildGameplayManagersStoryAndSpawner(scene, zona3Instance, groundLayer, obstacleLayer);

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene, Level3Path);
        Debug.Log("[Phase19C] Scene mandiri " + Level3Path + " berhasil dibangun ulang dan disimpan.");
    }

    private static void BuildLightingSection(Scene scene, Material skyboxMat)
    {
        GameObject lightingRoot = new GameObject("--- LIGHTING ---");
        SceneManager.MoveGameObjectToScene(lightingRoot, scene);

        GameObject lightGo = new GameObject("Directional Light", typeof(Light));
        lightGo.transform.SetParent(lightingRoot.transform, false);
        lightGo.transform.rotation = Quaternion.Euler(48f, -34f, 0f);

        Light dirLight = lightGo.GetComponent<Light>();
        dirLight.type = LightType.Directional;
        dirLight.color = new Color(1f, 0.91f, 0.76f, 1f);
        dirLight.intensity = 1.35f;
        dirLight.shadows = LightShadows.Soft;
        dirLight.shadowStrength = 0.72f;

        GameObject volGo = new GameObject("Global Volume", typeof(Volume));
        volGo.transform.SetParent(lightingRoot.transform, false);
        Volume vol = volGo.GetComponent<Volume>();
        vol.isGlobal = true;
        vol.weight = 1f;
        VolumeProfile profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(VolumeProfilePath);
        if (profile != null)
        {
            vol.sharedProfile = profile;
        }

        if (skyboxMat != null)
        {
            RenderSettings.skybox = skyboxMat;
        }
        RenderSettings.sun = dirLight;
        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.64f, 0.66f, 0.60f, 1f);
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.fogDensity = 0.0028f;
        RenderSettings.fogColor = new Color(0.80f, 0.90f, 0.92f, 1f);
    }

    private static GameObject BuildEnvironmentSection(Scene scene, int groundLayer, int obstacleLayer)
    {
        GameObject envRoot = new GameObject("--- ENVIRONMENT ---");
        SceneManager.MoveGameObjectToScene(envRoot, scene);

        Material plazaGrassMat = AssetDatabase.LoadAssetAtPath<Material>(PlazaGrassMatPath);
        if (plazaGrassMat == null) plazaGrassMat = AssetDatabase.LoadAssetAtPath<Material>(FallbackGrassMatPath);

        Material deepGrassMat = AssetDatabase.LoadAssetAtPath<Material>(DeepGrassMatPath);
        if (deepGrassMat == null) deepGrassMat = plazaGrassMat;

        // Lantai rumput bercollider: top surface Y = 0.0, X[-45..45], Z[-40..50]
        GameObject ground = GameObject.CreatePrimitive(PrimitiveType.Cube);
        ground.name = "Ground_Zona3_Grass";
        ground.transform.SetParent(envRoot.transform, false);
        ground.transform.position = new Vector3(0f, -0.5f, 5f);
        ground.transform.localScale = new Vector3(90f, 1f, 90f);
        ground.layer = groundLayer;
        if (plazaGrassMat != null) ground.GetComponent<Renderer>().sharedMaterial = plazaGrassMat;

        // Cakrawala rumput luar pagar (tanpa collider)
        GameObject horizon = GameObject.CreatePrimitive(PrimitiveType.Cube);
        horizon.name = "OuterGrass_Horizon";
        horizon.transform.SetParent(envRoot.transform, false);
        horizon.transform.position = new Vector3(0f, -0.75f, 5f);
        horizon.transform.localScale = new Vector3(400f, 0.5f, 400f);
        Collider horizonCol = horizon.GetComponent<Collider>();
        if (horizonCol != null) UnityEngine.Object.DestroyImmediate(horizonCol);
        if (deepGrassMat != null) horizon.GetComponent<Renderer>().sharedMaterial = deepGrassMat;

        // Instansiasi tepat 1 Prefab final Zona3_BalaiDesa di (0, 0, 0)
        GameObject zona3Prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Zona3PrefabPath);
        GameObject zona3Instance = null;
        if (zona3Prefab != null)
        {
            zona3Instance = (GameObject)PrefabUtility.InstantiatePrefab(zona3Prefab, envRoot.transform);
            zona3Instance.name = "Zona3_BalaiDesa";
            zona3Instance.transform.position = Vector3.zero;
            zona3Instance.transform.rotation = Quaternion.identity;
            zona3Instance.transform.localScale = Vector3.one;

            // Strategi Hybrid: nonaktifkan SampahAwal di scene instance, aktifkan TumpukanSampah (12) + 3 tong + SpawnPoints
            Transform sampahAwal = FindDescendant(zona3Instance.transform, "SampahAwal");
            if (sampahAwal != null) sampahAwal.gameObject.SetActive(false);

            Transform tumpukan = FindDescendant(zona3Instance.transform, "TumpukanSampah");
            if (tumpukan != null) tumpukan.gameObject.SetActive(true);

            Transform bins = FindDescendant(zona3Instance.transform, "TrashBins_Zona3");
            if (bins != null) bins.gameObject.SetActive(true);

            Transform spawnRoot = FindDescendant(zona3Instance.transform, "SpawnPoints_Zona3");
            if (spawnRoot != null) spawnRoot.gameObject.SetActive(true);

            Transform balaiRusak = FindDescendant(zona3Instance.transform, "BalaiDesa_Rusak");
            if (balaiRusak != null) balaiRusak.gameObject.SetActive(true);

            Transform balaiMegah = FindDescendant(zona3Instance.transform, "BalaiDesa_Megah");
            if (balaiMegah != null) balaiMegah.gameObject.SetActive(false);
        }

        // Dinding pembatas keliling X[-29..+29], Z[-24..+34] + trigger feedback di Layer 2 (Ignore Raycast)
        GameObject boundaryRoot = new GameObject("MapBoundary_Walls");
        boundaryRoot.transform.SetParent(envRoot.transform, false);

        CreateBoundaryWall(boundaryRoot.transform, "Boundary_North", new Vector3(0f, 5f, 34f), new Vector3(60f, 12f, 1f), new Vector3(0f, 2f, 33.1f), new Vector3(58f, 4f, 0.8f), obstacleLayer);
        CreateBoundaryWall(boundaryRoot.transform, "Boundary_South", new Vector3(0f, 5f, -24f), new Vector3(60f, 12f, 1f), new Vector3(0f, 2f, -23.1f), new Vector3(58f, 4f, 0.8f), obstacleLayer);
        CreateBoundaryWall(boundaryRoot.transform, "Boundary_East", new Vector3(29f, 5f, 5f), new Vector3(1f, 12f, 60f), new Vector3(28.1f, 2f, 5f), new Vector3(0.8f, 4f, 58f), obstacleLayer);
        CreateBoundaryWall(boundaryRoot.transform, "Boundary_West", new Vector3(-29f, 5f, 5f), new Vector3(1f, 12f, 60f), new Vector3(-28.1f, 2f, 5f), new Vector3(0.8f, 4f, 58f), obstacleLayer);

        return zona3Instance;
    }

    private static void CreateBoundaryWall(
        Transform parent,
        string name,
        Vector3 wallPos,
        Vector3 wallSize,
        Vector3 feedbackPos,
        Vector3 feedbackSize,
        int obstacleLayer)
    {
        GameObject wall = new GameObject(name);
        wall.transform.SetParent(parent, false);
        wall.transform.position = wallPos;
        wall.layer = obstacleLayer;

        BoxCollider solid = wall.AddComponent<BoxCollider>();
        solid.size = wallSize;
        solid.isTrigger = false;

        GameObject fb = new GameObject("BoundaryFeedbackTrigger");
        fb.transform.SetParent(wall.transform, false);
        fb.transform.position = feedbackPos;
        fb.layer = 2; // Layer 2 Ignore Raycast agar tidak mengganggu kamera

        BoxCollider triggerCol = fb.AddComponent<BoxCollider>();
        triggerCol.size = feedbackSize;
        triggerCol.isTrigger = true;

        BoundaryFeedbackTrigger bft = fb.AddComponent<BoundaryFeedbackTrigger>();
        SerializedObject soBft = new SerializedObject(bft);
        SerializedProperty msgProp = soBft.FindProperty("warningMessage");
        if (msgProp != null)
        {
            msgProp.stringValue = "Batas Wilayah Desa Sukamaju - Bersihkan Area Alun-Alun Balai Desa!";
            soBft.ApplyModifiedPropertiesWithoutUndo();
        }
        EditorUtility.SetDirty(bft);
    }

    private static void BuildGameplayManagersStoryAndSpawner(Scene scene, GameObject zona3Instance, int groundLayer, int obstacleLayer)
    {
        // ---- GAMEPLAY ----
        GameObject gameplayRoot = new GameObject("--- GAMEPLAY ---");
        SceneManager.MoveGameObjectToScene(gameplayRoot, scene);

        GameObject kades = InstantiateShared(PlayerPrefabPath, gameplayRoot.transform, "PF_Player_Kades", new Vector3(0f, 0.1f, -13.0f), Quaternion.identity);
        GameObject mainCam = InstantiateShared(CameraPrefabPath, gameplayRoot.transform, "PF_MainCamera", new Vector3(0f, 4.8f, -19.5f), Quaternion.Euler(16f, 0f, 0f));

        if (kades != null && mainCam != null)
        {
            ThirdPersonCamera tpc = mainCam.GetComponent<ThirdPersonCamera>();
            if (tpc != null)
            {
                tpc.target = kades.transform;
                EditorUtility.SetDirty(tpc);
            }

            PlayerController pc = kades.GetComponent<PlayerController>();
            if (pc != null)
            {
                pc.cam = mainCam.transform;
                EditorUtility.SetDirty(pc);
            }

            B3DebuffVisualEffect b3Effect = kades.GetComponent<B3DebuffVisualEffect>();
            TrashInventory kadesInv = kades.GetComponent<TrashInventory>();
            if (b3Effect != null && kadesInv != null)
            {
                SerializedObject soB3 = new SerializedObject(b3Effect);
                SerializedProperty invProp = soB3.FindProperty("inventory");
                if (invProp != null && invProp.objectReferenceValue == null)
                {
                    invProp.objectReferenceValue = kadesInv;
                    soB3.ApplyModifiedPropertiesWithoutUndo();
                }
            }
        }

        Vector3 tetuaPos = FindSafePlacement(new Vector3(6.8f, 0f, -6.5f), obstacleLayer);
        GameObject tetua = InstantiateShared(TetuaPrefabPath, gameplayRoot.transform, "PF_TetuaDesa", tetuaPos, Quaternion.Euler(0f, -90f, 0f));
        GameObject mesinKompos = InstantiateShared(CompostPrefabPath, gameplayRoot.transform, "PF_Mesin_Kompos", FindSafePlacement(new Vector3(9.5f, 0f, -5.0f), obstacleLayer), Quaternion.Euler(0f, -90f, 0f));
        GameObject mesinPress = InstantiateShared(PressPrefabPath, gameplayRoot.transform, "PF_Mesin_Press", FindSafePlacement(new Vector3(9.5f, 0f, -8.0f), obstacleLayer), Quaternion.Euler(0f, -90f, 0f));

        if (mesinKompos != null) mesinKompos.SetActive(false);
        if (mesinPress != null) mesinPress.SetActive(false);

        if (tetua != null)
        {
            ShopManager shop = tetua.GetComponent<ShopManager>();
            if (shop != null)
            {
                shop.playerController = kades != null ? kades.GetComponent<PlayerController>() : null;
                shop.playerInventory = kades != null ? kades.GetComponent<TrashInventory>() : null;
                shop.gerobakVisual = kades != null ? FindDescendant(kades.transform, "GerobakVisual")?.gameObject : null;
                shop.mesinKomposVisual = mesinKompos;
                shop.mesinPressVisual = mesinPress;
                shop.sellKantong = true;
                shop.sellBoots = true;
                shop.sellSarungTangan = true;
                shop.sellGerobak = true;
                shop.sellMesinKompos = true;
                shop.sellMesinPress = true;
                shop.sellRenovasi = true;
                EditorUtility.SetDirty(shop);
            }
        }

        // ---- MANAGERS & HUD ----
        GameObject managersRoot = new GameObject("--- MANAGERS ---");
        SceneManager.MoveGameObjectToScene(managersRoot, scene);

        InstantiateShared(AudioPrefabPath, managersRoot.transform, "PF_AudioManager", Vector3.zero, Quaternion.identity);
        InstantiateShared(VfxPrefabPath, managersRoot.transform, "PF_VFXManager", Vector3.zero, Quaternion.identity);
        InstantiateShared(ScorePrefabPath, managersRoot.transform, "PF_ScoreManager", Vector3.zero, Quaternion.identity);
        GameObject canvasHud = InstantiateShared(CanvasHudPrefabPath, managersRoot.transform, "PF_Canvas_HUD", Vector3.zero, Quaternion.identity);

        if (canvasHud != null)
        {
            UIManager ui = canvasHud.GetComponent<UIManager>();
            if (ui != null)
            {
                ui.playerInventory = kades != null ? kades.GetComponent<TrashInventory>() : null;
                ui.targetPoin = 1500;
                ui.showTotalGoal = true;
                ui.targetReachedHint = "Siap Renovasi Balai Desa! Temui Tetua Desa [E]";
                EditorUtility.SetDirty(ui);
            }

            PauseMenu pause = canvasHud.GetComponent<PauseMenu>();
            if (pause == null) pause = canvasHud.AddComponent<PauseMenu>();
            pause.pauseMenuPanel = null; // Dibangun dinamis saat runtime dengan TextMeshPro Alegreya-Bold SDF
            EditorUtility.SetDirty(pause);

            // Pastikan VictoryPanel lama bawaan prefab nonaktif agar GameManager memakai panel Victory lengkap (MAIN LAGI / MENU UTAMA).
            Transform legacyVictory = canvasHud.transform.Find("VictoryPanel");
            if (legacyVictory != null)
            {
                legacyVictory.gameObject.SetActive(false);
            }
        }

        // ---- TRASH SYSTEM (HYBRID) ----
        GameObject trashRoot = new GameObject("--- TRASH SYSTEM ---");
        SceneManager.MoveGameObjectToScene(trashRoot, scene);

        GameObject trashContainer = new GameObject("TrashContainer");
        trashContainer.transform.SetParent(trashRoot.transform, false);

        GameObject spawnerGo = new GameObject("TrashSpawnerManager", typeof(TrashSpawner));
        spawnerGo.transform.SetParent(trashRoot.transform, false);
        TrashSpawner spawner = spawnerGo.GetComponent<TrashSpawner>();
        spawner.mode = TrashSpawner.SpawnerMode.ZonaQuota;
        spawner.zona1Target = 0;
        spawner.zona2Target = 0;
        spawner.zona3Target = 22;
        spawner.initialSpawnCount = 22;
        spawner.maxActiveTrash = 40;
        spawner.maxTrashOnMap = 40;
        spawner.occupiedRadius = 2.2f;
        spawner.minDistanceBetweenTrash = 2.2f;
        spawner.spawnInterval = 5f;
        spawner.isSpawning = true;
        spawner.trashContainer = trashContainer.transform;
        spawner.groundLayer = 1 << groundLayer;
        spawner.blockingLayers = 1 << obstacleLayer;

        List<Transform> validZona3Points = CollectFilteredZona3SpawnPoints(zona3Instance, kades, tetua);
        ConfigureHybridSpawnerReferences(spawner, validZona3Points);

        // ---- GAMEMANAGER ----
        GameObject gmGo = new GameObject("GameManager", typeof(GameManager));
        gmGo.transform.SetParent(managersRoot.transform, false);
        GameManager gm = gmGo.GetComponent<GameManager>();
        gm.allowBalaiDesaVictory = true;
        gm.balaiDesaRusak = zona3Instance != null ? FindDescendant(zona3Instance.transform, "BalaiDesa_Rusak")?.gameObject : null;
        gm.balaiDesaMegah = zona3Instance != null ? FindDescendant(zona3Instance.transform, "BalaiDesa_Megah")?.gameObject : null;
        gm.victoryPanelUI = null;
        gm.trashSpawner = spawner;
        EditorUtility.SetDirty(gm);

        // ---- STORY / PORTAL KEMBALI KE ZONA 2 ----
        GameObject storyRoot = new GameObject("--- STORY / GATE ---");
        SceneManager.MoveGameObjectToScene(storyRoot, scene);

        GameObject dmGo = new GameObject("DialogueManager", typeof(DialogueManager));
        dmGo.transform.SetParent(storyRoot.transform, false);
        DialogueManager dm = dmGo.GetComponent<DialogueManager>();
        dm.openingSequence = AssetDatabase.LoadAssetAtPath<DialogueSequence>(OpeningDialoguePath);
        dm.zone1Sequence = AssetDatabase.LoadAssetAtPath<DialogueSequence>(Zona1DialoguePath);
        dm.zone2Sequence = AssetDatabase.LoadAssetAtPath<DialogueSequence>(Zona2DialoguePath);
        dm.zone3Sequence = AssetDatabase.LoadAssetAtPath<DialogueSequence>(Zona3DialoguePath);
        dm.portraitKepalaDesa = AssetDatabase.LoadAssetAtPath<Sprite>(PortraitKadesPath);
        dm.portraitTetuaDesa = AssetDatabase.LoadAssetAtPath<Sprite>(PortraitTetuaPath);
        dm.bubbleSprite = AssetDatabase.LoadAssetAtPath<Sprite>(BubbleSpritePath);
        dm.fontAsset = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(DialogueFontPath);
        EditorUtility.SetDirty(dm);

        GameObject flowGo = new GameObject("StoryFlow", typeof(StoryFlow));
        flowGo.transform.SetParent(storyRoot.transform, false);
        StoryFlow flow = flowGo.GetComponent<StoryFlow>();
        flow.dialogueManager = dm;
        flow.levelSceneName = "Level1_Zona1_Pinggiran";
        EditorUtility.SetDirty(flow);

        GameObject exitBack = new GameObject("Exit_Back_To_Zone2");
        exitBack.transform.SetParent(storyRoot.transform, false);
        exitBack.transform.position = new Vector3(0f, 1.5f, -20.0f);

        BoxCollider exitCol = exitBack.AddComponent<BoxCollider>();
        exitCol.isTrigger = true;
        exitCol.size = new Vector3(8f, 4f, 2.5f);
        exitCol.center = Vector3.zero;

        ZoneExitMarker exitMarker = exitBack.AddComponent<ZoneExitMarker>();
        exitMarker.targetSceneName = "Level2_Zona2_Pinggiran";
        exitMarker.portalLabel = "Kembali ke Zona 2";
        exitMarker.requireZoneAccess = false;
        exitMarker.loadOnEnter = false;
        exitMarker.requireTargetScore = false;
        EditorUtility.SetDirty(exitMarker);

        WorldLabelBillboard.CreateLabel(exitBack.transform, "KEMBALI KE ZONA 2",
            new Color(0.12f, 0.34f, 0.22f), new Vector3(0f, 3.6f, 0f));

        Debug.Log("[Phase19C] Hybrid Trash Zona 3 terpasang: 12 TumpukanSampah + 22 dinamis dari " + validZona3Points.Count + " SP_Zona3 terfilter (maxActiveTrash = 40).");
    }

    private static List<Transform> CollectFilteredZona3SpawnPoints(GameObject zona3Instance, GameObject kades, GameObject tetua)
    {
        List<Transform> results = new List<Transform>();
        if (zona3Instance == null) return results;

        Transform spawnRoot = FindDescendant(zona3Instance.transform, "SpawnPoints_Zona3");
        if (spawnRoot == null) return results;

        List<Vector3> forbiddenCenters = new List<Vector3>();
        if (kades != null) forbiddenCenters.Add(kades.transform.position);
        if (tetua != null) forbiddenCenters.Add(tetua.transform.position);

        TrashBin[] bins = zona3Instance.GetComponentsInChildren<TrashBin>(true);
        for (int i = 0; i < bins.Length; i++)
        {
            if (bins[i] != null) forbiddenCenters.Add(bins[i].transform.position);
        }

        const float MinKeepoutRadius = 2.5f;
        float minSq = MinKeepoutRadius * MinKeepoutRadius;

        for (int i = 0; i < spawnRoot.childCount; i++)
        {
            Transform pt = spawnRoot.GetChild(i);
            Vector3 p = pt.position;
            bool tooClose = false;
            for (int f = 0; f < forbiddenCenters.Count; f++)
            {
                Vector3 c = forbiddenCenters[f];
                float dx = p.x - c.x;
                float dz = p.z - c.z;
                if ((dx * dx + dz * dz) < minSq)
                {
                    tooClose = true;
                    break;
                }
            }

            if (!tooClose)
            {
                results.Add(pt);
            }
        }

        return results;
    }

    private static void ConfigureHybridSpawnerReferences(TrashSpawner spawner, List<Transform> zona3Points)
    {
        SerializedObject so = new SerializedObject(spawner);

        SetTransformArray(so, "spawnPoints", Array.Empty<Transform>());
        SetTransformArray(so, "zona1SpawnPoints", Array.Empty<Transform>());
        SetTransformArray(so, "zona2SpawnPoints", Array.Empty<Transform>());
        SetTransformArray(so, "zona3SpawnPoints", zona3Points.ToArray());

        GameObject orgPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(OrganicPrefabPath);
        GameObject[] orgArr = orgPrefab != null ? new[] { orgPrefab } : Array.Empty<GameObject>();
        GameObject[] anorgArr = LoadPrefabs(AnorganicPrefabPaths);
        GameObject[] b3Arr = LoadPrefabs(B3PrefabPaths);

        SetObjectArray(so, "organicPrefabs", orgArr);
        SetObjectArray(so, "anorganicPrefabs", anorgArr);
        SetObjectArray(so, "b3Prefabs", b3Arr);

        spawner.organicPrefab = orgPrefab;
        spawner.anorganicPrefab = anorgArr.Length > 0 ? anorgArr[0] : null;
        spawner.b3Prefab = b3Arr.Length > 0 ? b3Arr[0] : null;

        List<GameObject> fallbackAll = new List<GameObject>();
        fallbackAll.AddRange(orgArr);
        fallbackAll.AddRange(anorgArr);
        fallbackAll.AddRange(b3Arr);
        SetObjectArray(so, "trashPrefabs", fallbackAll.ToArray());

        so.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(spawner);
    }

    // ================================================================
    // 3. VERIFIKASI MAINMENU & BUILD SETTINGS
    // ================================================================

    private static void VerifyMainMenuScene()
    {
        if (!File.Exists(MainMenuPath)) return;

        Scene menuScene = EditorSceneManager.OpenScene(MainMenuPath, OpenSceneMode.Single);
        MainMenu menu = UnityEngine.Object.FindFirstObjectByType<MainMenu>(FindObjectsInactive.Include);
        if (menu != null)
        {
            menu.gameplaySceneName = "Level1_Zona1_Pinggiran";
            menu.tutorialPanel = null; // Pastikan BuildMenuUI() runtime TMP aktif saat Start
            EditorUtility.SetDirty(menu);
            EditorSceneManager.MarkSceneDirty(menuScene);
            EditorSceneManager.SaveScene(menuScene);
        }
    }

    private static void VerifyBuildSettings()
    {
        EditorBuildSettings.scenes = new[]
        {
            new EditorBuildSettingsScene(MainMenuPath, true),
            new EditorBuildSettingsScene(Level1Path, true),
            new EditorBuildSettingsScene(Level2Path, true),
            new EditorBuildSettingsScene(Level3Path, true)
        };
    }

    // ================================================================
    // UTILITIES
    // ================================================================

    private static GameObject InstantiateShared(string assetPath, Transform parent, string name, Vector3 pos, Quaternion rot)
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(assetPath);
        if (prefab == null)
        {
            Debug.LogWarning("[Phase19C] Shared prefab tidak ditemukan: " + assetPath);
            return null;
        }

        GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
        instance.name = name;
        instance.transform.position = pos;
        instance.transform.rotation = rot;
        return instance;
    }

    private static Vector3 FindSafePlacement(Vector3 desired, int obstacleLayer)
    {
        int mask = 1 << obstacleLayer;
        if (Physics.OverlapSphere(desired + Vector3.up * 0.8f, 0.7f, mask, QueryTriggerInteraction.Ignore).Length == 0)
        {
            return desired;
        }

        for (float radius = 1f; radius <= 4f; radius += 1f)
        {
            for (int step = 0; step < 8; step++)
            {
                float angle = step * (Mathf.PI * 2f / 8f);
                Vector3 candidate = desired + new Vector3(Mathf.Cos(angle) * radius, 0f, Mathf.Sin(angle) * radius);
                if (Physics.OverlapSphere(candidate + Vector3.up * 0.8f, 0.7f, mask, QueryTriggerInteraction.Ignore).Length == 0)
                {
                    return candidate;
                }
            }
        }
        return desired;
    }

    private static GameObject[] LoadPrefabs(string[] paths)
    {
        List<GameObject> loaded = new List<GameObject>();
        for (int i = 0; i < paths.Length; i++)
        {
            GameObject go = AssetDatabase.LoadAssetAtPath<GameObject>(paths[i]);
            if (go != null) loaded.Add(go);
        }
        return loaded.ToArray();
    }

    private static void SetTransformArray(SerializedObject so, string propName, Transform[] values)
    {
        SerializedProperty prop = so.FindProperty(propName);
        if (prop == null) return;
        prop.arraySize = values.Length;
        for (int i = 0; i < values.Length; i++)
        {
            prop.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
        }
    }

    private static void SetObjectArray(SerializedObject so, string propName, GameObject[] values)
    {
        SerializedProperty prop = so.FindProperty(propName);
        if (prop == null) return;
        prop.arraySize = values.Length;
        for (int i = 0; i < values.Length; i++)
        {
            prop.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
        }
    }

    private static string ResolveCategoryFromObject(GameObject go)
    {
        if (go.CompareTag("B3") || go.name.IndexOf("B3", StringComparison.OrdinalIgnoreCase) >= 0) return "B3";
        if (go.CompareTag("Anorganik") || go.name.IndexOf("Anorganik", StringComparison.OrdinalIgnoreCase) >= 0) return "Anorganik";
        if (go.CompareTag("Organik") || go.name.IndexOf("Organik", StringComparison.OrdinalIgnoreCase) >= 0) return "Organik";
        return "Organik";
    }

    private static string ResolveFriendlyTrashName(string objName, string category)
    {
        if (category == "B3") return "Limbah B3 Alun-Alun";
        if (category == "Anorganik") return "Sampah Plastik Alun-Alun";
        return "Sisa Organik Alun-Alun";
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

    private static int ResolveLayer(string layerName, int fallbackIndex)
    {
        int layer = LayerMask.NameToLayer(layerName);
        return layer >= 0 ? layer : fallbackIndex;
    }
}
