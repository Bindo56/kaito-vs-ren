using System.Collections.Generic;
using System.Linq;
using ConceptHaus.Fighting.Editor;
using ConceptHaus.Fighting.View;
using ConceptHaus.Fighting.View.Vfx;
using NUnit.Framework;
using UnityEditor;

namespace ConceptHaus.Fighting.Tests
{
    /// <summary>What an impact does while the hit it belongs to stops the fight, and that the kicks leave a sweep wide enough to be seen in it.</summary>
    public class VfxPauseTests
    {
        static VfxLibrary Library => AssetDatabase.LoadAssetAtPath<VfxLibrary>(AssetDatabase.GUIDToAssetPath(AssetDatabase.FindAssets("t:VfxLibrary").Single()));

        const string Impacts = VfxIds.HitLight + "," + VfxIds.HitMedium + "," + VfxIds.HitHeavy + "," + VfxIds.HitCounter + "," + VfxIds.HitPunish + "," + VfxIds.DriveRushHit + "," + VfxIds.Block + ","
            + VfxIds.KaitoKiHit + "," + VfxIds.KaitoKiBlock + "," + VfxIds.RenFlameHit + "," + VfxIds.RenFlameBlock + "," + VfxIds.DriveParryHit + "," + VfxIds.KoBurst + "," + VfxIds.DustKnockdown + ","
            + VfxIds.DriveImpactSplash + "," + VfxIds.DriveImpactPunish + "," + VfxIds.DriveImpactBlock + "," + VfxIds.KaitoSuperHit + "," + VfxIds.RenSuperHit;
        static IEnumerable<string> EveryImpact => Impacts.Split(',');

        /// <summary>Every length a pause has in the rules, and some more.</summary>
        [Test]
        public void Impact_IsOpenWhenTheFightersAreLetGo([ValueSource(nameof(EveryImpact))] string id, [Values(8, 10, 13, 18, 24, 30, 36)] int pause)
        {
            var open = Library.Get(id).Open;
            Assert.Greater(open.y, open.x, "it does not know when it is open");
            float at = 0f;
            for (int left = pause; left > 0; left--)
            {
                float next = at + VfxEffect.PaceFor(at, open.x, open.y, left);
                Assert.GreaterOrEqual(next, at);
                at = next;
            }
            Assert.LessOrEqual(at, open.y + 0.01f, "it leaves before the pause is over");
            Assert.GreaterOrEqual(at, System.Math.Min(pause, open.x) - 0.01f, "it opens at its own speed");
            Assert.AreEqual(1f, VfxEffect.PaceFor(at, open.x, open.y, 0), "and goes on at once");
        }

        [Test]
        public void Sweeps_ShowOnBothSidesOfTheBody()
        {
            const int Seen = EventPlayer.TrailContactFrame + 5;
            var all = StrikeSweep.Trails("only=^214[LMH]K$|^236[LMH]K$|^SA1$ sides=2").Where(p => p.Kick && p.EffectFrame == Seen).ToList();
            var names = all.Select(p => p.Name).Distinct().ToList();
            Assert.Greater(names.Count, 20);
            var wrong = new List<string>();
            foreach (var p in all)
            {
                var shown = p.Path.Where((_, i) => i * p.Step <= p.Length).ToList();
                float side = System.Math.Sign(p.Tip.x - p.Joint.x);
                float ahead = shown.Max(q => (q.x - p.Joint.x) * side), after = shown.Max(q => (p.Joint.x - q.x) * side);
                if (ahead < 0.4f) wrong.Add($"{p.Name}: {ahead:0.00} m on the side of the foot");
                if (after < 0.4f) wrong.Add($"{p.Name}: {after:0.00} m on the other side");
            }
            CollectionAssert.IsEmpty(wrong);
        }
    }
}
