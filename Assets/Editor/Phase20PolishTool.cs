using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Modul 20: audit visual/struktural, polish UI & lingkungan, verifikasi build Windows.
/// Semua perubahan scene/prefab dilakukan lewat Unity Editor API (tanpa edit YAML mentah).
/// Menu ini idempoten dan aman dijalankan berulang.
/// </summary>
public static class Phase20PolishTool
{
    private const string MainMenuPath = "Assets/Scenes/MainMenu.unity";
    private const string Level1Path = "Assets/Scenes/Level1_Zona1_Pinggiran.unity";
    private const string Level2Path = "Assets/Scenes/Level2_Zona2_Pinggiran.unity";
    private const string Level3Path = "Assets/Scenes/Level3_Zona3_BalaiDesa.unity";
    private const string ReportPath = "Logs/Phase20SceneDump.txt";
    private const string AuditPath = "Logs/Phase20Audit.txt";

    private static readonly string[] KeyNameFragments =
    {
        "Gate", "Exit", "Tetua", "Mesin", "TrashBins", "Tong", "Kades", "Player", "Camera",
        "UIManager", "Canvas", "Shop", "Victory", "Tutorial", "Spawner", "SP19B", "SP15_Z2",
        "SP_Zona3", "Boundary", "Fence", "Tree", "Bush", "Rock", "Lamp", "Bench", "Sign",
        "Ground", "Water", "River", "TPS", "Gerobak", "Audio", "Dialogue", "Story", "Pause",
        "HUD", "Light", "Volume", "BalaiDesa", "Tumpukan", "Sampah", "Patch", "Path", "Grass",
        "Blocker", "Wall", "Invisible", "Safety", "Sky", "Sun", "Post", "Palm", "Plant", "Flower"
    };

    [MenuItem("YeVillage/20 - Dump Scene Audit")]
    public static void DumpScenes()
    {
        StringBuilder sb = new StringBuilder();
        sb.AppendLine("PHASE 20 SCENE DUMP — " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
        sb.AppendLine();

        WithCleanScenes(() =>
        {
            foreach (var path in new[] { MainMenuPath, Level1Path, Level2Path, Level3Path }) DumpScene(path, sb);
        });

        Directory.CreateDirectory("Logs");
        File.WriteAllText(ReportPath, sb.ToString());
        Debug.Log("[Phase20] Scene dump ditulis ke " + ReportPath + " (" + sb.Length + " chars).");
    }

    [MenuItem("YeVillage/20 - Run Phase 20 Audit")]
    public static void RunAudit()
    {
        StringBuilder sb = new StringBuilder();
        sb.AppendLine("PHASE 20 AUDIT — " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
        sb.AppendLine();

        WithCleanScenes(() =>
        {
            AuditMainMenu(sb);
            AuditLevel1(sb);
            AuditLevel2(sb);
            AuditLevel3(sb);
            AuditBuildSettings(sb);
        });

        Directory.CreateDirectory("Logs");
        File.WriteAllText(AuditPath, sb.ToString());
        Debug.Log("[Phase20] Audit ditulis ke " + AuditPath + " (" + sb.Length + " chars).");
    }

    private static void DumpScene(string path, StringBuilder sb)
    {
        Scene scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
        sb.AppendLine("=== SCENE: " + scene.name + " (" + path + ") ===");
        GameObject[] roots = scene.GetRootGameObjects();
        sb.AppendLine("Root objects: " + roots.Length);

        foreach (GameObject root in roots)
        {
            sb.AppendLine("ROOT: " + root.name + " | active=" + root.activeSelf + " | pos=" + Fmt(root.transform.position));
        }

        Transform[] all = UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        int emitted = 0;
        foreach (Transform t in all)
        {
            if (t == null || t.gameObject.scene != scene) continue;
            if (!IsKeyObject(t.name)) continue;

            emitted++;
            sb.AppendLine("OBJ: " + GetPath(t));
            sb.AppendLine("  pos=" + Fmt(t.position) + " rot=" + Fmt(t.eulerAngles) + " scale=" + Fmt(t.lossyScale)
                + " active=" + t.gameObject.activeInHierarchy + " tag=" + t.tag + " layer=" + t.gameObject.layer);

            Component[] comps = t.GetComponents<Component>();
            StringBuilder compNames = new StringBuilder();
            for (int i = 0; i < comps.Length; i++)
            {
                if (comps[i] == null) continue;
                if (compNames.Length > 0) compNames.Append(", ");
                compNames.Append(comps[i].GetType().Name);
            }
            sb.AppendLine("  components=" + compNames);

            Collider col = t.GetComponent<Collider>();
            if (col != null)
            {
                sb.AppendLine("  collider=" + col.GetType().Name + " enabled=" + col.enabled + " trigger=" + col.isTrigger
                    + " bounds=" + Fmt(col.bounds.center) + " size=" + Fmt(col.bounds.size));
            }

            Renderer rend = t.GetComponent<Renderer>();
            if (rend != null)
            {
                sb.AppendLine("  renderer=" + rend.GetType().Name + " bounds=" + Fmt(rend.bounds.center) + " size=" + Fmt(rend.bounds.size));
            }

            if (t.name == "PF_TetuaDesa" || t.name == "TetuaDesa" || t.name == "PF_Mesin_Kompos" || t.name == "PF_Mesin_Press")
            {
                ShopManager shop = t.GetComponent<ShopManager>();
                if (shop != null)
                {
                    sb.AppendLine("  shop: sellKantong=" + shop.sellKantong + " sellBoots=" + shop.sellBoots
                        + " sellSarungTangan=" + shop.sellSarungTangan + " sellGerobak=" + shop.sellGerobak
                        + " sellMesinKompos=" + shop.sellMesinKompos + " sellMesinPress=" + shop.sellMesinPress
                        + " sellRenovasi=" + shop.sellRenovasi + " shopUIPanel=" + (shop.shopUIPanel != null ? shop.shopUIPanel.name : "null"));
                }
            }

            if (t.name == "TrashSpawnerManager" || t.name == "TrashSpawner")
            {
                TrashSpawner sp = t.GetComponent<TrashSpawner>();
                if (sp != null)
                {
                    sb.AppendLine("  spawner: mode=" + sp.mode + " z1=" + sp.zona1Target + " z2=" + sp.zona2Target
                        + " z3=" + sp.zona3Target + " initial=" + sp.initialSpawnCount + " maxActive=" + sp.maxActiveTrash
                        + " spawnPoints=" + (sp.spawnPoints != null ? sp.spawnPoints.Length : 0)
                        + " z1Pts=" + (sp.zona1SpawnPoints != null ? sp.zona1SpawnPoints.Length : 0)
                        + " z2Pts=" + (sp.zona2SpawnPoints != null ? sp.zona2SpawnPoints.Length : 0)
                        + " z3Pts=" + (sp.zona3SpawnPoints != null ? sp.zona3SpawnPoints.Length : 0));
                }
            }

            if (t.name == "PF_Canvas_HUD" || t.name == "Canvas_HUD")
            {
                UIManager ui = t.GetComponent<UIManager>();
                if (ui != null)
                {
                    sb.AppendLine("  ui: targetPoin=" + ui.targetPoin + " showTotalGoal=" + ui.showTotalGoal
                        + " hint=" + ui.targetReachedHint);
                }
                PauseMenu pause = t.GetComponent<PauseMenu>();
                if (pause != null)
                {
                    sb.AppendLine("  pause: panel=" + (pause.pauseMenuPanel != null ? pause.pauseMenuPanel.name : "null"));
                }
            }

            if (t.name == "GameManager")
            {
                GameManager gm = t.GetComponent<GameManager>();
                if (gm != null)
                {
                    sb.AppendLine("  gameManager: allowVictory=" + gm.allowBalaiDesaVictory
                        + " rusak=" + (gm.balaiDesaRusak != null ? gm.balaiDesaRusak.name : "null")
                        + " megah=" + (gm.balaiDesaMegah != null ? gm.balaiDesaMegah.name : "null")
                        + " victoryPanel=" + (gm.victoryPanelUI != null ? gm.victoryPanelUI.name : "null")
                        + " spawner=" + (gm.trashSpawner != null ? gm.trashSpawner.name : "null"));
                }
            }

            if (t.name == "MainMenu")
            {
                MainMenu menu = t.GetComponent<MainMenu>();
                if (menu != null)
                {
                    sb.AppendLine("  mainMenu: gameplayScene=" + menu.gameplaySceneName
                        + " tutorialPanel=" + (menu.tutorialPanel != null ? menu.tutorialPanel.name : "null"));
                }
            }
        }

        sb.AppendLine("Key objects emitted: " + emitted);
        sb.AppendLine();
    }

    private static bool IsKeyObject(string name)
    {
        if (string.IsNullOrEmpty(name)) return false;
        for (int i = 0; i < KeyNameFragments.Length; i++)
        {
            if (name.IndexOf(KeyNameFragments[i], StringComparison.OrdinalIgnoreCase) >= 0) return true;
        }
        return false;
    }

    private static string GetPath(Transform t)
    {
        StringBuilder sb = new StringBuilder(t.name);
        Transform parent = t.parent;
        while (parent != null)
        {
            sb.Insert(0, parent.name + "/");
            parent = parent.parent;
        }
        return sb.ToString();
    }

    private static string Fmt(Vector3 v)
    {
        return "(" + v.x.ToString("0.###") + ", " + v.y.ToString("0.###") + ", " + v.z.ToString("0.###") + ")";
    }

    private static Transform FindByName(Scene scene, string name)
    {
        GameObject[] roots = scene.GetRootGameObjects();
        for (int i = 0; i < roots.Length; i++)
        {
            Transform found = FindByNameRecursive(roots[i].transform, name);
            if (found != null) return found;
        }
        return null;
    }

    private static Transform FindByNameRecursive(Transform parent, string name)
    {
        if (parent.name == name) return parent;
        for (int i = 0; i < parent.childCount; i++)
        {
            Transform found = FindByNameRecursive(parent.GetChild(i), name);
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

    private static void Check(StringBuilder sb, string label, bool ok, string detail)
    {
        sb.AppendLine((ok ? "[PASS] " : "[FAIL] ") + label + (string.IsNullOrEmpty(detail) ? "" : " — " + detail));
        if (ok) Debug.Log("[Phase20][PASS] " + label + (string.IsNullOrEmpty(detail) ? "" : " — " + detail));
        else Debug.LogWarning("[Phase20][FAIL] " + label + (string.IsNullOrEmpty(detail) ? "" : " — " + detail));
    }

    private static void AuditMainMenu(StringBuilder sb)
    {
        sb.AppendLine("--- MAIN MENU ---");
        Scene scene = EditorSceneManager.OpenScene(MainMenuPath, OpenSceneMode.Single);
        MainMenu menu = FindFirstInScene<MainMenu>(scene);
        Check(sb, "MainMenu script ada", menu != null, menu != null ? menu.gameplaySceneName : "tidak ditemukan");
        Check(sb, "Canvas_MainMenu ada", FindByName(scene, "Canvas_MainMenu") != null, "");
        Check(sb, "EventSystem ada", FindFirstInScene<UnityEngine.EventSystems.EventSystem>(scene) != null, "");
        sb.AppendLine();
    }

    private static void AuditLevel1(StringBuilder sb)
    {
        sb.AppendLine("--- LEVEL 1 ---");
        Scene scene = EditorSceneManager.OpenScene(Level1Path, OpenSceneMode.Single);
        Transform gate = FindByName(scene, "Gate_Zone1_To_Zone2");
        Transform exit = FindByName(scene, "Exit_To_Zona2");
        Transform ground = FindByName(scene, "Ground");
        Transform walls = FindByName(scene, "InvisibleWalls");
        Transform safety = FindByName(scene, "Ground_SafetyCollider");
        UIManager ui = FindFirstInScene<UIManager>(scene);
        GameManager gm = FindFirstInScene<GameManager>(scene);
        ShopManager shop = FindFirstInScene<ShopManager>(scene);
        TrashSpawner spawner = FindFirstInScene<TrashSpawner>(scene);
        var bins = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<TrashBin>()).ToArray();
        int tongCount = bins.Select(b => b.acceptedTrashTag).Distinct().Count();

        Check(sb, "Gate_Zone1_To_Zone2", gate != null, gate != null ? Fmt(gate.position) : "");
        Check(sb, "Exit_To_Zona2", exit != null, exit != null ? Fmt(exit.position) : "");
        Check(sb, "Ground", ground != null, "");
        Check(sb, "InvisibleWalls", walls != null, "");
        Check(sb, "Ground_SafetyCollider", safety != null, "");
        Check(sb, "3 tong sampah dengan collider solid", tongCount == 3 && bins.All(b => b.GetComponentsInChildren<Collider>().Any(c => c.enabled && !c.isTrigger)), "kategori=" + string.Join(", ", bins.Select(b => b.acceptedTrashTag)));
        Check(sb, "UIManager target 250", ui != null && ui.targetPoin == 250, ui != null ? ui.targetPoin.ToString() : "null");
        Check(sb, "Victory tidak tersedia di Zona 1", gm == null || !gm.allowBalaiDesaVictory, gm == null ? "tanpa GameManager renovasi" : gm.allowBalaiDesaVictory.ToString());
        Check(sb, "ShopManager sellRenovasi=false", shop != null && !shop.sellRenovasi, shop != null ? shop.sellRenovasi.ToString() : "null");
        Check(sb, "TrashSpawner ada", spawner != null, spawner != null ? ("z1=" + spawner.zona1Target) : "");
        sb.AppendLine();
    }

    private static void AuditLevel2(StringBuilder sb)
    {
        sb.AppendLine("--- LEVEL 2 ---");
        Scene scene = EditorSceneManager.OpenScene(Level2Path, OpenSceneMode.Single);
        Transform gate = FindByName(scene, "Gate_Zone2_To_Zone3");
        Transform exit = FindByName(scene, "Exit_To_Zona3");
        Transform exitBack = FindByName(scene, "Exit_Back_To_Zone1");
        Transform samples = FindByName(scene, "Trash_Samples");
        UIManager ui = FindFirstInScene<UIManager>(scene);
        GameManager gm = FindFirstInScene<GameManager>(scene);
        ShopManager shop = FindFirstInScene<ShopManager>(scene);
        TrashSpawner spawner = FindFirstInScene<TrashSpawner>(scene);
        int northCount = CountByNamePrefix(scene, "SP19B_Z2_North_");
        int z2Count = CountByNamePrefix(scene, "SP15_Z2_");
        int totalSpawn = (spawner != null && spawner.zona2SpawnPoints != null) ? spawner.zona2SpawnPoints.Length : 0;

        Check(sb, "Gate_Zone2_To_Zone3 di Z=50.5", gate != null && Mathf.Abs(gate.position.z - 50.5f) < 0.2f,
            gate != null ? Fmt(gate.position) : "tidak ada");
        Check(sb, "Exit_To_Zona3 di Z=54", exit != null && Mathf.Abs(exit.position.z - 54f) < 0.3f,
            exit != null ? Fmt(exit.position) : "tidak ada");
        Check(sb, "Exit_Back_To_Zone1 ada", exitBack != null, exitBack != null ? Fmt(exitBack.position) : "");
        Check(sb, "Trash_Samples sudah dihapus", samples == null, samples != null ? "masih ada" : "");
        Check(sb, "8 spawn SP19B_Z2_North", northCount == 8, "count=" + northCount);
        Check(sb, "24 spawn SP15_Z2", z2Count == 24, "count=" + z2Count);
        Check(sb, "Spawner 32 titik Zona 2", totalSpawn == 32, "count=" + totalSpawn);
        Check(sb, "UIManager target 750", ui != null && ui.targetPoin == 750, ui != null ? ui.targetPoin.ToString() : "null");
        Check(sb, "GameManager victory hanya Zona 3", gm != null && !gm.allowBalaiDesaVictory, gm != null ? gm.allowBalaiDesaVictory.ToString() : "null");
        Check(sb, "ShopManager sellRenovasi=false", shop != null && !shop.sellRenovasi, shop != null ? shop.sellRenovasi.ToString() : "null");
        sb.AppendLine();
    }

    private static void AuditLevel3(StringBuilder sb)
    {
        sb.AppendLine("--- LEVEL 3 ---");
        Scene scene = EditorSceneManager.OpenScene(Level3Path, OpenSceneMode.Single);
        Transform tetua = FindByName(scene, "PF_TetuaDesa");
        Transform kompos = FindByName(scene, "PF_Mesin_Kompos");
        Transform press = FindByName(scene, "PF_Mesin_Press");
        Transform exitBack = FindByName(scene, "Exit_Back_To_Zone2");
        Transform rusak = FindByName(scene, "BalaiDesa_Rusak");
        Transform megah = FindByName(scene, "BalaiDesa_Megah");
        GameManager gm = FindFirstInScene<GameManager>(scene);
        TrashSpawner spawner = FindFirstInScene<TrashSpawner>(scene);
        Transform pile = FindByName(scene, "TumpukanSampah");
        int tumpukan = pile != null ? pile.GetComponentsInChildren<TrashItem>().Length : 0;
        int spawnCount = (spawner != null && spawner.zona3SpawnPoints != null) ? spawner.zona3SpawnPoints.Length : 0;

        Check(sb, "PF_TetuaDesa di (6.8, 0, -6.5)", tetua != null && Vector3.Distance(tetua.position, new Vector3(6.8f, 0f, -6.5f)) < 0.3f,
            tetua != null ? Fmt(tetua.position) : "tidak ada");
        Check(sb, "PF_Mesin_Kompos ada", kompos != null, kompos != null ? Fmt(kompos.position) : "");
        Check(sb, "PF_Mesin_Press ada", press != null, press != null ? Fmt(press.position) : "");
        Check(sb, "Exit_Back_To_Zone2 ada", exitBack != null, exitBack != null ? Fmt(exitBack.position) : "");
        Check(sb, "BalaiDesa_Rusak ada", rusak != null, "");
        Check(sb, "BalaiDesa_Megah ada", megah != null, "");
        Check(sb, "12 TumpukanSampah", tumpukan == 12, "count=" + tumpukan);
        Check(sb, "Hybrid spawner 22 titik", spawner != null && spawner.zona3Target == 22 && spawnCount >= 22,
            spawner != null ? ("target=" + spawner.zona3Target + " points=" + spawnCount) : "null");
        Check(sb, "GameManager allowVictory=true", gm != null && gm.allowBalaiDesaVictory, gm != null ? gm.allowBalaiDesaVictory.ToString() : "null");
        Check(sb, "VictoryPanel runtime (null)", gm != null && gm.victoryPanelUI == null, gm != null && gm.victoryPanelUI != null ? gm.victoryPanelUI.name : "null");
        sb.AppendLine();
    }

    private static void AuditBuildSettings(StringBuilder sb)
    {
        sb.AppendLine("--- BUILD SETTINGS ---");
        EditorBuildSettingsScene[] scenes = EditorBuildSettings.scenes;
        Check(sb, "4 scene aktif", scenes.Length == 4, "count=" + scenes.Length);
        string[] expected =
        {
            "Assets/Scenes/MainMenu.unity",
            "Assets/Scenes/Level1_Zona1_Pinggiran.unity",
            "Assets/Scenes/Level2_Zona2_Pinggiran.unity",
            "Assets/Scenes/Level3_Zona3_BalaiDesa.unity"
        };
        for (int i = 0; i < expected.Length && i < scenes.Length; i++)
        {
            Check(sb, "Scene " + i + " = " + Path.GetFileNameWithoutExtension(expected[i]),
                scenes[i].enabled && scenes[i].path == expected[i], scenes[i].path);
        }
        sb.AppendLine();
    }

    private static void WithCleanScenes(Action action)
    {
        if (EditorApplication.isPlaying || Enumerable.Range(0, SceneManager.sceneCount).Any(i => SceneManager.GetSceneAt(i).isDirty))
            throw new InvalidOperationException("Simpan scene dan keluar dari Play Mode sebelum polish.");
        var setup = EditorSceneManager.GetSceneManagerSetup();
        try { action(); }
        finally { EditorSceneManager.RestoreSceneManagerSetup(setup); }
    }

    [MenuItem("YeVillage/20 - Apply Final Polish")]
    public static void ApplyFinalPolish()
    {
        WithCleanScenes(() =>
        {
            Scene scene = EditorSceneManager.OpenScene(MainMenuPath);
            if (FindFirstInScene<AudioManager>(scene) == null)
            {
                PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Shared/PF_AudioManager.prefab"), scene);
                EditorSceneManager.SaveScene(scene);
            }
            scene = EditorSceneManager.OpenScene(Level1Path);
            var bins = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<TrashBin>()).ToArray();
            bool addedRedBin = false;
            if (!bins.Any(b => b.acceptedTrashTag == "B3"))
            {
                Transform yellow = bins.Single(b => b.acceptedTrashTag == "Anorganik").transform;
                var red = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Shared/PF_Tong_Merah.prefab"), yellow.parent);
                red.name = "Bin_Red";
                red.transform.localRotation = yellow.localRotation;
                red.transform.localScale = yellow.localScale;
                PrefabUtility.RecordPrefabInstancePropertyModifications(red);
                PrefabUtility.RecordPrefabInstancePropertyModifications(red.transform);
                addedRedBin = true;
            }

            // Fase 20B: layout final TPS — dek 10 m (center X=0), tong di X -2.4 / 0 / +2.4
            // dengan Z=0.9, serta mesin di X -3.6 / +3.6 dengan Z=2.3. Rumus/koordinat ini
            // memakai satu sumber kebenaran yang sama dengan Phase20BHotfixTool.
            bool tpsLayoutChanged = Phase20BHotfixTool.ApplyLevel1TpsLayout(scene);
            if (addedRedBin || tpsLayoutChanged)
            {
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
            }
            scene = EditorSceneManager.OpenScene(Level2Path);
            Transform env = FindByName(scene, "Environment_Expanded_P15");
            Transform grove = env.Find("North_Grove_P20");
            bool added = false;
            if (grove == null) { grove = new GameObject("North_Grove_P20").transform; grove.SetParent(env, false); }
            var points = FindFirstInScene<TrashSpawner>(scene).zona2SpawnPoints;
            // Silhouettes at the edges frame the gate; the middle path stays clear.
            string models = "Assets/ThirdParty/KenneyNatureKit/Models/";
            string props = "Assets/ThirdParty/Quaternius/Environment/MedievalVillage/Props/";
            string mats = "Assets/Materials/Zona2_Environment/Mat_Zona2_";
            void Place(string name, string model, string surface, float x, float z, float height, float yaw)
            {
                if (grove.Find(name) != null) return;
                var asset = AssetDatabase.LoadAssetAtPath<GameObject>(model + ".fbx");
                var mat = AssetDatabase.LoadAssetAtPath<Material>(mats + surface + ".mat");
                if (!asset || !mat) throw new InvalidOperationException("Aset dekorasi hilang: " + model + " / " + surface);
                var obj = (GameObject)PrefabUtility.InstantiatePrefab(asset, grove);
                added = true;
                obj.name = name;
                obj.transform.position = new Vector3(x, 0, z);
                obj.transform.rotation = Quaternion.Euler(0, yaw, 0) * asset.transform.rotation;
                var renderers = obj.GetComponentsInChildren<Renderer>();
                Bounds BoundsOf() => renderers.Skip(1).Aggregate(renderers[0].bounds, (b, r) => { b.Encapsulate(r.bounds); return b; });
                obj.transform.localScale *= height / BoundsOf().size.y;
                obj.transform.position -= Vector3.up * BoundsOf().min.y;
                foreach (Renderer r in renderers)
                {
                    var slots = r.sharedMaterials;
                    for (int i = 0; i < slots.Length; i++)
                        slots[i] = model.Contains("tree_") && slots[i] && slots[i].name.IndexOf("wood", StringComparison.OrdinalIgnoreCase) >= 0
                            ? AssetDatabase.LoadAssetAtPath<Material>(mats + "WoodDark.mat") : mat;
                    r.sharedMaterials = slots;
                    PrefabUtility.RecordPrefabInstancePropertyModifications(r);
                }
                Bounds footprint = BoundsOf();
                foreach (Transform point in points)
                {
                    Vector3 p = point.position; p.y = footprint.center.y;
                    if (footprint.SqrDistance(p) < 4f) throw new InvalidOperationException(name + " terlalu dekat " + point.name);
                }
                PrefabUtility.RecordPrefabInstancePropertyModifications(obj);
                PrefabUtility.RecordPrefabInstancePropertyModifications(obj.transform);
            }
            Place("Oak_West", models+"tree_oak", "GrassDeep", -29, 32, 4.3f, 20);
            Place("Bush_West", models+"plant_bush", "GrassOlive", -27, 33, .95f, 24);
            Place("Stone_West", models+"rock_largeC", "RiverRockLight", -26, 31, .62f, 40);
            Place("Oak_East", models+"tree_default", "GrassDeep", 29, 37, 4.8f, 45);
            Place("Bush_East", models+"plant_bushSmall", "GrassOlive", 27, 36, .8f, 61);
            Place("Stone_East", models+"rock_largeA", "RiverRock", 28, 39, .75f, 10);
            Place("Bench_Overlook", props+"Bench_1", "WoodDark", -14, 44, 1.05f, 55);
            Place("Gate_Signpost", models+"sign", "WoodLight", 6.5f, 45, 1.85f, 10);
            if (added) { EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene); }
            AddPlazaReservePoints(EditorSceneManager.OpenScene(Level3Path));
        });
    }

    private static void AddPlazaReservePoints(Scene scene)
    {
        var sp = FindFirstInScene<TrashSpawner>(scene);
        var points = sp.zona3SpawnPoints.ToList();
        const string groupName = "Plaza_Vergettes_P20";
        Transform group = sp.transform.parent.Find(groupName);
        if (!group) { group = new GameObject(groupName).transform; group.SetParent(sp.transform.parent, false); }
        if (group.childCount >= 12) return;
        var keepout = points.Concat(scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Transform>(true))
            .Where(t => t.GetComponent<TrashBin>() || t.GetComponent<ShopManager>() || t.GetComponent<PlayerController>() ||
                        t.GetComponent<ZoneExitMarker>() || t.GetComponent<TrashItem>() || t.name.StartsWith("PF_Mesin_")))
            .Select(t => new Vector2(t.position.x, t.position.z)).ToList();
        int ground = 1 << LayerMask.NameToLayer("Ground");
        Physics.SyncTransforms();
        foreach (int z in new[] {-12, -5, 2, 9, 16}) foreach (int x in new[] {-12, 12, -17, 17, -6, 6})
        {
            if (group.childCount == 12) break;
            var xz = new Vector2(x,z);
            if (keepout.Any(p => (p-xz).sqrMagnitude < 12.25f)) continue;
            if (!Physics.Raycast(new Vector3(x,3,z), Vector3.down, out var floor, 5, ground, QueryTriggerInteraction.Ignore)) continue;
            if (Physics.CheckSphere(floor.point+Vector3.up*.75f, .68f, ~(ground | (1<<2)), QueryTriggerInteraction.Ignore)) continue;
            var point = new GameObject($"SP20_Plaza_{group.childCount+1:00}").transform;
            point.SetParent(group,false); point.position = floor.point;
            keepout.Add(xz); points.Add(point);
        }
        if (group.childCount < 12) throw new InvalidOperationException("Tidak cukup area lapang untuk kuota plaza.");
        sp.zona3SpawnPoints = points.ToArray(); EditorUtility.SetDirty(sp);
        EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene);
    }

    [MenuItem("YeVillage/20 - Build Windows x64")]
    public static void BuildWindows()
    {
        var expected = new[] { MainMenuPath, Level1Path, Level2Path, Level3Path };
        if (!EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).SequenceEqual(expected))
            throw new InvalidOperationException("Build Settings tidak cocok dengan rute empat scene.");
        const string path = "Builds/Windows/YeVillageRaker.exe";
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        var report = BuildPipeline.BuildPlayer(expected, path, BuildTarget.StandaloneWindows64, BuildOptions.StrictMode);
        var s = report.summary;
        string result = $"{s.result} | {s.platform} | errors={s.totalErrors} warnings={s.totalWarnings} | {s.totalTime} | {s.totalSize} bytes | {path}";
        Directory.CreateDirectory("Logs");
        File.WriteAllText("Logs/Phase20WindowsBuild.txt", result + Environment.NewLine);
        if (s.result != BuildResult.Succeeded || s.totalErrors != 0 || !File.Exists(path)) throw new InvalidOperationException(result);
        Debug.Log("[Phase20] " + result);
    }

    private static int CountByNamePrefix(Scene scene, string prefix)
    {
        int count = 0;
        Transform[] all = UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        for (int i = 0; i < all.Length; i++)
        {
            if (all[i] != null && all[i].gameObject.scene == scene && all[i].name.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) count++;
        }
        return count;
    }
}
