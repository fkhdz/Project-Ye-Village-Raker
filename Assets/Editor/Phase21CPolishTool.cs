using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

public static class Phase21CPolishTool
{
    private const string PrefabPath = "Assets/Prefabs/Zona3_BalaiDesa.prefab";
    private const string ScenePath = "Assets/Scenes/Level3_Zona3_BalaiDesa.unity";
    private const string MaterialFolder = "Assets/Materials/Custom_Zona3";
    private const string BinGroup = "TrashBins_Zona3";
    private const string VisualName = "BinVisual_P21C";

    [MenuItem("YeVillage/21C - Polish Level 3 Trash Bins")]
    public static void Apply()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            Debug.LogWarning("[21C] Keluar dari Play Mode terlebih dahulu.");
            return;
        }
        if (PrefabStageUtility.GetCurrentPrefabStage() != null)
        {
            Debug.LogWarning("[21C] Tutup Prefab Mode sebelum memoles tong Level 3.");
            return;
        }
        for (int i = 0; i < SceneManager.sceneCount; i++)
        {
            Scene open = SceneManager.GetSceneAt(i);
            if (open.isDirty || string.IsNullOrEmpty(open.path))
            {
                Debug.LogWarning("[21C] Simpan scene yang terbuka terlebih dahulu.");
                return;
            }
        }

        SceneSetup[] previous = EditorSceneManager.GetSceneManagerSetup();
        try
        {
            PolishPrefab();
            bool sceneChanged = CheckLevel3();
            Debug.Log("[21C] Tiga tong dipoles pada prefab. " + (sceneChanged
                ? "Override renderer Level 3 dikoreksi dan scene disimpan."
                : "Level 3 sudah mewarisi renderer prefab."));
        }
        finally { EditorSceneManager.RestoreSceneManagerSetup(previous); }
    }

    private static void PolishPrefab()
    {
        GameObject root = PrefabUtility.LoadPrefabContents(PrefabPath);
        try
        {
            var bins = FindBins(root);
            var materials = new Palette();
            foreach (TrashBin bin in bins) BuildVisual(root.transform, bin, materials);
            PrefabUtility.SaveAsPrefabAsset(root, PrefabPath, out bool saved);
            if (!saved) throw new IOException("[21C] Gagal menyimpan " + PrefabPath);
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
    }

    // Phase19C identifies the bins by component under TrashBins_Zona3, not by a display name or sibling index.
    private static TrashBin[] FindBins(GameObject root)
    {
        var group = root.GetComponentsInChildren<Transform>(true).SingleOrDefault(t => t.name == BinGroup);
        if (group == null) throw new InvalidOperationException("[21C] Tidak ditemukan " + BinGroup + " pada " + root.name);
        var bins = group.GetComponentsInChildren<TrashBin>(true);
        if (bins.Length != 3 || !bins.Any(b => b.acceptedTrashTag == "Organik") ||
            !bins.Any(b => b.acceptedTrashTag == "Anorganik") || !bins.Any(b => b.acceptedTrashTag == "B3"))
            throw new InvalidOperationException("[21C] Diperlukan tepat satu tong Organik, Anorganik, dan B3.");
        return bins;
    }

    private static void BuildVisual(Transform plaza, TrashBin bin, Palette palette)
    {
        Transform parent = bin.transform;
        Vector3 scale = parent.lossyScale;
        if (Mathf.Abs(scale.x) < .0001f || Mathf.Abs(scale.y) < .0001f || Mathf.Abs(scale.z) < .0001f)
            throw new InvalidOperationException("[21C] Skala root tong nol: " + parent.name);
        for (int i = parent.childCount - 1; i >= 0; i--)
        {
            Transform child = parent.GetChild(i);
            if (child.name == VisualName) Object.DestroyImmediate(child.gameObject);
        }
        if (bin.TryGetComponent<MeshRenderer>(out var cylinder) && cylinder.enabled)
        {
            cylinder.enabled = false;
            if (PrefabUtility.IsPartOfPrefabInstance(cylinder)) PrefabUtility.RecordPrefabInstancePropertyModifications(cylinder);
        }

        var visual = new GameObject(VisualName).transform;
        Attach(visual, parent);
        // Cancel the inherited scale before rotating any meshes. The old cylinder's pivot need not be on the ground.
        visual.localScale = new Vector3(1f / scale.x, 1f / scale.y, 1f / scale.z);
        Vector3 foot = plaza.InverseTransformPoint(parent.position);
        foot.y = 0f;
        visual.position = plaza.TransformPoint(foot);
        // The player approaches from plaza -Z, regardless of the individual bin's yaw.
        Quaternion facing = Quaternion.Inverse(visual.rotation) * plaza.rotation;
        Material body = bin.acceptedTrashTag == "Organik" ? palette.organic :
                        bin.acceptedTrashTag == "Anorganik" ? palette.inorganic : palette.b3;

        Ring("BasePlinth", .05f, .76f, .10f, palette.frame);
        Ring("BodyCore", .46f, .66f, .72f, body);
        Ring("LowerBand", .18f, .70f, .05f, palette.frame);
        Ring("UpperBand", .775f, .70f, .05f, palette.frame);
        Ring("LidHood", .84f, .76f, .07f, palette.frame);
        Ring("LidCollar", .91f, .68f, .09f, body);
        Ring("LidTrim", .88f, .73f, .02f, palette.trim);
        Part("LidCap", PrimitiveType.Sphere, Vector3.up * .98f, new Vector3(.70f, .24f, .70f), body);
        Part("DisposalSlot", PrimitiveType.Cube, new Vector3(0, .665f, -.304f), new Vector3(.30f, .105f, .085f), palette.slot);
        Part("SlotLip", PrimitiveType.Cube, new Vector3(0, .728f, -.32f), new Vector3(.33f, .025f, .10f), palette.frame);
        Part("FrontBadge", PrimitiveType.Cube, new Vector3(0, .435f, -.31f), new Vector3(.19f, .14f, .06f), palette.trim);
        if (visual.GetComponentInChildren<Collider>(true) != null)
            throw new InvalidOperationException("[21C] Collider tidak boleh menjadi bagian " + VisualName);

        void Ring(string name, float y, float diameter, float height, Material mat)
        {
            // Unity's unit cylinder is 1 m wide and 2 m tall.
            Part(name, PrimitiveType.Cylinder, Vector3.up * y, new Vector3(diameter, height * .5f, diameter), mat);
        }
        void Part(string name, PrimitiveType type, Vector3 offset, Vector3 size, Material mat)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            Object.DestroyImmediate(go.GetComponent<Collider>());
            Attach(go.transform, visual);
            go.transform.SetLocalPositionAndRotation(facing * offset, facing);
            go.transform.localScale = size;
            go.GetComponent<MeshRenderer>().sharedMaterial = mat;
        }
    }

    private static void Attach(Transform child, Transform parent)
    {
        if (child.gameObject.scene != parent.gameObject.scene)
            SceneManager.MoveGameObjectToScene(child.gameObject, parent.gameObject.scene);
        child.SetParent(parent, false);
    }

    private static bool CheckLevel3()
    {
        Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var asset = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        var instances = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Transform>(true))
            .Where(t => PrefabUtility.IsAnyPrefabInstanceRoot(t.gameObject) && PrefabUtility.GetCorrespondingObjectFromSource(t.gameObject) == asset)
            .ToArray();
        if (instances.Length == 0) throw new InvalidOperationException("[21C] Instance Zona3_BalaiDesa tidak ditemukan di Level 3.");
        bool changed = false;
        try
        {
            foreach (var instance in instances) foreach (var bin in FindBins(instance.gameObject))
            {
                if (bin.TryGetComponent<MeshRenderer>(out var legacy)) changed |= InheritRenderer(legacy, false);
                var visual = bin.transform.Find(VisualName);
                if (visual == null) throw new InvalidOperationException("[21C] Visual prefab tidak diwarisi oleh " + bin.name);
                foreach (var mesh in visual.GetComponentsInChildren<MeshRenderer>(true)) changed |= InheritRenderer(mesh, true);
            }
            if (changed)
            {
                EditorSceneManager.MarkSceneDirty(scene);
                if (!EditorSceneManager.SaveScene(scene)) throw new IOException("[21C] Gagal menyimpan " + ScenePath);
            }
            return changed;
        }
        catch
        {
            // Do not leave a partially corrected instance in a previously clean scene.
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            throw;
        }
    }

    private static bool InheritRenderer(MeshRenderer renderer, bool checkMaterials)
    {
        var source = PrefabUtility.GetCorrespondingObjectFromSourceAtPath(renderer, PrefabPath);
        if (source == null)
        {
            // A scene-added cylinder has no prefab property to revert. Hide only its renderer.
            if (checkMaterials || !renderer.enabled || !PrefabUtility.IsAddedComponentOverride(renderer)) return false;
            renderer.enabled = false;
            EditorUtility.SetDirty(renderer);
            return true;
        }
        bool enabledDiffers = renderer.enabled != source.enabled;
        bool materialDiffers = checkMaterials && !renderer.sharedMaterials.SequenceEqual(source.sharedMaterials);
        if (!enabledDiffers && !materialDiffers) return false;

        // Revert just the conflicting renderer properties, never all overrides on the bin/instance.
        using (var so = new SerializedObject(renderer))
        {
            if (enabledDiffers) PrefabUtility.RevertPropertyOverride(so.FindProperty("m_Enabled"), InteractionMode.AutomatedAction);
            if (materialDiffers)
            {
                so.Update();
                PrefabUtility.RevertPropertyOverride(so.FindProperty("m_Materials"), InteractionMode.AutomatedAction);
            }
        }
        if (renderer.enabled != source.enabled || (materialDiffers && !renderer.sharedMaterials.SequenceEqual(source.sharedMaterials)))
            throw new InvalidOperationException("[21C] Override renderer belum teratasi: " + renderer.name);
        return true;
    }

    private sealed class Palette
    {
        public readonly Material frame, slot, organic, inorganic, b3, trim;

        public Palette()
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (!shader) throw new InvalidOperationException("[21C] Shader URP Lit tidak tersedia.");
            if (!AssetDatabase.IsValidFolder(MaterialFolder)) AssetDatabase.CreateFolder("Assets/Materials", "Custom_Zona3");
            frame = Load("DarkFrame", new Color32(0x2F, 0x2A, 0x26, 255), .30f);
            slot = Load("SlotDark", new Color32(0x12, 0x10, 0x0E, 255), .10f);
            organic = Load("Organik", new Color32(0x2E, 0x8B, 0x47, 255), .35f);
            inorganic = Load("Anorganik", new Color32(0xDF, 0xA8, 0x22, 255), .35f);
            b3 = Load("B3", new Color32(0xC6, 0x35, 0x2B, 255), .35f);
            trim = Load("AccentTrim", new Color32(0xD8, 0xC8, 0x9E, 255), .45f, .35f);

            Material Load(string suffix, Color color, float smoothness, float metallic = 0f)
            {
                string name = "Mat_Bin3_" + suffix, path = MaterialFolder + "/" + name + ".mat";
                var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (mat == null)
                {
                    if (File.Exists(path)) throw new IOException("[21C] Path material sudah ditempati: " + path);
                    mat = new Material(shader) { name = name };
                    AssetDatabase.CreateAsset(mat, path);
                }
                mat.shader = shader;
                mat.SetColor("_BaseColor", color);
                mat.SetFloat("_Smoothness", smoothness);
                mat.SetFloat("_Metallic", metallic);
                EditorUtility.SetDirty(mat);
                AssetDatabase.SaveAssetIfDirty(mat);
                return mat;
            }
        }
    }
}
