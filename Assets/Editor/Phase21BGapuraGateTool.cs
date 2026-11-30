using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

public static class Phase21BGapuraGateTool
{
    private const string Level1 = "Assets/Scenes/Level1_Zona1_Pinggiran.unity";
    private const string Level2 = "Assets/Scenes/Level2_Zona2_Pinggiran.unity";
    private const string Container = "Gapura_Visual_P21B";
    private const string MaterialFolder = "Assets/Materials/Custom_Gapura";
    private const int Obstacle = 9;
    private const float PillarX = 3.85f, PassageWidth = 6.8f, BlockerWidth = 7.2f;
    private const float BoardY = 3.72f, JointOverlap = 0.35f;

    [MenuItem("YeVillage/21B - Upgrade Zone Gates to Village Gapura")]
    public static void Apply()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) { Debug.LogWarning("[21B] Keluar dari Play Mode terlebih dahulu."); return; }
        for (int i = 0; i < SceneManager.sceneCount; i++)
        {
            Scene open = SceneManager.GetSceneAt(i);
            if (open.isDirty || string.IsNullOrEmpty(open.path)) { Debug.LogWarning("[21B] Simpan scene yang terbuka terlebih dahulu."); return; }
        }
        if (LayerMask.NameToLayer("Obstacle") != Obstacle) throw new InvalidOperationException("[21B] Layer 9 harus Obstacle.");

        var previous = EditorSceneManager.GetSceneManagerSetup();
        try
        {
            var materials = new Palette();
            Upgrade(Level1, "Gate_Zone1_To_Zone2", "Exit_To_Zona2", false, materials);
            Upgrade(Level2, "Gate_Zone2_To_Zone3", "Exit_To_Zona3", true, materials);
        }
        finally { EditorSceneManager.RestoreSceneManagerSetup(previous); }
    }

    private static void Upgrade(string path, string gateName, string exitName, bool river, Palette m)
    {
        Scene scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
        try
        {
            var gate = Find(scene, gateName).GetComponent<ZoneGate>();
            if (!gate || !gate.barrier || gate.barrier.transform.parent != gate.transform)
                throw new InvalidOperationException("[21B] ZoneGate dan Barrier langsung di bawah " + gateName + " diperlukan.");
            ValidateSign(gate.lockedSign);
            ValidateSign(gate.unlockedSign);
            var barrier = gate.barrier.transform;
            var visuals = gate.GetComponent<ZoneGateVisuals>();

            // The two signs belong to ZoneGate. Preserve their IDs and TMP bindings across rebuilds.
            gate.lockedSign.transform.SetParent(gate.transform, true);
            gate.unlockedSign.transform.SetParent(gate.transform, true);
            foreach (var old in gate.transform.Cast<Transform>().Where(t => t.name == Container).ToArray())
                Object.DestroyImmediate(old.gameObject);

            Transform art = Group(gate.transform, Container);
            float exitZ = gate.transform.InverseTransformPoint(Find(scene, exitName).position).z;
            if (Mathf.Abs(exitZ) < 0.01f) throw new InvalidOperationException("[21B] Arah keluar gerbang tidak dapat ditentukan.");
            if (exitZ < 0f) art.localRotation = Quaternion.Euler(0, 180, 0);
            art.localScale = UnitScale(art.localToWorldMatrix);
            float span = MeasureOpening(art, barrier);
            if (span <= 0f) throw new InvalidOperationException("[21B] Lebar bukaan gerbang harus positif: " + gateName);
            if (visuals && visuals.OriginalGapWidth > 0 && Mathf.Abs(span - BlockerWidth) < 0.01f) span = visuals.OriginalGapWidth;
            // +Z of the new art points towards the exit. Gate, trigger and portal keep their poses.
            Transform frame = Group(art, "Gapura_Frame");
            BuildTimbers(frame, m);
            Transform anchor = BuildSignboard(frame, m, out Renderer accent);
            var glass = new Renderer[2]; var lights = new Light[2];
            for (int i = 0; i < 2; i++) BuildLantern(frame, i == 0 ? -1 : 1, m, out glass[i], out lights[i]);
            BuildWings(scene, frame, river, span, m);
            Transform doors = Group(art, "Gapura_Doors");
            Transform left = BuildLeaf(doors, -1, m), right = BuildLeaf(doors, 1, m);
            BoxCollider blocker = ConfigureBlocker(art, barrier);

            if (!visuals) visuals = gate.gameObject.AddComponent<ZoneGateVisuals>();
            var so = new SerializedObject(visuals);
            so.FindProperty("leftDoorPivot").objectReferenceValue = left;
            so.FindProperty("rightDoorPivot").objectReferenceValue = right;
            SetArray(so.FindProperty("lanternGlassRenderers"), glass);
            SetArray(so.FindProperty("lanternLights"), lights);
            so.FindProperty("signboardAccentRenderer").objectReferenceValue = accent;
            so.FindProperty("bannerAnchor").objectReferenceValue = anchor;
            so.FindProperty("openAngle").floatValue = 88f;
            so.FindProperty("openDuration").floatValue = 0.85f;
            so.FindProperty("originalGapWidth").floatValue = span;
            so.ApplyModifiedPropertiesWithoutUndo();
            var gateData = new SerializedObject(gate);
            gateData.FindProperty("gateVisuals").objectReferenceValue = visuals;
            gateData.ApplyModifiedPropertiesWithoutUndo();
            visuals.MountBanner(gate.lockedSign);
            visuals.MountBanner(gate.unlockedSign);

            if (doors.GetComponentsInChildren<Collider>(true).Length != 0 || art.parent != barrier.parent ||
                gate.lockedSign.transform.parent != anchor || gate.unlockedSign.transform.parent != anchor ||
                Mathf.Abs(BoxBounds(art, blocker).size.x - BlockerWidth) > 0.01f)
                throw new InvalidOperationException("[21B] Susunan pintu, banner atau collider tidak valid: " + gateName);
            EditorUtility.SetDirty(visuals); EditorUtility.SetDirty(gate);
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new IOException("[21B] Gagal menyimpan " + path);
            Debug.Log($"[21B] {gateName}: bukaan lama {span:F2} m, lintasan gerobak {PassageWidth:F1} m, 2 pintu dan 2 lentera terpasang.");
        }
        catch
        {
            // Input scenes were clean. Discard any incomplete construction, including on the active scene.
            EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
            throw;
        }
    }

    private static Transform Find(Scene scene, string name)
    {
        var found = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Transform>(true))
            .SingleOrDefault(t => t.name == name && t.gameObject.activeInHierarchy);
        if (!found) throw new InvalidOperationException($"[21B] {name} tidak ditemukan di {scene.name}.");
        return found;
    }

    private static void ValidateSign(GameObject sign)
    {
        if (!sign || !sign.TryGetComponent<Canvas>(out var canvas) || canvas.renderMode != RenderMode.WorldSpace)
            throw new InvalidOperationException("[21B] Kedua banner World Space milik ZoneGate harus terhubung.");
    }

    private static void SetArray(SerializedProperty property, Object[] values)
    {
        property.arraySize = values.Length;
        for (int i = 0; i < values.Length; i++) property.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
    }

    private static Bounds InSpace(Transform space, Transform source, Bounds local)
    {
        Matrix4x4 matrix = space.worldToLocalMatrix * source.localToWorldMatrix;
        var result = new Bounds(matrix.MultiplyPoint3x4(local.center), Vector3.zero);
        for (int i = 0; i < 8; i++)
        {
            var direction = new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1);
            result.Encapsulate(matrix.MultiplyPoint3x4(local.center + Vector3.Scale(direction, local.extents)));
        }
        return result;
    }
    private static Bounds BoxBounds(Transform space, BoxCollider box) => InSpace(space, box.transform, new Bounds(box.center, box.size));

    private static Vector3 UnitScale(Matrix4x4 basis)
    {
        float x = basis.MultiplyVector(Vector3.right).magnitude;
        float y = basis.MultiplyVector(Vector3.up).magnitude;
        float z = basis.MultiplyVector(Vector3.forward).magnitude;
        if (Mathf.Min(x, Mathf.Min(y, z)) < 0.00001f) throw new InvalidOperationException("[21B] Skala gerbang tidak valid.");
        return new Vector3(1f / x, 1f / y, 1f / z);
    }

    private static float MeasureOpening(Transform gate, Transform barrier)
    {
        var primary = barrier.Find("SolidCollider");
        if (primary && primary.TryGetComponent<BoxCollider>(out var box)) return BoxBounds(gate, box).size.x;
        // Older gates have a collider on the scaled Barrier itself, or separate pieces of timber.
        var parts = barrier.GetComponentsInChildren<BoxCollider>(true).Where(c => c.enabled && !c.isTrigger).Select(c => BoxBounds(gate,c)).ToArray();
        if (parts.Length == 0) parts = barrier.GetComponentsInChildren<MeshFilter>(true).Where(f => f.sharedMesh)
            .Select(f => InSpace(gate, f.transform, f.sharedMesh.bounds)).ToArray();
        if (parts.Length == 0) throw new InvalidOperationException("[21B] Lebar Barrier lama tidak dapat diukur.");
        var extent = parts[0];
        for (int i = 1; i < parts.Length; i++) extent.Encapsulate(parts[i]);
        return extent.size.x;
    }

    private static BoxCollider ConfigureBlocker(Transform art, Transform barrier)
    {
        foreach (var r in barrier.GetComponentsInChildren<Renderer>(true)) r.enabled = false;
        Transform solid = barrier.Find("SolidCollider");
        if (!solid) solid = Group(barrier, "SolidCollider");
        if (!solid.TryGetComponent<BoxCollider>(out var box)) box = solid.gameObject.AddComponent<BoxCollider>();
        foreach (var other in barrier.GetComponentsInChildren<Collider>(true)) if (other != box) other.enabled = false;
        solid.gameObject.layer = Obstacle;
        solid.SetPositionAndRotation(art.TransformPoint(new Vector3(0, 1.4f, 0)), art.rotation);
        solid.localScale = Vector3.one;
        solid.localScale = UnitScale(art.worldToLocalMatrix * solid.localToWorldMatrix);
        box.center = Vector3.zero; box.size = new Vector3(BlockerWidth, 2.8f, 0.6f);
        box.isTrigger = false; box.enabled = true;
        solid.gameObject.SetActive(true);
        return box;
    }

    private static void BuildTimbers(Transform frame, Palette m)
    {
        foreach (int side in new[] { -1, 1 })
        {
            string hand = Hand(side);
            Vector3 foot = new Vector3(side * PillarX, 0, 0);
            var plinth = Group(frame, "PillarBase_" + hand, foot);
            // Step the extra stone thickness outwards; the inner edges keep the 6.8 m passage.
            Part(plinth, "LowerStone", new Vector3(side*.125f,.225f,0), new Vector3(1.15f,.45f,1.15f), m.stone);
            Part(plinth, "UpperStone", new Vector3(side*.025f,.625f,0), new Vector3(.95f,.35f,.95f), m.stone);
            var post = Group(frame, "PillarMain_" + hand, foot);
            Part(post, "TeakPost", new Vector3(0,2.675f,0), new Vector3(.65f,3.85f,.65f), m.dark);
            foreach (float y in new[] { .86f, 3.98f })
            {
                Part(post, "Collar", Vector3.up*y, new Vector3(.83f,.18f,.83f), m.wood);
                Part(post, "BrassBand", Vector3.up*(y+.045f), new Vector3(.85f,.045f,.85f), m.gold);
            }
            SolidBox(post, Vector3.up*2.30f, new Vector3(2*PillarX-PassageWidth,4.60f,.95f));
            Strut(frame, "Brace_" + hand, foot + new Vector3(0,3.24f,0), foot + new Vector3(-side*1.05f,4.29f,0), .22f,.34f,m.dark);
            Part(frame, "RoofSupport_" + hand, foot+Vector3.up*5.08f, new Vector3(.38f,.72f,.42f), m.dark);
        }
        Part(frame,"MainBeam",Vector3.up*4.30f,new Vector3(9.2f,.42f,.58f),m.dark);
        Part(frame,"UpperBeam",Vector3.up*4.70f,new Vector3(9.65f,.32f,.82f),m.wood);
        foreach (int slope in new[] { -1, 1 })
        {
            var panel = Part(frame, slope < 0 ? "Roof_Lower" : "Roof_Upper", new Vector3(0,5.32f,slope*.60f),new Vector3(10.2f,.15f,1.32f),m.tile);
            panel.localRotation = Quaternion.Euler(slope*20f,0,0);
            Part(frame,"EaveTrim", new Vector3(0,5.08f,slope*1.20f), new Vector3(10.28f,.14f,.15f),m.dark);
        }
        Part(frame,"Roof_Ridge",Vector3.up*5.55f,new Vector3(10.32f,.18f,.27f),m.tile);
        var crest = Part(frame,"Crest",Vector3.up*5.69f,new Vector3(.25f,.25f,.22f),m.gold);
        crest.localRotation = Quaternion.Euler(0,0,45);
    }

    private static Transform BuildSignboard(Transform frame, Palette m, out Renderer accent)
    {
        var sign = Group(frame, "Signboard_Frame", new Vector3(0,BoardY,.06f));
        Part(sign,"CarvedBoard",Vector3.zero,new Vector3(6.2f,.95f,.16f),m.dark);
        foreach (int side in new[] { -1, 1 })
        {
            Part(sign,"HorizontalTrim",new Vector3(0,side*.445f,-.084f),new Vector3(6.2f,.06f,.035f),m.gold);
            Part(sign,"VerticalTrim",new Vector3(side*3.07f,0,-.084f),new Vector3(.06f,.87f,.035f),m.gold);
            Part(sign,"Hanger",new Vector3(side*2.42f,.53f,0),new Vector3(.12f,.33f,.14f),m.gold);
        }
        accent = Part(sign,"StatusInlay",new Vector3(0,-.405f,-.103f),new Vector3(.92f,.05f,.03f),m.gold).GetComponent<Renderer>();
        // Board face is at gate Z=-0.02: the text sits another 0.08 m towards the approaching player.
        return Group(sign,"BannerAnchor",new Vector3(0,0,-.16f));
    }

    private static void BuildLantern(Transform frame, int side, Palette m, out Renderer glass, out Light lamp)
    {
        var lantern = Group(frame,"Lantern_"+Hand(side),new Vector3(side*PillarX,3.15f,-.65f));
        Part(lantern,"Arm",new Vector3(0,.68f,.25f),new Vector3(.15f,.15f,.95f),m.dark);
        Part(lantern,"Chain",Vector3.up*.48f,new Vector3(.055f,.32f,.055f),m.gold);
        Part(lantern,"Cap",Vector3.up*.30f,new Vector3(.54f,.14f,.54f),m.dark);
        Part(lantern,"BrassLid",Vector3.up*.23f,new Vector3(.47f,.055f,.47f),m.gold);
        Part(lantern,"Base",Vector3.down*.27f,new Vector3(.49f,.11f,.49f),m.gold);
        foreach (int x in new[] {-1,1}) foreach (int z in new[] {-1,1})
            Part(lantern,"Rib",new Vector3(x*.205f,0,z*.205f),new Vector3(.043f,.50f,.043f),m.gold);
        glass = Part(lantern,"LanternGlass",Vector3.zero,new Vector3(.42f,.50f,.42f),m.glass,PrimitiveType.Sphere).GetComponent<Renderer>();
        lamp = Group(lantern,"PointLight",Vector3.back*.08f).gameObject.AddComponent<Light>();
        lamp.type = LightType.Point; lamp.shadows = LightShadows.None; lamp.renderMode = LightRenderMode.Auto;
        lamp.color = new Color32(255,204,51,255); lamp.range = 6f; lamp.intensity = 2.6f;
    }

    private static void BuildWings(Scene scene, Transform frame, bool river, float originalWidth, Palette m)
    {
        Bounds Neighbour(string name)
        {
            Transform support = Find(scene, name);
            Transform solid = river ? support.Find("SolidCollider") : support;
            if (!solid || !solid.TryGetComponent<BoxCollider>(out var c) || !c.enabled || c.isTrigger)
                throw new InvalidOperationException("[21B] Sambungan pagar tidak solid: " + name);
            return BoxBounds(frame, c);
        }
        Bounds a = Neighbour(river ? "NorthGate_SideFence_West" : "Wall_North_Left");
        Bounds b = Neighbour(river ? "NorthGate_SideFence_East" : "Wall_North_Right");
        if (a.center.x > b.center.x) (a,b) = (b,a);
        foreach (int side in new[] {-1,1})
        {
            var wing = Group(frame,"WingFence_"+Hand(side));
            Bounds neighbour = side < 0 ? a : b;
            float innerEdge = side < 0 ? -neighbour.max.x : neighbour.min.x;
            float reach = Mathf.Max(originalWidth*.5f, innerEdge);
            // A narrow corridor needs just a collar at the post; wider openings get a full fence run.
            float end = reach > 4.1f ? reach+JointOverlap : 4.35f;
            var joint = new Vector3(side*end,0,0);
            FenceRun(wing,"CrossRun",new Vector3(side*4.15f,0,0),joint,m);

            // Level 1's north wall can be behind the gate plane. Return the wing into the wall,
            // outside the central passage, instead of leaving a route around its end to the exit.
            float z = Mathf.Clamp(0f, neighbour.min.z, neighbour.max.z);
            if (Mathf.Abs(z) > .2f)
            {
                float inside = Mathf.MoveTowards(z,neighbour.center.z,JointOverlap);
                var tie = new Vector3(Mathf.Clamp(joint.x,neighbour.min.x,neighbour.max.x),0,inside);
                FenceRun(wing,"ReturnToBoundary",joint,tie,m);
            }
            Bounds post = BoxBounds(frame, frame.Find("PillarMain_" + Hand(side) + "/SolidCollider").GetComponent<BoxCollider>());
            var segments = wing.GetComponentsInChildren<BoxCollider>().Select(c => BoxBounds(frame, c)).ToArray();
            if (!segments.Any(s => s.Intersects(post)) || !segments.Any(s => s.Intersects(neighbour)))
                throw new InvalidOperationException("[21B] Pagar sayap belum terhubung ke pilar dan pembatas: " + wing.name);
        }
    }

    private static void FenceRun(Transform wing, string name, Vector3 from, Vector3 to, Palette m)
    {
        Vector3 dir = to-from;
        float length = dir.magnitude;
        var run = Group(wing,name,(from+to)*.5f);
        run.localRotation = Quaternion.LookRotation(Vector3.Cross(dir.normalized,Vector3.up));
        foreach (float y in new[] {.82f,2.12f}) Part(run,"Rail",Vector3.up*y,new Vector3(length,.21f,.30f),m.wood);
        int sections = length < .5f ? 0 : Mathf.CeilToInt(length / 2.8f);
        for (int i=0;i<=sections;i++)
        {
            float x = sections == 0 ? 0f : length * ((float)i / sections - .5f);
            Part(run,"FencePost_"+i,new Vector3(x,1.35f,0),new Vector3(.23f,2.7f,.34f),m.dark);
        }
        SolidBox(run,Vector3.up*1.35f,new Vector3(length,2.7f,.50f));
    }

    private static Transform BuildLeaf(Transform doors, int side, Palette m)
    {
        const float width = 3.42f, baseY = .08f, height = 2.15f, stile = .16f;
        var pivot = Group(doors,"GateLeaf_"+Hand(side)+"_Pivot",new Vector3(side*3.45f,0,0));
        Vector3 At(float x, float y, float z = 0) => new Vector3(-side*x,baseY+y,z);
        foreach (float y in new[]{.09f,height-.09f}) Part(pivot,"Rail",At(width/2,y),new Vector3(width,.18f,.19f),m.dark);
        foreach (float x in new[]{stile/2,width-stile/2}) Part(pivot,"Stile",At(x,height/2),new Vector3(stile,height,.18f),m.dark);
        float pitch = (width-2*stile)/6f;
        for (int i=0;i<6;i++)
            Part(pivot,"Slat_"+(i+1),At(stile+pitch*(i+.5f),height/2),new Vector3(pitch-.055f,height-.30f,.12f),m.wood);
        Strut(pivot,"CrossBrace",At(.16f,.18f,-.10f),At(width-.16f,height-.18f,-.10f),.15f,.08f,m.dark);
        foreach (float y in new[]{.37f,height-.37f}) Part(pivot,"Hinge",At(.22f,y,-.135f),new Vector3(.45f,.13f,.065f),m.gold);
        Part(pivot,"Handle",At(width-.28f,1.05f,-.15f),new Vector3(.09f,.31f,.14f),m.gold);
        if (side < 0) Part(pivot,"MeetingStrip",At(width+.017f,height/2,-.115f),new Vector3(.11f,height,.05f),m.wood);
        return pivot;
    }

    private static string Hand(int side) => side < 0 ? "Left" : "Right";
    private static Transform Group(Transform parent, string name, Vector3 position = default)
    {
        var t = new GameObject(name).transform;
        t.SetParent(parent,false); t.localPosition = position;
        return t;
    }
    private static Transform Part(Transform parent, string name, Vector3 position, Vector3 size, Material mat, PrimitiveType shape = PrimitiveType.Cube)
    {
        var go = GameObject.CreatePrimitive(shape);
        go.name = name; go.transform.SetParent(parent,false);
        go.transform.localPosition = position; go.transform.localScale = size;
        Object.DestroyImmediate(go.GetComponent<Collider>());
        go.GetComponent<Renderer>().sharedMaterial = mat;
        return go.transform;
    }
    private static void Strut(Transform parent, string name, Vector3 a, Vector3 b, float width, float depth, Material mat)
    {
        var t = Part(parent,name,(a+b)*.5f,new Vector3(width,(b-a).magnitude,depth),mat);
        t.localRotation = Quaternion.FromToRotation(Vector3.up,(b-a).normalized);
    }
    private static void SolidBox(Transform parent, Vector3 center, Vector3 size)
    {
        var solid = Group(parent,"SolidCollider").gameObject;
        solid.layer = Obstacle;
        var box = solid.AddComponent<BoxCollider>(); box.center = center; box.size = size; box.isTrigger = false;
    }

    private sealed class Palette
    {
        public readonly Material stone, dark, wood, tile, gold, glass;
        public Palette()
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (!shader) throw new InvalidOperationException("[21B] Shader URP Lit tidak tersedia.");
            if (!AssetDatabase.IsValidFolder(MaterialFolder)) AssetDatabase.CreateFolder("Assets/Materials","Custom_Gapura");
            stone = Make("StoneBase",0x7C766C,.18f);
            dark = Make("DarkWood",0x4A2E1B,.22f);
            wood = Make("LightWood",0x6E472B,.24f);
            tile = Make("RoofTile",0x8F3D27,.28f);
            gold = Make("GoldTrim",0xC9A243,.55f,.65f);
            glass = Make("LanternGlass",0xFFD147,.80f,emissive:true);

            Material Make(string suffix, int rgb, float smoothness, float metallic = 0f, bool emissive = false)
            {
                string name = "Mat_Gapura_" + suffix, path = $"{MaterialFolder}/{name}.mat";
                var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (!mat)
                {
                    if (File.Exists(path)) throw new IOException("[21B] Path material sudah ditempati: " + path);
                    mat = new Material(shader) { name = name };
                    AssetDatabase.CreateAsset(mat,path);
                }
                mat.shader = shader;
                mat.SetColor("_BaseColor",new Color32((byte)(rgb>>16),(byte)((rgb>>8)&255),(byte)(rgb&255),255));
                mat.SetFloat("_Smoothness",smoothness); mat.SetFloat("_Metallic",metallic);
                if (emissive)
                {
                    mat.EnableKeyword("_EMISSION");
                    mat.SetColor("_EmissionColor",(Color)new Color32(255,204,51,255)*2.4f);
                    mat.globalIlluminationFlags &= ~MaterialGlobalIlluminationFlags.EmissiveIsBlack;
                }
                EditorUtility.SetDirty(mat); AssetDatabase.SaveAssetIfDirty(mat);
                return mat;
            }
        }
    }
}
