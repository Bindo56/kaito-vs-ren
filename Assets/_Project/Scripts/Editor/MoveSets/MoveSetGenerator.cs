using System.Collections.Generic;
using System.IO;
using ConceptHaus.Fighting.Data;
using UnityEditor;
using UnityEngine;

namespace ConceptHaus.Fighting.Editor.MoveSets
{
    /// <summary>
    /// Writes a character's move set to MoveData assets plus a CharacterData asset. Once a move asset exists it
    /// is the source of truth (edited in the Move Editor): "Generate" only adds missing moves, and only
    /// "Reset ... From Code" overwrites, in place so GUIDs and references survive.
    /// </summary>
    public static class MoveSetGenerator
    {
        public const string MovesRoot = "Assets/_Project/ScriptableObjects/Moves";
        public const string CharactersFolder = "Assets/_Project/ScriptableObjects/Characters";
        public const string KaitoCharacterPath = CharactersFolder + "/Kaito.asset";
        public const string RenCharacterPath = CharactersFolder + "/Ren.asset";

        [MenuItem("Concept Haus/Move Sets/Generate Missing Moves")]
        public static void GenerateAll()
        {
            GenerateKaito();
            GenerateRen();
        }

        [MenuItem("Concept Haus/Move Sets/Reset Kaito From Code (overwrites edits)")]
        static void ResetKaitoMenu()
        {
            if (EditorUtility.DisplayDialog("Reset Kaito", "Overwrite every Kaito move asset with the values in KaitoMoveSet.cs?", "Overwrite", "Cancel"))
                GenerateKaito(overwrite: true);
        }

        [MenuItem("Concept Haus/Move Sets/Reset Ren From Code (overwrites edits)")]
        static void ResetRenMenu()
        {
            if (EditorUtility.DisplayDialog("Reset Ren", "Overwrite every Ren move asset with the values in RenMoveSet.cs?", "Overwrite", "Cancel"))
                GenerateRen(overwrite: true);
        }

        public static CharacterData GenerateKaito(bool overwrite = false) => Generate("Kaito", KaitoCharacterPath, KaitoMoveSet.Build(), overwrite);

        public static CharacterData GenerateRen(bool overwrite = false) => Generate("Ren", RenCharacterPath, RenMoveSet.Build(), overwrite);

        static CharacterData Generate(string displayName, string characterPath, List<MoveData> moves, bool overwrite)
        {
            string movesFolder = $"{MovesRoot}/{displayName}";
            Directory.CreateDirectory(movesFolder);
            Directory.CreateDirectory(CharactersFolder);
            AssetDatabase.Refresh();

            var character = AssetDatabase.LoadAssetAtPath<CharacterData>(characterPath);
            if (character == null)
            {
                character = ScriptableObject.CreateInstance<CharacterData>();
                AssetDatabase.CreateAsset(character, characterPath);
            }
            character.displayName = displayName;
            character.moves.Clear();

            foreach (var move in moves)
            {
                string path = $"{movesFolder}/{move.id.Replace('.', '_')}.asset";
                var existing = AssetDatabase.LoadAssetAtPath<MoveData>(path);
                if (existing != null && !overwrite)
                {
                    Object.DestroyImmediate(move);
                    character.moves.Add(existing);
                }
                else if (existing != null)
                {
                    EditorUtility.CopySerialized(move, existing);
                    existing.name = Path.GetFileNameWithoutExtension(path);
                    Object.DestroyImmediate(move);
                    EditorUtility.SetDirty(existing);
                    character.moves.Add(existing);
                }
                else
                {
                    move.name = Path.GetFileNameWithoutExtension(path);
                    AssetDatabase.CreateAsset(move, path);
                    character.moves.Add(move);
                }
            }

            character.Bake(); // throws with the full list if any move data is invalid
            EditorUtility.SetDirty(character);
            AssetDatabase.SaveAssets();
            Debug.Log($"{displayName} move set written: {character.moves.Count} moves.");
            return character;
        }
    }
}
