using System.Collections.Generic;
using System.IO;
using ConceptHaus.Fighting.Data;
using UnityEditor;
using UnityEngine;

namespace ConceptHaus.Fighting.Editor.MoveSets
{
    /// <summary>
    /// Writes a character's move set to MoveData assets plus a CharacterData asset. Existing assets are
    /// updated in place, so their GUIDs (and any references to them) survive regeneration.
    /// </summary>
    public static class MoveSetGenerator
    {
        public const string MovesRoot = "Assets/_Project/ScriptableObjects/Moves";
        public const string CharactersFolder = "Assets/_Project/ScriptableObjects/Characters";
        public const string KaitoCharacterPath = CharactersFolder + "/Kaito.asset";
        public const string RenCharacterPath = CharactersFolder + "/Ren.asset";

        [MenuItem("Concept Haus/Generate Move Sets")]
        public static void GenerateAll()
        {
            GenerateKaito();
            GenerateRen();
        }

        public static CharacterData GenerateKaito() => Generate("Kaito", KaitoCharacterPath, KaitoMoveSet.Build());

        public static CharacterData GenerateRen() => Generate("Ren", RenCharacterPath, RenMoveSet.Build());

        static CharacterData Generate(string displayName, string characterPath, List<MoveData> moves)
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
                if (existing != null)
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
