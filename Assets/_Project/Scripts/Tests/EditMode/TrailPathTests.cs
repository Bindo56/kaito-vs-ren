using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using ConceptHaus.Fighting.Editor;
using ConceptHaus.Fighting.Game;
using ConceptHaus.Fighting.View;
using ConceptHaus.Fighting.View.Vfx;
using NUnit.Framework;
using UnityEngine;

namespace ConceptHaus.Fighting.Tests
{
    /// <summary>
    /// The paint of a strike on the real models and clips: it has to stay with the fist or foot when an animation changes.
    /// Measured by <see cref="StrikeSweep.Trails"/>, the attacker on either side.
    /// </summary>
    public class TrailPathTests
    {
        /// <summary>Metres between the head of a trail and the limb, and that a trail may hang below a raised leg.</summary>
        const float AtLimb = 0.05f, BelowLeg = 0.12f;

        static IEnumerable<string> Bad(IEnumerable<StrikeSweep.TrailPicture> pictures, bool kick)
        {
            foreach (var p in pictures)
            {
                float away = Vector2.Distance(p.Path[0], p.Tip);
                if (p.Drawing && away > AtLimb) yield return $"{p.Name} frame {p.Frame}: {away:0.00} m from the limb";
                if (!kick) continue;
                float leg = Mathf.Min(p.Tip.y, p.Joint.y), lowest = Shown(p).Min(q => q.y);
                if (leg - lowest > BelowLeg) yield return $"{p.Name} frame {p.Frame}: hangs {leg - lowest:0.00} m below the leg";
            }
        }

        static IEnumerable<Vector4> Shown(StrikeSweep.TrailPicture p) => p.Path.Where((_, i) => i * p.Step <= p.Length);

        [Test]
        public void KickTrails_LieAtTheHeightOfTheLeg()
        {
            var all = StrikeSweep.Trails("only=^214[LMH]K$|^214KK$|^236[LMH]K$|^236KK$|^SA1$ sides=2").Where(p => p.Kick && p.Length > 0f).ToList();
            foreach (string kick in new[] { "Kaito_214MK_left", "Kaito_236HK_right", "Ren_214KK_right", "Ren_236LK_left", "Ren_SA1_right" })
                Assert.Greater(all.Where(p => p.Name == kick).Select(p => p.Frame).Distinct().Count(), 4, kick);
            CollectionAssert.IsEmpty(Bad(all.Where(p => p.EffectFrame <= EventPlayer.TrailContactFrame + 5), true).Distinct());
        }

        [Test]
        public void FistTrails_StartAtTheFist()
        {
            var all = StrikeSweep.Trails("only=^623[LH]P$|^SA3$").Where(p => p.Length > 0f && p.EffectFrame <= EventPlayer.TrailContactFrame + 10).ToList();
            Assert.Greater(all.Count, 40);
            CollectionAssert.IsEmpty(Bad(all, false).Distinct());
        }

        [Test]
        public void DriveRushPaint_IsOnTheWayOfTheFistOrFoot()
        {
            const int Contact = EventPlayer.SmearContactFrame;
            var all = StrikeSweep.Trails("only=^[25][LMH][PK]$ sides=2").ToList();
            var landing = all.Where(p => p.EffectFrame == Contact).ToList();
            Assert.AreEqual(48, landing.Select(p => p.Name).Distinct().Count(), "every normal of both fighters, from both sides");
            CollectionAssert.IsEmpty(landing.Where(p => p.Length < 0.15f).Select(p => p.Name).Distinct(), "nothing to see");
            var raised = new Regex("_5[MH]K_");
            CollectionAssert.IsEmpty(Bad(landing.Where(p => raised.IsMatch(p.Name)), true).Concat(Bad(landing.Where(p => !raised.IsMatch(p.Name)), false)).Distinct());
        }

        // ------------------------------------------------------------------ the picture of the winner

        const float WidthPerMetre = 2f * 0.36397f * 16f / 9f;

        [Test]
        public void WinShot_ShowsTheWholeLoserOrNone([Values(-1, 1)] int side, [Values(0.2f, 0.6f, 1f, 1.6f, 2.5f, 4f)] float away, [Values] bool lying)
        {
            const float Winner = 1.3f;
            float a = Winner + side * away, b = a + side * (lying ? 1.75f : 0.6f);
            float left = Mathf.Min(a, b), right = Mathf.Max(a, b);
            var shot = WinShot.Frame(Winner, left, right, lying, WidthPerMetre);
            float half = shot.Distance * WidthPerMetre * 0.5f;
            Assert.LessOrEqual(shot.Distance, WinShot.Far, "the winner stays large");
            Assert.LessOrEqual(Mathf.Abs(Winner - shot.X) + 0.5f, half, "the winner is in the picture");
            if (shot.Both) Assert.IsTrue(left > shot.X - half && right < shot.X + half, "the whole loser");
            else Assert.IsTrue(left > shot.X + half || right < shot.X - half, "nothing of the loser");
            if (away < 1.1f) Assert.IsTrue(shot.Both, "close enough for both");
            float name = (shot.NameAt(Winner, WidthPerMetre) - 0.5f) * 2f * half + shot.X;
            Assert.GreaterOrEqual((name - Winner) * shot.NameSide, 1.2f, "the name is clear of the winner");
            if (shot.Both && !lying) Assert.AreEqual(-side, shot.NameSide, "and on the other side of a loser who stands");
        }

        [Test]
        public void DamageNumber_StaysNearTheHit_AndOffTheFloor([Values(0.1f, 0.5f, 1.2f, 1.6f, 2.1f, 3.5f)] float hit)
        {
            float at = FightTextBoard.NumberHeight(hit);
            Assert.GreaterOrEqual(at, FightTextBoard.LowestNumber);
            Assert.LessOrEqual(at, FightTextBoard.HighestNumber);
            if (hit > 0.9f && hit < 2.2f) Assert.AreEqual(hit, at, 0.2f);
        }

        [Test]
        public void LowHealth_BlinksOnlyWhileTheRoundGoesOn()
        {
            Assert.IsTrue(FightHud.LowHealthBlinks(0.1f, true));
            Assert.IsFalse(FightHud.LowHealthBlinks(0.1f, false));
            Assert.IsFalse(FightHud.LowHealthBlinks(0.6f, true));
            Assert.IsFalse(FightHud.LowHealthBlinks(0f, true));
        }
    }
}
