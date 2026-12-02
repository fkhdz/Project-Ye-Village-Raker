using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Modul 19A: Perbaikan fondasi, dialog &amp; sprite gelembung, Level 1, shared prefabs,
/// serta animasi jalan Kades menggunakan Unity Editor API resmi (tanpa raw edit YAML).
/// </summary>
public static class Phase19AFixTool
{
    private const string DialogueFolder = "Assets/Resources/Dialogue";
    private const string BubbleSpritePath = "Assets/Resources/Dialogue/SP_Bubble.png";
    private const string SuitFbxPath = "Assets/ThirdParty/Quaternius/Characters/Suit.fbx";
    private const string KadesPrefabPath = "Assets/Prefabs/Shared/PF_Player_Kades.prefab";

    private static readonly string[] TongPrefabPaths =
    {
        "Assets/Prefabs/Shared/PF_Tong_Hijau.prefab",
        "Assets/Prefabs/Shared/PF_Tong_Kuning.prefab",
        "Assets/Prefabs/Shared/PF_Tong_Merah.prefab"
    };

    private const string FencePrefabPath = "Assets/ThirdParty/KenneyNatureKit/Models/fence_simple.fbx";
    private const string FencePlanksPrefabPath = "Assets/ThirdParty/KenneyNatureKit/Models/fence_planks.fbx";
    private const string WoodMaterialPath = "Assets/Materials/Ye_Village/M_Wood.mat";

    private const string Level1Path = "Assets/Scenes/Level1_Zona1_Pinggiran.unity";
    private const string Level2Path = "Assets/Scenes/Level2_Zona2_Pinggiran.unity";
    private const string Level3Path = "Assets/Scenes/Level3_Zona3_BalaiDesa.unity";

    private const int DefaultGroundLayer = 8;
    private const int DefaultObstacleLayer = 9;

    [MenuItem("YeVillage/19A - Apply Foundation, Level 1, Prefab & Animation Fixes")]
    public static void ApplyAllFixes()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
        {
            Debug.LogWarning("[Phase19A] Eksekusi dibatalkan oleh pengguna karena scene memiliki perubahan belum tersimpan.");
            return;
        }

        Scene originalScene = SceneManager.GetActiveScene();
        string originalScenePath = originalScene.IsValid() ? originalScene.path : string.Empty;

        try
        {
            FixDialogueAssets();
            FixBubbleSprite();
            ConfigureSuitFbxClips();

            GameObject suitAsset = AssetDatabase.LoadAssetAtPath<GameObject>(SuitFbxPath);
            if (suitAsset == null)
            {
                Debug.LogError("[Phase19A] Gagal memuat Suit.fbx pada path: " + SuitFbxPath);
                return;
            }

            FixKadesPrefab(suitAsset);
            FixTongPrefabs();
            FixLevel1Scene(suitAsset);
            FixLevel2Scene(suitAsset);
            FixLevel3Scene(suitAsset);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[Phase19A] Seluruh perbaikan Modul 19A (Dialog, SP_Bubble, Animasi, Prefab Shared, Level 1, dan rig Level 2/3) berhasil dijalankan.");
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
    // 1. DIALOG ASSETS & SP_BUBBLE SPRITE
    // ================================================================

    private static void FixDialogueAssets()
    {
        UpdateDialogueAsset("Opening",
            Line(DialogueSpeaker.KepalaDesa, "Waduh, kenapa aku dilengserkan seperti ini?"),
            Line(DialogueSpeaker.TetuaDesa, "HAHAHA!"),
            Line(DialogueSpeaker.TetuaDesa, "Kamu masih belum tahu kesalahanmu di mana?"),
            Line(DialogueSpeaker.KepalaDesa, "Hah?"),
            Line(DialogueSpeaker.KepalaDesa, "Memangnya aku salah apa? Aku sudah berusaha menjadi kepala desa yang baik."),
            Line(DialogueSpeaker.TetuaDesa, "Memang benar banyak kebijakanmu yang baik, namun apakah kamu pernah sesekali peduli terhadap lingkunganmu?"),
            Line(DialogueSpeaker.KepalaDesa, "....."),
            Line(DialogueSpeaker.TetuaDesa, "Kan... kamu tidak bisa berkata apa-apa setelah melihat banyaknya sampah yang ada di desa ini."),
            Line(DialogueSpeaker.KepalaDesa, "Lalu aku harus bagaimana?"),
            Line(DialogueSpeaker.TetuaDesa, "Hmm... aku akan coba berunding bersama warga dulu."));

        UpdateDialogueAsset("Zona1",
            Line(DialogueSpeaker.KepalaDesa, "Bagaimana hasilnya?"),
            Line(DialogueSpeaker.TetuaDesa, "Para warga setuju: kalau kamu bisa membersihkan sampah di 3 zona ini dan membuatnya lebih bersih, mereka akan menerimamu kembali sebagai pemimpin."),
            Line(DialogueSpeaker.TetuaDesa, "Tugasmu sederhana, mulai dari mengambil sampah dan membuangnya sesuai dengan jenis sampahnya."),
            Line(DialogueSpeaker.KepalaDesa, "Baiklah, aku akan berusaha lagi dan membuktikan kepada mereka bahwa aku peduli terhadap lingkungan di sekitarku."),
            Line(DialogueSpeaker.TetuaDesa, "Bagus, sekarang kerjakan!"),
            Line(DialogueSpeaker.TetuaDesa, "Oh iya, setiap kamu mengumpulkan sampah dan membuangnya di tempat yang benar, kamu akan mendapatkan poin. Poin tersebut bisa kamu tukarkan kepadaku."));

        UpdateDialogueAsset("Zona2",
            Line(DialogueSpeaker.TetuaDesa, "Selamat datang di Zona 2!"),
            Line(DialogueSpeaker.KepalaDesa, "Hufft... jujur ini cukup melelahkan, tapi tak apa."),
            Line(DialogueSpeaker.TetuaDesa, "Hahaha, itulah mengapa banyak orang mengatakan merusak lebih mudah daripada memperbaiki."),
            Line(DialogueSpeaker.KepalaDesa, "Baiklah, itu kata-kata yang cukup bagus untukku saat ini."),
            Line(DialogueSpeaker.TetuaDesa, "HAHAHA!"),
            Line(DialogueSpeaker.KepalaDesa, "Jadi di sini ada sampah apa saja? Apakah ada yang berbeda dari sebelumnya?"),
            Line(DialogueSpeaker.TetuaDesa, "Di Zona 2 ini akan ada sampah B3. Jika kamu belum membeli sarung tangan, kamu akan terkena efek racun dan gerakanmu melambat."),
            Line(DialogueSpeaker.TetuaDesa, "Tapi sebelumnya, apakah kamu tahu apa itu sampah B3?"),
            Line(DialogueSpeaker.KepalaDesa, "Waduh, aku belum banyak tahu soal sampah B3."),
            Line(DialogueSpeaker.TetuaDesa, "Sampah B3 adalah Bahan Berbahaya dan Beracun. Istilah itu merujuk pada zat, energi, atau komponen lain yang dapat mencemari lingkungan serta membahayakan kesehatan makhluk hidup."),
            Line(DialogueSpeaker.KepalaDesa, "J-jadi a-aku harus berhati-hati, dong?"),
            Line(DialogueSpeaker.TetuaDesa, "Ya, benar sekali."),
            Line(DialogueSpeaker.TetuaDesa, "Contoh sampah B3 antara lain baterai bekas, aki, oli bekas, sisa bahan kimia, dan lainnya."),
            Line(DialogueSpeaker.KepalaDesa, "O-okay."),
            Line(DialogueSpeaker.TetuaDesa, "Baguslah jika kamu cepat paham."),
            Line(DialogueSpeaker.TetuaDesa, "Silakan, kamu bisa mulai melakukan pekerjaanmu sekarang."));

        UpdateDialogueAsset("Zona3",
            Line(DialogueSpeaker.TetuaDesa, "Kerja yang sangat bagus, aku sangat mengapresiasi usahamu!"),
            Line(DialogueSpeaker.KepalaDesa, "Terima kasih!"),
            Line(DialogueSpeaker.TetuaDesa, "Sekarang, selamat datang di Zona 3."),
            Line(DialogueSpeaker.KepalaDesa, "Ya ampun, tidak terasa sudah tinggal 1 zona lagi. Aku tidak sabar ingin kembali ke kediamanku!"),
            Line(DialogueSpeaker.TetuaDesa, "HAHAHA!"),
            Line(DialogueSpeaker.TetuaDesa, "Kalau begitu, aku jelaskan langsung saja."),
            Line(DialogueSpeaker.TetuaDesa, "Di sini jenis sampahnya masih sama seperti di Zona 2, namun sampahnya jauh lebih banyak dan menumpuk sehingga kamu harus berusaha lebih keras untuk membersihkannya."),
            Line(DialogueSpeaker.KepalaDesa, "Waduh, tak apa. Aku sudah mulai terbiasa memilah dan membuang sampah pada tempatnya."),
            Line(DialogueSpeaker.TetuaDesa, "Baguslah kalau begitu."));
    }

    private static DialogueLine Line(DialogueSpeaker speaker, string text)
    {
        return new DialogueLine { speaker = speaker, text = text };
    }

    private static void UpdateDialogueAsset(string sequenceId, params DialogueLine[] lines)
    {
        string assetPath = DialogueFolder + "/" + sequenceId + ".asset";
        DialogueSequence sequence = AssetDatabase.LoadAssetAtPath<DialogueSequence>(assetPath);
        if (sequence == null)
        {
            sequence = ScriptableObject.CreateInstance<DialogueSequence>();
            AssetDatabase.CreateAsset(sequence, assetPath);
        }

        sequence.sequenceId = sequenceId;
        sequence.lines = lines;
        EditorUtility.SetDirty(sequence);
        Debug.Log("[Phase19A] Dialog '" + sequenceId + "' diperbarui (" + lines.Length + " baris).");
    }

    private static void FixBubbleSprite()
    {
        string fullPath = Path.GetFullPath(BubbleSpritePath);
        if (!File.Exists(fullPath))
        {
            Debug.LogWarning("[Phase19A] SP_Bubble.png tidak ditemukan pada path: " + BubbleSpritePath);
            return;
        }

        byte[] rawBytes = File.ReadAllBytes(fullPath);
        Texture2D tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        try
        {
            if (!tex.LoadImage(rawBytes, false))
            {
                Debug.LogError("[Phase19A] Gagal membaca piksel SP_Bubble.png.");
                return;
            }

            int width = tex.width;
            int height = tex.height;
            Color32[] pixels = tex.GetPixels32();

            // Tandai piksel bingkai/ornamen/panah yang wajib dilindungi lalu dilasi radius 2 px agar tepi anti-aliasing utuh.
            bool[] protect = new bool[pixels.Length];
            int minX = 21;
            int maxX = width - 23;
            int minTopY = 64;
            int maxTopY = height - 23;

            for (int y = 0; y < height; y++)
            {
                int topY = (height - 1) - y;
                for (int x = 0; x < width; x++)
                {
                    int idx = y * width + x;
                    Color32 p = pixels[idx];

                    bool insideFrame = x >= minX && x <= maxX && topY >= minTopY && topY <= maxTopY;
                    bool inNameplate = x <= 564 && topY <= 118;
                    bool isDarkInterior = p.a >= 220 && p.r <= 40 && p.g <= 44 && p.b <= 56 && p.b >= p.r - 2;

                    if (!insideFrame || inNameplate || !isDarkInterior)
                    {
                        protect[idx] = true;
                    }
                }
            }

            bool[] dilatedProtect = new bool[pixels.Length];
            const int guardRadius = 2;
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    int idx = y * width + x;
                    if (!protect[idx]) continue;

                    for (int dy = -guardRadius; dy <= guardRadius; dy++)
                    {
                        int ny = y + dy;
                        if (ny < 0 || ny >= height) continue;
                        for (int dx = -guardRadius; dx <= guardRadius; dx++)
                        {
                            int nx = x + dx;
                            if (nx < 0 || nx >= width) continue;
                            dilatedProtect[ny * width + nx] = true;
                        }
                    }
                }
            }

            int replacedCount = 0;
            for (int y = 0; y < height; y++)
            {
                int topY = (height - 1) - y;
                float t = Mathf.Clamp01((float)(topY - minTopY) / Mathf.Max(1, maxTopY - minTopY));
                byte r = (byte)Mathf.RoundToInt(Mathf.Lerp(14f, 8f, t));   // #0E1B2E -> #08111E
                byte g = (byte)Mathf.RoundToInt(Mathf.Lerp(27f, 17f, t));
                byte b = (byte)Mathf.RoundToInt(Mathf.Lerp(46f, 30f, t));
                Color32 fillColor = new Color32(r, g, b, 240);

                for (int x = 0; x < width; x++)
                {
                    int idx = y * width + x;
                    if (dilatedProtect[idx]) continue;

                    pixels[idx] = fillColor;
                    replacedCount++;
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, false);

            byte[] outPng = tex.EncodeToPNG();
            File.WriteAllBytes(fullPath, outPng);
            Debug.Log("[Phase19A] Interior SP_Bubble.png (" + width + "x" + height + ") dibersihkan: " + replacedCount + " piksel.");
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(tex);
        }

        AssetDatabase.ImportAsset(BubbleSpritePath, ImportAssetOptions.ForceUpdate);
        TextureImporter importer = AssetImporter.GetAtPath(BubbleSpritePath) as TextureImporter;
        if (importer != null)
        {
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spriteBorder = Vector4.zero;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = false;
            importer.filterMode = FilterMode.Bilinear;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.maxTextureSize = 2048;
            importer.SaveAndReimport();
            Debug.Log("[Phase19A] Sprite importer SP_Bubble.png diperbarui ke Single/FullRect.");
        }
    }

    // ================================================================
    // 2. ANIMATION CLIPS (Suit.fbx)
    // ================================================================

    private static void ConfigureSuitFbxClips()
    {
        ModelImporter importer = AssetImporter.GetAtPath(SuitFbxPath) as ModelImporter;
        if (importer == null)
        {
            Debug.LogWarning("[Phase19A] ModelImporter Suit.fbx tidak ditemukan pada path: " + SuitFbxPath);
            return;
        }

        ModelImporterClipAnimation[] defaults = importer.defaultClipAnimations;
        if (defaults == null || defaults.Length == 0)
        {
            Debug.LogWarning("[Phase19A] defaultClipAnimations pada Suit.fbx kosong.");
            return;
        }

        ModelImporterClipAnimation[] clips = new ModelImporterClipAnimation[defaults.Length];
        int loopedCount = 0;

        for (int i = 0; i < defaults.Length; i++)
        {
            ModelImporterClipAnimation src = defaults[i];
            ModelImporterClipAnimation clip = new ModelImporterClipAnimation
            {
                name = src.name,
                takeName = src.takeName,
                firstFrame = src.firstFrame,
                lastFrame = src.lastFrame,
                wrapMode = src.wrapMode,
                cycleOffset = src.cycleOffset,
                maskType = src.maskType,
                maskSource = src.maskSource
            };

            if (IsCyclicClip(clip.name) || IsCyclicClip(clip.takeName))
            {
                clip.loopTime = true;
                clip.loopPose = true;
                clip.keepOriginalOrientation = true;
                clip.keepOriginalPositionY = true;
                clip.keepOriginalPositionXZ = true;
                clip.lockRootRotation = true;
                clip.lockRootHeightY = true;
                clip.lockRootPositionXZ = true;
                loopedCount++;
            }
            else
            {
                clip.loopTime = src.loopTime;
                clip.loopPose = src.loopPose;
            }

            clips[i] = clip;
        }

        importer.clipAnimations = clips;
        importer.SaveAndReimport();
        Debug.Log("[Phase19A] Konfigurasi " + clips.Length + " klip Suit.fbx selesai (" + loopedCount + " klip siklus di-loop).");
    }

    private static bool IsCyclicClip(string clipName)
    {
        if (string.IsNullOrEmpty(clipName)) return false;

        string lower = clipName.ToLowerInvariant();
        if (lower.Contains("death") || lower.Contains("die") || lower.Contains("hit") ||
            lower.Contains("damage") || lower.Contains("jump") || lower.Contains("attack") ||
            lower.Contains("punch") || lower.Contains("kick") || lower.Contains("interact") ||
            lower.Contains("pick") || lower.Contains("wave") || lower.Contains("slash"))
        {
            return false;
        }

        return lower.Contains("idle") || lower.Contains("walk") || lower.Contains("run") ||
               lower.Contains("sprint") || lower.Contains("strafe") || lower.Contains("sit") ||
               lower.Contains("hold") || lower.Contains("carry");
    }

    // ================================================================
    // 3. SHARED PREFABS (KADES + TONG)
    // ================================================================

    private static void FixKadesPrefab(GameObject suitAsset)
    {
        if (AssetDatabase.LoadAssetAtPath<GameObject>(KadesPrefabPath) == null)
        {
            Debug.LogWarning("[Phase19A] Prefab Kades tidak ditemukan: " + KadesPrefabPath);
            return;
        }

        GameObject root = PrefabUtility.LoadPrefabContents(KadesPrefabPath);
        try
        {
            B3DebuffVisualEffect b3Effect = root.GetComponent<B3DebuffVisualEffect>();
            if (b3Effect == null)
            {
                b3Effect = root.AddComponent<B3DebuffVisualEffect>();
            }

            TrashInventory inventory = root.GetComponent<TrashInventory>();
            if (inventory != null)
            {
                SerializedObject so = new SerializedObject(b3Effect);
                SerializedProperty invProp = so.FindProperty("inventory");
                if (invProp != null && invProp.objectReferenceValue == null)
                {
                    invProp.objectReferenceValue = inventory;
                    so.ApplyModifiedPropertiesWithoutUndo();
                }
            }

            ResetCharacterRigToSuitRestPose(root, suitAsset);
            PrefabUtility.SaveAsPrefabAsset(root, KadesPrefabPath);
            Debug.Log("[Phase19A] PF_Player_Kades.prefab diperbarui (B3DebuffVisualEffect + rest pose Suit.fbx).");
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    private static void FixTongPrefabs()
    {
        for (int i = 0; i < TongPrefabPaths.Length; i++)
        {
            string path = TongPrefabPaths[i];
            if (AssetDatabase.LoadAssetAtPath<GameObject>(path) == null)
            {
                Debug.LogWarning("[Phase19A] Prefab tong tidak ditemukan: " + path);
                continue;
            }

            GameObject root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                EnsureSolidTongColliders(root);
                PrefabUtility.SaveAsPrefabAsset(root, path);
                Debug.Log("[Phase19A] Collider solid dipastikan pada prefab: " + path);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }
    }

    private static void EnsureSolidTongColliders(GameObject tongRoot)
    {
        Collider[] allColliders = tongRoot.GetComponentsInChildren<Collider>(true);
        for (int i = 0; i < allColliders.Length; i++)
        {
            Collider col = allColliders[i];
            if (col.gameObject == tongRoot) continue;
            if (col.name.EndsWith("_Body", StringComparison.Ordinal) ||
                col.name.EndsWith("_Lid", StringComparison.Ordinal) ||
                col.name == "SolidBodyCollider")
            {
                col.isTrigger = false;
            }
        }

        Transform solidChild = tongRoot.transform.Find("SolidBodyCollider");
        if (solidChild == null)
        {
            GameObject solidObj = new GameObject("SolidBodyCollider");
            solidObj.transform.SetParent(tongRoot.transform, false);
            solidObj.transform.localPosition = new Vector3(0f, 0.575f, 0f);
            solidObj.layer = tongRoot.layer;

            CapsuleCollider cap = solidObj.AddComponent<CapsuleCollider>();
            cap.direction = 1;
            cap.radius = 0.42f;
            cap.height = 1.15f;
            cap.isTrigger = false;
        }
        else
        {
            CapsuleCollider cap = solidChild.GetComponent<CapsuleCollider>();
            if (cap == null) cap = solidChild.gameObject.AddComponent<CapsuleCollider>();
            cap.direction = 1;
            cap.radius = 0.42f;
            cap.height = 1.15f;
            cap.isTrigger = false;
        }
    }

    // ================================================================
    // 4. SCENE FIXES (LEVEL 1 PENUH + RIG/EXIT MINIMAL LEVEL 2 & 3)
    // ================================================================

    private static void FixLevel1Scene(GameObject suitAsset)
    {
        Scene scene = EditorSceneManager.OpenScene(Level1Path, OpenSceneMode.Single);

        // 4A. HUD targetReachedHint
        UIManager uiManager = UnityEngine.Object.FindFirstObjectByType<UIManager>();
        if (uiManager != null)
        {
            uiManager.targetPoin = 250;
            uiManager.targetReachedHint = "Target Tercapai! Buka Gerbang Utara [E] (150 Poin)";
            EditorUtility.SetDirty(uiManager);
        }

        // 4B. Gate & Exit Marker Level 1
        GameObject gateObj = GameObject.Find("Gate_Zone1_To_Zone2");
        if (gateObj != null)
        {
            ZoneGate gate = gateObj.GetComponent<ZoneGate>();
            if (gate != null)
            {
                gate.gateId = "Zone2";
                gate.zoneLabel = "Zona 2";
                gate.price = 150;
                gate.targetSceneName = "Level2_Zona2_Pinggiran";
                EditorUtility.SetDirty(gate);
            }
        }

        GameObject exitObj = GameObject.Find("Exit_To_Zona2");
        if (exitObj != null)
        {
            ZoneExitMarker marker = exitObj.GetComponent<ZoneExitMarker>();
            if (marker != null)
            {
                marker.requireZoneAccess = true;
                marker.requiredGateId = "Zone2";
                marker.targetSceneName = "Level2_Zona2_Pinggiran";
                EditorUtility.SetDirty(marker);
            }
        }

        // 4C. Kades & ShopManager Gerobak wiring
        GameObject playerObj = FindPlayerRootInScene();
        if (playerObj != null)
        {
            ResetCharacterRigToSuitRestPose(playerObj, suitAsset);

            ShopManager shop = UnityEngine.Object.FindFirstObjectByType<ShopManager>();
            if (shop != null)
            {
                Transform gerobakTransform = FindDescendantByName(playerObj.transform, "GerobakVisual");
                if (gerobakTransform != null)
                {
                    shop.gerobakVisual = gerobakTransform.gameObject;
                    EditorUtility.SetDirty(shop);
                }
            }
        }

        // 4D. Environment: Ground Safety Collider + InvisibleWalls + Fence gaps + TPS Fence colliders
        GameObject envRoot = GameObject.Find("--- ENVIRONMENT ---");
        Transform envTransform = envRoot != null ? envRoot.transform : null;

        int groundLayer = ResolveLayer("Ground", DefaultGroundLayer);
        int obstacleLayer = ResolveLayer("Obstacle", DefaultObstacleLayer);

        EnsureGroundSafetyCollider(envTransform, groundLayer);
        EnsureTightInvisibleWalls(envTransform, obstacleLayer);
        FillPerimeterFenceGaps(envTransform, obstacleLayer);
        EnsureBrokenTpsFenceColliders(obstacleLayer);

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log("[Phase19A] Level1_Zona1_Pinggiran.unity berhasil diperbarui.");
    }

    private static void FixLevel2Scene(GameObject suitAsset)
    {
        Scene scene = EditorSceneManager.OpenScene(Level2Path, OpenSceneMode.Single);

        GameObject exitObj = GameObject.Find("Exit_To_Zona3");
        if (exitObj != null)
        {
            ZoneExitMarker marker = exitObj.GetComponent<ZoneExitMarker>();
            if (marker != null)
            {
                marker.requiredGateId = "Zone3";
                marker.requireZoneAccess = true;
                EditorUtility.SetDirty(marker);
            }
        }

        GameObject playerObj = FindPlayerRootInScene();
        if (playerObj != null)
        {
            ResetCharacterRigToSuitRestPose(playerObj, suitAsset);
        }

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log("[Phase19A] Level2_Zona2_Pinggiran.unity diperbarui (Exit_To_Zona3.requiredGateId + rest pose Kades).");
    }

    private static void FixLevel3Scene(GameObject suitAsset)
    {
        Scene scene = EditorSceneManager.OpenScene(Level3Path, OpenSceneMode.Single);

        GameObject playerObj = FindPlayerRootInScene();
        if (playerObj != null)
        {
            ResetCharacterRigToSuitRestPose(playerObj, suitAsset);
        }

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log("[Phase19A] Level3_Zona3_BalaiDesa.unity diperbarui (rest pose Kades).");
    }

    // ================================================================
    // LEVEL 1 COLLIDER & FENCE HELPERS
    // ================================================================

    private static void EnsureGroundSafetyCollider(Transform envTransform, int groundLayer)
    {
        GameObject safety = null;
        if (envTransform != null)
        {
            Transform child = envTransform.Find("Ground_SafetyCollider");
            if (child != null) safety = child.gameObject;
        }
        if (safety == null)
        {
            safety = GameObject.Find("Ground_SafetyCollider");
        }
        if (safety == null)
        {
            safety = new GameObject("Ground_SafetyCollider");
            if (envTransform != null)
            {
                safety.transform.SetParent(envTransform, false);
            }
        }

        safety.transform.position = new Vector3(0f, -0.5f, 0f);
        safety.transform.rotation = Quaternion.identity;
        safety.transform.localScale = Vector3.one;
        safety.layer = groundLayer;

        BoxCollider box = safety.GetComponent<BoxCollider>();
        if (box == null) box = safety.AddComponent<BoxCollider>();
        box.center = Vector3.zero;
        box.size = new Vector3(72f, 1f, 72f);
        box.isTrigger = false;
        EditorUtility.SetDirty(safety);
    }

    private static void EnsureTightInvisibleWalls(Transform envTransform, int obstacleLayer)
    {
        Transform walls = envTransform != null ? envTransform.Find("InvisibleWalls") : null;
        if (walls == null)
        {
            GameObject found = GameObject.Find("InvisibleWalls");
            if (found != null) walls = found.transform;
        }
        if (walls == null)
        {
            GameObject wallsObj = new GameObject("InvisibleWalls");
            if (envTransform != null) wallsObj.transform.SetParent(envTransform, false);
            walls = wallsObj.transform;
        }

        // Tebal tembok 1.0 -> pusat +/-30.3 menempatkan muka dalam tepat di +/-29.8 (di dalam Ground +/-30).
        SetWallCollider(walls, "Wall_West", new Vector3(-30.3f, 2.5f, 0f), new Vector3(1f, 8f, 62f), obstacleLayer);
        SetWallCollider(walls, "Wall_East", new Vector3(30.3f, 2.5f, 0f), new Vector3(1f, 8f, 62f), obstacleLayer);
        SetWallCollider(walls, "Wall_South", new Vector3(0f, 2.5f, -30.3f), new Vector3(62f, 8f, 1f), obstacleLayer);
        SetWallCollider(walls, "Wall_North_Left", new Vector3(-17f, 2.5f, 30.3f), new Vector3(27f, 8f, 1f), obstacleLayer);
        SetWallCollider(walls, "Wall_North_Right", new Vector3(17f, 2.5f, 30.3f), new Vector3(27f, 8f, 1f), obstacleLayer);
        SetWallCollider(walls, "Wall_North_GateBack", new Vector3(0f, 2.5f, 30.2f), new Vector3(8f, 8f, 1f), obstacleLayer);
    }

    private static void SetWallCollider(Transform parent, string name, Vector3 pos, Vector3 size, int obstacleLayer)
    {
        Transform existing = parent.Find(name);
        GameObject go = existing != null ? existing.gameObject : new GameObject(name);
        if (existing == null)
        {
            go.transform.SetParent(parent, false);
        }

        go.transform.position = pos;
        go.transform.rotation = Quaternion.identity;
        go.transform.localScale = Vector3.one;
        go.layer = obstacleLayer;

        BoxCollider box = go.GetComponent<BoxCollider>();
        if (box == null) box = go.AddComponent<BoxCollider>();
        box.center = Vector3.zero;
        box.size = size;
        box.isTrigger = false;
        EditorUtility.SetDirty(go);
    }

    private static void FillPerimeterFenceGaps(Transform envTransform, int obstacleLayer)
    {
        Transform fencesRoot = envTransform != null ? envTransform.Find("Fences") : null;
        if (fencesRoot == null)
        {
            GameObject found = GameObject.Find("Fences");
            if (found != null) fencesRoot = found.transform;
        }
        if (fencesRoot == null) return;

        for (int i = fencesRoot.childCount - 1; i >= 0; i--)
        {
            Transform child = fencesRoot.GetChild(i);
            if (child.name.StartsWith("Fence_Fill_", StringComparison.Ordinal))
            {
                UnityEngine.Object.DestroyImmediate(child.gameObject);
            }
        }

        GameObject fencePlanks = AssetDatabase.LoadAssetAtPath<GameObject>(FencePlanksPrefabPath);
        if (fencePlanks == null) fencePlanks = AssetDatabase.LoadAssetAtPath<GameObject>(FencePrefabPath);
        Material woodMat = AssetDatabase.LoadAssetAtPath<Material>(WoodMaterialPath);

        List<Transform> west = new List<Transform>();
        List<Transform> east = new List<Transform>();
        List<Transform> northLeft = new List<Transform>();
        List<Transform> northRight = new List<Transform>();

        for (int i = 0; i < fencesRoot.childCount; i++)
        {
            Transform fc = fencesRoot.GetChild(i);
            if (fc.name == "Fence_Gate_Exit") continue;
            Vector3 p = fc.position;
            if (Mathf.Abs(p.x + 29.5f) < 0.8f) west.Add(fc);
            else if (Mathf.Abs(p.x - 29.5f) < 0.8f) east.Add(fc);
            else if (Mathf.Abs(p.z - 29.5f) < 0.8f && p.x < -3.5f) northLeft.Add(fc);
            else if (Mathf.Abs(p.z - 29.5f) < 0.8f && p.x > 3.5f) northRight.Add(fc);
        }

        int created = 0;
        created += FillSortedAxisGaps(fencesRoot, west, true, -29.5f, Quaternion.Euler(0f, 90f, 0f), "West", fencePlanks, woodMat, obstacleLayer);
        created += FillSortedAxisGaps(fencesRoot, east, true, 29.5f, Quaternion.Euler(0f, -90f, 0f), "East", fencePlanks, woodMat, obstacleLayer);
        created += FillSortedAxisGaps(fencesRoot, northLeft, false, 29.5f, Quaternion.Euler(0f, 180f, 0f), "NorthL", fencePlanks, woodMat, obstacleLayer);
        created += FillSortedAxisGaps(fencesRoot, northRight, false, 29.5f, Quaternion.Euler(0f, 180f, 0f), "NorthR", fencePlanks, woodMat, obstacleLayer);

        Debug.Log("[Phase19A] Segmen penghubung celah pagar perimeter terpasang: " + created);
    }

    private static int FillSortedAxisGaps(
        Transform parent,
        List<Transform> items,
        bool sortByZ,
        float fixedCoord,
        Quaternion rot,
        string sideTag,
        GameObject fencePrefab,
        Material woodMat,
        int obstacleLayer)
    {
        if (items.Count < 2) return 0;

        items.Sort((a, b) => sortByZ
            ? a.position.z.CompareTo(b.position.z)
            : a.position.x.CompareTo(b.position.x));

        const float MaxNormalGap = 4.6f;
        const float SegmentSpan = 3.6f;
        int created = 0;

        for (int i = 0; i < items.Count - 1; i++)
        {
            float a = sortByZ ? items[i].position.z : items[i].position.x;
            float b = sortByZ ? items[i + 1].position.z : items[i + 1].position.x;
            float gap = b - a;
            if (gap <= MaxNormalGap) continue;

            int segments = Mathf.Max(1, Mathf.RoundToInt(gap / SegmentSpan) - 1);
            for (int s = 1; s <= segments; s++)
            {
                float t = (float)s / (segments + 1);
                float coord = Mathf.Lerp(a, b, t);
                Vector3 pos = sortByZ
                    ? new Vector3(fixedCoord, 0f, coord)
                    : new Vector3(coord, 0f, fixedCoord);

                GameObject piece = fencePrefab != null
                    ? (GameObject)PrefabUtility.InstantiatePrefab(fencePrefab, parent)
                    : GameObject.CreatePrimitive(PrimitiveType.Cube);

                if (fencePrefab == null)
                {
                    piece.transform.SetParent(parent, false);
                    piece.transform.localScale = new Vector3(2.2f, 1.2f, 0.25f);
                }
                else
                {
                    piece.transform.localScale = Vector3.one * 1.5f;
                }

                piece.name = "Fence_Fill_" + sideTag + "_" + (++created);
                piece.transform.position = pos;
                piece.transform.rotation = rot;
                SetLayerRecursive(piece, obstacleLayer);

                if (woodMat != null)
                {
                    MeshRenderer[] renderers = piece.GetComponentsInChildren<MeshRenderer>(true);
                    for (int r = 0; r < renderers.Length; r++)
                    {
                        renderers[r].sharedMaterial = woodMat;
                    }
                }

                if (piece.GetComponent<Collider>() == null)
                {
                    BoxCollider box = piece.AddComponent<BoxCollider>();
                    box.center = new Vector3(0f, 0.45f, 0f);
                    box.size = new Vector3(2.5f, 1.1f, 0.35f);
                    box.isTrigger = false;
                }

                EditorUtility.SetDirty(piece);
            }
        }

        return created;
    }

    private static void EnsureBrokenTpsFenceColliders(int obstacleLayer)
    {
        string[] brokenNames = { "TPS_Fence_Broken_01", "TPS_Fence_Broken_02", "TPS_Fence_Broken_03" };
        for (int i = 0; i < brokenNames.Length; i++)
        {
            GameObject fence = GameObject.Find(brokenNames[i]);
            if (fence == null) continue;

            BoxCollider box = fence.GetComponent<BoxCollider>();
            if (box == null) box = fence.AddComponent<BoxCollider>();
            box.center = new Vector3(0f, 0.4f, 0f);
            box.size = new Vector3(2.0f, 0.9f, 0.35f);
            box.isTrigger = false;
            SetLayerRecursive(fence, obstacleLayer);
            EditorUtility.SetDirty(fence);
        }
    }

    // ================================================================
    // BONE POSE RESET & HIERARCHY HELPERS
    // ================================================================

    private static void ResetCharacterRigToSuitRestPose(GameObject playerRoot, GameObject suitAsset)
    {
        Transform suitArmature = FindDescendantByName(suitAsset.transform, "CharacterArmature");
        Transform targetArmature = FindDescendantByName(playerRoot.transform, "CharacterArmature");

        if (suitArmature != null && targetArmature != null)
        {
            Dictionary<string, Transform> restPoseMap = new Dictionary<string, Transform>();
            CollectRelativeBonePaths(suitArmature, "CharacterArmature", restPoseMap);

            int restoredBones = ApplyRestPoseRecursive(targetArmature, "CharacterArmature", restPoseMap);
            Debug.Log("[Phase19A] Pose tulang " + playerRoot.name + " di-reset ke rest pose Suit.fbx (" + restoredBones + " tulang).");
        }
        else
        {
            Debug.LogWarning("[Phase19A] CharacterArmature tidak ditemukan pada " + playerRoot.name + " atau Suit.fbx.");
        }

        Animator[] animators = playerRoot.GetComponentsInChildren<Animator>(true);
        for (int i = 0; i < animators.Length; i++)
        {
            Animator anim = animators[i];
            anim.applyRootMotion = false;
            anim.updateMode = AnimatorUpdateMode.Normal;
            EditorUtility.SetDirty(anim);
            if (PrefabUtility.IsPartOfPrefabInstance(anim))
            {
                PrefabUtility.RecordPrefabInstancePropertyModifications(anim);
            }
        }
    }

    private static void CollectRelativeBonePaths(Transform node, string path, Dictionary<string, Transform> map)
    {
        map[path] = node;
        for (int i = 0; i < node.childCount; i++)
        {
            Transform child = node.GetChild(i);
            CollectRelativeBonePaths(child, path + "/" + child.name, map);
        }
    }

    private static int ApplyRestPoseRecursive(Transform node, string path, Dictionary<string, Transform> restPoseMap)
    {
        int count = 0;
        if (restPoseMap.TryGetValue(path, out Transform source))
        {
            node.localPosition = source.localPosition;
            node.localRotation = source.localRotation;
            node.localScale = source.localScale;
            EditorUtility.SetDirty(node);
            if (PrefabUtility.IsPartOfPrefabInstance(node))
            {
                PrefabUtility.RecordPrefabInstancePropertyModifications(node);
            }
            count++;
        }

        for (int i = 0; i < node.childCount; i++)
        {
            Transform child = node.GetChild(i);
            count += ApplyRestPoseRecursive(child, path + "/" + child.name, restPoseMap);
        }

        return count;
    }

    private static GameObject FindPlayerRootInScene()
    {
        PlayerController controller = UnityEngine.Object.FindFirstObjectByType<PlayerController>();
        if (controller != null) return controller.gameObject;

        GameObject tagged = GameObject.FindWithTag("Player");
        if (tagged != null) return tagged;

        GameObject kades = GameObject.Find("PF_Player_Kades");
        if (kades != null) return kades;

        return GameObject.Find("Kades");
    }

    private static Transform FindDescendantByName(Transform root, string targetName)
    {
        if (root == null) return null;
        if (root.name == targetName) return root;

        for (int i = 0; i < root.childCount; i++)
        {
            Transform found = FindDescendantByName(root.GetChild(i), targetName);
            if (found != null) return found;
        }

        return null;
    }

    private static int ResolveLayer(string layerName, int fallbackIndex)
    {
        int layer = LayerMask.NameToLayer(layerName);
        return layer >= 0 ? layer : fallbackIndex;
    }

    private static void SetLayerRecursive(GameObject obj, int layer)
    {
        obj.layer = layer;
        for (int i = 0; i < obj.transform.childCount; i++)
        {
            SetLayerRecursive(obj.transform.GetChild(i).gameObject, layer);
        }
    }
}
