using ConceptHaus.Fighting.Data;
using ConceptHaus.Fighting.Editor.MoveSets;
using ConceptHaus.Fighting.Sim;
using UnityEditor;
using UnityEngine;

namespace ConceptHaus.Fighting.Tests
{
    /// <summary>Character tables for tests, baked from the project's CharacterData assets.</summary>
    internal static class TestCharacters
    {
        static CharacterTable _kaito, _ren;

        /// <summary>Kaito as saved in the project; falls back to the generator's data if the asset is missing.</summary>
        public static CharacterTable Kaito => _kaito ??= Load(MoveSetGenerator.KaitoCharacterPath, "Kaito", KaitoMoveSet.Build);

        public static CharacterTable Ren => _ren ??= Load(MoveSetGenerator.RenCharacterPath, "Ren", RenMoveSet.Build);

        public static CharacterTable ByName(string name) => name == "Ren" ? Ren : Kaito;

        static CharacterTable Load(string path, string name, System.Func<System.Collections.Generic.List<MoveData>> build)
        {
            var asset = AssetDatabase.LoadAssetAtPath<CharacterData>(path);
            if (asset == null)
            {
                Debug.LogWarning($"{path} not found; using the generator's in-memory move set.");
                asset = ScriptableObject.CreateInstance<CharacterData>();
                asset.displayName = name;
                asset.moves.AddRange(build());
            }
            return asset.Bake();
        }
    }
}
