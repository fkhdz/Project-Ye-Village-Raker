using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Modul 20B: hotfix pasca-audit untuk tata letak TPS Level 1, polish Level 2,
/// dan metadata sprite bubble. Semua perubahan scene/aset memakai Unity Editor API
/// (tanpa edit YAML mentah) dan aman dijalankan berulang.
/// </summary>
public static class Phase20BHotfixTool
{
    private const string Level1Path = "Assets/Scenes/Level1_Zona1_Pinggiran.unity";
    private const string Level2Path = "Assets/Scenes/Level2_Zona2_Pinggiran.unity";
    private const string BubbleAssetPath = "Assets/Resources/Dialogue/SP_Bubble.png";
    private const string DialogueFolder = "Assets/Resources/Dialogue/";

    // Satu sumber kebenaran tata letak TPS Level 1 (dipakai juga oleh Phase20PolishTool).
    internal const float TpsDeckWidth = 10f;
    internal static readonly Vector3 BinGreenLocalPosition = new Vector3(-2.4f, 0.17f, 0.9f);
    internal static readonly Vector3 BinYellowLocalPosition = new Vector3(0f, 0.17f, 0.9f);
    internal static readonly Vector3 BinRedLocalPosition = new Vector3(2.4f, 0.17f, 0.9f);
    internal static readonly Vector3 MachineCompostLocalPosition = new Vector3(-3.6f, 0.15f, 2.3f);
    internal static readonly Vector3 MachinePressLocalPosition = new Vector3(3.6f, 0.15f, 2.3f);

    [MenuItem("YeVillage/20B - Apply Hotfix Scenes & Assets")]
    public static void ApplyHotfixes()
    {
        if (EditorApplication.isPlaying)
        {
            throw new InvalidOperationException("[Phase20B] Keluar dari Play Mode sebelum menjalankan hotfix.");
        }

        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
        {
            Debug.LogWarning("[Phase20B] Hotfix dibatalkan karena scene memiliki perubahan yang belum disimpan.");
            return;
        }

        SceneSetup[] setup = EditorSceneManager.GetSceneManagerSetup();
        try
        {
            Scene level1 = EditorSceneManager.OpenScene(Level1Path, OpenSceneMode.Single);
            ApplyLevel1TpsLayout(level1);
            EditorSceneManager.MarkSceneDirty(level1);
            if (!EditorSceneManager.SaveScene(level1))
            {
                throw new InvalidOperationException("[Phase20B] Gagal menyimpan " + Level1Path + ".");
            }
            Debug.Log("[Phase20B] Level 1: TPS_Deck 10 m, 3 tong, dan 2 mesin ditata sesuai layout final.");

            Scene level2 = EditorSceneManager.OpenScene(Level2Path, OpenSceneMode.Single);
            ApplyLevel2Polish(level2);
            EditorSceneManager.MarkSceneDirty(level2);
            if (!EditorSceneManager.SaveScene(level2))
            {
                throw new InvalidOperationException("[Phase20B] Gagal menyimpan " + Level2Path + ".");
            }
            Debug.Log("[Phase20B] Level 2: Rock_Moss_1, DialogueManager, dan GameManager.victoryPanelUI sudah dipoles.");

            ApplyBubbleSpriteImportFix();

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[Phase20B] Seluruh hotfix scene dan aset selesai.");
        }
        finally
        {
            EditorSceneManager.RestoreSceneManagerSetup(setup);
        }
    }

    /// <summary>
    /// Menata TPS Level 1 secara idempoten. Mengembalikan true jika ada nilai yang berubah.
    /// </summary>
    internal static bool ApplyLevel1TpsLayout(Scene scene)
    {
        Transform tps = FindTransform(scene, "TPS_Station");
        if (tps == null)
        {
            throw new InvalidOperationException("[Phase20B] TPS_Station tidak ditemukan di " + scene.path + ".");
        }

        Transform deck = FindDirectOrDescendant(tps, "TPS_Deck");
        if (deck == null)
        {
            throw new InvalidOperationException("[Phase20B] TPS_Deck tidak ditemukan di bawah TPS_Station.");
        }

        BoxCollider deckCollider = deck.GetComponent<BoxCollider>();
        if (deckCollider == null)
        {
            throw new InvalidOperationException("[Phase20B] TPS_Deck tidak memiliki BoxCollider.");
        }

        bool changed = false;
        SerializedObject serializedCollider = new SerializedObject(deckCollider);
        SerializedProperty size = serializedCollider.FindProperty("m_Size");
        SerializedProperty center = serializedCollider.FindProperty("m_Center");
        if (size == null || center == null)
        {
            throw new InvalidOperationException("[Phase20B] Properti m_Size/m_Center BoxCollider TPS_Deck tidak ditemukan.");
        }

        Vector3 targetSize = new Vector3(TpsDeckWidth, size.vector3Value.y, size.vector3Value.z);
        Vector3 targetCenter = new Vector3(0f, center.vector3Value.y, center.vector3Value.z);
        if ((size.vector3Value - targetSize).sqrMagnitude > 1e-8f)
        {
            size.vector3Value = targetSize;
            changed = true;
        }
        if ((center.vector3Value - targetCenter).sqrMagnitude > 1e-8f)
        {
            center.vector3Value = targetCenter;
            changed = true;
        }
        if (changed)
        {
            serializedCollider.ApplyModifiedPropertiesWithoutUndo();
        }

        changed |= SetLocalPosition(FindRequiredChild(tps, "Bin_Green"), BinGreenLocalPosition);
        changed |= SetLocalPosition(FindRequiredChild(tps, "Bin_Yellow"), BinYellowLocalPosition);
        changed |= SetLocalPosition(FindRequiredChild(tps, "Bin_Red"), BinRedLocalPosition);
        changed |= SetLocalPosition(FindRequiredChild(tps, "Machine_Compost"), MachineCompostLocalPosition);
        changed |= SetLocalPosition(FindRequiredChild(tps, "Machine_Press"), MachinePressLocalPosition);

        return changed;
    }

    private static void ApplyLevel2Polish(Scene scene)
    {
        Transform nature = FindTransform(scene, "YeVillage_Nature");
        if (nature == null)
        {
            throw new InvalidOperationException("[Phase20B] YeVillage_Nature tidak ditemukan di " + scene.path + ".");
        }

        Transform rock = nature.Find("Rock_Moss_1");
        if (rock == null)
        {
            throw new InvalidOperationException("[Phase20B] YeVillage_Nature/Rock_Moss_1 tidak ditemukan.");
        }
        SetLocalPosition(rock, new Vector3(-4f, 0f, -3.9f));

        DialogueManager dialogueManager = FindFirstInScene<DialogueManager>(scene);
        if (dialogueManager == null)
        {
            throw new InvalidOperationException("[Phase20B] DialogueManager tidak ditemukan di " + scene.path + ".");
        }

        DialogueSequence opening = LoadDialogueSequence("Opening");
        DialogueSequence zona1 = LoadDialogueSequence("Zona1");
        DialogueSequence zona2 = LoadDialogueSequence("Zona2");
        DialogueSequence zona3 = LoadDialogueSequence("Zona3");

        SerializedObject serializedDialogue = new SerializedObject(dialogueManager);
        AssignObjectReference(serializedDialogue, "openingSequence", opening);
        AssignObjectReference(serializedDialogue, "zone1Sequence", zona1);
        AssignObjectReference(serializedDialogue, "zone2Sequence", zona2);
        AssignObjectReference(serializedDialogue, "zone3Sequence", zona3);
        serializedDialogue.ApplyModifiedPropertiesWithoutUndo();

        GameManager gameManager = FindFirstInScene<GameManager>(scene);
        if (gameManager == null)
        {
            throw new InvalidOperationException("[Phase20B] GameManager tidak ditemukan di " + scene.path + ".");
        }

        SerializedObject serializedGameManager = new SerializedObject(gameManager);
        SerializedProperty victoryPanel = serializedGameManager.FindProperty("victoryPanelUI");
        if (victoryPanel == null)
        {
            throw new InvalidOperationException("[Phase20B] Field GameManager.victoryPanelUI tidak ditemukan.");
        }
        victoryPanel.objectReferenceValue = null;
        serializedGameManager.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void ApplyBubbleSpriteImportFix()
    {
        TextureImporter importer = AssetImporter.GetAtPath(BubbleAssetPath) as TextureImporter;
        if (importer == null)
        {
            throw new InvalidOperationException("[Phase20B] TextureImporter tidak ditemukan untuk " + BubbleAssetPath + ".");
        }

        importer.spriteImportMode = SpriteImportMode.Single;
        importer.SaveAndReimport();

        // Buang sisa rect sub-sprite legacy yang masih tersimpan di serialized importer.
        TextureImporter reimported = AssetImporter.GetAtPath(BubbleAssetPath) as TextureImporter;
        if (reimported == null || reimported.spriteImportMode != SpriteImportMode.Single)
        {
            throw new InvalidOperationException("[Phase20B] Gagal menerapkan spriteImportMode Single pada SP_Bubble.png.");
        }

        SerializedObject serializedImporter = new SerializedObject(reimported);
        SerializedProperty spriteSheet = serializedImporter.FindProperty("spriteSheet");
        if (spriteSheet != null)
        {
            SerializedProperty sprites = spriteSheet.FindPropertyRelative("sprites");
            if (sprites != null && sprites.arraySize > 0)
            {
                sprites.arraySize = 0;
                serializedImporter.ApplyModifiedPropertiesWithoutUndo();
                reimported.SaveAndReimport();
            }
        }

        Sprite sprite = AssetDatabase.LoadAssetAtPath<Sprite>(BubbleAssetPath);
        Texture2D texture = AssetDatabase.LoadAssetAtPath<Texture2D>(BubbleAssetPath);
        if (sprite == null || texture == null)
        {
            throw new InvalidOperationException("[Phase20B] Sprite SP_Bubble.png tidak dapat dimuat ulang setelah reimport.");
        }
        if (!Mathf.Approximately(sprite.rect.width, texture.width) || !Mathf.Approximately(sprite.rect.height, texture.height))
        {
            throw new InvalidOperationException("[Phase20B] Rect sprite SP_Bubble masih legacy: " + sprite.rect.size
                + " vs tekstur " + texture.width + "x" + texture.height + ".");
        }

        Debug.Log("[Phase20B] SP_Bubble.png: spriteImportMode=Single, rect=" + sprite.rect.size
            + " (tekstur " + texture.width + "x" + texture.height + ").");
    }

    private static DialogueSequence LoadDialogueSequence(string sequenceName)
    {
        string path = DialogueFolder + sequenceName + ".asset";
        DialogueSequence sequence = AssetDatabase.LoadAssetAtPath<DialogueSequence>(path);
        if (sequence == null)
        {
            throw new InvalidOperationException("[Phase20B] DialogueSequence tidak ditemukan: " + path + ".");
        }
        if (!string.Equals(sequence.sequenceId, sequenceName, StringComparison.Ordinal))
        {
            throw new InvalidOperationException("[Phase20B] sequenceId '" + sequence.sequenceId + "' tidak cocok dengan " + path + ".");
        }
        return sequence;
    }

    private static bool SetLocalPosition(Transform target, Vector3 localPosition)
    {
        if ((target.localPosition - localPosition).sqrMagnitude <= 1e-8f)
        {
            return false;
        }

        SerializedObject serializedTransform = new SerializedObject(target);
        SerializedProperty property = serializedTransform.FindProperty("m_LocalPosition");
        if (property == null)
        {
            throw new InvalidOperationException("[Phase20B] Properti m_LocalPosition tidak ditemukan pada " + target.name + ".");
        }
        property.vector3Value = localPosition;
        serializedTransform.ApplyModifiedPropertiesWithoutUndo();

        if (PrefabUtility.IsPartOfPrefabInstance(target))
        {
            PrefabUtility.RecordPrefabInstancePropertyModifications(target);
        }
        return true;
    }

    private static void AssignObjectReference(SerializedObject serializedObject, string propertyName, UnityEngine.Object value)
    {
        SerializedProperty property = serializedObject.FindProperty(propertyName);
        if (property == null)
        {
            throw new InvalidOperationException("[Phase20B] Field '" + propertyName + "' tidak ditemukan pada "
                + serializedObject.targetObject.GetType().Name + ".");
        }
        property.objectReferenceValue = value;
    }

    private static Transform FindTransform(Scene scene, string name)
    {
        GameObject[] roots = scene.GetRootGameObjects();
        for (int i = 0; i < roots.Length; i++)
        {
            Transform found = FindTransformRecursive(roots[i].transform, name);
            if (found != null) return found;
        }
        return null;
    }

    private static Transform FindTransformRecursive(Transform parent, string name)
    {
        if (parent.name == name) return parent;
        for (int i = 0; i < parent.childCount; i++)
        {
            Transform found = FindTransformRecursive(parent.GetChild(i), name);
            if (found != null) return found;
        }
        return null;
    }

    private static Transform FindDirectOrDescendant(Transform parent, string name)
    {
        Transform direct = parent.Find(name);
        if (direct != null) return direct;
        for (int i = 0; i < parent.childCount; i++)
        {
            Transform found = FindTransformRecursive(parent.GetChild(i), name);
            if (found != null) return found;
        }
        return null;
    }

    private static Transform FindRequiredChild(Transform parent, string name)
    {
        Transform found = FindDirectOrDescendant(parent, name);
        if (found == null)
        {
            throw new InvalidOperationException("[Phase20B] Objek '" + name + "' tidak ditemukan di bawah " + parent.name + ".");
        }
        return found;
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
}
