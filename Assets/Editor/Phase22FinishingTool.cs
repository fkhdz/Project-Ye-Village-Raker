using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

/// <summary>
/// Fase 22: Finishing Zona 1 &amp; Zona 2 tanpa menyentuh Level 3 maupun Zona3_BalaiDesa.prefab.
/// - Membangun 2 variasi prefab Organik low-poly + menyambungkan pool prefab low-poly seragam ke Level 1 &amp; Level 2.
/// - Level 1: menonaktifkan TONG B3, memusatkan &amp; memoles 2 tong berkubah simetris, menyembunyikan Sarung Tangan di Shop, mengunci TrashSpawner B3=0.
/// - Level 2: menaikkan harga Gate_Zone2_To_Zone3 ke 750 poin (+ HUD &amp; target air jernih 20 sampah), memoles 3 tong berkubah,
///            membuat 3 material lumpur matte organik + memindahkan 5 lumpur organik ke area gersang selatan,
///            serta membangun kawasan rintangan dusun (4 rumah desa, sumur, pagar pekarangan, jalan bercabang, koridor &gt;= 4.5 m) di area hijau utara.
/// Menu: YeVillage/22 - Apply Finishing Zona 1 &amp; 2
/// </summary>
public static class Phase22FinishingTool
{
    private const string Level1ScenePath = "Assets/Scenes/Level1_Zona1_Pinggiran.unity";
    private const string Level2ScenePath = "Assets/Scenes/Level2_Zona2_Pinggiran.unity";

    private const string TrashPrefabFolder = "Assets/Prefabs/Trash";
    private const string BinMaterialFolder = "Assets/Materials/Custom_Zona3";
    private const string Zona2CustomMatFolder = "Assets/Materials/Custom_Zona2";
    private const string Zona2EnvMatFolder = "Assets/Materials/Zona2_Environment";
    private const string HighlightRingMatPath = "Assets/Materials/Zona2_VFX/Mat_HighlightRing_URP.mat";

    private const string KenneyNatureFolder = "Assets/ThirdParty/KenneyNatureKit/Models/";
    private const string QuatBuildingFolder = "Assets/ThirdParty/Quaternius/Environment/MedievalVillage/Buildings/";
    private const string QuatPropFolder = "Assets/ThirdParty/Quaternius/Environment/MedievalVillage/Props/";

    private const string BinVisualName = "BinVisual_P22";
    private const string LayoutRootName = "Zona2_Layout_P22";
    private const string SouthMudContainerName = "South_MudPuddles_P22";
    private const string NorthHamletContainerName = "North_HamletObstacles_P22";

    private const int ObstacleLayer = 9;
    private const int IgnoreRaycastLayer = 2;

    [MenuItem("YeVillage/22 - Apply Finishing Zona 1 & 2")]
    public static void ApplyFinishing()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            Debug.LogWarning("[Phase22] Keluar dari Play Mode terlebih dahulu.");
            return;
        }

        if (PrefabStageUtility.GetCurrentPrefabStage() != null)
        {
            Debug.LogWarning("[Phase22] Tutup Prefab Mode sebelum menjalankan Phase 22 Finishing.");
            return;
        }

        for (int i = 0; i < SceneManager.sceneCount; i++)
        {
            Scene open = SceneManager.GetSceneAt(i);
            if (open.isDirty || string.IsNullOrEmpty(open.path))
            {
                Debug.LogWarning("[Phase22] Simpan semua scene yang terbuka terlebih dahulu.");
                return;
            }
        }

        if (LayerMask.NameToLayer("Obstacle") != ObstacleLayer || LayerMask.NameToLayer("Ground") < 0)
        {
            throw new InvalidOperationException("[Phase22] Layer Obstacle (9) dan Ground wajib tersedia.");
        }

        SceneSetup[] previousSetup = EditorSceneManager.GetSceneManagerSetup();
        try
        {
            BinPalette binPalette = new BinPalette();
            MudPalette mudPalette = new MudPalette();
            TrashPrefabPoolSet trashPools = EnsureUnifiedTrashPrefabs();

            ApplyLevel1(binPalette, trashPools);
            ApplyLevel2(binPalette, mudPalette, trashPools);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[Phase22] Finishing Zona 1 & 2 selesai (Level 3 tidak disentuh).");
        }
        finally
        {
            EditorSceneManager.RestoreSceneManagerSetup(previousSetup);
        }
    }

    // =========================================================================
    //  1. POOL PREFAB LOW-POLY SERAGAM (ORGANIK + ANORGANIK + B3)
    // =========================================================================

    private sealed class TrashPrefabPoolSet
    {
        public GameObject[] organic;
        public GameObject[] anorganic;
        public GameObject[] b3;
    }

    private static TrashPrefabPoolSet EnsureUnifiedTrashPrefabs()
    {
        EnsureFolder(TrashPrefabFolder);
        EnsureFolder(Zona2CustomMatFolder);

        GameObject orgApple = LoadOptional<GameObject>(TrashPrefabFolder + "/Trash_Organik.prefab");
        GameObject orgLeaf = BuildOrganicLowPolyVariant(
            TrashPrefabFolder + "/Trash_Organik_Daun.prefab",
            KenneyNatureFolder + "plant_bushSmall.fbx",
            "Tumpukan Daun",
            0.48f,
            Vector3.zero,
            Zona2CustomMatFolder + "/Mat_Trash_Organik_Daun.mat",
            new Color32(0x52, 0x99, 0x38, 255));

        GameObject orgTwig = BuildOrganicLowPolyVariant(
            TrashPrefabFolder + "/Trash_Organik_Ranting.prefab",
            KenneyNatureFolder + "log.fbx",
            "Ranting Kering",
            0.54f,
            new Vector3(0f, 18f, 82f),
            Zona2CustomMatFolder + "/Mat_Trash_Organik_Ranting.mat",
            new Color32(0x7D, 0x55, 0x32, 255));

        List<GameObject> organics = new List<GameObject>();
        if (orgApple != null) organics.Add(orgApple);
        if (orgLeaf != null) organics.Add(orgLeaf);
        if (orgTwig != null) organics.Add(orgTwig);

        List<GameObject> anorganics = new List<GameObject>();
        AddIfPresent(anorganics, TrashPrefabFolder + "/Trash_Anorganik_Botol.prefab");
        AddIfPresent(anorganics, TrashPrefabFolder + "/Trash_Anorganik_Kaleng.prefab");
        AddIfPresent(anorganics, TrashPrefabFolder + "/Trash_Anorganik_Kardus.prefab");

        List<GameObject> b3s = new List<GameObject>();
        AddIfPresent(b3s, TrashPrefabFolder + "/Trash_B3_Baterai.prefab");
        AddIfPresent(b3s, TrashPrefabFolder + "/Trash_B3_Bohlam.prefab");
        AddIfPresent(b3s, TrashPrefabFolder + "/Trash_B3_Jerigen.prefab");

        return new TrashPrefabPoolSet
        {
            organic = organics.ToArray(),
            anorganic = anorganics.ToArray(),
            b3 = b3s.ToArray()
        };
    }

    private static void AddIfPresent(List<GameObject> list, string assetPath)
    {
        GameObject go = LoadOptional<GameObject>(assetPath);
        if (go != null) list.Add(go);
    }

    private static GameObject BuildOrganicLowPolyVariant(
        string prefabPath,
        string modelPath,
        string displayName,
        float targetMaxDim,
        Vector3 modelEuler,
        string materialPath,
        Color baseColor)
    {
        GameObject modelAsset = LoadOptional<GameObject>(modelPath);
        if (modelAsset == null)
        {
            Debug.LogWarning("[Phase22] Model organik low-poly tidak ditemukan: " + modelPath);
            return null;
        }

        Material mat = CreateOrUpdateUrpMaterial(materialPath, baseColor, 0.25f, 0f, matte: false);
        mat.EnableKeyword("_EMISSION");
        EditorUtility.SetDirty(mat);
        AssetDatabase.SaveAssetIfDirty(mat);

        GameObject root = new GameObject(Path.GetFileNameWithoutExtension(prefabPath));
        try
        {
            root.tag = "Organik";

            SphereCollider col = root.AddComponent<SphereCollider>();
            col.isTrigger = true;
            col.center = new Vector3(0f, 0.25f, 0f);
            col.radius = 0.85f;

            TrashItem item = root.AddComponent<TrashItem>();
            item.category = "Organik";
            item.displayName = displayName;
            item.enableAnimation = true;
            item.bobbingHeight = 0.06f;

            GameObject visual = Object.Instantiate(modelAsset, root.transform, false);
            visual.name = "Model";
            foreach (Collider c in visual.GetComponentsInChildren<Collider>(true))
            {
                Object.DestroyImmediate(c);
            }
            visual.transform.localRotation = Quaternion.Euler(modelEuler);

            Bounds rawBounds = MeasureWorldBounds(visual);
            float maxDim = Mathf.Max(rawBounds.size.x, Mathf.Max(rawBounds.size.y, rawBounds.size.z));
            float scale = maxDim > 0.0001f ? targetMaxDim / maxDim : 1f;
            visual.transform.localScale *= scale;

            Bounds scaledBounds = MeasureWorldBounds(visual);
            visual.transform.position += root.transform.position - new Vector3(scaledBounds.center.x, scaledBounds.min.y, scaledBounds.center.z);

            foreach (Renderer r in visual.GetComponentsInChildren<Renderer>(true))
            {
                Material[] mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++) mats[i] = mat;
                r.sharedMaterials = mats;
            }

            Material ringMat = LoadOptional<Material>(HighlightRingMatPath);
            if (ringMat != null)
            {
                GameObject ring = GameObject.CreatePrimitive(PrimitiveType.Quad);
                ring.name = "HighlightRing";
                Collider ringCol = ring.GetComponent<Collider>();
                if (ringCol != null) Object.DestroyImmediate(ringCol);
                ring.transform.SetParent(root.transform, false);
                ring.transform.localPosition = new Vector3(0f, 0.03f, 0f);
                ring.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                ring.transform.localScale = new Vector3(0.75f, 0.75f, 0.75f);

                Renderer rr = ring.GetComponent<Renderer>();
                rr.sharedMaterial = ringMat;
                rr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                rr.receiveShadows = false;

                TrashHighlightVisual highlight = root.AddComponent<TrashHighlightVisual>();
                using (SerializedObject so = new SerializedObject(highlight))
                {
                    SerializedProperty prop = so.FindProperty("highlightRing");
                    if (prop != null) prop.objectReferenceValue = ring.transform;
                    so.ApplyModifiedPropertiesWithoutUndo();
                }
            }

            GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            return saved;
        }
        finally
        {
            Object.DestroyImmediate(root);
        }
    }

    // =========================================================================
    //  2. REUSABLE HELPER VISUAL TONG BERKUBAH DESA (SERAGAM DENGAN LEVEL 3 21C)
    // =========================================================================

    private sealed class BinPalette
    {
        public readonly Material frame;
        public readonly Material slot;
        public readonly Material organic;
        public readonly Material inorganic;
        public readonly Material b3;
        public readonly Material trim;

        public BinPalette()
        {
            EnsureFolder(BinMaterialFolder);
            frame = CreateOrUpdateUrpMaterial(BinMaterialFolder + "/Mat_Bin3_DarkFrame.mat", new Color32(0x2F, 0x2A, 0x26, 255), 0.30f, 0f, matte: false);
            slot = CreateOrUpdateUrpMaterial(BinMaterialFolder + "/Mat_Bin3_SlotDark.mat", new Color32(0x12, 0x10, 0x0E, 255), 0.10f, 0f, matte: false);
            organic = CreateOrUpdateUrpMaterial(BinMaterialFolder + "/Mat_Bin3_Organik.mat", new Color32(0x2E, 0x8B, 0x47, 255), 0.35f, 0f, matte: false);
            inorganic = CreateOrUpdateUrpMaterial(BinMaterialFolder + "/Mat_Bin3_Anorganik.mat", new Color32(0xDF, 0xA8, 0x22, 255), 0.35f, 0f, matte: false);
            b3 = CreateOrUpdateUrpMaterial(BinMaterialFolder + "/Mat_Bin3_B3.mat", new Color32(0xC6, 0x35, 0x2B, 255), 0.35f, 0f, matte: false);
            trim = CreateOrUpdateUrpMaterial(BinMaterialFolder + "/Mat_Bin3_AccentTrim.mat", new Color32(0xD8, 0xC8, 0x9E, 255), 0.45f, 0.35f, matte: false);
        }

        public Material GetBody(string acceptedTag)
        {
            if (string.Equals(acceptedTag, "Organik", StringComparison.OrdinalIgnoreCase)) return organic;
            if (string.Equals(acceptedTag, "Anorganik", StringComparison.OrdinalIgnoreCase)) return inorganic;
            return b3;
        }
    }

    private static void BuildDomedBinVisual(TrashBin bin, float worldSurfaceY, Vector3 worldApproachDir, BinPalette palette)
    {
        Transform parent = bin.transform;
        Vector3 scale = parent.lossyScale;
        if (Mathf.Abs(scale.x) < 0.0001f || Mathf.Abs(scale.y) < 0.0001f || Mathf.Abs(scale.z) < 0.0001f)
        {
            throw new InvalidOperationException("[Phase22] Skala root tong nol: " + parent.name);
        }

        for (int i = parent.childCount - 1; i >= 0; i--)
        {
            Transform child = parent.GetChild(i);
            if (child.name == BinVisualName)
            {
                Object.DestroyImmediate(child.gameObject);
            }
        }

        // Nonaktifkan renderer silinder lama (root & child lama non-label), tetapi jaga collider & WorldLabelBillboard tetap utuh.
        foreach (MeshRenderer mr in parent.GetComponentsInChildren<MeshRenderer>(true))
        {
            if (mr.GetComponentInParent<WorldLabelBillboard>() != null) continue;
            if (mr.enabled)
            {
                mr.enabled = false;
                EditorUtility.SetDirty(mr);
                if (PrefabUtility.IsPartOfPrefabInstance(mr))
                {
                    PrefabUtility.RecordPrefabInstancePropertyModifications(mr);
                }
            }
        }

        Transform visual = new GameObject(BinVisualName).transform;
        Scene targetScene = parent.gameObject.scene;
        if (visual.gameObject.scene != targetScene)
        {
            SceneManager.MoveGameObjectToScene(visual.gameObject, targetScene);
        }
        visual.SetParent(parent, false);
        visual.localRotation = Quaternion.identity;
        visual.localScale = new Vector3(1f / scale.x, 1f / scale.y, 1f / scale.z);
        visual.position = new Vector3(parent.position.x, worldSurfaceY, parent.position.z);

        Vector3 dir = worldApproachDir;
        dir.y = 0f;
        if (dir.sqrMagnitude < 0.0001f) dir = Vector3.back;
        dir.Normalize();

        // DisposalSlot berada di -Z lokal visual -> agar -Z menghadap dir, forward (+Z) menghadap -dir.
        Quaternion targetWorldRot = Quaternion.LookRotation(-dir, Vector3.up);
        Quaternion facing = Quaternion.Inverse(visual.rotation) * targetWorldRot;

        Material body = palette.GetBody(bin.acceptedTrashTag);

        Ring("BasePlinth", 0.05f, 0.76f, 0.10f, palette.frame);
        Ring("BodyCore", 0.46f, 0.66f, 0.72f, body);
        Ring("LowerBand", 0.18f, 0.70f, 0.05f, palette.frame);
        Ring("UpperBand", 0.775f, 0.70f, 0.05f, palette.frame);
        Ring("LidHood", 0.84f, 0.76f, 0.07f, palette.frame);
        Ring("LidCollar", 0.91f, 0.68f, 0.09f, body);
        Ring("LidTrim", 0.88f, 0.73f, 0.02f, palette.trim);
        Part("LidCap", PrimitiveType.Sphere, Vector3.up * 0.98f, new Vector3(0.70f, 0.24f, 0.70f), body);
        Part("DisposalSlot", PrimitiveType.Cube, new Vector3(0f, 0.665f, -0.304f), new Vector3(0.30f, 0.105f, 0.085f), palette.slot);
        Part("SlotLip", PrimitiveType.Cube, new Vector3(0f, 0.728f, -0.32f), new Vector3(0.33f, 0.025f, 0.10f), palette.frame);
        Part("FrontBadge", PrimitiveType.Cube, new Vector3(0f, 0.435f, -0.31f), new Vector3(0.19f, 0.14f, 0.06f), palette.trim);

        if (visual.GetComponentInChildren<Collider>(true) != null)
        {
            throw new InvalidOperationException("[Phase22] Collider tidak boleh ada pada " + BinVisualName);
        }

        void Ring(string partName, float y, float diameter, float height, Material mat)
        {
            Part(partName, PrimitiveType.Cylinder, Vector3.up * y, new Vector3(diameter, height * 0.5f, diameter), mat);
        }

        void Part(string partName, PrimitiveType type, Vector3 offset, Vector3 size, Material mat)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            go.name = partName;
            Object.DestroyImmediate(go.GetComponent<Collider>());
            if (go.scene != targetScene)
            {
                SceneManager.MoveGameObjectToScene(go, targetScene);
            }
            go.transform.SetParent(visual, false);
            go.transform.SetLocalPositionAndRotation(facing * offset, facing);
            go.transform.localScale = size;
            go.GetComponent<MeshRenderer>().sharedMaterial = mat;
        }
    }

    // =========================================================================
    //  3. LEVEL 1 FINISHING (STERIL B3, 2 TONG BERKUBAH SIMETRIS, SHOP & SPAWNER)
    // =========================================================================

    private static void ApplyLevel1(BinPalette binPalette, TrashPrefabPoolSet pools)
    {
        Scene scene = EditorSceneManager.OpenScene(Level1ScenePath, OpenSceneMode.Single);
        try
        {
            Transform tpsStation = FindInSceneByName(scene, "TPS_Station")?.transform;
            if (tpsStation == null)
            {
                throw new InvalidOperationException("[Phase22] TPS_Station tidak ditemukan di Level 1.");
            }

            Transform deck = tpsStation.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "TPS_Deck");
            float deckTopY = MeasureSurfaceTopY(deck, 0.15f);
            Vector3 approachDir = -tpsStation.forward;

            TrashBin[] bins = FindAllInScene<TrashBin>(scene);
            if (bins.Length == 0)
            {
                throw new InvalidOperationException("[Phase22] TrashBin tidak ditemukan di Level 1.");
            }

            int keptBins = 0;
            int disabledB3 = 0;
            for (int i = 0; i < bins.Length; i++)
            {
                TrashBin bin = bins[i];
                if (bin == null) continue;

                bool isB3 = string.Equals(bin.acceptedTrashTag, "B3", StringComparison.OrdinalIgnoreCase)
                    || bin.name.IndexOf("Red", StringComparison.OrdinalIgnoreCase) >= 0
                    || bin.name.IndexOf("B3", StringComparison.OrdinalIgnoreCase) >= 0;

                if (isB3)
                {
                    foreach (Collider c in bin.GetComponentsInChildren<Collider>(true))
                    {
                        c.enabled = false;
                        EditorUtility.SetDirty(c);
                    }
                    foreach (Renderer r in bin.GetComponentsInChildren<Renderer>(true))
                    {
                        r.enabled = false;
                        EditorUtility.SetDirty(r);
                    }
                    bin.gameObject.SetActive(false);
                    EditorUtility.SetDirty(bin.gameObject);
                    disabledB3++;
                    continue;
                }

                bin.gameObject.SetActive(true);
                bool isOrganic = string.Equals(bin.acceptedTrashTag, "Organik", StringComparison.OrdinalIgnoreCase);
                float targetLocalX = isOrganic ? -1.25f : 1.25f;
                Vector3 lp = bin.transform.localPosition;
                bin.transform.localPosition = new Vector3(targetLocalX, lp.y, 0.85f);
                EditorUtility.SetDirty(bin.transform);

                BuildDomedBinVisual(bin, deckTopY, approachDir, binPalette);

                WorldLabelBillboard existingLabel = bin.GetComponentInChildren<WorldLabelBillboard>(true);
                if (existingLabel != null)
                {
                    Vector3 worldLabelPos = new Vector3(bin.transform.position.x, deckTopY + 1.55f, bin.transform.position.z);
                    existingLabel.transform.position = worldLabelPos;
                    EditorUtility.SetDirty(existingLabel.transform);
                }

                keptBins++;
            }

            // Matikan label B3 terpisah jika ada di bawah TPS_Station atau scene root.
            foreach (WorldLabelBillboard lb in FindAllInScene<WorldLabelBillboard>(scene))
            {
                if (lb != null && lb.name.IndexOf("B3", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    lb.gameObject.SetActive(false);
                    EditorUtility.SetDirty(lb.gameObject);
                }
            }

            // Toko Tetua Level 1: matikan item B3 & upgrade zona lanjutan.
            ShopManager shop = FindFirstInScene<ShopManager>(scene);
            if (shop != null)
            {
                using (SerializedObject so = new SerializedObject(shop))
                {
                    SetBool(so, "sellKantong", true);
                    SetBool(so, "sellBoots", true);
                    SetBool(so, "sellSarungTangan", false);
                    SetBool(so, "sellGerobak", true);
                    SetBool(so, "sellMesinKompos", false);
                    SetBool(so, "sellMesinPress", false);
                    SetBool(so, "sellRenovasi", false);
                    so.ApplyModifiedPropertiesWithoutUndo();
                }
                EditorUtility.SetDirty(shop);
            }

            // TrashSpawner Level 1: 0 B3 + unified low-poly pools + spacing aman 2.4 m.
            TrashSpawner spawner = FindFirstInScene<TrashSpawner>(scene);
            if (spawner != null)
            {
                using (SerializedObject so = new SerializedObject(spawner))
                {
                    SetPrefabArray(so, "organicPrefabs", pools.organic);
                    SetPrefabArray(so, "anorganicPrefabs", pools.anorganic);
                    SetPrefabArray(so, "b3Prefabs", Array.Empty<GameObject>());
                    SetObjectRef(so, "b3Prefab", null);
                    ClearListProperty(so, "b3Pool");

                    SetInt(so, "organicWeight", 50);
                    SetInt(so, "inorganicWeight", 50);
                    SetInt(so, "b3Weight", 0);
                    SetInt(so, "zona1Target", 14);
                    SetInt(so, "zona3Target", 0);
                    SetFloat(so, "minDistanceBetweenTrash", 2.4f);
                    SetFloat(so, "occupiedRadius", 2.4f);
                    SetInt(so, "maxPlacementAttempts", 28);
                    SetInt(so, "initialSpawnCount", 14);
                    SetInt(so, "minActiveTrash", 10);
                    SetInt(so, "maxActiveTrash", 24);
                    SetBool(so, "isSpawning", true);

                    if (tpsStation != null) SetVector3(so, "tpsCenter", tpsStation.position);
                    if (shop != null) SetVector3(so, "tetuaCenter", shop.transform.position);
                    GameObject player = FindPlayerInScene(scene);
                    if (player != null) SetVector3(so, "playerSpawnCenter", player.transform.position);

                    so.ApplyModifiedPropertiesWithoutUndo();
                }
                EditorUtility.SetDirty(spawner);
            }

            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene))
            {
                throw new IOException("[Phase22] Gagal menyimpan " + Level1ScenePath);
            }

            Debug.Log($"[Phase22] Level 1 tersimpan: {keptBins} tong berkubah simetris, {disabledB3} tong B3 dinonaktifkan, Shop 3 item, TrashSpawner 0 B3.");
        }
        catch
        {
            EditorSceneManager.OpenScene(Level1ScenePath, OpenSceneMode.Single);
            throw;
        }
    }

    // =========================================================================
    //  4. LEVEL 2 FINISHING (GATE 750, 3 TONG BERKUBAH, 5 LUMPUR SELATAN, DUSUN UTARA)
    // =========================================================================

    private sealed class MudPalette
    {
        public readonly Material core;
        public readonly Material rim;
        public readonly Material debris;

        public MudPalette()
        {
            EnsureFolder(Zona2CustomMatFolder);
            core = CreateOrUpdateUrpMaterial(Zona2CustomMatFolder + "/Mat_MudPuddle_Core.mat", HexColor("#3B2616"), 0.22f, 0f, matte: true);
            rim = CreateOrUpdateUrpMaterial(Zona2CustomMatFolder + "/Mat_MudPuddle_Rim.mat", HexColor("#523924"), 0.12f, 0f, matte: true);
            debris = CreateOrUpdateUrpMaterial(Zona2CustomMatFolder + "/Mat_MudPuddle_Debris.mat", HexColor("#2A1B10"), 0.10f, 0f, matte: true);
        }
    }

    private sealed class EnvMaterialSet
    {
        public readonly Material pathOchre = LoadOptional<Material>(Zona2EnvMatFolder + "/Mat_Zona2_PathOchre.mat");
        public readonly Material woodLight = LoadOptional<Material>(Zona2EnvMatFolder + "/Mat_Zona2_WoodLight.mat");
        public readonly Material grassDeep = LoadOptional<Material>(Zona2EnvMatFolder + "/Mat_Zona2_GrassDeep.mat");
        public readonly Material fallback = LoadOptional<Material>(Zona2EnvMatFolder + "/Mat_Zona2_PropFallback.mat");
    }

    private static void ApplyLevel2(BinPalette binPalette, MudPalette mudPalette, TrashPrefabPoolSet pools)
    {
        Scene scene = EditorSceneManager.OpenScene(Level2ScenePath, OpenSceneMode.Single);
        try
        {
            // 4.1 Naikkan harga Gate_Zone2_To_Zone3 menjadi 750 Poin + sinkron HUD & Target Sungai 20.
            ZoneGate gate = FindAllInScene<ZoneGate>(scene)
                .FirstOrDefault(g => string.Equals(g.gateId, "Zone3", StringComparison.OrdinalIgnoreCase)
                                  || g.name == "Gate_Zone2_To_Zone3");
            if (gate == null)
            {
                throw new InvalidOperationException("[Phase22] Gate_Zone2_To_Zone3 tidak ditemukan di Level 2.");
            }
            using (SerializedObject so = new SerializedObject(gate))
            {
                SetInt(so, "price", 750);
                so.ApplyModifiedPropertiesWithoutUndo();
            }
            EditorUtility.SetDirty(gate);

            UIManager ui = FindFirstInScene<UIManager>(scene);
            if (ui != null)
            {
                using (SerializedObject so = new SerializedObject(ui))
                {
                    SetInt(so, "targetPoin", 750);
                    SetBool(so, "showTotalGoal", true);
                    SetString(so, "targetReachedHint", "Target Tercapai! Buka Gerbang Utara [E] (750 Poin)");
                    so.ApplyModifiedPropertiesWithoutUndo();
                }
                EditorUtility.SetDirty(ui);
            }

            Zona2WaterPurificationController waterCtrl = FindFirstInScene<Zona2WaterPurificationController>(scene);
            if (waterCtrl != null)
            {
                using (SerializedObject so = new SerializedObject(waterCtrl))
                {
                    SetInt(so, "trashTargetForFullClean", 20);
                    so.ApplyModifiedPropertiesWithoutUndo();
                }
                EditorUtility.SetDirty(waterCtrl);
            }

            // 4.2 Seragamkan 3 tong TPS Level 2 memakai desain berkubah Level 3.
            Transform tpsDeck = FindInSceneByName(scene, "TPS_Platform_Deck")?.transform;
            float tpsSurfaceY = MeasureSurfaceTopY(tpsDeck, 0.05f);
            TrashBin[] z2Bins = FindAllInScene<TrashBin>(scene);
            GameObject z2Player = FindPlayerInScene(scene);
            Vector3 binCentroid = Vector3.zero;
            int activeBinCount = 0;
            for (int i = 0; i < z2Bins.Length; i++)
            {
                if (z2Bins[i] != null && z2Bins[i].gameObject.activeInHierarchy)
                {
                    binCentroid += z2Bins[i].transform.position;
                    activeBinCount++;
                }
            }
            if (activeBinCount > 0) binCentroid /= activeBinCount;

            Vector3 z2Approach = Vector3.back;
            if (z2Player != null && activeBinCount > 0)
            {
                Vector3 toPlayer = z2Player.transform.position - binCentroid;
                toPlayer.y = 0f;
                if (toPlayer.sqrMagnitude > 0.25f) z2Approach = toPlayer.normalized;
            }

            for (int i = 0; i < z2Bins.Length; i++)
            {
                if (z2Bins[i] == null) continue;
                BuildDomedBinVisual(z2Bins[i], tpsSurfaceY, z2Approach, binPalette);
            }

            // 4.3 Hapus kontainer lama 21A & 22 sebelum rebuild idempoten.
            DestroyRootObjectsByName(scene, "Zona2_North_Obstacles_P21A");
            DestroyRootObjectsByName(scene, "Zona2_Obstacles_P21A");
            DestroyRootObjectsByName(scene, LayoutRootName);
            Physics.SyncTransforms();

            GameObject layoutRoot = new GameObject(LayoutRootName);
            SceneManager.MoveGameObjectToScene(layoutRoot, scene);

            Transform southMudRoot = CreateChild(layoutRoot.transform, SouthMudContainerName, IgnoreRaycastLayer);
            Transform northHamletRoot = CreateChild(layoutRoot.transform, NorthHamletContainerName, ObstacleLayer);

            List<Bounds> reservedMudFootprints = BuildSouthOrganicMudPuddles(scene, southMudRoot, mudPalette);
            BuildNorthVillageHamlet(scene, northHamletRoot, new EnvMaterialSet());

            Physics.SyncTransforms();

            // 4.4 Wire pool low-poly seragam & rapikan titik spawn agar bebas dari rumah/pagar/lumpur.
            TrashSpawner spawner = FindFirstInScene<TrashSpawner>(scene);
            if (spawner != null)
            {
                int nudgedCount = EnsureSpawnPointsClear(scene, spawner, reservedMudFootprints);

                using (SerializedObject so = new SerializedObject(spawner))
                {
                    SetPrefabArray(so, "organicPrefabs", pools.organic);
                    SetPrefabArray(so, "anorganicPrefabs", pools.anorganic);
                    SetPrefabArray(so, "b3Prefabs", pools.b3);

                    SetInt(so, "zona2Target", 18);
                    SetInt(so, "initialSpawnCount", 18);
                    SetInt(so, "minActiveTrash", 12);
                    SetInt(so, "maxActiveTrash", 26);
                    SetInt(so, "maxTrashOnMap", 26);
                    SetFloat(so, "minDistanceBetweenTrash", 2.4f);
                    SetFloat(so, "occupiedRadius", 2.4f);
                    SetFloat(so, "spawnOffsetJitter", 1.35f);
                    SetInt(so, "maxPlacementAttempts", 28);
                    SetBool(so, "isSpawning", true);
                    so.ApplyModifiedPropertiesWithoutUndo();
                }
                EditorUtility.SetDirty(spawner);

                Debug.Log($"[Phase22] Level 2 SpawnPoints diperiksa ({nudgedCount} digeser agar bebas bangunan/lumpur).");
            }

            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene))
            {
                throw new IOException("[Phase22] Gagal menyimpan " + Level2ScenePath);
            }

            Debug.Log("[Phase22] Level 2 tersimpan: Gate=750 Poin, TargetAir=20, 3 Tong Berkubah, 5 Lumpur Organik Selatan, Dusun Utara (4 Rumah + Sumur + Pagar + Jalan).");
        }
        catch
        {
            EditorSceneManager.OpenScene(Level2ScenePath, OpenSceneMode.Single);
            throw;
        }
    }

    // -------------------------------------------------------------------------
    //  4A. 5 GENANGAN LUMPUR ORGANIK MATTE DI AREA GERSANG SELATAN (ZONA 2)
    // -------------------------------------------------------------------------

    private static List<Bounds> BuildSouthOrganicMudPuddles(Scene scene, Transform parent, MudPalette mudPalette)
    {
        List<Bounds> placedMudBounds = new List<Bounds>();

        Transform playerSpawn = FindPlayerInScene(scene)?.transform;
        Transform tetua = FindFirstInScene<ShopManager>(scene)?.transform;
        Transform tpsDeck = FindInSceneByName(scene, "TPS_Platform_Deck")?.transform;
        Transform exitZone1 = FindInSceneByName(scene, "Exit_Back_To_Zone1")?.transform;
        Transform bridgeSouth = FindInSceneByName(scene, "Bridge_Ramp_South")?.transform;

        Vector3 playerPos = playerSpawn != null ? playerSpawn.position : new Vector3(0f, 0f, -38f);
        Vector3 tetuaPos = tetua != null ? tetua.position : new Vector3(9f, 0f, -31f);
        Vector3 tpsPos = tpsDeck != null ? tpsDeck.position : new Vector3(-9.3f, 0f, -29.2f);
        Vector3 exit1Pos = exitZone1 != null ? exitZone1.position : new Vector3(0f, 0f, -47f);
        Vector3 bridgePos = bridgeSouth != null ? bridgeSouth.position : new Vector3(0f, 0f, -1.5f);

        TrashBin[] bins = FindAllInScene<TrashBin>(scene);

        // Kumpulkan seluruh collider solid existing di separuh selatan agar lumpur tidak menembus batu/pohon.
        int groundLayerMask = LayerMask.GetMask("Ground");
        List<Rect> southSolids = new List<Rect>();
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            foreach (Collider col in root.GetComponentsInChildren<Collider>())
            {
                if (!col.enabled || col.isTrigger) continue;
                if ((groundLayerMask & (1 << col.gameObject.layer)) != 0) continue;
                if (col.bounds.max.y <= 0.08f) continue;
                Bounds cb = col.bounds;
                if (cb.min.z <= -3.5f && cb.max.z >= -44f)
                {
                    southSolids.Add(BoundsToXZRect(cb));
                }
            }
        }

        // 5 koordinat target di jalur strategis area gersang selatan (barat, tengah-timur, jalur jembatan barat & timur, bantaran selatan).
        (float x, float z, float radius, float yaw)[] specs =
        {
            (-16.5f, -22.5f, 2.35f,  19f), // Jalur dari TPS menuju lapangan barat
            (  7.5f, -21.0f, 2.55f, -32f), // Jalur dari Spawn/Tetua ke utara
            ( -7.5f, -13.5f, 2.45f,  46f), // Bantaran selatan barat sebelum jembatan
            ( 15.0f, -12.0f, 2.40f, -58f), // Bantaran selatan timur
            ( -2.2f, -19.5f, 2.20f,  12f)  // Koridor tengah menuju jembatan selatan
        };

        List<Vector2> placedCenters = new List<Vector2>();

        for (int i = 0; i < specs.Length; i++)
        {
            var spec = specs[i];
            if (!TryPlaceSouthMudPoint(
                    new Vector2(spec.x, spec.z),
                    spec.radius,
                    playerPos,
                    tetuaPos,
                    tpsPos,
                    exit1Pos,
                    bridgePos,
                    bins,
                    southSolids,
                    placedCenters,
                    groundLayerMask,
                    out Vector3 finalWorldPos))
            {
                throw new InvalidOperationException("[Phase22] Tidak menemukan titik aman untuk genangan lumpur selatan #" + (i + 1));
            }

            placedCenters.Add(new Vector2(finalWorldPos.x, finalWorldPos.z));

            Transform puddle = CreateChild(parent, $"MudPuddle_South_{i + 1:00}", IgnoreRaycastLayer);
            puddle.position = finalWorldPos;
            puddle.rotation = Quaternion.Euler(0f, spec.yaw, 0f);

            BuildOrganicMudPuddleVisual(puddle, spec.radius, i, mudPalette);

            SphereCollider trigger = puddle.gameObject.AddComponent<SphereCollider>();
            trigger.isTrigger = true;
            trigger.center = new Vector3(0f, 0.2f, 0f);
            trigger.radius = spec.radius;
            puddle.gameObject.AddComponent<MudPuddleHazard>();

            placedMudBounds.Add(new Bounds(finalWorldPos, new Vector3(spec.radius * 2.2f, 1f, spec.radius * 2.2f)));
            Debug.Log($"[Phase22] MudPuddle_South_{i + 1:00} XZ=({finalWorldPos.x:F2}, {finalWorldPos.z:F2}) r={spec.radius:F2}m");
        }

        return placedMudBounds;
    }

    private static bool TryPlaceSouthMudPoint(
        Vector2 preferred,
        float mudRadius,
        Vector3 playerPos,
        Vector3 tetuaPos,
        Vector3 tpsPos,
        Vector3 exit1Pos,
        Vector3 bridgePos,
        TrashBin[] bins,
        List<Rect> southSolids,
        List<Vector2> placedCenters,
        int groundMask,
        out Vector3 placedWorldPos)
    {
        placedWorldPos = Vector3.zero;
        int searchLayerMask = groundMask != 0 ? groundMask : ~0;

        for (int ring = 0; ring <= 18; ring++)
        {
            int steps = ring == 0 ? 1 : 20;
            for (int s = 0; s < steps; s++)
            {
                float ang = 2f * Mathf.PI * s / steps;
                Vector2 candidate = preferred + new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * (ring * 0.85f);

                // Wajib berada di area gersang selatan (sebelum palung sungai Z = -2.6 dan di utara Exit1).
                if (candidate.x < -27f || candidate.x > 27f || candidate.y < -41f || candidate.y > -5.8f) continue;

                Vector3 worldGuess = new Vector3(candidate.x, 0f, candidate.y);
                if (HorizontalDistance(worldGuess, playerPos) < 3.5f + mudRadius) continue;
                if (HorizontalDistance(worldGuess, tetuaPos) < 3.5f + mudRadius) continue;
                if (HorizontalDistance(worldGuess, tpsPos) < 4.5f + mudRadius) continue;
                if (HorizontalDistance(worldGuess, exit1Pos) < 3.0f + mudRadius) continue;
                if (HorizontalDistance(worldGuess, bridgePos) < 3.0f + mudRadius) continue;

                // Cek jarak ke setiap tong TPS & tenda/deck TPS.
                bool nearBin = false;
                for (int b = 0; b < bins.Length; b++)
                {
                    if (bins[b] == null) continue;
                    if (HorizontalDistance(worldGuess, bins[b].transform.position) < 3.5f + mudRadius)
                    {
                        nearBin = true;
                        break;
                    }
                }
                if (nearBin) continue;

                // Minimal 3.5m antar-pusat genangan agar tersebar alami.
                bool nearMud = false;
                for (int m = 0; m < placedCenters.Count; m++)
                {
                    if (Vector2.Distance(candidate, placedCenters[m]) < 5.0f)
                    {
                        nearMud = true;
                        break;
                    }
                }
                if (nearMud) continue;

                Rect puddleRect = Rect.MinMaxRect(
                    candidate.x - mudRadius * 0.95f,
                    candidate.y - mudRadius * 0.95f,
                    candidate.x + mudRadius * 0.95f,
                    candidate.y + mudRadius * 0.95f);

                if (IsRectCloseToAny(puddleRect, southSolids, 0.9f)) continue;

                if (!Physics.Raycast(new Vector3(candidate.x, 12f, candidate.y), Vector3.down, out RaycastHit hit, 25f, searchLayerMask, QueryTriggerInteraction.Ignore))
                {
                    continue;
                }

                // Pastikan menapak di tanah gersang, bukan jatuh ke palung sungai (-0.9) atau atap.
                if (hit.point.y < -0.25f || hit.point.y > 0.65f) continue;

                placedWorldPos = new Vector3(candidate.x, hit.point.y, candidate.y);
                return true;
            }
        }

        return false;
    }

    private static void BuildOrganicMudPuddleVisual(Transform puddle, float radius, int variantSeed, MudPalette mudPalette)
    {
        // Bentuk organik: 4 elips tepi becek (Rim) + 4 elips inti lumpur gelap (Core) dengan rasio & rotasi berbeda.
        float r = radius;
        float flip = (variantSeed % 2 == 0) ? 1f : -1f;

        CreateFlatMudLobe(puddle, "Rim_Main", mudPalette.rim, new Vector3(0f, 0.015f, 0f), 2.15f * r, 1.55f * r, 14f * flip);
        CreateFlatMudLobe(puddle, "Rim_EastLobe", mudPalette.rim, new Vector3(0.42f * r * flip, 0.014f, 0.22f * r), 1.38f * r, 0.96f * r, -36f * flip);
        CreateFlatMudLobe(puddle, "Rim_WestLobe", mudPalette.rim, new Vector3(-0.36f * r * flip, 0.014f, -0.28f * r), 1.28f * r, 0.88f * r, 42f * flip);
        CreateFlatMudLobe(puddle, "Rim_Tail", mudPalette.rim, new Vector3(-0.12f * r, 0.013f, 0.44f * r * flip), 0.98f * r, 1.24f * r, -18f);

        CreateFlatMudLobe(puddle, "Core_Main", mudPalette.core, new Vector3(-0.04f * r, 0.022f, 0.03f * r), 1.72f * r, 1.18f * r, 18f * flip);
        CreateFlatMudLobe(puddle, "Core_LobeA", mudPalette.core, new Vector3(0.38f * r * flip, 0.023f, 0.18f * r), 1.05f * r, 0.72f * r, -32f * flip);
        CreateFlatMudLobe(puddle, "Core_LobeB", mudPalette.core, new Vector3(-0.32f * r * flip, 0.021f, -0.22f * r), 0.96f * r, 0.66f * r, 46f * flip);
        CreateFlatMudLobe(puddle, "Core_Spill", mudPalette.core, new Vector3(-0.08f * r, 0.020f, 0.36f * r * flip), 0.72f * r, 0.92f * r, -14f);

        // Tambahan gumpalan lumpur / batu tepi (Mat_MudPuddle_Debris) di pinggiran genangan.
        Vector3[] debrisOffsets =
        {
            new Vector3( 0.78f * r * flip, 0.03f, -0.18f * r),
            new Vector3(-0.74f * r * flip, 0.03f,  0.26f * r),
            new Vector3( 0.22f * r,        0.025f, 0.76f * r * flip),
            new Vector3(-0.34f * r,        0.025f, -0.66f * r * flip)
        };

        for (int d = 0; d < debrisOffsets.Length; d++)
        {
            string modelPath = (d % 2 == 0)
                ? KenneyNatureFolder + "rock_smallFlatA.fbx"
                : KenneyNatureFolder + "rock_smallC.fbx";
            Vector3 desiredSize = (d % 2 == 0)
                ? new Vector3(0.34f, 0.09f, 0.24f)
                : new Vector3(0.24f, 0.11f, 0.20f);
            PlaceStaticVisualModel(
                puddle,
                $"MudDebris_{d + 1}",
                modelPath,
                IgnoreRaycastLayer,
                debrisOffsets[d],
                desiredSize,
                d * 57f + variantSeed * 23f,
                mudPalette.debris,
                addSolidCollider: false,
                useLocalTransform: true);
        }
    }

    private static void CreateFlatMudLobe(Transform parent, string name, Material mat, Vector3 localPos, float width, float depth, float yaw)
    {
        GameObject lobe = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        lobe.name = name;
        lobe.layer = IgnoreRaycastLayer;
        Object.DestroyImmediate(lobe.GetComponent<Collider>());
        SceneManager.MoveGameObjectToScene(lobe, parent.gameObject.scene);
        lobe.transform.SetParent(parent, false);
        lobe.transform.localPosition = localPos;
        lobe.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
        lobe.transform.localScale = new Vector3(width, 0.0125f, depth);

        Renderer r = lobe.GetComponent<Renderer>();
        r.sharedMaterial = mat;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
    }

    // -------------------------------------------------------------------------
    //  4B. KAWASAN RINTANGAN DUSUN DI AREA HIJAU UTARA (RUMAH DESA + SUMUR + JALAN)
    // -------------------------------------------------------------------------

    private static void BuildNorthVillageHamlet(Scene scene, Transform parent, EnvMaterialSet envMats)
    {
        Transform bridgeNorth = FindInSceneByName(scene, "Bridge_Ramp_North")?.transform;
        Transform gateNorth = FindInSceneByName(scene, "Gate_Zone2_To_Zone3")?.transform;
        float bridgeExitZ = bridgeNorth != null ? bridgeNorth.position.z : 9.5f;
        float gateZ = gateNorth != null ? gateNorth.position.z : 50.5f;

        Transform pathsRoot = CreateChild(parent, "Hamlet_Footpaths", IgnoreRaycastLayer);
        Transform housesRoot = CreateChild(parent, "Hamlet_Houses", ObstacleLayer);
        Transform propsRoot = CreateChild(parent, "Hamlet_YardProps", ObstacleLayer);

        // Bersihkan prop pohon/batu North_Grove_P20 atau Rock_Moss yang menghalangi footprint dusun baru.
        List<(string name, Rect rect)> hamletReserved = new List<(string, Rect)>();

        // 1. 4 Rumah Kayu Dusun Quaternius berselang-seling di kiri & kanan lapangan hijau utara, menghadap jalan setapak.
        (string name, string fbx, float x, float z, float yaw, float height)[] houseSpecs =
        {
            ("Hamlet_House_01_SW", QuatBuildingFolder + "House_1.fbx", -13.5f, 23.0f,   72f, 5.8f),
            ("Hamlet_House_02_SE", QuatBuildingFolder + "House_2.fbx",  14.0f, 25.0f,  -78f, 6.0f),
            ("Hamlet_House_03_NW", QuatBuildingFolder + "House_3.fbx", -14.0f, 35.5f,  102f, 5.8f),
            ("Hamlet_House_04_NE", QuatBuildingFolder + "House_4.fbx",  14.0f, 36.5f, -108f, 5.9f)
        };

        int groundMask = LayerMask.GetMask("Ground");
        float SampleGroundY(float x, float z)
        {
            int mask = groundMask != 0 ? groundMask : ~0;
            if (Physics.Raycast(new Vector3(x, 12f, z), Vector3.down, out RaycastHit hit, 25f, mask, QueryTriggerInteraction.Ignore))
            {
                return hit.point.y;
            }
            return 0f;
        }

        // Hitung zona aman mulut jembatan & plaza depan Gerbang Zona 3 sebelum menempatkan rintangan.
        float bridgeMouthZ = Mathf.Max(10.5f, bridgeExitZ + 1.0f);
        float gatePlazaZ = Mathf.Min(49.5f, gateZ - 1.0f);
        Rect bridgeClearZone = Rect.MinMaxRect(-4.5f, bridgeMouthZ - 0.5f, 4.5f, 17.5f);
        Rect gateClearZone = Rect.MinMaxRect(-7.5f, gateZ - 7.0f, 7.5f, gateZ + 1.0f);

        // Bangun jalan setapak tanah oker bercabang tanpa collider (groundY + 0.014f).
        AddFootpathSegment(pathsRoot, "Path_BridgeMouth",    new Vector2( 0.0f, 15.2f), 4.8f,  9.5f,   0f,  SampleGroundY(0f, 15.2f), envMats.pathOchre);
        AddFootpathSegment(pathsRoot, "Path_WestBranch_A",   new Vector2(-4.2f, 23.8f), 3.6f, 11.2f, -34f,  SampleGroundY(-4.2f, 23.8f), envMats.pathOchre);
        AddFootpathSegment(pathsRoot, "Path_EastBranch_A",   new Vector2( 4.2f, 24.4f), 3.6f, 11.8f,  32f,  SampleGroundY(4.2f, 24.4f), envMats.pathOchre);
        AddFootpathSegment(pathsRoot, "Path_WestLane_Mid",   new Vector2(-5.4f, 31.8f), 3.6f, 11.0f,   8f,  SampleGroundY(-5.4f, 31.8f), envMats.pathOchre);
        AddFootpathSegment(pathsRoot, "Path_EastLane_Mid",   new Vector2( 5.4f, 32.0f), 3.6f, 11.0f,  -8f,  SampleGroundY(5.4f, 32.0f), envMats.pathOchre);
        AddFootpathSegment(pathsRoot, "Path_WestJoinGate",   new Vector2(-3.2f, 40.5f), 3.6f, 10.6f,  30f,  SampleGroundY(-3.2f, 40.5f), envMats.pathOchre);
        AddFootpathSegment(pathsRoot, "Path_EastJoinGate",   new Vector2( 3.2f, 40.5f), 3.6f, 10.6f, -30f,  SampleGroundY(3.2f, 40.5f), envMats.pathOchre);
        AddFootpathSegment(pathsRoot, "Path_GatePlaza",      new Vector2( 0.0f, (gatePlazaZ + 43.5f) * 0.5f), 6.2f, 7.2f, 0f, SampleGroundY(0f, gatePlazaZ - 3f), envMats.pathOchre);

        // Pastikan zona mulut jembatan & depan gerbang bebas obstacle.
        for (int i = 0; i < houseSpecs.Length; i++)
        {
            var hs = houseSpecs[i];
            float y = SampleGroundY(hs.x, hs.z);
            GameObject houseGo = SpawnQuaterniusBuildingWithSolidCollider(
                housesRoot,
                hs.name,
                hs.fbx,
                new Vector3(hs.x, y, hs.z),
                hs.yaw,
                hs.height,
                ObstacleLayer,
                envMats.fallback);

            TryNudgeClearOfZones(houseGo, bridgeClearZone, gateClearZone, SampleGroundY, 6);
            Rect hr = BoundsToXZRect(MeasureColliderOrRendererBounds(houseGo));
            hamletReserved.Add((hs.name, hr));
            Debug.Log($"[Phase22] {hs.name} bounds X=[{hr.xMin:F2}..{hr.xMax:F2}], Z=[{hr.yMin:F2}..{hr.yMax:F2}]");
        }

        // 2. Sumur Dusun di persimpangan tengah utara (tetap sisakan gang kanan & kiri >= 4.5 m).
        float wellY = SampleGroundY(0f, 30.0f);
        GameObject wellGo = SpawnQuaterniusPropSolid(
            propsRoot,
            "Hamlet_CentralWell",
            QuatPropFolder + "Well.fbx",
            new Vector3(0f, wellY, 30.0f),
            targetHeight: 2.6f,
            yaw: 22f,
            ObstacleLayer,
            envMats.fallback,
            addCollider: true);
        TryNudgeClearOfZones(wellGo, bridgeClearZone, gateClearZone, SampleGroundY, 4);
        Rect wellRect = BoundsToXZRect(MeasureColliderOrRendererBounds(wellGo));
        hamletReserved.Add(("Hamlet_CentralWell", wellRect));
        Debug.Log($"[Phase22] Hamlet_CentralWell bounds X=[{wellRect.xMin:F2}..{wellRect.xMax:F2}], Z=[{wellRect.yMin:F2}..{wellRect.yMax:F2}]");

        // 3. Pagar Pekarangan (Layer 9 solid BoxCollider) melingkari sisi luar rumah, tetap sisakan gang >= 4.8 m dari tengah & gerbang.
        (string name, Vector3 pos, float yaw, float length)[] fenceSpecs =
        {
            ("Hamlet_Fence_SW", new Vector3(-19.5f, 0f, 23.0f),  86f, 5.6f),
            ("Hamlet_Fence_SE", new Vector3( 20.0f, 0f, 25.0f), -84f, 5.6f),
            ("Hamlet_Fence_NW", new Vector3(-20.0f, 0f, 35.5f),  92f, 5.6f),
            ("Hamlet_Fence_NE", new Vector3( 20.0f, 0f, 36.5f), -90f, 5.6f)
        };

        for (int i = 0; i < fenceSpecs.Length; i++)
        {
            var fs = fenceSpecs[i];
            float fy = SampleGroundY(fs.pos.x, fs.pos.z);
            GameObject fence = PlaceStaticVisualModel(
                propsRoot,
                fs.name,
                KenneyNatureFolder + "fence_planksDouble.fbx",
                ObstacleLayer,
                new Vector3(fs.pos.x, fy, fs.pos.z),
                new Vector3(fs.length, 1.32f, 0.40f),
                fs.yaw,
                envMats.woodLight,
                addSolidCollider: true,
                useLocalTransform: false);
            TryNudgeClearOfZones(fence, bridgeClearZone, gateClearZone, SampleGroundY, 4);
            hamletReserved.Add((fs.name, BoundsToXZRect(MeasureColliderOrRendererBounds(fence))));
        }

        // 4. Properti halaman rumah (tong kayu, peti, jerami, semak hias) menempel rapat di pekarangan rumah.
        (string name, string model, Vector3 pos, float targetH, float yaw, Material mat, bool solid)[] yardProps =
        {
            ("Yard_Barrel_SW", QuatPropFolder + "Barrel.fbx",             new Vector3( -9.6f, 0f, 20.8f), 1.05f,  15f, null, true),
            ("Yard_Crate_SE",  QuatPropFolder + "Crate.fbx",              new Vector3( 10.2f, 0f, 22.8f), 0.95f, -24f, null, true),
            ("Yard_Hay_NW",    QuatPropFolder + "Hay.fbx",                new Vector3(-10.2f, 0f, 38.2f), 1.35f,  32f, null, true),
            ("Yard_Barrel_NE", QuatPropFolder + "Barrel.fbx",             new Vector3( 10.2f, 0f, 38.8f), 1.05f,  45f, null, true),
            ("Yard_Bush_W",    KenneyNatureFolder + "plant_bush.fbx",     new Vector3(-17.5f, 0f, 29.2f), 1.10f,  18f, envMats.grassDeep, false),
            ("Yard_Bush_E",    KenneyNatureFolder + "plant_bush.fbx",     new Vector3( 17.5f, 0f, 31.0f), 1.15f, -35f, envMats.grassDeep, false)
        };

        for (int i = 0; i < yardProps.Length; i++)
        {
            var yp = yardProps[i];
            float py = SampleGroundY(yp.pos.x, yp.pos.z);
            GameObject prop = SpawnQuaterniusPropSolid(
                propsRoot,
                yp.name,
                yp.model,
                new Vector3(yp.pos.x, py, yp.pos.z),
                yp.targetH,
                yp.yaw,
                yp.solid ? ObstacleLayer : IgnoreRaycastLayer,
                yp.mat != null ? yp.mat : envMats.fallback,
                addCollider: yp.solid);

            if (!TryNudgeClearOfZones(prop, bridgeClearZone, gateClearZone, SampleGroundY, 3))
            {
                Rect pr = BoundsToXZRect(MeasureColliderOrRendererBounds(prop));
                Debug.LogWarning($"[Phase22] Lewati properti kecil {yp.name} X=[{pr.xMin:F2}..{pr.xMax:F2}] Z=[{pr.yMin:F2}..{pr.yMax:F2}] karena menyentuh zona aman.");
                Object.DestroyImmediate(prop);
                continue;
            }

            if (yp.solid)
            {
                hamletReserved.Add((yp.name, BoundsToXZRect(MeasureColliderOrRendererBounds(prop))));
            }
        }

        // Hapus batu/semak lepas North_Grove_P20 yang beririsan dengan rumah atau jalan dusun.
        CleanupOverlappingNorthProps(scene, hamletReserved.Select(e => e.rect).ToList(), bridgeMouthZ);

        // Verifikasi akhir: cetak nama objek & bounds XZ secara detail bila ada pelanggaran zona aman.
        for (int i = 0; i < hamletReserved.Count; i++)
        {
            var entry = hamletReserved[i];
            bool hitsBridge = RectOverlaps(entry.rect, bridgeClearZone);
            bool hitsGate = RectOverlaps(entry.rect, gateClearZone);
            if (hitsBridge || hitsGate)
            {
                string zoneInfo = hitsBridge
                    ? $"bridgeClearZone X=[{bridgeClearZone.xMin:F2}..{bridgeClearZone.xMax:F2}] Z=[{bridgeClearZone.yMin:F2}..{bridgeClearZone.yMax:F2}]"
                    : $"gateClearZone X=[{gateClearZone.xMin:F2}..{gateClearZone.xMax:F2}] Z=[{gateClearZone.yMin:F2}..{gateClearZone.yMax:F2}]";
                string detail = $"[Phase22] Rintangan dusun '{entry.name}' (X=[{entry.rect.xMin:F2}..{entry.rect.xMax:F2}], Z=[{entry.rect.yMin:F2}..{entry.rect.yMax:F2}]) melanggar {zoneInfo}.";
                Debug.LogError(detail);
                throw new InvalidOperationException(detail);
            }
        }
    }

    private static bool TryNudgeClearOfZones(
        GameObject go,
        Rect bridgeClearZone,
        Rect gateClearZone,
        Func<float, float, float> sampleGroundY,
        int maxSteps)
    {
        Rect rect = BoundsToXZRect(MeasureColliderOrRendererBounds(go));
        for (int step = 0; step < maxSteps; step++)
        {
            bool hitsBridge = RectOverlaps(rect, bridgeClearZone);
            bool hitsGate = RectOverlaps(rect, gateClearZone);
            if (!hitsBridge && !hitsGate)
            {
                return true;
            }

            Vector3 p = go.transform.position;
            p.x += p.x >= 0f ? 1.0f : -1.0f;
            if (hitsBridge) p.z += 1.0f;
            if (hitsGate) p.z -= 1.0f;
            p.y = sampleGroundY(p.x, p.z);
            go.transform.position = p;
            Physics.SyncTransforms();

            rect = BoundsToXZRect(MeasureColliderOrRendererBounds(go));
        }

        return !RectOverlaps(rect, bridgeClearZone) && !RectOverlaps(rect, gateClearZone);
    }

    private static int EnsureSpawnPointsClear(Scene scene, TrashSpawner spawner, List<Bounds> mudBounds)
    {
        if (spawner.zona2SpawnPoints == null || spawner.zona2SpawnPoints.Length == 0) return 0;

        int obstacleMask = LayerMask.GetMask("Obstacle");
        int groundMask = LayerMask.GetMask("Ground");
        int searchGround = groundMask != 0 ? groundMask : ~0;

        List<Transform> resolved = new List<Transform>();
        int nudged = 0;

        for (int i = 0; i < spawner.zona2SpawnPoints.Length; i++)
        {
            Transform pt = spawner.zona2SpawnPoints[i];
            if (pt == null) continue;

            Vector3 original = pt.position;
            if (!IsSpawnPointValid(original, obstacleMask, mudBounds, resolved))
            {
                if (TryFindNearestCleanSpawnPoint(original, obstacleMask, mudBounds, resolved, searchGround, out Vector3 safePos))
                {
                    pt.position = safePos;
                    EditorUtility.SetDirty(pt);
                    nudged++;
                }
            }

            if (Physics.Raycast(new Vector3(pt.position.x, 12f, pt.position.z), Vector3.down, out RaycastHit hit, 25f, searchGround, QueryTriggerInteraction.Ignore))
            {
                if (Mathf.Abs(pt.position.y - hit.point.y) > 0.01f)
                {
                    pt.position = new Vector3(pt.position.x, hit.point.y, pt.position.z);
                    EditorUtility.SetDirty(pt);
                }
            }

            resolved.Add(pt);
        }

        // Pastikan scene bersih dari collider tersisa yang mengganggu.
        Physics.SyncTransforms();
        return nudged;
    }

    private static bool IsSpawnPointValid(Vector3 pos, int obstacleMask, List<Bounds> mudBounds, List<Transform> others)
    {
        // Hindari jembatan dan air sungai.
        if (Mathf.Abs(pos.x) < 3.8f && pos.z > -4.2f && pos.z < 11.2f) return false;
        if (pos.z > -2.8f && pos.z < 9.8f) return false;

        if (obstacleMask != 0 && Physics.CheckSphere(pos + Vector3.up * 0.8f, 1.55f, obstacleMask, QueryTriggerInteraction.Ignore))
        {
            return false;
        }

        for (int i = 0; i < mudBounds.Count; i++)
        {
            Vector3 mp = mudBounds[i].center;
            float r = mudBounds[i].extents.x + 1.0f;
            float dx = pos.x - mp.x;
            float dz = pos.z - mp.z;
            if (dx * dx + dz * dz < r * r) return false;
        }

        for (int i = 0; i < others.Count; i++)
        {
            if (HorizontalDistance(pos, others[i].position) < 2.6f) return false;
        }

        return true;
    }

    private static bool TryFindNearestCleanSpawnPoint(
        Vector3 desired,
        int obstacleMask,
        List<Bounds> mudBounds,
        List<Transform> others,
        int searchGround,
        out Vector3 safePos)
    {
        safePos = desired;
        bool isNorth = desired.z >= 9.8f;

        for (float radius = 1.4f; radius <= 14.0f; radius += 1.4f)
        {
            for (int step = 0; step < 16; step++)
            {
                float angle = step * (Mathf.PI * 2f / 16f);
                float x = Mathf.Clamp(desired.x + Mathf.Cos(angle) * radius, -30f, 30f);
                float z = isNorth
                    ? Mathf.Clamp(desired.z + Mathf.Sin(angle) * radius, 11.2f, 44.5f)
                    : Mathf.Clamp(desired.z + Mathf.Sin(angle) * radius, -36f, -4.5f);

                if (!Physics.Raycast(new Vector3(x, 12f, z), Vector3.down, out RaycastHit hit, 25f, searchGround, QueryTriggerInteraction.Ignore))
                {
                    continue;
                }

                Vector3 candidate = new Vector3(x, hit.point.y, z);
                if (IsSpawnPointValid(candidate, obstacleMask, mudBounds, others))
                {
                    safePos = candidate;
                    return true;
                }
            }
        }

        return false;
    }

    private static void CleanupOverlappingNorthProps(Scene scene, List<Rect> blockedRects, float bridgeMouthZ)
    {
        Transform envExpanded = FindInSceneByName(scene, "Environment_Expanded_P15")?.transform;
        if (envExpanded == null) return;

        Transform northGrove = envExpanded.Find("North_Grove_P20");
        if (northGrove != null)
        {
            for (int i = northGrove.childCount - 1; i >= 0; i--)
            {
                Transform child = northGrove.GetChild(i);
                Rect childRect = BoundsToXZRect(MeasureColliderOrRendererBounds(child.gameObject));
                bool overlapsHamlet = IsRectCloseToAny(childRect, blockedRects, 0.8f);
                bool blocksPath = child.position.z >= bridgeMouthZ && child.position.z <= 45f && Mathf.Abs(child.position.x) < 7.5f;
                if (overlapsHamlet || blocksPath)
                {
                    Object.DestroyImmediate(child.gameObject);
                }
            }
        }
    }

    // =========================================================================
    //  5. GEOMETRY & MATERIAL HELPERS
    // =========================================================================

    private static void AddFootpathSegment(Transform parent, string name, Vector2 centerXZ, float width, float length, float yaw, float groundY, Material pathMat)
    {
        GameObject quad = GameObject.CreatePrimitive(PrimitiveType.Cube);
        quad.name = name;
        quad.layer = IgnoreRaycastLayer;
        Object.DestroyImmediate(quad.GetComponent<Collider>());
        SceneManager.MoveGameObjectToScene(quad, parent.gameObject.scene);
        quad.transform.SetParent(parent, false);
        quad.transform.position = new Vector3(centerXZ.x, groundY + 0.008f, centerXZ.y);
        quad.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
        quad.transform.localScale = new Vector3(width, 0.012f, length);

        Renderer r = quad.GetComponent<Renderer>();
        if (pathMat != null) r.sharedMaterial = pathMat;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
    }

    private static GameObject SpawnQuaterniusBuildingWithSolidCollider(
        Transform parent,
        string objectName,
        string assetPath,
        Vector3 worldPos,
        float yaw,
        float targetHeight,
        int layer,
        Material fallbackMat)
    {
        GameObject asset = AssetDatabase.LoadAssetAtPath<GameObject>(assetPath)
            ?? throw new FileNotFoundException("[Phase22] Prefab rumah tidak ditemukan: " + assetPath);

        GameObject wrapper = new GameObject(objectName) { layer = layer };
        SceneManager.MoveGameObjectToScene(wrapper, parent.gameObject.scene);
        wrapper.transform.SetParent(parent, false);

        GameObject model = (GameObject)PrefabUtility.InstantiatePrefab(asset, wrapper.transform);
        foreach (Collider c in model.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
        foreach (Transform t in model.GetComponentsInChildren<Transform>(true))
        {
            t.gameObject.layer = layer;
            PrefabUtility.RecordPrefabInstancePropertyModifications(t.gameObject);
        }

        EnsureUrpShaders(model, fallbackMat);

        Bounds raw = MeasureWorldBounds(model);
        float scale = raw.size.y > 0.0001f ? targetHeight / raw.size.y : 1f;
        model.transform.localScale *= scale;
        Physics.SyncTransforms();

        Bounds scaled = MeasureWorldBounds(model);
        model.transform.position += wrapper.transform.position - new Vector3(scaled.center.x, scaled.min.y, scaled.center.z);
        PrefabUtility.RecordPrefabInstancePropertyModifications(model.transform);

        Bounds localBounds = MeasureWorldBounds(model);
        BoxCollider solid = wrapper.AddComponent<BoxCollider>();
        solid.isTrigger = false;
        solid.center = localBounds.center;
        solid.size = new Vector3(
            Mathf.Max(1.0f, localBounds.size.x * 0.92f),
            Mathf.Max(2.0f, localBounds.size.y),
            Mathf.Max(1.0f, localBounds.size.z * 0.92f));

        wrapper.transform.position = worldPos;
        wrapper.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
        Physics.SyncTransforms();
        return wrapper;
    }

    private static GameObject SpawnQuaterniusPropSolid(
        Transform parent,
        string objectName,
        string assetPath,
        Vector3 worldPos,
        float targetHeight,
        float yaw,
        int layer,
        Material overrideOrFallbackMat,
        bool addCollider)
    {
        GameObject asset = AssetDatabase.LoadAssetAtPath<GameObject>(assetPath)
            ?? throw new FileNotFoundException("[Phase22] Model prop tidak ditemukan: " + assetPath);

        GameObject wrapper = new GameObject(objectName) { layer = layer };
        SceneManager.MoveGameObjectToScene(wrapper, parent.gameObject.scene);
        wrapper.transform.SetParent(parent, false);

        GameObject model = (GameObject)PrefabUtility.InstantiatePrefab(asset, wrapper.transform);
        foreach (Collider c in model.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
        foreach (Transform t in model.GetComponentsInChildren<Transform>(true))
        {
            t.gameObject.layer = layer;
            PrefabUtility.RecordPrefabInstancePropertyModifications(t.gameObject);
        }

        EnsureUrpShaders(model, overrideOrFallbackMat);

        Bounds raw = MeasureWorldBounds(model);
        float scale = raw.size.y > 0.0001f ? targetHeight / raw.size.y : 1f;
        model.transform.localScale *= scale;

        Bounds scaled = MeasureWorldBounds(model);
        model.transform.position += wrapper.transform.position - new Vector3(scaled.center.x, scaled.min.y, scaled.center.z);
        PrefabUtility.RecordPrefabInstancePropertyModifications(model.transform);

        if (addCollider)
        {
            Bounds localBounds = MeasureWorldBounds(model);
            BoxCollider col = wrapper.AddComponent<BoxCollider>();
            col.isTrigger = false;
            col.center = localBounds.center;
            col.size = new Vector3(
                Mathf.Max(0.45f, localBounds.size.x * 0.9f),
                Mathf.Max(0.6f, localBounds.size.y),
                Mathf.Max(0.45f, localBounds.size.z * 0.9f));
        }

        wrapper.transform.position = worldPos;
        wrapper.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
        Physics.SyncTransforms();
        return wrapper;
    }

    private static GameObject PlaceStaticVisualModel(
        Transform parent,
        string objectName,
        string assetPath,
        int layer,
        Vector3 pos,
        Vector3 desiredSize,
        float yaw,
        Material mat,
        bool addSolidCollider,
        bool useLocalTransform)
    {
        GameObject asset = AssetDatabase.LoadAssetAtPath<GameObject>(assetPath)
            ?? throw new FileNotFoundException("[Phase22] Model visual tidak ditemukan: " + assetPath);

        GameObject wrapper = new GameObject(objectName) { layer = layer };
        SceneManager.MoveGameObjectToScene(wrapper, parent.gameObject.scene);
        wrapper.transform.SetParent(parent, false);

        Transform pivot = CreateChild(wrapper.transform, "Pivot", layer);
        GameObject model = (GameObject)PrefabUtility.InstantiatePrefab(asset, pivot);
        foreach (Collider c in model.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
        foreach (Transform t in model.GetComponentsInChildren<Transform>(true))
        {
            t.gameObject.layer = layer;
            PrefabUtility.RecordPrefabInstancePropertyModifications(t.gameObject);
        }

        Bounds raw = MeasureWorldBounds(model);
        if (raw.size.z > raw.size.x)
        {
            model.transform.localRotation = Quaternion.Euler(0f, 90f, 0f) * model.transform.localRotation;
            raw = MeasureWorldBounds(model);
        }

        model.transform.position += pivot.position - new Vector3(raw.center.x, raw.min.y, raw.center.z);
        PrefabUtility.RecordPrefabInstancePropertyModifications(model.transform);

        float Fit(float target, float actual) => actual > 0.0001f ? target / actual : 1f;
        pivot.localScale = new Vector3(Fit(desiredSize.x, raw.size.x), Fit(desiredSize.y, raw.size.y), Fit(desiredSize.z, raw.size.z));

        if (mat != null)
        {
            foreach (Renderer r in model.GetComponentsInChildren<Renderer>(true))
            {
                Material[] mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++) mats[i] = mat;
                r.sharedMaterials = mats;
                PrefabUtility.RecordPrefabInstancePropertyModifications(r);
            }
        }

        if (addSolidCollider)
        {
            Bounds localBounds = MeasureWorldBounds(wrapper);
            BoxCollider col = wrapper.AddComponent<BoxCollider>();
            col.isTrigger = false;
            col.center = localBounds.center;
            col.size = localBounds.size;
        }

        if (useLocalTransform)
        {
            wrapper.transform.localPosition = pos;
            wrapper.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
        }
        else
        {
            wrapper.transform.position = pos;
            wrapper.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
        }

        Physics.SyncTransforms();
        return wrapper;
    }

    private static void EnsureUrpShaders(GameObject go, Material fallbackMat)
    {
        foreach (Renderer r in go.GetComponentsInChildren<Renderer>(true))
        {
            Material[] mats = r.sharedMaterials;
            bool changed = false;
            for (int i = 0; i < mats.Length; i++)
            {
                Material m = mats[i];
                string shaderName = m != null && m.shader != null ? m.shader.name : "";
                bool isUrp = shaderName.StartsWith("Universal Render Pipeline", StringComparison.Ordinal)
                             || shaderName.StartsWith("Shader Graphs", StringComparison.Ordinal);
                if (!isUrp && fallbackMat != null)
                {
                    mats[i] = fallbackMat;
                    changed = true;
                }
            }
            if (changed)
            {
                r.sharedMaterials = mats;
                PrefabUtility.RecordPrefabInstancePropertyModifications(r);
            }
        }
    }

    private static Material CreateOrUpdateUrpMaterial(string assetPath, Color color, float smoothness, float metallic, bool matte)
    {
        Shader shader = Shader.Find("Universal Render Pipeline/Lit")
            ?? throw new InvalidOperationException("[Phase22] Shader Universal Render Pipeline/Lit tidak ditemukan.");

        Material mat = AssetDatabase.LoadAssetAtPath<Material>(assetPath);
        if (mat == null)
        {
            mat = new Material(shader) { name = Path.GetFileNameWithoutExtension(assetPath) };
            AssetDatabase.CreateAsset(mat, assetPath);
        }

        mat.shader = shader;
        mat.SetColor("_BaseColor", color);
        mat.SetFloat("_Smoothness", smoothness);
        mat.SetFloat("_Metallic", metallic);

        if (matte)
        {
            mat.SetFloat("_EnvironmentReflections", 0f);
            mat.SetFloat("_SpecularHighlights", 0f);
            mat.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
            mat.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
        }

        EditorUtility.SetDirty(mat);
        AssetDatabase.SaveAssetIfDirty(mat);
        return mat;
    }

    // =========================================================================
    //  6. SCENE & SERIALIZED HELPERS
    // =========================================================================

    private static float MeasureSurfaceTopY(Transform surface, float fallbackY)
    {
        if (surface == null) return fallbackY;
        Bounds b = MeasureColliderOrRendererBounds(surface.gameObject);
        return b.size.sqrMagnitude > 0.0001f ? b.max.y : fallbackY;
    }

    private static Bounds MeasureWorldBounds(GameObject go)
    {
        Renderer[] renderers = go.GetComponentsInChildren<Renderer>(true);
        Bounds b = new Bounds(go.transform.position, Vector3.zero);
        bool init = false;
        for (int i = 0; i < renderers.Length; i++)
        {
            if (renderers[i] == null) continue;
            if (!init)
            {
                b = renderers[i].bounds;
                init = true;
            }
            else
            {
                b.Encapsulate(renderers[i].bounds);
            }
        }
        return b;
    }

    private static Bounds MeasureColliderOrRendererBounds(GameObject go)
    {
        Bounds b = MeasureWorldBounds(go);
        bool init = b.size.sqrMagnitude > 0.0001f;
        foreach (Collider c in go.GetComponentsInChildren<Collider>())
        {
            if (!c.enabled) continue;
            if (!init)
            {
                b = c.bounds;
                init = true;
            }
            else
            {
                b.Encapsulate(c.bounds);
            }
        }
        return b;
    }

    private static Rect BoundsToXZRect(Bounds b) => Rect.MinMaxRect(b.min.x, b.min.z, b.max.x, b.max.z);

    private static bool RectOverlaps(Rect a, Rect b)
    {
        return a.xMin < b.xMax && a.xMax > b.xMin && a.yMin < b.yMax && a.yMax > b.yMin;
    }

    private static bool IsRectCloseToAny(Rect area, List<Rect> others, float minGap)
    {
        float gapSq = minGap * minGap;
        for (int i = 0; i < others.Count; i++)
        {
            Rect r = others[i];
            float dx = Mathf.Max(0f, Mathf.Max(area.xMin - r.xMax, r.xMin - area.xMax));
            float dz = Mathf.Max(0f, Mathf.Max(area.yMin - r.yMax, r.yMin - area.yMax));
            if (dx * dx + dz * dz < gapSq) return true;
        }
        return false;
    }

    private static float HorizontalDistance(Vector3 a, Vector3 b)
    {
        float dx = a.x - b.x;
        float dz = a.z - b.z;
        return Mathf.Sqrt(dx * dx + dz * dz);
    }

    private static Transform CreateChild(Transform parent, string name, int layer)
    {
        GameObject go = new GameObject(name) { layer = layer };
        SceneManager.MoveGameObjectToScene(go, parent.gameObject.scene);
        go.transform.SetParent(parent, false);
        return go.transform;
    }

    private static void DestroyRootObjectsByName(Scene scene, string name)
    {
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            if (root != null && root.name == name)
            {
                Object.DestroyImmediate(root);
            }
        }
    }

    private static GameObject FindInSceneByName(Scene scene, string objectName)
    {
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            {
                if (t.name == objectName) return t.gameObject;
            }
        }
        return null;
    }

    private static GameObject FindPlayerInScene(Scene scene)
    {
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            PlayerController pc = root.GetComponentInChildren<PlayerController>(true);
            if (pc != null) return pc.gameObject;
        }
        return null;
    }

    private static T FindFirstInScene<T>(Scene scene) where T : Component
    {
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            T found = root.GetComponentInChildren<T>(true);
            if (found != null) return found;
        }
        return null;
    }

    private static T[] FindAllInScene<T>(Scene scene) where T : Component
    {
        List<T> list = new List<T>();
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            list.AddRange(root.GetComponentsInChildren<T>(true));
        }
        return list.ToArray();
    }

    private static void SetBool(SerializedObject so, string propName, bool value)
    {
        SerializedProperty p = so.FindProperty(propName);
        if (p != null) p.boolValue = value;
    }

    private static void SetInt(SerializedObject so, string propName, int value)
    {
        SerializedProperty p = so.FindProperty(propName);
        if (p != null) p.intValue = value;
    }

    private static void SetFloat(SerializedObject so, string propName, float value)
    {
        SerializedProperty p = so.FindProperty(propName);
        if (p != null) p.floatValue = value;
    }

    private static void SetString(SerializedObject so, string propName, string value)
    {
        SerializedProperty p = so.FindProperty(propName);
        if (p != null) p.stringValue = value;
    }

    private static void SetVector3(SerializedObject so, string propName, Vector3 value)
    {
        SerializedProperty p = so.FindProperty(propName);
        if (p != null) p.vector3Value = value;
    }

    private static void SetObjectRef(SerializedObject so, string propName, Object value)
    {
        SerializedProperty p = so.FindProperty(propName);
        if (p != null) p.objectReferenceValue = value;
    }

    private static void SetPrefabArray(SerializedObject so, string propName, GameObject[] values)
    {
        SerializedProperty p = so.FindProperty(propName);
        if (p == null || !p.isArray) return;
        p.arraySize = values != null ? values.Length : 0;
        for (int i = 0; i < p.arraySize; i++)
        {
            p.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
        }
    }

    private static void ClearListProperty(SerializedObject so, string propName)
    {
        SerializedProperty p = so.FindProperty(propName);
        if (p != null && p.isArray)
        {
            p.arraySize = 0;
        }
    }

    private static void EnsureFolder(string folderPath)
    {
        if (AssetDatabase.IsValidFolder(folderPath)) return;
        string parent = Path.GetDirectoryName(folderPath)?.Replace('\\', '/');
        string leaf = Path.GetFileName(folderPath);
        if (!string.IsNullOrEmpty(parent)) EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, leaf);
    }

    private static T LoadOptional<T>(string path) where T : Object
    {
        return AssetDatabase.LoadAssetAtPath<T>(path);
    }

    private static Color HexColor(string hex)
    {
        if (ColorUtility.TryParseHtmlString(hex, out Color color)) return color;
        return new Color(0.23f, 0.15f, 0.09f, 1f);
    }
}
