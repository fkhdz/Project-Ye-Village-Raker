using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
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

        DumpScene(MainMenuPath, sb);
        DumpScene(Level1Path, sb);
        DumpScene(Level2Path, sb);
        DumpScene(Level3Path, sb);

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

        AuditMainMenu(sb);
        AuditLevel1(sb);
        AuditLevel2(sb);
        AuditLevel3(sb);
        AuditBuildSettings(sb);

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
        int tongCount = CountByName(scene, "PF_Tong_");

        Check(sb, "Gate_Zone1_To_Zone2", gate != null, gate != null ? Fmt(gate.position) : "");
        Check(sb, "Exit_To_Zona2", exit != null, exit != null ? Fmt(exit.position) : "");
        Check(sb, "Ground", ground != null, "");
        Check(sb, "InvisibleWalls", walls != null, "");
        Check(sb, "Ground_SafetyCollider", safety != null, "");
        Check(sb, "3 tong sampah", tongCount >= 3, "count=" + tongCount);
        Check(sb, "UIManager target 250", ui != null && ui.targetPoin == 250, ui != null ? ui.targetPoin.ToString() : "null");
        Check(sb, "GameManager victory hanya Zona 3", gm != null && !gm.allowBalaiDesaVictory, gm != null ? gm.allowBalaiDesaVictory.ToString() : "null");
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
        int tumpukan = CountByNamePrefix(scene, "TumpukanSampah");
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

    private static int CountByName(Scene scene, string exactName)
    {
        int count = 0;
        Transform[] all = UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        for (int i = 0; i < all.Length; i++)
        {
            if (all[i] != null && all[i].gameObject.scene == scene && all[i].name == exactName) count++;
        }
        return count;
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
