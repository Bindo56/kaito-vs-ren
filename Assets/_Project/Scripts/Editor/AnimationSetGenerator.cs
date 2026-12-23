using System.IO;
using ConceptHaus.Fighting.Data;
using ConceptHaus.Fighting.View;
using UnityEditor;
using UnityEngine;

namespace ConceptHaus.Fighting.Editor
{
    /// <summary>
    /// Creates or tops up a fighter's animation set: one entry per universal state and per move in the
    /// character's list, with clips left empty for the art pass. Existing entries and clips are kept.
    /// </summary>
    public static class AnimationSetGenerator
    {
        public const string Folder = "Assets/_Project/ScriptableObjects/Animation";

        public static string PathFor(string character) => $"{Folder}/{character}_Animations.asset";

        public static FighterAnimationSet GetOrCreate(CharacterData character)
        {
            string name = string.IsNullOrEmpty(character.displayName) ? character.name : character.displayName;
            string path = PathFor(name);
            var set = AssetDatabase.LoadAssetAtPath<FighterAnimationSet>(path);
            if (set == null)
            {
                Directory.CreateDirectory(Folder);
                set = ScriptableObject.CreateInstance<FighterAnimationSet>();
                AssetDatabase.CreateAsset(set, path);
            }

            foreach (var key in FighterAnimationSet.Keys.All)
                AddIfMissing(set, key, FighterAnimationSet.Keys.LoopsByDefault(key));
            foreach (var move in character.moves)
                if (move != null) AddIfMissing(set, move.id, false);

            EditorUtility.SetDirty(set);
            AssetDatabase.SaveAssets();
            return set;
        }

        static void AddIfMissing(FighterAnimationSet set, string key, bool loop)
        {
            if (set.entries.Exists(e => e.key == key)) return;
            set.entries.Add(new FighterAnimationSet.Entry
            {
                key = key,
                loop = loop,
                timing = loop ? FighterAnimationSet.Timing.Native : FighterAnimationSet.Timing.MatchFrames,
            });
        }

        [MenuItem("Concept Haus/Move Sets/Create Or Update Animation Sets")]
        public static void UpdateAll()
        {
            foreach (var guid in AssetDatabase.FindAssets("t:CharacterData"))
            {
                var c = AssetDatabase.LoadAssetAtPath<CharacterData>(AssetDatabase.GUIDToAssetPath(guid));
                if (c != null) Debug.Log($"Animation set ready: {AssetDatabase.GetAssetPath(GetOrCreate(c))}");
            }
        }
    }
}
