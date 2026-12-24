using ConceptHaus.Fighting.Editor;
using NUnit.Framework;
using UnityEngine;

namespace ConceptHaus.Fighting.Tests
{
    /// <summary>Ren's coat stays outside his legs in the poses that bend them most, with the rope physics running.</summary>
    public class CoatTests
    {
        /// <summary>Share of the covered part of the trousers that may be through the cloth, in percent; it was 5 to 14.</summary>
        const float MaxThrough = 3.5f;

        [Test]
        public void LegsStayUnderTheCoat([Values("Idle", "Crouch", "LandingKneel", "2HK", "5HK", "j.MK", "KnockdownLand")] string key)
        {
            using var stage = new CoatReview.Stage();
            Assert.That(stage.Set.TryGet(key, out var entry), Is.True);
            int last = Mathf.RoundToInt(entry.clip.length * 60f);
            for (int f = 0; f <= last; f++)
            {
                stage.Pose(key, f);
                if (f % 5 == 0) Assert.That(stage.Measure().Through, Is.LessThan(MaxThrough), $"{key} frame {f}");
            }
        }
    }
}
