#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

// After scripts compile, puts the "HeartSound" audio clip into the Heart prefab's
// Heart Sound field if it is empty, and saves the prefab, so the sound also plays
// in builds. It only fills an empty field and never replaces a clip you picked.
[InitializeOnLoad]
public static class HeartSoundAutoAssign
{
    private const string ClipName = "HeartSound";
    private const string FieldName = "heartSound";

    static HeartSoundAutoAssign()
    {
        EditorApplication.delayCall += AssignIfMissing;
    }

    [MenuItem("Tools/Super Smash Blocks/Assign Heart Sound")]
    private static void AssignIfMissing()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;

        AudioClip clip = FindClip();
        if (clip == null) return;

        foreach (string guid in AssetDatabase.FindAssets("t:Prefab"))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (prefab == null) continue;

            HeartPickup heart = prefab.GetComponent<HeartPickup>();
            if (heart == null) continue;

            SerializedObject serialized = new SerializedObject(heart);
            SerializedProperty field = serialized.FindProperty(FieldName);
            if (field == null || field.objectReferenceValue != null) continue;

            field.objectReferenceValue = clip;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(prefab);
            AssetDatabase.SaveAssets();
            Debug.Log($"Heart sound: put {AssetDatabase.GetAssetPath(clip)} into {path}.");
        }
    }

    private static AudioClip FindClip()
    {
        foreach (string guid in AssetDatabase.FindAssets(ClipName + " t:AudioClip"))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            if (System.IO.Path.GetFileNameWithoutExtension(path) == ClipName)
                return AssetDatabase.LoadAssetAtPath<AudioClip>(path);
        }

        return null;
    }
}
#endif
