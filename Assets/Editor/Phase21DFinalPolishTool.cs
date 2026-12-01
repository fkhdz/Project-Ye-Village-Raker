using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

/// <summary>
/// Sesi 4 (Fase 21D): Remodel Gerobak anti-clipping (bak kayu beroda dua, Y >= +0.015 m),
/// gapura mini untuk portal KEMBALI KE ZONA 1 & 2, penutupan celah tanah & pagar ganda Level 1,
/// serta pembingkaian area keluar selatan Level 3.
/// 100% memakai Unity Editor API (tanpa edit YAML mentah) dan idempoten.
/// </summary>
public static class Phase21DFinalPolishTool
{
    private const string PlayerPrefabPath = "Assets/Prefabs/Shared/PF_Player_Kades.prefab";
    private const string Level1Path = "Assets/Scenes/Level1_Zona1_Pinggiran.unity";
    private const string Level2Path = "Assets/Scenes/Level2_Zona2_Pinggiran.unity";
    private const string Level3Path = "Assets/Scenes/Level3_Zona3_BalaiDesa.unity";

    private const string CartMaterialFolder = "Assets/Materials/Custom_Gerobak";
    private const string GapuraMaterialFolder = "Assets/Materials/Custom_Gapura";
    private const string KenneyModelsFolder = "Assets/ThirdParty/KenneyNatureKit/Models/";
    private const string Level1MaterialFolder = "Assets/Materials/Level1/";
    private const string Zona2MaterialFolder = "Assets/Materials/Zona2_Environment/";

    private const string CartVisualName = "GerobakVisual_P21D";
    private const string ReturnPortalVisualName = "ReturnPortal_Visual_P21D";
    private const string Level1SeamContainerName = "Level1_NorthSeamFix_P21D";
    private const string Level3SouthContainerName = "Level3_SouthExit_Polish_P21D";

    private const int GroundLayerFallback = 8;
    private const int ObstacleLayerExpected = 9;

    // Dimensi gerobak (meter dunia nyata relatif terhadap kaki Kades Y = 0, Kades menghadap +Z).
    private const float CartAxleZ = -1.15f;
    private const float WheelCenterX = 0.46f;
    private const float WheelCenterY = 0.295f;
    private const float WheelRadius = 0.28f;
    private const float WheelThickness = 0.06f; // minY = 0.295 - 0.280 = +0.015 m

    [MenuItem("YeVillage/21D - Final Polish Cart, Portals & Seams")]
    public static void Apply()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            Debug.LogWarning("[21D] Keluar dari Play Mode terlebih dahulu.");
            return;
        }

        if (PrefabStageUtility.GetCurrentPrefabStage() != null)
        {
            Debug.LogWarning("[21D] Tutup Prefab Mode sebelum menjalankan 21D.");
            return;
        }

        for (int i = 0; i < SceneManager.sceneCount; i++)
        {
            Scene open = SceneManager.GetSceneAt(i);
            if (open.isDirty || string.IsNullOrEmpty(open.path))
            {
                Debug.LogWarning("[21D] Simpan semua scene yang terbuka terlebih dahulu.");
                return;
            }
        }

        int obstacleLayer = ResolveObstacleLayer();
        int groundLayer = ResolveGroundLayer();

        SceneSetup[] previous = EditorSceneManager.GetSceneManagerSetup();
        try
        {
            CartPalette cartPalette = new CartPalette();
            GapuraPalette gapuraPalette = new GapuraPalette();

            bool prefabUpdated = PolishPlayerPrefab(cartPalette);
            PolishLevel1(cartPalette, groundLayer);
            PolishLevel2(cartPalette, gapuraPalette, groundLayer, obstacleLayer);
            PolishLevel3(cartPalette, gapuraPalette, groundLayer, obstacleLayer);

            AssetDatabase.SaveAssets();
            Debug.Log("[21D] Selesai! PrefabPlayer=" + (prefabUpdated ? "diperbarui" : "dilewati")
                + " | Gerobak anti-clipping (Y >= +0.015 m, Z = -1.15 m), 2 portal kembali, celah utara Level 1, dan bingkai selatan Level 3 tersimpan.");
        }
        finally
        {
            EditorSceneManager.RestoreSceneManagerSetup(previous);
        }
    }

    // =========================================================================
    //  BAGIAN 2: REMODEL GEROBAK ANTI-CLIPPING (PREFAB + SCENE 1..3)
    // =========================================================================

    private static bool PolishPlayerPrefab(CartPalette palette)
    {
        if (AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefabPath) == null)
        {
            Debug.LogWarning("[21D] Prefab pemain tidak ditemukan di " + PlayerPrefabPath + "; lanjut ke perbaikan per scene.");
            return false;
        }

        GameObject root = PrefabUtility.LoadPrefabContents(PlayerPrefabPath);
        try
        {
            GameObject gerobak = FindGerobakRoot(root.transform);
            if (gerobak == null)
            {
                throw new InvalidOperationException("[21D] Objek GerobakVisual tidak ditemukan di " + PlayerPrefabPath);
            }

            float minY = RebuildCartVisual(root.transform, gerobak, palette);
            PrefabUtility.SaveAsPrefabAsset(root, PlayerPrefabPath, out bool saved);
            if (!saved) throw new IOException("[21D] Gagal menyimpan " + PlayerPrefabPath);

            Debug.Log($"[21D] Prefab {PlayerPrefabPath}: GerobakVisual_P21D dibangun ulang (minY={minY:+0.000;-0.000} m di atas kaki Kades, 0 collider).");
            return true;
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    private static void SyncPlayerCartInScene(Scene scene, CartPalette palette)
    {
        Transform playerRoot = FindPlayerRoot(scene);
        if (playerRoot == null)
        {
            Debug.LogWarning("[21D] Player tidak ditemukan di " + scene.name);
            return;
        }

        ShopManager shop = FindFirstInScene<ShopManager>(scene);
        GameObject gerobak = null;
        if (shop != null && shop.gerobakVisual != null && shop.gerobakVisual.transform.IsChildOf(playerRoot))
        {
            gerobak = shop.gerobakVisual;
        }
        if (gerobak == null)
        {
            gerobak = FindGerobakRoot(playerRoot);
        }
        if (gerobak == null)
        {
            throw new InvalidOperationException("[21D] GerobakVisual tidak ditemukan pada Player di " + scene.name);
        }

        GameObject playerPrefabAsset = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefabPath);
        bool isFromPlayerPrefab = playerPrefabAsset != null
            && PrefabUtility.IsPartOfPrefabInstance(gerobak)
            && PrefabUtility.GetCorrespondingObjectFromSourceAtPath(gerobak, PlayerPrefabPath) != null;

        if (isFromPlayerPrefab)
        {
            SyncPrefabCartInstance(playerRoot, gerobak);
        }
        else
        {
            float minY = RebuildCartVisual(playerRoot, gerobak, palette);
            Debug.Log($"[21D] {scene.name}: GerobakVisual scene dibangun ulang langsung (minY={minY:+0.000;-0.000} m, 0 collider).");
        }

        if (shop != null && shop.gerobakVisual != gerobak)
        {
            shop.gerobakVisual = gerobak;
            EditorUtility.SetDirty(shop);
        }
    }

    private static void SyncPrefabCartInstance(Transform playerRoot, GameObject gerobak)
    {
        bool wasActive = gerobak.activeSelf;

        // Bersihkan override posisi/rotasi/skala lama agar gerobak mewarisi transform presisi dari prefab.
        RevertTransformOverrides(gerobak.transform, PlayerPrefabPath);

        // Pastikan seluruh child lama tetap nonaktif/renderer mati, dan child P21D mewarisi material prefab.
        Transform visual = gerobak.transform.Find(CartVisualName);
        if (visual == null)
        {
            throw new InvalidOperationException("[21D] Instance prefab di scene belum mewarisi " + CartVisualName);
        }

        foreach (MeshRenderer rootRenderer in gerobak.GetComponents<MeshRenderer>())
        {
            InheritRendererFromPrefab(rootRenderer, PlayerPrefabPath, false);
        }
        foreach (Collider rootCollider in gerobak.GetComponents<Collider>())
        {
            InheritColliderFromPrefab(rootCollider, PlayerPrefabPath);
        }

        for (int i = 0; i < gerobak.transform.childCount; i++)
        {
            Transform child = gerobak.transform.GetChild(i);
            if (child == visual)
            {
                RevertTransformOverrides(child, PlayerPrefabPath);
                foreach (MeshRenderer r in child.GetComponentsInChildren<MeshRenderer>(true))
                {
                    InheritRendererFromPrefab(r, PlayerPrefabPath, true);
                }
                continue;
            }

            if (PrefabUtility.GetCorrespondingObjectFromSourceAtPath(child.gameObject, PlayerPrefabPath) != null)
            {
                RevertPropertyIfOverridden(child.gameObject, "m_IsActive");
                foreach (MeshRenderer r in child.GetComponentsInChildren<MeshRenderer>(true))
                {
                    InheritRendererFromPrefab(r, PlayerPrefabPath, false);
                }
                foreach (Collider c in child.GetComponentsInChildren<Collider>(true))
                {
                    InheritColliderFromPrefab(c, PlayerPrefabPath);
                }
            }
            else
            {
                // Objek legacy tambahan khusus scene: nonaktifkan renderer & collider tanpa menghapus root gerobak.
                foreach (MeshRenderer r in child.GetComponentsInChildren<MeshRenderer>(true))
                {
                    r.enabled = false;
                    EditorUtility.SetDirty(r);
                }
                foreach (Collider c in child.GetComponentsInChildren<Collider>(true))
                {
                    c.enabled = false;
                    EditorUtility.SetDirty(c);
                }
                if (child.gameObject.activeSelf)
                {
                    child.gameObject.SetActive(false);
                    EditorUtility.SetDirty(child.gameObject);
                }
            }
        }

        if (visual.GetComponentsInChildren<Collider>(true).Length != 0)
        {
            throw new InvalidOperationException("[21D] " + CartVisualName + " tidak boleh memiliki collider.");
        }

        float footLocalY = ResolvePlayerFootLocalY(playerRoot);
        Bounds cartBounds = MeasureMeshBoundsInSpace(playerRoot, visual);
        float clearance = cartBounds.min.y - footLocalY;
        if (clearance < 0.010f)
        {
            throw new InvalidOperationException($"[21D] Clearance gerobak terlalu rendah pada instance {playerRoot.name}: {clearance:F4} m.");
        }

        // Jaga status activeSelf awal gerobak (jangan ubah default scene/prefab).
        if (gerobak.activeSelf != wasActive)
        {
            gerobak.SetActive(wasActive);
            EditorUtility.SetDirty(gerobak);
        }

        Debug.Log($"[21D] Instance {playerRoot.name}: override Gerobak disinkronkan (clearance={clearance:+0.000;-0.000} m).");
    }

    private static float RebuildCartVisual(Transform playerRoot, GameObject gerobak, CartPalette m)
    {
        bool wasActive = gerobak.activeSelf;

        // 1. Nonaktifkan seluruh visual & collider lama tanpa menghapus/mengganti nama root GerobakVisual.
        foreach (MeshRenderer r in gerobak.GetComponents<MeshRenderer>())
        {
            r.enabled = false;
            EditorUtility.SetDirty(r);
        }
        foreach (Collider c in gerobak.GetComponents<Collider>())
        {
            c.enabled = false;
            EditorUtility.SetDirty(c);
        }

        for (int i = gerobak.transform.childCount - 1; i >= 0; i--)
        {
            Transform child = gerobak.transform.GetChild(i);
            if (child.name == CartVisualName)
            {
                Object.DestroyImmediate(child.gameObject);
                continue;
            }

            foreach (MeshRenderer r in child.GetComponentsInChildren<MeshRenderer>(true))
            {
                r.enabled = false;
                EditorUtility.SetDirty(r);
            }
            foreach (Collider c in child.GetComponentsInChildren<Collider>(true))
            {
                c.enabled = false;
                EditorUtility.SetDirty(c);
            }
            if (child.gameObject.activeSelf)
            {
                child.gameObject.SetActive(false);
                EditorUtility.SetDirty(child.gameObject);
            }
        }

        // 2. Normalisasi transform root GerobakVisual terhadap Player agar ukuran selalu meter presisi.
        float footLocalY = ResolvePlayerFootLocalY(playerRoot);
        if (gerobak.transform.parent == playerRoot)
        {
            gerobak.transform.localPosition = Vector3.zero;
            gerobak.transform.localRotation = Quaternion.identity;
            gerobak.transform.localScale = Vector3.one;
            EditorUtility.SetDirty(gerobak.transform);
        }

        Transform visual = Group(gerobak.transform, CartVisualName);
        if (gerobak.transform.parent == playerRoot)
        {
            visual.localPosition = new Vector3(0f, footLocalY, 0f);
            visual.localRotation = Quaternion.identity;
            visual.localScale = UnitScale(playerRoot.localToWorldMatrix);
        }
        else
        {
            visual.SetPositionAndRotation(playerRoot.TransformPoint(new Vector3(0f, footLocalY, 0f)), playerRoot.rotation);
            visual.localScale = Vector3.one;
            visual.localScale = UnitScale(visual.localToWorldMatrix);
        }

        // 3. Roda kiri & kanan berjari-jari (pusat Y = 0.295, R = 0.28 -> bawah roda di Y = +0.015 m).
        BuildSpokedWheel(visual, "Wheel_Left", -WheelCenterX, m);
        BuildSpokedWheel(visual, "Wheel_Right", WheelCenterX, m);

        // 4. As roda besi & sasis kayu bawah.
        Transform chassis = Group(visual, "Chassis");
        Transform axle = Part(chassis, "Axle", new Vector3(0f, WheelCenterY, CartAxleZ),
            new Vector3(0.048f, 0.50f, 0.048f), m.metal, PrimitiveType.Cylinder);
        axle.localRotation = Quaternion.Euler(0f, 0f, 90f);

        foreach (int side in new[] { -1, 1 })
        {
            string tag = side < 0 ? "Left" : "Right";
            Part(chassis, "Chassis_" + tag, new Vector3(side * 0.32f, 0.34f, -1.145f),
                new Vector3(0.068f, 0.06f, 1.04f), m.darkFrame);
            Part(chassis, "AxleBracket_" + tag, new Vector3(side * 0.32f, 0.315f, CartAxleZ),
                new Vector3(0.082f, 0.06f, 0.11f), m.metal);
        }

        // 5. Bak kayu terbuka (tanpa atap tenda): lantai Y = 0.37, lebar 0.78, panjang 1.05, tinggi dinding 0.46 -> bibir Y = 0.83.
        Transform cargo = Group(visual, "CargoBox");
        const float boxCenterZ = -1.145f; // Z in [-1.67 .. -0.62]
        const float boxWidth = 0.78f;
        const float boxLength = 1.05f;
        const float wallThickness = 0.045f;
        const float wallHeight = 0.46f;
        const float wallCenterY = 0.37f + wallHeight * 0.5f; // 0.60 m

        // Dasar lantai & alas dalam gelap agar bak tampak punya kedalaman.
        Part(cargo, "FloorBoard", new Vector3(0f, 0.39f, boxCenterZ),
            new Vector3(boxWidth, 0.04f, boxLength), m.woodBody);
        Part(cargo, "InnerBin_Floor", new Vector3(0f, 0.415f, boxCenterZ),
            new Vector3(boxWidth - 0.10f, 0.014f, boxLength - 0.10f), m.innerBin);
        Part(cargo, "InnerBin_Left", new Vector3(-(boxWidth * 0.5f - wallThickness - 0.008f), 0.585f, boxCenterZ),
            new Vector3(0.012f, 0.35f, boxLength - 0.10f), m.innerBin);
        Part(cargo, "InnerBin_Right", new Vector3(boxWidth * 0.5f - wallThickness - 0.008f, 0.585f, boxCenterZ),
            new Vector3(0.012f, 0.35f, boxLength - 0.10f), m.innerBin);
        Part(cargo, "InnerBin_Front", new Vector3(0f, 0.585f, -0.62f - wallThickness - 0.008f),
            new Vector3(boxWidth - 0.10f, 0.35f, 0.012f), m.innerBin);
        Part(cargo, "InnerBin_Back", new Vector3(0f, 0.585f, -1.67f + wallThickness + 0.008f),
            new Vector3(boxWidth - 0.10f, 0.35f, 0.012f), m.innerBin);

        // 4 dinding kayu luar.
        Part(cargo, "Wall_Left", new Vector3(-(boxWidth * 0.5f - wallThickness * 0.5f), wallCenterY, boxCenterZ),
            new Vector3(wallThickness, wallHeight, boxLength), m.woodBody);
        Part(cargo, "Wall_Right", new Vector3(boxWidth * 0.5f - wallThickness * 0.5f, wallCenterY, boxCenterZ),
            new Vector3(wallThickness, wallHeight, boxLength), m.woodBody);
        Part(cargo, "Wall_Front", new Vector3(0f, wallCenterY, -0.62f - wallThickness * 0.5f),
            new Vector3(boxWidth, wallHeight, wallThickness), m.woodBody);
        Part(cargo, "Wall_Back", new Vector3(0f, wallCenterY, -1.67f + wallThickness * 0.5f),
            new Vector3(boxWidth, wallHeight, wallThickness), m.woodBody);

        // 4 tiang sudut gelap.
        foreach (int sx in new[] { -1, 1 })
        {
            foreach (int sz in new[] { -1, 1 })
            {
                string tag = (sz > 0 ? "F" : "B") + (sx < 0 ? "L" : "R");
                float cz = sz > 0 ? -0.632f : -1.658f;
                Part(cargo, "CornerPost_" + tag, new Vector3(sx * 0.378f, 0.605f, cz),
                    new Vector3(0.062f, 0.485f, 0.062f), m.darkFrame);
                // Paku/baut sudut logam kecil.
                Part(cargo, "CornerBolt_" + tag, new Vector3(sx * 0.412f, 0.72f, cz),
                    new Vector3(0.014f, 0.028f, 0.028f), m.metal);
            }
        }

        // Lis bingkai atas bak.
        Part(cargo, "TopRim_Left", new Vector3(-0.37f, 0.836f, boxCenterZ),
            new Vector3(0.072f, 0.038f, boxLength + 0.025f), m.darkFrame);
        Part(cargo, "TopRim_Right", new Vector3(0.37f, 0.836f, boxCenterZ),
            new Vector3(0.072f, 0.038f, boxLength + 0.025f), m.darkFrame);
        Part(cargo, "TopRim_Front", new Vector3(0f, 0.836f, -0.632f),
            new Vector3(boxWidth + 0.03f, 0.038f, 0.072f), m.darkFrame);
        Part(cargo, "TopRim_Back", new Vector3(0f, 0.836f, -1.658f),
            new Vector3(boxWidth + 0.03f, 0.038f, 0.072f), m.darkFrame);

        // 2 sabuk penguat samping kiri/kanan + tulang vertikal tengah.
        foreach (int side in new[] { -1, 1 })
        {
            string tag = side < 0 ? "Left" : "Right";
            Part(cargo, "SideBelt_Lower_" + tag, new Vector3(side * 0.396f, 0.49f, boxCenterZ),
                new Vector3(0.022f, 0.052f, boxLength - 0.02f), m.darkFrame);
            Part(cargo, "SideBelt_Upper_" + tag, new Vector3(side * 0.396f, 0.70f, boxCenterZ),
                new Vector3(0.022f, 0.052f, boxLength - 0.02f), m.darkFrame);
            Part(cargo, "SideRib_Center_" + tag, new Vector3(side * 0.395f, 0.60f, boxCenterZ),
                new Vector3(0.026f, 0.44f, 0.05f), m.darkFrame);
        }

        // 6. Dua gagang tarik kayu dari (X=±0.34, Y=0.56, Z=-0.62) ke (X=±0.34, Y=0.74, Z=-0.26).
        Transform handles = Group(visual, "Handles");
        foreach (int side in new[] { -1, 1 })
        {
            string tag = side < 0 ? "Left" : "Right";
            Vector3 from = new Vector3(side * 0.34f, 0.56f, -0.62f);
            Vector3 to = new Vector3(side * 0.34f, 0.74f, -0.26f);
            Strut(handles, "Handle_" + tag, from, to, 0.044f, 0.044f, m.darkFrame);
            Part(handles, "HandleMount_" + tag, from, new Vector3(0.068f, 0.075f, 0.05f), m.metal);
            Part(handles, "HandleGrip_" + tag, to, new Vector3(0.054f, 0.054f, 0.09f), m.woodBody);
        }

        // 7. Kaki penyangga depan pendek (melayang di Y = +0.14 m saat ditarik).
        Transform stand = Group(visual, "FrontSupport");
        foreach (int side in new[] { -1, 1 })
        {
            string tag = side < 0 ? "Left" : "Right";
            Part(stand, "SupportLeg_" + tag, new Vector3(side * 0.30f, 0.255f, -0.76f),
                new Vector3(0.042f, 0.23f, 0.042f), m.darkFrame);
        }
        Part(stand, "SupportCrossbar", new Vector3(0f, 0.155f, -0.76f),
            new Vector3(0.64f, 0.03f, 0.042f), m.darkFrame);

        // 8. Verifikasi otomatis: 0 collider & clearance Y >= +0.015 m (toleransi float 0.001 m).
        if (visual.GetComponentsInChildren<Collider>(true).Length != 0)
        {
            throw new InvalidOperationException("[21D] Collider tidak boleh ada pada " + CartVisualName);
        }

        Bounds bounds = MeasureMeshBoundsInSpace(playerRoot, visual);
        float clearance = bounds.min.y - footLocalY;
        if (clearance < 0.014f)
        {
            throw new InvalidOperationException($"[21D] Gerobak terlalu rendah (clearance={clearance:F4} m < 0.014 m).");
        }

        // Kembalikan activeSelf asal gerobak.
        gerobak.SetActive(wasActive);
        EditorUtility.SetDirty(gerobak);
        return clearance;
    }

    private static void BuildSpokedWheel(Transform visual, string name, float xPos, CartPalette m)
    {
        Transform wheel = Group(visual, name, new Vector3(xPos, WheelCenterY, CartAxleZ));

        // Ban luar: Cylinder Unity berdiameter 1 dan tinggi 2 -> radius 0.28 = diameter 0.56, tebal 0.06 = scaleY 0.03.
        Transform tire = Part(wheel, "Tire", Vector3.zero,
            new Vector3(WheelRadius * 2f, WheelThickness * 0.5f, WheelRadius * 2f),
            m.wheelTire, PrimitiveType.Cylinder);
        tire.localRotation = Quaternion.Euler(0f, 0f, 90f);

        // Velg kayu dalam sedikit menonjol di tengah agar kontras dengan ban gelap.
        Transform innerRim = Part(wheel, "WoodRim", Vector3.zero,
            new Vector3(0.43f, 0.031f, 0.43f), m.darkFrame, PrimitiveType.Cylinder);
        innerRim.localRotation = Quaternion.Euler(0f, 0f, 90f);

        // 2 batang jari-jari besi menyilang menonjol tipis di kiri & kanan permukaan roda.
        Part(wheel, "Spoke_Vertical", Vector3.zero, new Vector3(WheelThickness + 0.010f, 0.48f, 0.034f), m.metal);
        Part(wheel, "Spoke_Horizontal", Vector3.zero, new Vector3(WheelThickness + 0.010f, 0.034f, 0.48f), m.metal);

        // Hub besi tengah.
        Transform hub = Part(wheel, "Hub", Vector3.zero,
            new Vector3(0.13f, 0.048f, 0.13f), m.metal, PrimitiveType.Cylinder);
        hub.localRotation = Quaternion.Euler(0f, 0f, 90f);
    }

    // =========================================================================
    //  BAGIAN 3.2: LEVEL 1 — CELAH TANAH UTARA & PAGAR GANDA GERBANG
    // =========================================================================

    private static void PolishLevel1(CartPalette cartPalette, int groundLayer)
    {
        Scene scene = EditorSceneManager.OpenScene(Level1Path, OpenSceneMode.Single);
        try
        {
            SyncPlayerCartInScene(scene, cartPalette);
            ApplyLevel1NorthSeamAndFenceFix(scene, groundLayer);

            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene))
            {
                throw new IOException("[21D] Gagal menyimpan " + Level1Path);
            }
        }
        catch
        {
            EditorSceneManager.OpenScene(Level1Path, OpenSceneMode.Single);
            throw;
        }
    }

    private static void ApplyLevel1NorthSeamAndFenceFix(Scene scene, int groundLayer)
    {
        Transform gate = FindActiveByName(scene, "Gate_Zone1_To_Zone2");
        if (gate == null)
        {
            throw new InvalidOperationException("[21D] Gate_Zone1_To_Zone2 tidak ditemukan di Level 1.");
        }

        // Hapus kontainer lama jika pernah dijalankan (idempoten).
        DestroyAllByName(scene, Level1SeamContainerName);

        Transform envParent = FindActiveByName(scene, "--- ENVIRONMENT ---");
        Transform seamRoot = new GameObject(Level1SeamContainerName).transform;
        SceneManager.MoveGameObjectToScene(seamRoot.gameObject, scene);
        if (envParent != null) seamRoot.SetParent(envParent, true);
        seamRoot.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
        seamRoot.localScale = Vector3.one;

        Vector3 gatePos = gate.position;
        float groundY = SampleGroundY(new Vector3(gatePos.x, gatePos.y, gatePos.z - 2f), groundLayer, 0f);

        Material roadTrack = LoadFirstMaterial(
            Level1MaterialFolder + "M_Road_Track.mat",
            Level1MaterialFolder + "M_Road_Dust.mat",
            Level1MaterialFolder + "M_Yard_Dirt.mat",
            Zona2MaterialFolder + "Mat_Zona2_PathOchre.mat");
        Material roadShoulder = LoadFirstMaterial(
            Level1MaterialFolder + "M_Road_Dust.mat",
            Level1MaterialFolder + "M_Sandstone.mat",
            Level1MaterialFolder + "M_Yard_Dirt.mat",
            Zona2MaterialFolder + "Mat_Zona2_DirtBare.mat");
        Material stoneSlab = LoadFirstMaterial(
            Level1MaterialFolder + "M_Sandstone.mat",
            Level1MaterialFolder + "M_Sandstone_Light.mat",
            GapuraMaterialFolder + "/Mat_Gapura_StoneBase.mat");
        Material horizonSkirt = LoadFirstMaterial(
            Level1MaterialFolder + "M_Yard_Dirt.mat",
            Level1MaterialFolder + "M_Horizon_Floor.mat",
            Level1MaterialFolder + "M_Road_Dust.mat");

        // Hamparan jalan tanah/batu datar tanpa collider (lebar 6.0 m, panjang 16.0 m, top di groundY + 0.014f).
        // Membentang dari koridor desa menuju gerbang hingga tepat di belakang gerbang untuk menutup garis celah tanah.
        const float pathWidth = 6.0f;
        const float pathLength = 16.0f;
        const float patchThickness = 0.02f;
        float pathCenterY = groundY + 0.014f - patchThickness * 0.5f;
        float pathCenterZ = gatePos.z - 3.6f; // Z in [14.1 .. 30.1]

        Part(seamRoot, "NorthCorridor_PathPatch",
            new Vector3(gatePos.x, pathCenterY, pathCenterZ),
            new Vector3(pathWidth, patchThickness, pathLength), roadTrack);

        // Bahu jalan tipis kiri & kanan agar transisi ke tanah sekitarnya natural.
        foreach (int side in new[] { -1, 1 })
        {
            Part(seamRoot, side < 0 ? "NorthCorridor_Shoulder_West" : "NorthCorridor_Shoulder_East",
                new Vector3(gatePos.x + side * (pathWidth * 0.5f + 0.25f), pathCenterY - 0.004f, pathCenterZ),
                new Vector3(0.55f, patchThickness, pathLength - 0.4f), roadShoulder);
        }

        // Deretan batu ambang datar di bawah bukaan Gapura (top di groundY + 0.019f, 0 collider).
        for (int i = -2; i <= 2; i++)
        {
            Part(seamRoot, "GateThreshold_Stone_" + (i + 3),
                new Vector3(gatePos.x + i * 1.18f, groundY + 0.010f, gatePos.z),
                new Vector3(0.95f, 0.018f, 0.62f), stoneSlab);
        }

        // Jembatan visual tepi utara (di balik Wall_North_* pada Z ~ 30.2) untuk menutup retakan tepi Ground 60x60.
        Part(seamRoot, "NorthEdge_SeamSkirt",
            new Vector3(0f, groundY - 0.002f, 30.25f),
            new Vector3(61.5f, 0.016f, 2.2f), horizonSkirt);

        // Nonaktifkan pagar kayu statis lama yang menumpuk di bukaan tengah Gate_Zone1_To_Zone2.
        Transform exitToZone2 = FindActiveByName(scene, "Exit_To_Zona2");
        float maxBackZ = exitToZone2 != null ? Mathf.Max(gatePos.z + 1.8f, exitToZone2.position.z + 2.4f) : gatePos.z + 1.8f;

        int disabledFences = 0;
        Transform[] allTransforms = scene.GetRootGameObjects()
            .SelectMany(r => r.GetComponentsInChildren<Transform>(true))
            .ToArray();

        foreach (Transform candidate in allTransforms)
        {
            if (candidate == null || !candidate.gameObject.activeSelf) continue;
            if (candidate == gate || candidate.IsChildOf(gate)) continue; // Lindungi Gapura_Visual_P21B, Barrier, Signs
            if (candidate == seamRoot || candidate.IsChildOf(seamRoot)) continue;
            if (IsProtectedWallOrSystem(candidate)) continue;

            if (!IsLegacyStaticFenceSegment(candidate)) continue;

            Vector3 checkPos = GetObjectHorizontalCenter(candidate);
            float dx = Mathf.Abs(checkPos.x - gatePos.x);
            float dz = checkPos.z - gatePos.z;

            bool insideDoorOpening = dx < 3.6f && Mathf.Abs(dz) < 1.8f;
            bool isLegacyExitFence = string.Equals(candidate.name, "Fence_Gate_Exit", StringComparison.OrdinalIgnoreCase)
                && dx < 3.6f && checkPos.z >= gatePos.z - 1.8f && checkPos.z <= maxBackZ;

            if (insideDoorOpening || isLegacyExitFence)
            {
                candidate.gameObject.SetActive(false);
                EditorUtility.SetDirty(candidate.gameObject);
                disabledFences++;
                Debug.Log($"[21D] Level 1: menonaktifkan pagar ganda lama '{candidate.name}' di {checkPos}.");
            }
        }

        Debug.Log($"[21D] Level 1: {Level1SeamContainerName} terpasang (groundY={groundY:F3}), pagar ganda dinonaktifkan={disabledFences}.");
    }

    // =========================================================================
    //  BAGIAN 3.1: LEVEL 2 — GEROBAK & GAPURA MINI PORTAL KEMBALI KE ZONA 1
    // =========================================================================

    private static void PolishLevel2(CartPalette cartPalette, GapuraPalette gapuraPalette, int groundLayer, int obstacleLayer)
    {
        Scene scene = EditorSceneManager.OpenScene(Level2Path, OpenSceneMode.Single);
        try
        {
            SyncPlayerCartInScene(scene, cartPalette);

            ZoneExitMarker returnMarker = FindReturnPortalMarker(scene, "Exit_Back_To_Zone1", "Level1_Zona1_Pinggiran");
            if (returnMarker == null)
            {
                throw new InvalidOperationException("[21D] Portal kembali Level 2 (Exit_Back_To_Zone1) tidak ditemukan.");
            }

            BuildReturnPortalVisual(scene, returnMarker, "KEMBALI KE ZONA 1", gapuraPalette, groundLayer, obstacleLayer);

            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene))
            {
                throw new IOException("[21D] Gagal menyimpan " + Level2Path);
            }
        }
        catch
        {
            EditorSceneManager.OpenScene(Level2Path, OpenSceneMode.Single);
            throw;
        }
    }

    // =========================================================================
    //  BAGIAN 3.1 & 3.3: LEVEL 3 — GEROBAK, PORTAL KEMBALI & SISI SELATAN
    // =========================================================================

    private static void PolishLevel3(CartPalette cartPalette, GapuraPalette gapuraPalette, int groundLayer, int obstacleLayer)
    {
        Scene scene = EditorSceneManager.OpenScene(Level3Path, OpenSceneMode.Single);
        try
        {
            SyncPlayerCartInScene(scene, cartPalette);

            ZoneExitMarker returnMarker = FindReturnPortalMarker(scene, "Exit_Back_To_Zone2", "Level2_Zona2_Pinggiran");
            if (returnMarker == null)
            {
                throw new InvalidOperationException("[21D] Portal kembali Level 3 (Exit_Back_To_Zone2) tidak ditemukan.");
            }

            Transform portalVisual = BuildReturnPortalVisual(scene, returnMarker, "KEMBALI KE ZONA 2", gapuraPalette, groundLayer, obstacleLayer);
            BuildLevel3SouthExitPolish(scene, returnMarker.transform, portalVisual, gapuraPalette, groundLayer, obstacleLayer);

            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene))
            {
                throw new IOException("[21D] Gagal menyimpan " + Level3Path);
            }
        }
        catch
        {
            EditorSceneManager.OpenScene(Level3Path, OpenSceneMode.Single);
            throw;
        }
    }

    private static Transform BuildReturnPortalVisual(
        Scene scene,
        ZoneExitMarker marker,
        string expectedBannerText,
        GapuraPalette m,
        int groundLayer,
        int obstacleLayer)
    {
        Transform portalRoot = marker.transform;

        // Selamatkan banner World Space eksisting sebelum membangun ulang kontainer visual (idempoten).
        Transform bannerTransform = FindReturnPortalBanner(portalRoot);
        if (bannerTransform != null && bannerTransform.parent != portalRoot)
        {
            bannerTransform.SetParent(portalRoot, true);
        }

        for (int i = portalRoot.childCount - 1; i >= 0; i--)
        {
            Transform child = portalRoot.GetChild(i);
            if (child.name == ReturnPortalVisualName)
            {
                Object.DestroyImmediate(child.gameObject);
            }
        }

        Vector3 portalPos = portalRoot.position;
        float groundY = SampleGroundY(portalPos, groundLayer, 0f);

        // +Z mengarah keluar peta (menjauhi pemain yang datang), sehingga -Z menghadap pemain — sama dengan 21B.
        Vector3 awayFromPlayer = ResolveOutwardDirection(scene, portalPos);
        Quaternion portalRotation = Quaternion.LookRotation(awayFromPlayer, Vector3.up);

        Transform visual = Group(portalRoot, ReturnPortalVisualName);
        visual.SetPositionAndRotation(new Vector3(portalPos.x, groundY, portalPos.z), portalRotation);
        visual.localScale = Vector3.one;
        visual.localScale = UnitScale(visual.localToWorldMatrix);

        // 2 umpak batu kecil (0.65 x 0.25 x 0.65) di X = ±2.35 m, menapak di Y = 0 (celah bersih >= 4.2 m).
        // 2 tiang kayu (0.32 x 3.10 x 0.32) di X = ±2.35 m dengan BoxCollider solid khusus tiang saja.
        foreach (int side in new[] { -1, 1 })
        {
            string hand = side < 0 ? "Left" : "Right";
            float px = side * 2.35f;

            Part(visual, "StoneBase_" + hand, new Vector3(px, 0.125f, 0f), new Vector3(0.65f, 0.25f, 0.65f), m.stone);
            Transform postGroup = Group(visual, "Post_" + hand, new Vector3(px, 0f, 0f));
            Part(postGroup, "Timber", new Vector3(0f, 1.55f, 0f), new Vector3(0.32f, 3.10f, 0.32f), m.darkWood);
            Part(postGroup, "BaseCollar", new Vector3(0f, 0.29f, 0f), new Vector3(0.42f, 0.08f, 0.42f), m.lightWood);
            Part(postGroup, "TopCollar", new Vector3(0f, 2.86f, 0f), new Vector3(0.42f, 0.08f, 0.42f), m.lightWood);

            // Collider solid pada tiang saja (lebar 0.42 -> celah bersih 4.70 - 0.42 = 4.28 m >= 4.2 m).
            SolidBox(postGroup, "PostCollider", new Vector3(0f, 1.55f, 0f), new Vector3(0.42f, 3.10f, 0.42f), obstacleLayer);

            // Siku penguat atas (berada di atas Y = 2.45 m, tidak mengganggu lintasan).
            Strut(visual, "KneeBrace_" + hand,
                new Vector3(px, 2.48f, 0f),
                new Vector3(px - side * 0.56f, 3.00f, 0f),
                0.14f, 0.16f, m.darkWood);

            // Patok penanda rendah di sisi lintasan tanah (tanpa collider, di luar jalur 4.2 m).
            Transform bollard = Group(visual, "TrailBollard_" + hand, new Vector3(side * 2.65f, 0f, -0.95f));
            Part(bollard, "StoneFoot", new Vector3(0f, 0.10f, 0f), new Vector3(0.38f, 0.20f, 0.38f), m.stone);
            Part(bollard, "WoodPost", new Vector3(0f, 0.42f, 0f), new Vector3(0.20f, 0.56f, 0.20f), m.lightWood);
            Part(bollard, "Cap", new Vector3(0f, 0.72f, 0f), new Vector3(0.25f, 0.06f, 0.25f), m.darkWood);
        }

        // 1 balok palang atas (5.40 x 0.28 x 0.34) di Y = 3.05 m.
        Part(visual, "TopBeam", new Vector3(0f, 3.05f, 0f), new Vector3(5.40f, 0.28f, 0.34f), m.darkWood);

        // Atap pelindung papan kayu sederhana di atas palang (Y ≈ 3.25 m, jelas lebih ringkas dari Gapura 21B).
        foreach (int slope in new[] { -1, 1 })
        {
            Transform plank = Part(visual, slope < 0 ? "CanopyPlank_Front" : "CanopyPlank_Back",
                new Vector3(0f, 3.25f, slope * 0.21f), new Vector3(5.68f, 0.08f, 0.52f), m.lightWood);
            plank.localRotation = Quaternion.Euler(slope * 13f, 0f, 0f);
        }
        Part(visual, "CanopyRidge", new Vector3(0f, 3.33f, 0f), new Vector3(5.72f, 0.08f, 0.14f), m.darkWood);

        // 1 papan kayu gantung di tengah bawah palang (Y = 2.65 m, 3.40 x 0.62 x 0.12).
        Transform signboard = Group(visual, "Signboard", new Vector3(0f, 2.65f, 0f));
        Part(signboard, "WoodPlank", Vector3.zero, new Vector3(3.40f, 0.62f, 0.12f), m.darkWood);
        Part(signboard, "TrimTop", new Vector3(0f, 0.30f, -0.01f), new Vector3(3.46f, 0.05f, 0.14f), m.lightWood);
        Part(signboard, "TrimBottom", new Vector3(0f, -0.30f, -0.01f), new Vector3(3.46f, 0.05f, 0.14f), m.lightWood);
        foreach (int side in new[] { -1, 1 })
        {
            Part(signboard, "Hanger_" + (side < 0 ? "Left" : "Right"),
                new Vector3(side * 1.25f, 0.35f, 0f), new Vector3(0.08f, 0.20f, 0.08f), m.gold);
        }

        // Anchor banner di sisi depan papan (-Z menghadap pemain, offset 0.095 m agar bebas Z-fighting).
        Transform bannerAnchor = Group(signboard, "BannerAnchor", new Vector3(0f, 0f, -0.095f));
        MountReturnPortalBanner(portalRoot, bannerAnchor, bannerTransform, expectedBannerText);

        Debug.Log($"[21D] {scene.name}: {ReturnPortalVisualName} terpasang di {marker.name} (groundY={groundY:F3}, banner='{expectedBannerText}').");
        return visual;
    }

    private static void MountReturnPortalBanner(
        Transform portalRoot,
        Transform bannerAnchor,
        Transform existingBanner,
        string expectedText)
    {
        GameObject bannerGo;
        if (existingBanner != null)
        {
            bannerGo = existingBanner.gameObject;
        }
        else
        {
            bannerGo = WorldLabelBillboard.CreateLabel(portalRoot, expectedText, new Color(0.12f, 0.34f, 0.22f), Vector3.zero);
        }

        WorldLabelBillboard.NormalizeLegacyText(bannerGo);

        // Matikan billboard agar banner menempel rapi pada permukaan papan kayu dan tidak menembus papan saat dipandang miring.
        if (bannerGo.TryGetComponent<WorldLabelBillboard>(out var billboard))
        {
            billboard.enabled = false;
            EditorUtility.SetDirty(billboard);
        }

        foreach (ContentSizeFitter fitter in bannerGo.GetComponentsInChildren<ContentSizeFitter>(true))
        {
            fitter.enabled = false;
        }
        foreach (LayoutGroup layout in bannerGo.GetComponentsInChildren<LayoutGroup>(true))
        {
            layout.enabled = false;
        }

        // Pastikan tetap terpasang di bannerAnchor (sisi depan papan Y = 2.65 m).
        RectTransform face = bannerGo.transform as RectTransform;
        if (face == null) face = bannerGo.AddComponent<RectTransform>();
        face.SetParent(bannerAnchor, false);
        face.pivot = new Vector2(0.5f, 0.5f);
        face.sizeDelta = new Vector2(560f, 84f);
        face.localScale = Vector3.one * 0.0056f; // 3.136 m x 0.470 m -> muat rapi dalam papan 3.40 x 0.62 m
        face.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);

        if (face.Find("BG") is RectTransform bg)
        {
            StretchFull(bg, Vector2.zero);
            if (bg.TryGetComponent<Image>(out var bgImg))
            {
                bgImg.enabled = true;
                bgImg.color = new Color(0.10f, 0.24f, 0.17f, 0.88f);
                bgImg.raycastTarget = false;
                EditorUtility.SetDirty(bgImg);
            }
        }

        TMP_FontAsset font = VillageMenuStyle.LoadMenuFont();
        foreach (TextMeshProUGUI label in bannerGo.GetComponentsInChildren<TextMeshProUGUI>(true))
        {
            StretchFull(label.rectTransform, new Vector2(14f, 4f));
            if (font != null) label.font = font;
            label.text = expectedText;
            label.enableAutoSizing = true;
            label.fontSize = 36f;
            label.fontSizeMax = 38f;
            label.fontSizeMin = 18f;
            label.fontStyle = FontStyles.Bold;
            label.alignment = TextAlignmentOptions.Center;
            label.color = new Color(0xF7 / 255f, 0xF3 / 255f, 0xE3 / 255f, 1f);
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.overflowMode = TextOverflowModes.Overflow;
            label.outlineWidth = 0.10f;
            label.outlineColor = VillageMenuStyle.TextOutlineColor;
            label.raycastTarget = false;
            EditorUtility.SetDirty(label);
        }

        EditorUtility.SetDirty(bannerGo);
    }

    private static void BuildLevel3SouthExitPolish(
        Scene scene,
        Transform portalTransform,
        Transform portalVisual,
        GapuraPalette gapuraPalette,
        int groundLayer,
        int obstacleLayer)
    {
        DestroyAllByName(scene, Level3SouthContainerName);

        Transform envRoot = FindActiveByName(scene, "--- ENVIRONMENT ---");
        Transform root = new GameObject(Level3SouthContainerName).transform;
        SceneManager.MoveGameObjectToScene(root.gameObject, scene);
        if (envRoot != null) root.SetParent(envRoot, true);

        Vector3 portalPos = portalTransform.position;
        float groundY = SampleGroundY(portalPos, groundLayer, 0f);
        // Basis lokal sejajar dengan portalVisual: -Z mengarah ke alun-alun utara, +Z mengarah keluar selatan.
        root.SetPositionAndRotation(new Vector3(portalPos.x, groundY, portalPos.z), portalVisual.rotation);
        root.localScale = Vector3.one;

        // Kumpulkan semua titik yang wajib bebas rintangan >= 3.0 m (Player + seluruh spawn sampah Zona 3).
        List<Vector2> keepoutXZ = CollectLevel3KeepoutXZ(scene);

        Material pathMat = LoadFirstMaterial(
            Zona2MaterialFolder + "Mat_Zona2_PathOchre.mat",
            Zona2MaterialFolder + "Mat_Zona2_DirtBare.mat",
            Level1MaterialFolder + "M_Road_Track.mat",
            GapuraMaterialFolder + "/Mat_Gapura_StoneBase.mat");
        Material stoneEdgeMat = LoadFirstMaterial(
            Zona2MaterialFolder + "Mat_Zona2_PlazaStone.mat",
            Zona2MaterialFolder + "Mat_Zona2_RiverRockLight.mat",
            GapuraMaterialFolder + "/Mat_Gapura_StoneBase.mat");
        Material bushDeepMat = LoadFirstMaterial(
            Zona2MaterialFolder + "Mat_Zona2_GrassDeep.mat",
            Zona2MaterialFolder + "Mat_Zona2_GrassOlive.mat");
        Material bushOliveMat = LoadFirstMaterial(
            Zona2MaterialFolder + "Mat_Zona2_GrassOlive.mat",
            Zona2MaterialFolder + "Mat_Zona2_GrassDeep.mat");
        Material rockDarkMat = LoadFirstMaterial(
            Zona2MaterialFolder + "Mat_Zona2_RiverRock.mat",
            GapuraMaterialFolder + "/Mat_Gapura_StoneBase.mat");
        Material rockLightMat = LoadFirstMaterial(
            Zona2MaterialFolder + "Mat_Zona2_RiverRockLight.mat",
            GapuraMaterialFolder + "/Mat_Gapura_StoneBase.mat");

        // 1. Jalur setapak masuk/keluar (lebar 4.6 m, top di groundY + 0.014f, tanpa collider).
        // Membentang dari selatan gapura mini (local Z = +2.2) ke arah alun-alun utara (local Z = -12.6 -> Z dunia -7.4).
        const float pathWidth = 4.6f;
        const float pathLength = 14.8f;
        const float pathThickness = 0.02f;
        float pathCenterY = 0.014f - pathThickness * 0.5f;
        float pathCenterLocalZ = -5.2f; // local Z in [-12.6 .. +2.2]

        Transform pathGroup = Group(root, "SouthExit_Path");
        Part(pathGroup, "DirtPath_Main", new Vector3(0f, pathCenterY, pathCenterLocalZ),
            new Vector3(pathWidth, pathThickness, pathLength), pathMat);
        foreach (int side in new[] { -1, 1 })
        {
            Part(pathGroup, side < 0 ? "PathBorder_Left" : "PathBorder_Right",
                new Vector3(side * (pathWidth * 0.5f + 0.18f), pathCenterY - 0.002f, pathCenterLocalZ),
                new Vector3(0.36f, pathThickness, pathLength - 0.3f), stoneEdgeMat);
        }

        // 2. Pagar batas desa kiri & kanan (masing-masing ~14.4 m, mulai dari |X| = 2.75 m, ber-collider solid Layer 9).
        Transform fenceGroup = Group(root, "SouthExit_Fences");
        const float fenceStart = 2.75f;
        const float fenceLength = 14.4f;
        const int fenceSections = 6;
        float sectionLen = fenceLength / fenceSections;

        int placedFenceSegments = 0;
        foreach (int side in new[] { -1, 1 })
        {
            string hand = side < 0 ? "West" : "East";
            Transform wing = Group(fenceGroup, "VillageFence_" + hand);

            for (int s = 0; s < fenceSections; s++)
            {
                float segStart = fenceStart + s * sectionLen;
                float segCenterX = side * (segStart + sectionLen * 0.5f);
                Vector3 worldMid = root.TransformPoint(new Vector3(segCenterX, 0f, 0f));

                if (!HasSafeClearance(worldMid, keepoutXZ, 3.0f))
                {
                    continue;
                }

                Transform seg = Group(wing, $"FenceSeg_{s + 1:00}", new Vector3(segCenterX, 0f, 0f));
                // 2 rel kayu horizontal.
                Part(seg, "Rail_Lower", new Vector3(0f, 0.44f, 0f), new Vector3(sectionLen, 0.13f, 0.10f), gapuraPalette.lightWood);
                Part(seg, "Rail_Upper", new Vector3(0f, 0.92f, 0f), new Vector3(sectionLen, 0.14f, 0.10f), gapuraPalette.lightWood);
                // Tiang ujung segmen.
                Part(seg, "Post_Inner", new Vector3(-side * sectionLen * 0.5f, 0.62f, 0f), new Vector3(0.20f, 1.24f, 0.20f), gapuraPalette.darkWood);
                if (s == fenceSections - 1)
                {
                    Part(seg, "Post_Outer", new Vector3(side * sectionLen * 0.5f, 0.62f, 0f), new Vector3(0.22f, 1.32f, 0.22f), gapuraPalette.darkWood);
                }

                SolidBox(seg, "SolidCollider", new Vector3(0f, 0.70f, 0f), new Vector3(sectionLen, 1.40f, 0.42f), obstacleLayer);
                placedFenceSegments++;
            }
        }

        // 3. 6 klaster semak & batu sungai dari aset Kenney existing sepanjang tepi pagar (tanpa collider).
        Transform natureGroup = Group(root, "SouthExit_NatureClusters");
        GameObject bushLargeModel = AssetDatabase.LoadAssetAtPath<GameObject>(KenneyModelsFolder + "plant_bush.fbx");
        GameObject bushSmallModel = AssetDatabase.LoadAssetAtPath<GameObject>(KenneyModelsFolder + "plant_bushSmall.fbx");
        GameObject rockLargeModel = AssetDatabase.LoadAssetAtPath<GameObject>(KenneyModelsFolder + "rock_largeA.fbx");
        GameObject rockSmallModel = AssetDatabase.LoadAssetAtPath<GameObject>(KenneyModelsFolder + "rock_smallA.fbx");

        (string name, float x, float z, float yaw, float bushH, float rockH, bool useOlive)[] clusters =
        {
            ("Cluster_West_01", -4.4f, -0.85f, 22f, 0.92f, 0.52f, false),
            ("Cluster_West_02", -9.6f, 0.80f, 115f, 1.05f, 0.64f, true),
            ("Cluster_West_03", -15.2f, -0.75f, 208f, 0.96f, 0.58f, false),
            ("Cluster_East_01", 4.4f, -0.85f, -34f, 0.90f, 0.54f, true),
            ("Cluster_East_02", 9.6f, 0.80f, 68f, 1.08f, 0.62f, false),
            ("Cluster_East_03", 15.2f, -0.75f, 148f, 0.94f, 0.56f, true)
        };

        int placedClusters = 0;
        foreach (var c in clusters)
        {
            Vector3 worldPos = root.TransformPoint(new Vector3(c.x, 0f, c.z));
            if (!HasSafeClearance(worldPos, keepoutXZ, 3.0f))
            {
                continue;
            }

            Transform cluster = Group(natureGroup, c.name, new Vector3(c.x, 0f, c.z));
            Material bushMat = c.useOlive ? bushOliveMat : bushDeepMat;
            Material altBushMat = c.useOlive ? bushDeepMat : bushOliveMat;
            Material rockMat = c.useOlive ? rockLightMat : rockDarkMat;

            PlaceNatureProp(cluster, "Bush_Main", bushLargeModel, Vector3.zero, c.yaw, c.bushH, bushMat);
            PlaceNatureProp(cluster, "Bush_Side", bushSmallModel ?? bushLargeModel,
                new Vector3(c.x < 0 ? -0.75f : 0.75f, 0f, 0.25f), c.yaw + 55f, c.bushH * 0.68f, altBushMat);
            PlaceNatureProp(cluster, "Rock_Main", rockLargeModel,
                new Vector3(c.x < 0 ? 0.62f : -0.62f, 0f, -0.30f), c.yaw + 30f, c.rockH, rockMat);
            PlaceNatureProp(cluster, "Rock_Accent", rockSmallModel ?? rockLargeModel,
                new Vector3(c.x < 0 ? 0.25f : -0.25f, 0f, 0.52f), c.yaw + 140f, c.rockH * 0.55f, rockDarkMat);

            placedClusters++;
        }

        Debug.Log($"[21D] Level 3: {Level3SouthContainerName} terpasang (path 4.6x14.8 m, segmen pagar={placedFenceSegments}, klaster alam={placedClusters}, keepout={keepoutXZ.Count} titik).");
    }

    private static void PlaceNatureProp(
        Transform parent,
        string name,
        GameObject modelAsset,
        Vector3 localPos,
        float yaw,
        float targetHeight,
        Material material)
    {
        GameObject go;
        if (modelAsset != null)
        {
            go = (GameObject)PrefabUtility.InstantiatePrefab(modelAsset, parent);
            go.name = name;
            go.transform.localPosition = localPos;
            go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f) * modelAsset.transform.rotation;
            foreach (Collider col in go.GetComponentsInChildren<Collider>(true))
            {
                Object.DestroyImmediate(col);
            }

            Renderer[] renderers = go.GetComponentsInChildren<Renderer>(true);
            if (renderers.Length > 0)
            {
                Bounds combined = renderers[0].bounds;
                for (int i = 1; i < renderers.Length; i++) combined.Encapsulate(renderers[i].bounds);
                if (combined.size.y > 0.001f)
                {
                    go.transform.localScale *= targetHeight / combined.size.y;
                }

                Bounds rescaled = renderers[0].bounds;
                for (int i = 1; i < renderers.Length; i++) rescaled.Encapsulate(renderers[i].bounds);
                float baseY = parent.position.y;
                go.transform.position += Vector3.up * (baseY - rescaled.min.y);

                if (material != null)
                {
                    foreach (Renderer r in renderers)
                    {
                        Material[] slots = new Material[Mathf.Max(1, r.sharedMaterials.Length)];
                        for (int s = 0; s < slots.Length; s++) slots[s] = material;
                        r.sharedMaterials = slots;
                        PrefabUtility.RecordPrefabInstancePropertyModifications(r);
                    }
                }
            }

            PrefabUtility.RecordPrefabInstancePropertyModifications(go);
            PrefabUtility.RecordPrefabInstancePropertyModifications(go.transform);
            return;
        }

        // Fallback primitif rapi jika aset model tidak tersedia.
        Transform fallback = Part(parent, name, localPos + Vector3.up * (targetHeight * 0.45f),
            new Vector3(targetHeight * 1.15f, targetHeight * 0.9f, targetHeight * 1.1f),
            material, PrimitiveType.Sphere);
        fallback.localRotation = Quaternion.Euler(0f, yaw, 0f);
    }

    // =========================================================================
    //  UTILITAS SCENE, PREFAB, GEOMETRI & CLEARANCE
    // =========================================================================

    private static List<Vector2> CollectLevel3KeepoutXZ(Scene scene)
    {
        List<Vector2> points = new List<Vector2>();

        Transform player = FindPlayerRoot(scene);
        if (player != null)
        {
            points.Add(new Vector2(player.position.x, player.position.z));
        }

        TrashSpawner spawner = FindFirstInScene<TrashSpawner>(scene);
        if (spawner != null && spawner.zona3SpawnPoints != null)
        {
            for (int i = 0; i < spawner.zona3SpawnPoints.Length; i++)
            {
                Transform pt = spawner.zona3SpawnPoints[i];
                if (pt != null) points.Add(new Vector2(pt.position.x, pt.position.z));
            }
        }

        foreach (GameObject root in scene.GetRootGameObjects())
        {
            foreach (TrashItem item in root.GetComponentsInChildren<TrashItem>(false))
            {
                if (item != null)
                {
                    points.Add(new Vector2(item.transform.position.x, item.transform.position.z));
                }
            }
        }

        return points;
    }

    private static bool HasSafeClearance(Vector3 worldPos, List<Vector2> keepoutXZ, float minDistance)
    {
        float minSqr = minDistance * minDistance;
        Vector2 p = new Vector2(worldPos.x, worldPos.z);
        for (int i = 0; i < keepoutXZ.Count; i++)
        {
            if ((keepoutXZ[i] - p).sqrMagnitude < minSqr) return false;
        }
        return true;
    }

    private static Vector3 ResolveOutwardDirection(Scene scene, Vector3 portalPos)
    {
        Transform player = FindPlayerRoot(scene);
        Vector3 referencePos = player != null ? player.position : Vector3.zero;
        Vector3 toOutward = portalPos - referencePos;
        toOutward.y = 0f;
        if (toOutward.sqrMagnitude < 0.01f) return Vector3.back;

        // Snap ke arah kardinal terdekat agar gapura mini selalu sejajar rapi dengan grid jalan.
        if (Mathf.Abs(toOutward.z) >= Mathf.Abs(toOutward.x))
        {
            return toOutward.z >= 0f ? Vector3.forward : Vector3.back;
        }
        return toOutward.x >= 0f ? Vector3.right : Vector3.left;
    }

    private static Transform FindReturnPortalBanner(Transform portalRoot)
    {
        WorldLabelBillboard billboard = portalRoot.GetComponentInChildren<WorldLabelBillboard>(true);
        if (billboard != null) return billboard.transform;

        foreach (Canvas canvas in portalRoot.GetComponentsInChildren<Canvas>(true))
        {
            if (canvas.renderMode == RenderMode.WorldSpace) return canvas.transform;
        }

        return null;
    }

    private static ZoneExitMarker FindReturnPortalMarker(Scene scene, string expectedName, string expectedTargetScene)
    {
        ZoneExitMarker[] markers = scene.GetRootGameObjects()
            .SelectMany(r => r.GetComponentsInChildren<ZoneExitMarker>(true))
            .ToArray();

        ZoneExitMarker byName = markers.FirstOrDefault(m => string.Equals(m.name, expectedName, StringComparison.OrdinalIgnoreCase));
        if (byName != null) return byName;

        return markers.FirstOrDefault(m =>
            !m.requireZoneAccess &&
            string.Equals(m.targetSceneName, expectedTargetScene, StringComparison.OrdinalIgnoreCase));
    }

    private static Transform FindPlayerRoot(Scene scene)
    {
        PlayerController controller = FindFirstInScene<PlayerController>(scene);
        if (controller != null) return controller.transform;

        foreach (GameObject root in scene.GetRootGameObjects())
        {
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            {
                if (t.CompareTag("Player")) return t;
            }
        }
        return null;
    }

    private static GameObject FindGerobakRoot(Transform playerRoot)
    {
        Transform[] children = playerRoot.GetComponentsInChildren<Transform>(true);
        for (int i = 0; i < children.Length; i++)
        {
            if (children[i].name == "GerobakVisual") return children[i].gameObject;
        }
        for (int i = 0; i < children.Length; i++)
        {
            if (children[i].name.IndexOf("Gerobak", StringComparison.OrdinalIgnoreCase) >= 0)
                return children[i].gameObject;
        }
        return null;
    }

    private static float ResolvePlayerFootLocalY(Transform playerRoot)
    {
        CapsuleCollider cap = playerRoot.GetComponent<CapsuleCollider>();
        if (cap == null) return 0f;
        float halfSpan = Mathf.Max(cap.height * 0.5f, cap.radius);
        float bottomY = cap.center.y - halfSpan;
        return Mathf.Abs(bottomY) < 0.001f ? 0f : bottomY;
    }

    private static Bounds MeasureMeshBoundsInSpace(Transform targetSpace, Transform root)
    {
        MeshFilter[] filters = root.GetComponentsInChildren<MeshFilter>(true);
        bool hasAny = false;
        Bounds combined = default;

        for (int f = 0; f < filters.Length; f++)
        {
            MeshFilter mf = filters[f];
            if (mf == null || mf.sharedMesh == null) continue;
            if (!mf.TryGetComponent<MeshRenderer>(out var mr) || !mr.enabled) continue;

            Bounds local = mf.sharedMesh.bounds;
            Matrix4x4 matrix = targetSpace.worldToLocalMatrix * mf.transform.localToWorldMatrix;
            for (int c = 0; c < 8; c++)
            {
                Vector3 dir = new Vector3((c & 1) == 0 ? -1f : 1f, (c & 2) == 0 ? -1f : 1f, (c & 4) == 0 ? -1f : 1f);
                Vector3 pt = matrix.MultiplyPoint3x4(local.center + Vector3.Scale(dir, local.extents));
                if (!hasAny)
                {
                    combined = new Bounds(pt, Vector3.zero);
                    hasAny = true;
                }
                else
                {
                    combined.Encapsulate(pt);
                }
            }
        }

        if (!hasAny)
        {
            throw new InvalidOperationException("[21D] Tidak ada MeshFilter aktif di dalam " + root.name);
        }

        return combined;
    }

    private static float SampleGroundY(Vector3 position, int groundLayer, float fallbackY)
    {
        Physics.SyncTransforms();
        int mask = 1 << groundLayer;
        Vector3 origin = new Vector3(position.x, position.y + 6f, position.z);
        if (Physics.Raycast(origin, Vector3.down, out RaycastHit hit, 20f, mask, QueryTriggerInteraction.Ignore))
        {
            return hit.point.y;
        }
        return fallbackY;
    }

    private static bool IsProtectedWallOrSystem(Transform t)
    {
        Transform cur = t;
        while (cur != null)
        {
            string n = cur.name;
            if (n == "InvisibleWalls" || n == "MapBoundary_Walls" || n == "TPS_Station"
                || n == "Exit_To_Zona2" || n == "Gapura_Visual_P21B" || n == "Barrier"
                || n.StartsWith("Wall_", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
            cur = cur.parent;
        }
        return false;
    }

    private static bool IsLegacyStaticFenceSegment(Transform t)
    {
        // Abaikan container grup besar (mis. root "Fences").
        if (string.Equals(t.name, "Fences", StringComparison.OrdinalIgnoreCase)) return false;

        bool nameMatches = t.name.IndexOf("fence", StringComparison.OrdinalIgnoreCase) >= 0
            || t.name.IndexOf("pagar", StringComparison.OrdinalIgnoreCase) >= 0;
        bool directChildOfFences = t.parent != null
            && string.Equals(t.parent.name, "Fences", StringComparison.OrdinalIgnoreCase);

        if (!nameMatches && !directChildOfFences) return false;

        // Pastikan objek punya visual/collider sendiri dan bukan child mesh dalam prefab pagar yang sudah diperiksa induknya.
        if (t.parent != null && t.parent.name.IndexOf("fence", StringComparison.OrdinalIgnoreCase) >= 0
            && !string.Equals(t.parent.name, "Fences", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        return t.GetComponentInChildren<Renderer>(true) != null || t.GetComponentInChildren<Collider>(true) != null;
    }

    private static Vector3 GetObjectHorizontalCenter(Transform t)
    {
        Renderer[] renderers = t.GetComponentsInChildren<Renderer>(true);
        if (renderers.Length == 0) return t.position;

        Bounds b = renderers[0].bounds;
        for (int i = 1; i < renderers.Length; i++) b.Encapsulate(renderers[i].bounds);
        return b.size.sqrMagnitude > 0.0001f ? b.center : t.position;
    }

    private static void RevertTransformOverrides(Transform tr, string prefabPath)
    {
        if (PrefabUtility.GetCorrespondingObjectFromSourceAtPath(tr, prefabPath) == null) return;
        RevertPropertyIfOverridden(tr, "m_LocalPosition");
        RevertPropertyIfOverridden(tr, "m_LocalRotation");
        RevertPropertyIfOverridden(tr, "m_LocalScale");
    }

    private static void RevertPropertyIfOverridden(Object target, string propertyPath)
    {
        using (SerializedObject so = new SerializedObject(target))
        {
            SerializedProperty prop = so.FindProperty(propertyPath);
            if (prop != null && prop.prefabOverride)
            {
                PrefabUtility.RevertPropertyOverride(prop, InteractionMode.AutomatedAction);
            }
        }
    }

    private static void InheritRendererFromPrefab(MeshRenderer renderer, string prefabPath, bool checkMaterials)
    {
        MeshRenderer source = PrefabUtility.GetCorrespondingObjectFromSourceAtPath(renderer, prefabPath);
        if (source == null)
        {
            if (!checkMaterials && renderer.enabled)
            {
                renderer.enabled = false;
                EditorUtility.SetDirty(renderer);
            }
            return;
        }

        using (SerializedObject so = new SerializedObject(renderer))
        {
            if (renderer.enabled != source.enabled)
            {
                PrefabUtility.RevertPropertyOverride(so.FindProperty("m_Enabled"), InteractionMode.AutomatedAction);
            }
            if (checkMaterials && !renderer.sharedMaterials.SequenceEqual(source.sharedMaterials))
            {
                so.Update();
                PrefabUtility.RevertPropertyOverride(so.FindProperty("m_Materials"), InteractionMode.AutomatedAction);
            }
        }
    }

    private static void InheritColliderFromPrefab(Collider collider, string prefabPath)
    {
        Collider source = PrefabUtility.GetCorrespondingObjectFromSourceAtPath(collider, prefabPath);
        if (source == null)
        {
            if (collider.enabled)
            {
                collider.enabled = false;
                EditorUtility.SetDirty(collider);
            }
            return;
        }

        if (collider.enabled != source.enabled)
        {
            RevertPropertyIfOverridden(collider, "m_Enabled");
        }
    }

    private static Transform FindActiveByName(Scene scene, string name)
    {
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            {
                if (t.name == name && t.gameObject.activeInHierarchy) return t;
            }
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

    private static void DestroyAllByName(Scene scene, string name)
    {
        List<GameObject> toDestroy = new List<GameObject>();
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            {
                if (t.name == name) toDestroy.Add(t.gameObject);
            }
        }
        for (int i = 0; i < toDestroy.Count; i++)
        {
            if (toDestroy[i] != null) Object.DestroyImmediate(toDestroy[i]);
        }
    }

    private static int ResolveObstacleLayer()
    {
        int layer = LayerMask.NameToLayer("Obstacle");
        if (layer != ObstacleLayerExpected)
        {
            throw new InvalidOperationException("[21D] Layer 9 harus bernama 'Obstacle'.");
        }
        return layer;
    }

    private static int ResolveGroundLayer()
    {
        int layer = LayerMask.NameToLayer("Ground");
        return layer >= 0 ? layer : GroundLayerFallback;
    }

    private static Vector3 UnitScale(Matrix4x4 basis)
    {
        float x = basis.MultiplyVector(Vector3.right).magnitude;
        float y = basis.MultiplyVector(Vector3.up).magnitude;
        float z = basis.MultiplyVector(Vector3.forward).magnitude;
        if (Mathf.Min(x, Mathf.Min(y, z)) < 0.00001f)
        {
            throw new InvalidOperationException("[21D] Skala induk nol/tidak valid.");
        }
        return new Vector3(1f / x, 1f / y, 1f / z);
    }

    private static Transform Group(Transform parent, string name, Vector3 localPos = default)
    {
        GameObject go = new GameObject(name);
        if (parent != null && go.scene != parent.gameObject.scene)
        {
            SceneManager.MoveGameObjectToScene(go, parent.gameObject.scene);
        }
        Transform t = go.transform;
        t.SetParent(parent, false);
        t.localPosition = localPos;
        t.localRotation = Quaternion.identity;
        t.localScale = Vector3.one;
        return t;
    }

    private static Transform Part(
        Transform parent,
        string name,
        Vector3 localPos,
        Vector3 localScale,
        Material mat,
        PrimitiveType shape = PrimitiveType.Cube)
    {
        GameObject go = GameObject.CreatePrimitive(shape);
        go.name = name;
        Object.DestroyImmediate(go.GetComponent<Collider>());
        if (parent != null && go.scene != parent.gameObject.scene)
        {
            SceneManager.MoveGameObjectToScene(go, parent.gameObject.scene);
        }
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        go.transform.localRotation = Quaternion.identity;
        go.transform.localScale = localScale;
        if (mat != null) go.GetComponent<Renderer>().sharedMaterial = mat;
        return go.transform;
    }

    private static void Strut(
        Transform parent,
        string name,
        Vector3 a,
        Vector3 b,
        float width,
        float depth,
        Material mat)
    {
        Vector3 delta = b - a;
        Transform t = Part(parent, name, (a + b) * 0.5f, new Vector3(width, delta.magnitude, depth), mat);
        if (delta.sqrMagnitude > 0.000001f)
        {
            t.localRotation = Quaternion.FromToRotation(Vector3.up, delta.normalized);
        }
    }

    private static void SolidBox(Transform parent, string name, Vector3 center, Vector3 size, int layer)
    {
        GameObject solid = Group(parent, name).gameObject;
        solid.layer = layer;
        BoxCollider box = solid.AddComponent<BoxCollider>();
        box.center = center;
        box.size = size;
        box.isTrigger = false;
        box.enabled = true;
    }

    private static void StretchFull(RectTransform rect, Vector2 inset)
    {
        rect.localScale = Vector3.one;
        rect.localRotation = Quaternion.identity;
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.anchoredPosition3D = Vector3.zero;
        rect.offsetMin = inset;
        rect.offsetMax = -inset;
    }

    private static Material LoadFirstMaterial(params string[] paths)
    {
        for (int i = 0; i < paths.Length; i++)
        {
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(paths[i]);
            if (mat != null) return mat;
        }
        return null;
    }

    private static void EnsureFolder(string folderPath)
    {
        if (AssetDatabase.IsValidFolder(folderPath)) return;
        string parent = Path.GetDirectoryName(folderPath)?.Replace('\\', '/');
        string leaf = Path.GetFileName(folderPath);
        if (!string.IsNullOrEmpty(parent) && !AssetDatabase.IsValidFolder(parent))
        {
            EnsureFolder(parent);
        }
        if (!string.IsNullOrEmpty(parent) && !string.IsNullOrEmpty(leaf))
        {
            AssetDatabase.CreateFolder(parent, leaf);
        }
    }

    private static Material LoadOrCreateUrpLit(
        string folder,
        string name,
        int rgb,
        float smoothness,
        float metallic,
        bool overwriteExisting)
    {
        string path = folder + "/" + name + ".mat";
        Material existing = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (existing != null && !overwriteExisting)
        {
            return existing;
        }

        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null)
        {
            throw new InvalidOperationException("[21D] Shader Universal Render Pipeline/Lit tidak ditemukan.");
        }

        EnsureFolder(folder);
        Material mat = existing;
        if (mat == null)
        {
            if (File.Exists(path))
            {
                throw new IOException("[21D] Path material sudah ditempati file non-material: " + path);
            }
            mat = new Material(shader) { name = name };
            AssetDatabase.CreateAsset(mat, path);
        }

        mat.shader = shader;
        Color32 c = new Color32((byte)((rgb >> 16) & 0xFF), (byte)((rgb >> 8) & 0xFF), (byte)(rgb & 0xFF), 255);
        mat.SetColor("_BaseColor", c);
        mat.SetFloat("_Smoothness", smoothness);
        mat.SetFloat("_Metallic", metallic);
        EditorUtility.SetDirty(mat);
        AssetDatabase.SaveAssetIfDirty(mat);
        return mat;
    }

    private sealed class CartPalette
    {
        public readonly Material woodBody;
        public readonly Material darkFrame;
        public readonly Material innerBin;
        public readonly Material wheelTire;
        public readonly Material metal;

        public CartPalette()
        {
            woodBody = LoadOrCreateUrpLit(CartMaterialFolder, "Mat_Gerobak_WoodBody", 0x7A4E2D, 0.24f, 0f, true);
            darkFrame = LoadOrCreateUrpLit(CartMaterialFolder, "Mat_Gerobak_DarkFrame", 0x362418, 0.26f, 0f, true);
            innerBin = LoadOrCreateUrpLit(CartMaterialFolder, "Mat_Gerobak_InnerBin", 0x27201B, 0.15f, 0f, true);
            wheelTire = LoadOrCreateUrpLit(CartMaterialFolder, "Mat_Gerobak_WheelTire", 0x1F1E1D, 0.20f, 0f, true);
            metal = LoadOrCreateUrpLit(CartMaterialFolder, "Mat_Gerobak_Metal", 0x878C90, 0.48f, 0.55f, true);
        }
    }

    private sealed class GapuraPalette
    {
        public readonly Material stone;
        public readonly Material darkWood;
        public readonly Material lightWood;
        public readonly Material gold;

        public GapuraPalette()
        {
            // Pakai ulang material Custom_Gapura dari 21B jika sudah ada; buat hanya bila belum tersedia.
            stone = LoadOrCreateUrpLit(GapuraMaterialFolder, "Mat_Gapura_StoneBase", 0x7C766C, 0.18f, 0f, false);
            darkWood = LoadOrCreateUrpLit(GapuraMaterialFolder, "Mat_Gapura_DarkWood", 0x4A2E1B, 0.22f, 0f, false);
            lightWood = LoadOrCreateUrpLit(GapuraMaterialFolder, "Mat_Gapura_LightWood", 0x6E472B, 0.24f, 0f, false);
            gold = LoadOrCreateUrpLit(GapuraMaterialFolder, "Mat_Gapura_GoldTrim", 0xC9A243, 0.55f, 0.65f, false);
        }
    }
}
