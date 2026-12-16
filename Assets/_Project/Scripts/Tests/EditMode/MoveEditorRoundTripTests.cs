using ConceptHaus.Fighting.Data;
using ConceptHaus.Fighting.Editor.MoveEditor;
using ConceptHaus.Fighting.Editor.MoveSets;
using ConceptHaus.Fighting.Sim;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace ConceptHaus.Fighting.Tests
{
    /// <summary>An edit made to a move asset (what the Move Editor writes) reaches the sim on the next bake.</summary>
    public class MoveEditorRoundTripTests
    {
        [Test]
        public void EditedHitbox_IsWhatTheSimUses()
        {
            var character = AssetDatabase.LoadAssetAtPath<CharacterData>(MoveSetGenerator.KaitoCharacterPath);
            Assume.That(character, Is.Not.Null, "Kaito asset missing");
            var copy = Object.Instantiate(character.Find("5HK"));
            try
            {
                copy.hits[0].box = new RectCm(30, 150, 90, 140);
                CollectionAssert.IsEmpty(MoveEditorWindow.Validate(copy));

                var def = copy.Bake();
                Assert.AreEqual(Units.Cm(150), def.Hits[0].Box.Right);
                Assert.AreEqual(Units.Cm(30), def.Hits[0].Box.Left);
            }
            finally
            {
                Object.DestroyImmediate(copy);
            }
        }

        [Test]
        public void HitboxOutsideTheActiveFrames_IsReported()
        {
            var character = AssetDatabase.LoadAssetAtPath<CharacterData>(MoveSetGenerator.KaitoCharacterPath);
            Assume.That(character, Is.Not.Null, "Kaito asset missing");
            var copy = Object.Instantiate(character.Find("5LP"));
            try
            {
                copy.hits[0].to = copy.hits[0].to + 3;
                Assert.IsNotEmpty(MoveEditorWindow.Validate(copy));
            }
            finally
            {
                Object.DestroyImmediate(copy);
            }
        }
    }
}
