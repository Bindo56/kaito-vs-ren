using System.Linq;
using ConceptHaus.Fighting.Editor;
using ConceptHaus.Fighting.Sim;
using ConceptHaus.Fighting.View;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace ConceptHaus.Fighting.Tests
{
    /// <summary>
    /// Hits that connect on screen: the sim records where and how hard a strike landed, the victim's reaction is
    /// picked from that, and the attacker's limb is drawn onto the victim as a pure function of the two states.
    /// </summary>
    public class StrikeContactTests
    {
        /// <summary>Attacker on the left at this distance; steps to the first hitstop frame of the hit.</summary>
        static SimHarness Hit(string attacker, InputBits button, int distanceCm, InputBits victimHolds = InputBits.None, InputBits with = InputBits.None)
        {
            var h = new SimHarness(null, TestCharacters.ByName(attacker), TestCharacters.ByName(attacker == "Ren" ? "Kaito" : "Ren"));
            h.Place(-Units.Cm(distanceCm) / 2, Units.Cm(distanceCm) / 2);
            var idle = new InputFrame(victimHolds);
            h.Step(8, new InputFrame(with), idle);
            h.Step(new InputFrame(button | with), idle);
            Assert.IsTrue(h.StepUntil(x => x.P2.Hitstop > 0, 40, new InputFrame(with), idle), $"{attacker} {button} connects at {distanceCm} cm");
            return h;
        }

        [TestCase("Kaito", InputBits.MP, 110, HitZone.Body, false, 11, "HitBodyLight")]
        [TestCase("Kaito", InputBits.HP, 115, HitZone.Head, true, 14, "HitHeadHeavy")]
        [TestCase("Kaito", InputBits.HK, 125, HitZone.Body, true, 14, "HitBodyHeavy")]
        [TestCase("Ren", InputBits.MP, 110, HitZone.Body, false, 11, "HitBodyLight")]
        [TestCase("Ren", InputBits.HP, 115, HitZone.Head, true, 14, "HitHeadHeavy")]
        [TestCase("Ren", InputBits.HK, 125, HitZone.Body, true, 14, "HitBodyHeavy")]
        public void Strike_RecordsWhereAndHowHardItLanded(string attacker, InputBits button, int distance, HitZone zone, bool heavy, int hitstop, string reaction)
        {
            var h = Hit(attacker, button, distance);
            Assert.AreEqual(ActionId.Hitstun, h.P2.ActionId);
            Assert.AreEqual(zone, h.P2.HitZone);
            Assert.AreEqual(heavy, h.P2.HitHeavy);
            Assert.AreEqual(hitstop, h.P2.Hitstop);
            Assert.AreEqual(hitstop, h.P1.Hitstop, "both fighters freeze together");
            Assert.AreEqual(reaction, FighterAnimator.KeyFor(h.P2, h.Data.P2));
        }

        [Test]
        public void LowKick_HitsTheLeg_AndCrouchersGetTheirOwnReaction()
        {
            var low = Hit("Kaito", InputBits.LK, 80, with: InputBits.Down);
            Assert.AreEqual(HitZone.Leg, low.P2.HitZone);
            Assert.AreEqual("HitLegLight", FighterAnimator.KeyFor(low.P2, low.Data.P2));

            var crouched = Hit("Kaito", InputBits.HK, 115, victimHolds: InputBits.Down);
            Assert.AreEqual(ActionId.CrouchHitstun, crouched.P2.ActionId);
            Assert.AreEqual("HitCrouchHeavy", FighterAnimator.KeyFor(crouched.P2, crouched.Data.P2));
        }

        [Test]
        public void Zone_ComesFromTheHeightAboveTheFeet()
        {
            Assert.AreEqual(HitZone.Head, HitZones.At(Units.Cm(145)));
            Assert.AreEqual(HitZone.Head, HitZones.At(Units.Cm(HitZones.HeadCm)));
            Assert.AreEqual(HitZone.Body, HitZones.At(Units.Cm(HitZones.HeadCm) - 1));
            Assert.AreEqual(HitZone.Body, HitZones.At(Units.Cm(HitZones.LegCm)));
            Assert.AreEqual(HitZone.Leg, HitZones.At(Units.Cm(HitZones.LegCm) - 1));
        }

        [Test]
        public void ZoneAndStrength_ArePartOfTheStateHash()
        {
            var h = new SimHarness();
            uint clean = GameState.Hash(ref h.State);
            h.P2.HitZone = HitZone.Leg;
            uint leg = GameState.Hash(ref h.State);
            h.P2.HitHeavy = true;
            uint heavy = GameState.Hash(ref h.State);
            Assert.AreNotEqual(clean, leg);
            Assert.AreNotEqual(leg, heavy);
        }

        [TestCase("Kaito")]
        [TestCase("Ren")]
        public void BothFighters_HaveEveryReaction_AndOnlyTheThreeStrikesAreCorrected(string fighter)
        {
            var set = AssetDatabase.LoadAssetAtPath<FighterAnimationSet>(AnimationSetGenerator.PathFor(fighter));
            foreach (var key in AnimationPhaseMarkers.Reactions)
            {
                Assert.IsTrue(set.TryGet(key, out _), $"{fighter} {key}");
                Assert.AreEqual(BlendCategory.Reaction, AnimationBlendTable.CategoryOf(key), key);
            }
            var corrected = set.entries.Where(e => e.contactLimb != FighterAnimationSet.ContactLimb.None).Select(e => e.key);
            CollectionAssert.AreEquivalent(new[] { "5MP", "5HP", "5HK" }, corrected);
        }

        [Test]
        public void Correction_RampsInDuringHitstop_ReleasesAfter_AndNeverMoreThanTheCap()
        {
            var h = Hit("Kaito", InputBits.HP, 115);
            Assert.IsTrue(ContactCorrection.Weights(h.P1, h.Data.P1, h.P2, out float first, out _));
            Assert.AreEqual(0.5f, first, 1e-4f);
            h.Step(1);
            ContactCorrection.Weights(h.P1, h.Data.P1, h.P2, out float second, out float early);
            Assert.AreEqual(1f, second, 1e-4f, "on the body by the second frame of the freeze");

            Assert.IsTrue(h.StepUntil(x => x.P2.Hitstop == 1, 20));
            ContactCorrection.Weights(h.P1, h.Data.P1, h.P2, out float held, out float late);
            Assert.AreEqual(1f, held, 1e-4f);
            Assert.Greater(late, early, "the attacker keeps leaning in");
            Assert.LessOrEqual(late, ContactCorrection.Creep);

            float before = held;
            Assert.IsTrue(h.StepUntil(x => x.P2.Hitstop == 0, 5));
            for (int i = 0; i < ContactCorrection.ReleaseFrames; i++)
            {
                ContactCorrection.Weights(h.P1, h.Data.P1, h.P2, out float w, out _);
                Assert.LessOrEqual(w, before);
                before = w;
                h.Step(1);
            }
            Assert.IsFalse(ContactCorrection.Weights(h.P1, h.Data.P1, h.P2, out float gone, out _));
            Assert.AreEqual(0f, gone);
        }

        [Test]
        public void Correction_IsOffOnWhiffAndBlock()
        {
            var whiff = new SimHarness(null, TestCharacters.Kaito, TestCharacters.Ren);
            whiff.Place(-Units.Cm(150), Units.Cm(150));
            whiff.Step(new InputFrame(InputBits.HP));
            for (int i = 0; i < 30; i++)
            {
                Assert.IsFalse(ContactCorrection.Weights(whiff.P1, whiff.Data.P1, whiff.P2, out _, out _));
                whiff.Step(1);
            }
            var blocked = Hit("Kaito", InputBits.HP, 70, victimHolds: InputBits.Right);
            Assert.IsTrue(blocked.P2.ActionId.IsBlockstun());
            Assert.IsFalse(ContactCorrection.Weights(blocked.P1, blocked.Data.P1, blocked.P2, out _, out _));
        }

        [Test]
        public void TwoBone_ReachesTheTarget_AndStopsAtFullStretch()
        {
            var a = new GameObject("a").transform;
            var b = new GameObject("b").transform;
            var c = new GameObject("c").transform;
            try
            {
                b.SetParent(a); c.SetParent(b);
                b.localPosition = new Vector3(0f, -0.05f, 0.28f);
                c.localPosition = new Vector3(0f, 0.05f, 0.26f);
                var target = new Vector3(0.05f, 0.1f, 0.40f);
                ContactCorrection.TwoBone(a, b, c, target);
                Assert.Less(Vector3.Distance(target, c.position), 1e-3f);
                Assert.Less(b.position.y, 0.05f, "the elbow stays on the side it was bent to");

                float length = Vector3.Distance(a.position, b.position) + Vector3.Distance(b.position, c.position);
                ContactCorrection.TwoBone(a, b, c, new Vector3(0f, 0f, 2f));
                Assert.AreEqual(length, Vector3.Distance(a.position, c.position), 5e-3f);
            }
            finally { Object.DestroyImmediate(a.gameObject); }
        }

        [Test]
        public void Shake_IsStrongestOnContact_AndDiesAway()
        {
            var f = new FighterState { Action = (short)ActionId.Hitstun, ActionFrame = 1 };
            float last = float.MaxValue;
            for (int left = 14; left > 0; left--)
            {
                f.Hitstop = (byte)left;
                float now = Mathf.Abs(FighterView.HitstopShake(f, FighterView.DefaultHitstopShake).x);
                Assert.Less(now, last);
                last = now;
            }
        }
    }
}
