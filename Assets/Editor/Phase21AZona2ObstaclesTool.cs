using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

public static class Phase21AZona2ObstaclesTool
{
    private const string ScenePath = "Assets/Scenes/Level2_Zona2_Pinggiran.unity";
    private const string Container = "Zona2_North_Obstacles_P21A";
    private const string Nature = "Assets/ThirdParty/KenneyNatureKit/Models/";
    private const string Crate = "Assets/ThirdParty/Quaternius/Environment/MedievalVillage/Props/Crate.fbx";
    private const string EnvMaterial = "Assets/Materials/Zona2_Environment/Mat_Zona2_";
    private const string MudFolder = "Assets/Materials/Custom_Zona2";
    private const int Obstacle = 9, IgnoreRaycast = 2;
    private const float SpawnGap = 2.6f, GroveGap = 2.2f, CartGap = 4f;
    private static readonly Rect North = Rect.MinMaxRect(-27, 18, 27, 45);
    private static readonly Rect BridgeExit = Rect.MinMaxRect(-4.5f, 9, 4.5f, 16.5f);
    private static readonly Rect GateApproach = Rect.MinMaxRect(-7, 45, 7, 52);

    private enum Shape { RiverRocks, FallenLog, GardenFence, GateFlank }
    // Candidate centres (X,Z) and yaw. Each cluster is ONE solid obstacle with ONE collider.
    private static readonly (string name, Shape shape, float x, float z, float yaw)[] Obstacles =
    {
        ("Batu_Semak_Barat", Shape.RiverRocks, -7.5f, 22.5f, 14),
        ("Batu_Semak_Timur", Shape.RiverRocks, 9, 24.5f, 164),
        ("Kayu_Tumbang_Timur", Shape.FallenLog, 4.5f, 31, -28),
        ("Kayu_Tumbang_Barat", Shape.FallenLog, -11, 34.5f, 32),
        ("Pagar_Kebun_Barat", Shape.GardenFence, -16.5f, 29.5f, -18),
        ("Pagar_Kebun_Timur", Shape.GardenFence, 16, 36.5f, 21),
        ("Batu_Peti_Barat", Shape.GateFlank, -10.5f, 41.5f, -16),
        ("Batu_Peti_Timur", Shape.GateFlank, 10.5f, 42, 155)
    };
    private static readonly (float x, float z, float radius, float yaw)[] Puddles =
    {
        (0.5f, 22, 2.8f, 17), (-12.5f, 24, 2.5f, -28), (12.5f, 30.5f, 2.6f, 51),
        (-3.5f, 35.5f, 3f, -47), (5, 41, 2.4f, 32)
    };

    [MenuItem("YeVillage/21A - Add Zona 2 Obstacles & Mud Puddles")]
    public static void Apply()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) { Debug.LogWarning("[21A] Keluar dari Play Mode terlebih dahulu."); return; }
        for (int i = 0; i < SceneManager.sceneCount; i++)
        {
            Scene open = SceneManager.GetSceneAt(i);
            if (open.isDirty || string.IsNullOrEmpty(open.path)) { Debug.LogWarning("[21A] Simpan scene yang terbuka terlebih dahulu."); return; }
        }

        SceneSetup[] previous = EditorSceneManager.GetSceneManagerSetup();
        try
        {
            Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            try
            {
                int count = Rebuild(scene);
                EditorSceneManager.MarkSceneDirty(scene);
                if (!EditorSceneManager.SaveScene(scene)) throw new IOException("Gagal menyimpan " + ScenePath);
                Debug.Log($"[21A] Tersimpan: {count}/{Obstacles.Length} rintangan solid, {Puddles.Length} genangan. Koordinat aktual tercantum pada pesan penempatan.");
            }
            catch
            {
                // Discard only this run's in-memory edits, even if Level 2 was the original scene.
                EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
                throw;
            }
        }
        finally { EditorSceneManager.RestoreSceneManagerSetup(previous); }
    }

    private static int Rebuild(Scene scene)
    {
        if (LayerMask.NameToLayer("Obstacle") != Obstacle || LayerMask.NameToLayer("Ground") < 0)
            throw new InvalidOperationException("[21A] Layer Obstacle (9) dan Ground diperlukan.");
        foreach (var go in scene.GetRootGameObjects()) if (go.name == Container) Object.DestroyImmediate(go);
        Physics.SyncTransforms();
        var layout = new Layout(scene);
        var palette = new Palette();
        var root = new GameObject(Container);
        SceneManager.MoveGameObjectToScene(root, scene);
        var trail = Child(root.transform, "Rintangan_JalurBerliku", Obstacle);
        var mud = Child(root.transform, "Genangan_Lumpur", IgnoreRaycast);

        // Reserve the playable shortcuts first; solid obstacles must leave them uncovered.
        for (int i = 0; i < Puddles.Length; i++)
        {
            var p = Puddles[i];
            var group = Child(mud, $"MudPuddle_{i + 1:00}", IgnoreRaycast);
            MakePuddle(group, p.radius, palette);
            group.localRotation = Quaternion.Euler(0, p.yaw, 0);
            if (!layout.Place(group, new Vector2(p.x, p.z), false, North.yMin, North.yMax))
                throw new InvalidOperationException("[21A] Tidak ada lokasi aman untuk " + group.name + "; scene tidak disimpan.");
        }

        foreach (var spec in Obstacles)
        {
            var group = Child(trail, spec.name, Obstacle);
            MakeObstacle(group, spec.shape, palette);
            // At this point the neutral group is at world origin: visible world bounds are local bounds.
            Bounds box = FootprintBounds(group);
            var collider = group.gameObject.AddComponent<BoxCollider>();
            collider.isTrigger = false;
            collider.center = box.center;
            collider.size = box.size;
            group.localRotation = Quaternion.Euler(0, spec.yaw, 0);
            bool lower = spec.shape == Shape.RiverRocks, upper = spec.shape == Shape.GateFlank;
            if (!layout.Place(group, new Vector2(spec.x, spec.z), true, lower ? 19 : upper ? 38 : 28, lower ? 27 : upper ? 44.5f : 37))
            {
                Debug.LogWarning($"[21A] Lewati {spec.name} dekat ({spec.x}, {spec.z}): tidak ada celah aman untuk gerobak.");
                Object.DestroyImmediate(group.gameObject);
            }
        }
        return trail.childCount;
    }

    private sealed class Layout
    {
        private readonly List<Rect> spawns = new List<Rect>(), grove = new List<Rect>(), solids = new List<Rect>(), mud = new List<Rect>();
        private readonly int groundMask = LayerMask.GetMask("Ground");

        public Layout(Scene scene)
        {
            var roots = scene.GetRootGameObjects();
            var bank = roots.SingleOrDefault(r => r.name == "SpawnPoints_Expanded")?.transform.Find("Zona2_Riverbank");
            var oldGrove = roots.SingleOrDefault(r => r.name == "Environment_Expanded_P15")?.transform.Find("North_Grove_P20");
            if (bank == null || oldGrove == null || oldGrove.childCount == 0)
                throw new InvalidOperationException("[21A] Zona2_Riverbank atau North_Grove_P20 belum tersedia.");
            int legacy = 0, north = 0;
            foreach (var t in bank.GetComponentsInChildren<Transform>(true))
            {
                if (t.name.StartsWith("SP15_Z2_", StringComparison.Ordinal)) legacy++;
                else if (t.name.StartsWith("SP19B_Z2_North_", StringComparison.Ordinal)) north++;
                else continue;
                spawns.Add(new Rect(t.position.x, t.position.z, 0, 0));
            }
            if (legacy != 24 || north != 8) throw new InvalidOperationException($"[21A] Diperlukan 24 + 8 spawn, ditemukan {legacy} + {north}.");
            foreach (Transform prop in oldGrove) grove.Add(XZ(FootprintBounds(prop)));

            // Include existing solid scenery (also on Default) near the design area. The floor isn't an obstacle.
            foreach (var r in roots) foreach (var c in r.GetComponentsInChildren<Collider>())
            {
                if (!c.enabled || c.isTrigger || (groundMask & (1 << c.gameObject.layer)) != 0 || c.bounds.max.y <= 0.06f) continue;
                Rect footprint = XZ(c.bounds);
                if (DistanceSquared(footprint, North) <= CartGap * CartGap) solids.Add(footprint);
            }
        }

        public bool Place(Transform group, Vector2 target, bool solid, float minZ, float maxZ)
        {
            Physics.SyncTransforms();
            Rect local = XZ(FootprintBounds(group)); // includes rotated collider, all meshes and mud trigger
            local.position -= new Vector2(group.position.x, group.position.z);
            int rings = solid ? 16 : 6;
            for (int ring = 0; ring <= rings; ring++)
            {
                int steps = ring == 0 ? 1 : 24;
                for (int i = 0; i < steps; i++)
                {
                    float angle = 2f * Mathf.PI * i / steps;
                    Vector2 p = target + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * (ring * 0.5f);
                    Rect area = local; area.position += p;
                    if (p.y < minZ || p.y > maxZ || area.xMin < North.xMin || area.xMax > North.xMax || area.yMin < North.yMin || area.yMax > North.yMax) continue;
                    if (DistanceSquared(area, BridgeExit) == 0f || DistanceSquared(area, GateApproach) == 0f) continue;
                    if (solid && TooClose(area, spawns, SpawnGap)) continue;
                    if (TooClose(area, grove, solid ? GroveGap : 0.2f) || TooClose(area, solids, solid ? CartGap : 0.2f) || TooClose(area, mud, 0.2f)) continue;
                    if (!Physics.Raycast(new Vector3(p.x, 20, p.y), Vector3.down, out var ground, 50, groundMask, QueryTriggerInteraction.Ignore)) continue;
                    group.position = new Vector3(p.x, ground.point.y, p.y);
                    (solid ? solids : mud).Add(area);
                    Debug.Log($"[21A] {group.name} XZ=({p.x:F2}, {p.y:F2})" + (ring == 0 ? "" : $" — digeser dari ({target.x}, {target.y})"));
                    return true;
                }
            }
            return false;
        }
    }

    private static Rect XZ(Bounds b) => Rect.MinMaxRect(b.min.x, b.min.z, b.max.x, b.max.z);
    private static float DistanceSquared(Rect a, Rect b)
    {
        float x = Mathf.Max(0f, Mathf.Max(a.xMin - b.xMax, b.xMin - a.xMax));
        float z = Mathf.Max(0f, Mathf.Max(a.yMin - b.yMax, b.yMin - a.yMax));
        return x * x + z * z;
    }
    private static bool TooClose(Rect area, List<Rect> others, float gap)
    {
        foreach (Rect other in others) if (DistanceSquared(area, other) < gap * gap) return true;
        return false;
    }

    private static Bounds FootprintBounds(Transform group)
    {
        Bounds b = new Bounds(group.position, Vector3.zero);
        foreach (var r in group.GetComponentsInChildren<Renderer>(true)) b.Encapsulate(r.bounds);
        foreach (var c in group.GetComponentsInChildren<Collider>()) if (c.enabled) b.Encapsulate(c.bounds);
        return b;
    }

    private static void MakeObstacle(Transform g, Shape shape, Palette m)
    {
        switch (shape)
        {
            case Shape.RiverRocks:
                Model(g, Nature + "rock_largeC.fbx", m.Rock, new Vector3(-0.5f, 0, 0), new Vector3(2.5f, 1.25f, 1.85f), 12);
                Model(g, Nature + "rock_largeA.fbx", m.LightRock, new Vector3(0.94f, 0, 0.16f), new Vector3(1.35f, 0.75f, 1.15f), -18);
                Model(g, Nature + "plant_bush.fbx", m.Leaf, new Vector3(0.52f, 0, -0.6f), new Vector3(1.2f, 0.9f, 1.05f), 20);
                break;
            case Shape.FallenLog:
                Model(g, Nature + "log_large.fbx", m.Bark, Vector3.zero, new Vector3(4.6f, 0.78f, 0.83f), 0, true);
                Model(g, Nature + "log.fbx", m.Bark, new Vector3(1.05f, 0.24f, 0.28f), new Vector3(1.45f, 0.24f, 0.26f), -34, true);
                Model(g, Nature + "plant_bushSmall.fbx", m.Leaf, new Vector3(-0.72f, 0.63f, 0.02f), new Vector3(0.96f, 0.2f, 0.48f), 8);
                break;
            case Shape.GardenFence:
                Model(g, Nature + "fence_planksDouble.fbx", m.Wood, Vector3.zero, new Vector3(6.6f, 1.3f, 0.38f), 0, true);
                Model(g, Nature + "plant_bushSmall.fbx", m.Leaf, new Vector3(-3.1f, 0, 0.18f), new Vector3(1.1f, 0.72f, 0.92f), 16);
                Model(g, Nature + "rock_smallC.fbx", m.LightRock, new Vector3(3.22f, 0, -0.18f), new Vector3(0.88f, 0.48f, 0.7f), 9);
                break;
            case Shape.GateFlank:
                Model(g, Nature + "rock_largeB.fbx", m.Rock, new Vector3(-0.78f, 0, 0.15f), new Vector3(2f, 1.12f, 1.5f), -12);
                Model(g, Crate, m.Wood, new Vector3(0.83f, 0, 0.14f), new Vector3(1.05f, 0.94f, 1.05f), 14);
                Model(g, Nature + "plant_bush.fbx", m.Leaf, new Vector3(0.15f, 0, -0.63f), new Vector3(1.26f, 0.85f, 0.96f), -20);
                break;
        }
    }

    private static void MakePuddle(Transform g, float r, Palette m)
    {
        Disc(g, "Tepi_Basah", m.Rim, new Vector3(0, 0.015f, 0), 2.1f*r, 1.94f*r, 0);
        Disc(g, "Air_Lumpur", m.Mud, new Vector3(-0.08f*r, 0.028f, 0), 1.83f*r, 1.73f*r, -8);
        Disc(g, "Air_Lumpur_Samping", m.Mud, new Vector3(0.46f*r, 0.032f, 0.13f*r), 1.22f*r, 1.1f*r, 34);
        Model(g, Nature + "rock_smallFlatA.fbx", m.LightRock, new Vector3(-0.88f*r, 0.03f, -0.32f*r), new Vector3(0.36f, 0.13f, 0.29f), 22);
        Model(g, Nature + "rock_smallC.fbx", m.Rock, new Vector3(0.68f*r, 0.03f, 0.69f*r), new Vector3(0.23f, 0.16f, 0.2f), 5);
        Model(g, Nature + "grass.fbx", m.Leaf, new Vector3(0.5f*r, 0.02f, 0.82f*r), new Vector3(0.42f, 0.34f, 0.32f), -15);
        var trigger = g.gameObject.AddComponent<SphereCollider>();
        trigger.isTrigger = true; trigger.center = Vector3.up * 0.2f; trigger.radius = r;
        g.gameObject.AddComponent<MudPuddleHazard>();
    }

    private static void Disc(Transform g, string name, Material mat, Vector3 offset, float width, float depth, float yaw)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        go.name = name; go.layer = IgnoreRaycast;
        Object.DestroyImmediate(go.GetComponent<Collider>());
        go.transform.SetParent(g, false);
        go.transform.localPosition = offset; go.transform.localScale = new Vector3(width, 0.025f, depth);
        go.transform.localRotation = Quaternion.Euler(0, yaw, 0);
        var renderer = go.GetComponent<Renderer>(); renderer.sharedMaterial = mat;
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
    }

    // Fit in the neutral group's coordinate space before yaw/placement. Imported FBXs have different pivots and units.
    private static void Model(Transform group, string path, Material mat, Vector3 offset, Vector3 size, float yaw, bool lengthwise = false)
    {
        Transform pivot = Child(group, Path.GetFileNameWithoutExtension(path), group.gameObject.layer);
        var model = (GameObject)PrefabUtility.InstantiatePrefab(Asset<GameObject>(path), pivot);
        var t = model.transform; t.localPosition = Vector3.zero;
        foreach (var c in model.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
        foreach (var node in model.GetComponentsInChildren<Transform>(true))
        {
            node.gameObject.layer = group.gameObject.layer;
            PrefabUtility.RecordPrefabInstancePropertyModifications(node.gameObject);
        }
        var renderers = model.GetComponentsInChildren<Renderer>();
        if (renderers.Length == 0) throw new InvalidOperationException("[21A] Mesh kosong: " + path);
        Bounds Measure()
        {
            var b = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++) b.Encapsulate(renderers[i].bounds);
            return b;
        }
        var bounds = Measure();
        if (lengthwise)
        {
            Vector3 s = bounds.size;
            if (s.y > s.x && s.y > s.z) t.localRotation = Quaternion.Euler(0, 0, 90) * t.localRotation;
            else if (s.z > s.x) t.localRotation = Quaternion.Euler(0, 90, 0) * t.localRotation;
            bounds = Measure();
        }
        t.position += pivot.position - new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);
        PrefabUtility.RecordPrefabInstancePropertyModifications(t);
        float Fit(float wanted, float measured) => measured > 0.00001f ? wanted / measured : 1f;
        pivot.localScale = new Vector3(Fit(size.x, bounds.size.x), Fit(size.y, bounds.size.y), Fit(size.z, bounds.size.z));
        pivot.localRotation = Quaternion.Euler(0, yaw, 0); pivot.localPosition = offset;
        foreach (var renderer in renderers)
        {
            var slots = renderer.sharedMaterials; Array.Fill(slots, mat); renderer.sharedMaterials = slots;
            PrefabUtility.RecordPrefabInstancePropertyModifications(renderer);
        }
    }

    private static Transform Child(Transform parent, string name, int layer)
    {
        var go = new GameObject(name) { layer = layer };
        go.transform.SetParent(parent, false); return go.transform;
    }

    private sealed class Palette
    {
        public readonly Material Rock = Asset<Material>(EnvMaterial + "RiverRock.mat"), LightRock = Asset<Material>(EnvMaterial + "RiverRockLight.mat");
        public readonly Material Wood = Asset<Material>(EnvMaterial + "WoodLight.mat"), Bark = Asset<Material>(EnvMaterial + "WoodDark.mat");
        public readonly Material Leaf = Asset<Material>(EnvMaterial + "GrassDeep.mat");
        public readonly Material Mud = MudMaterial("Mat_Zona2_MudPuddle", new Color32(0x3B, 0x28, 0x18, 255), 0.72f);
        public readonly Material Rim = MudMaterial("Mat_Zona2_MudRim", new Color32(0x5A, 0x40, 0x28, 255), 0.25f);
    }

    private static T Asset<T>(string path) where T : Object => AssetDatabase.LoadAssetAtPath<T>(path)
        ?? throw new FileNotFoundException("[21A] Aset tidak ditemukan: " + path);

    private static Material MudMaterial(string name, Color color, float smoothness)
    {
        string path = $"{MudFolder}/{name}.mat";
        var shader = Shader.Find("Universal Render Pipeline/Lit");
        if (!shader) throw new InvalidOperationException("[21A] Shader URP Lit tidak tersedia.");
        if (!AssetDatabase.IsValidFolder(MudFolder)) AssetDatabase.CreateFolder("Assets/Materials", "Custom_Zona2");
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
        {
            if (File.Exists(path)) throw new IOException("[21A] Path material sudah ditempati: " + path);
            mat = new Material(shader) { name = name };
            AssetDatabase.CreateAsset(mat, path);
        }
        mat.shader = shader; mat.SetColor("_BaseColor", color); mat.SetFloat("_Smoothness", smoothness);
        EditorUtility.SetDirty(mat); AssetDatabase.SaveAssetIfDirty(mat);
        return mat;
    }
}
