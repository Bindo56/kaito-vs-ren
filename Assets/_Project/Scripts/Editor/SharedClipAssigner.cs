using System.Collections.Generic;
using ConceptHaus.Fighting.View;
using UnityEditor;
using UnityEngine;

namespace ConceptHaus.Fighting.Editor
{
    /// <summary>
    /// Puts the clips from Art/Animations/Shared into both fighters' animation sets, keyed by clip name
    /// ("Idle", "5LP"...). Clips in Art/Animations/Kaito or /Ren go only to that fighter and win over shared ones.
    /// </summary>
    public static class SharedClipAssigner
    {
        [MenuItem("Concept Haus/Animation/Assign Clips To Animation Sets")]
        public static void AssignAll()
        {
            foreach (var fighter in new[] { "Kaito", "Ren" })
            {
                string setPath = AnimationSetGenerator.PathFor(fighter);
                var set = AssetDatabase.LoadAssetAtPath<FighterAnimationSet>(setPath);
                if (set == null) { Debug.LogWarning($"No animation set at {setPath}"); continue; }

                var clips = new Dictionary<string, AnimationClip>();
                Collect(FighterAnimationPostprocessor.AnimationsRoot + "Shared", clips);
                Collect(FighterAnimationPostprocessor.AnimationsRoot + fighter, clips);

                int assigned = 0;
                foreach (var pair in clips)
                {
                    int i = set.entries.FindIndex(e => e.key == pair.Key);
                    if (i < 0)
                    {
                        Debug.LogWarning($"{fighter}: no animation-set entry named '{pair.Key}', clip skipped");
                        continue;
                    }
                    var entry = set.entries[i];
                    entry.clip = pair.Value;
                    entry.loop = pair.Value.isLooping;
                    set.entries[i] = entry;
                    assigned++;
                }
                EditorUtility.SetDirty(set);
                Debug.Log($"{fighter}: assigned {assigned} clip(s) to {setPath}");
            }
            AssetDatabase.SaveAssets();
        }

        static void Collect(string folder, Dictionary<string, AnimationClip> into)
        {
            if (!AssetDatabase.IsValidFolder(folder)) return;
            foreach (var guid in AssetDatabase.FindAssets("t:AnimationClip", new[] { folder }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                foreach (var asset in AssetDatabase.LoadAllAssetsAtPath(path))
                    if (asset is AnimationClip clip && !clip.name.StartsWith("__preview__"))
                        into[clip.name] = clip;
            }
        }
    }
}
