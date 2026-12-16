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
        public const string MovesFolder = "Assets/_Project/ScriptableObjects/Moves/Kaito";
        public const string CharactersFolder = "Assets/_Project/ScriptableObjects/Characters";
        public const string KaitoCharacterPath = CharactersFolder + "/Kaito.asset";

        [MenuItem("Concept Haus/Generate Kaito Move Set")]
        public static CharacterData GenerateKaito()
        {
            Directory.CreateDirectory(MovesFolder);
            Directory.CreateDirectory(CharactersFolder);
            AssetDatabase.Refresh();

            var character = AssetDatabase.LoadAssetAtPath<CharacterData>(KaitoCharacterPath);
            if (character == null)
            {
                character = ScriptableObject.CreateInstance<CharacterData>();
                AssetDatabase.CreateAsset(character, KaitoCharacterPath);
            }
            character.displayName = "Kaito";
            character.moves.Clear();

            foreach (var move in KaitoMoveSet.Build())
            {
                string path = $"{MovesFolder}/{move.id.Replace('.', '_')}.asset";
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
            Debug.Log($"Kaito move set written: {character.moves.Count} moves.");
            return character;
        }
    }
}
