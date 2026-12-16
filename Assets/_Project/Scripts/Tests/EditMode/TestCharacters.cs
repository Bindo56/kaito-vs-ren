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
        public const string KaitoPath = MoveSetGenerator.KaitoCharacterPath;

        static CharacterTable _kaito;

        /// <summary>Kaito as saved in the project; falls back to the generator's data if the asset is missing.</summary>
        public static CharacterTable Kaito
        {
            get
            {
                if (_kaito != null) return _kaito;
                var asset = AssetDatabase.LoadAssetAtPath<CharacterData>(KaitoPath);
                if (asset == null)
                {
                    Debug.LogWarning($"{KaitoPath} not found; using the generator's in-memory move set.");
                    asset = ScriptableObject.CreateInstance<CharacterData>();
                    asset.displayName = "Kaito";
                    asset.moves.AddRange(KaitoMoveSet.Build());
                }
                return _kaito = asset.Bake();
            }
        }
    }
}
