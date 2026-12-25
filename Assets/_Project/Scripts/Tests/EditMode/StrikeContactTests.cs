using System.Linq;
using ConceptHaus.Fighting.Editor;
using ConceptHaus.Fighting.Game;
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
        public void BothFighters_HaveEveryReaction_AndALimbForEveryAttack(string fighter)
        {
            var set = AssetDatabase.LoadAssetAtPath<FighterAnimationSet>(AnimationSetGenerator.PathFor(fighter));
            foreach (var key in AnimationPhaseMarkers.Reactions)
            {
                Assert.IsTrue(set.TryGet(key, out _), $"{fighter} {key}");
                Assert.AreEqual(key.StartsWith("Block") ? BlendCategory.Guard : BlendCategory.Reaction, AnimationBlendTable.CategoryOf(key), key);
            }
            var without = TestCharacters.ByName(fighter).Moves.Select(m => m.Id)
                .Where(id => !set.TryGet(id, out var e) || e.contactLimb == FighterAnimationSet.ContactLimb.None);
            CollectionAssert.IsEmpty(without, $"{fighter} attacks without a striking limb");
        }

        [Test]
        public void Correction_RampsInDuringHitstop_ReleasesAfter_AndNeverMoreThanTheCap()
        {
            var h = Hit("Kaito", InputBits.HP, 115);
            Assert.IsTrue(ContactCorrection.Weights(h.P1, h.Data.P1, h.P2, out float first, out _));
            Assert.AreEqual(0.85f, first, 1e-4f, "nearly there on the first frame, when the body snaps away");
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
        public void Correction_IsOffOnWhiff_AndMeetsAGuardWithoutLeaningIn()
        {
            var whiff = new SimHarness(null, TestCharacters.Kaito, TestCharacters.Ren);
            whiff.Place(-Units.Cm(150), Units.Cm(150));
            whiff.Step(new InputFrame(InputBits.HP));
            for (int i = 0; i < 30; i++)
            {
                Assert.IsFalse(ContactCorrection.Weights(whiff.P1, whiff.Data.P1, whiff.P2, out _, out _));
                whiff.Step(1);
            }
            var blocked = Hit("Kaito", InputBits.HP, 62, victimHolds: InputBits.Right); // the guard walks back until it is struck
            Assert.IsTrue(blocked.P2.ActionId.IsBlockstun());
            blocked.Step(6, default, new InputFrame(InputBits.Right));
            Assert.Greater(blocked.P2.Hitstop, 0);
            Assert.IsTrue(ContactCorrection.Weights(blocked.P1, blocked.Data.P1, blocked.P2, out float weight, out float creep));
            Assert.AreEqual(1f, weight, 1e-4f);
            Assert.AreEqual(0f, creep, "a guard holds the limb where it met it");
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

        // ------------------------------------------------------------------ depth

        [TestCase(InputBits.MP, FighterAnimationSet.ContactLimb.RightHand)]
        [TestCase(InputBits.HP, FighterAnimationSet.ContactLimb.RightHand)]
        [TestCase(InputBits.HK, FighterAnimationSet.ContactLimb.RightFoot)]
        public void StepBack_EasesInBeforeTheHit_HoldsThroughTheFreeze_AndIsGoneByTheEnd(InputBits button, FighterAnimationSet.ContactLimb limb)
        {
            var h = new SimHarness(null, TestCharacters.Kaito, TestCharacters.Ren);
            h.Place(-Units.Cm(30), Units.Cm(30));
            h.Step(8);
            h.Step(new InputFrame(button));
            float room = limb == FighterAnimationSet.ContactLimb.RightFoot ? ContactCorrection.KickRoom : ContactCorrection.PunchRoom;
            float last = 0f, atHit = -1f;
            for (int i = 0; i < 80 && (h.P1.InMove || i < 4); i++, h.Step(1))
            {
                if (!h.P1.InMove) continue;
                float back = ContactCorrection.StepBack(h.P1, h.Data.P1, h.P2, limb);
                Assert.LessOrEqual(Mathf.Abs(back - last), 0.12f, $"no jump on frame {h.P1.ActionFrame}");
                if (h.P2.Hitstop > 0)
                {
                    if (atHit < 0f) Assert.AreEqual(room - 0.6f, back + ContactCorrection.Knock(h.P2, h.P1), 5e-3f, "the step and the knock make the room between them");
                    else Assert.AreEqual(atHit, back, 1e-5f, "still through the freeze");
                    atHit = back;
                }
                last = back;
            }
            Assert.Greater(atHit, 0f, "it hit");
            Assert.Less(last, 0.02f, "back in place when the move ends");
        }

        [Test]
        public void StepBack_IsOnlyForStrikesWithTooLittleRoom()
        {
            var normal = Hit("Kaito", InputBits.MP, 110);
            Assert.AreEqual(0f, ContactCorrection.StepBack(normal.P1, normal.Data.P1, normal.P2, FighterAnimationSet.ContactLimb.RightHand));
            var close = Hit("Kaito", InputBits.MP, 60);
            Assert.AreEqual(0f, ContactCorrection.StepBack(close.P1, close.Data.P1, close.P2, FighterAnimationSet.ContactLimb.None));
            Assert.AreEqual(0.3f, ContactCorrection.StepBackAfter(0.3f, 0), 1e-5f);
            Assert.AreEqual(0f, ContactCorrection.StepBackAfter(0.3f, ContactCorrection.StepReleaseFrames), 1e-5f);
        }

        /// <summary>Both fighters drawn from the sim with their real models, as the match runner does.</summary>
        sealed class Stage : System.IDisposable
        {
            readonly FighterView[] _views = new FighterView[2];
            readonly Vector3[] _line = new Vector3[ContactCorrection.BodyPoints];

            public Stage(string p1, string p2)
            {
                _views[0] = Make(p1);
                _views[1] = Make(p2);
            }

            static FighterView Make(string fighter)
            {
                var entry = AssetDatabase.LoadAssetAtPath<CharacterRoster>(TestStageBuilder.RosterPath).entries.First(e => e.character.name == fighter);
                Assert.IsNotNull(entry.model, $"{fighter} has a model");
                var view = new GameObject(fighter).AddComponent<FighterView>();
                view.SetCharacter(entry.model, entry.animations, Color.white, Color.white);
                view.Model.cullingMode = AnimatorCullingMode.AlwaysAnimate; // nothing renders here, or the pose is not written
                return view;
            }

            public void Draw(SimHarness h)
            {
                FighterView.Pair(_views[0], _views[1], h.State);
                _views[0].Render(h.P1, h.Data.P1, h.Rules.Config);
                _views[1].Render(h.P2, h.Data.P2, h.Rules.Config);
                FighterView.Interact(_views[0], _views[1], h.State, h.Data);
            }

            /// <summary>Fist or middle of the foot in world space.</summary>
            public Vector3 Limb(bool kick)
            {
                var m = _views[0].Model;
                return kick ? (m.GetBoneTransform(HumanBodyBones.RightFoot).position + m.GetBoneTransform(HumanBodyBones.RightToes).position) * 0.5f
                            : m.GetBoneTransform(HumanBodyBones.RightMiddleProximal).position;
            }

            /// <summary>Angle at the elbow or knee, 180 when straight.</summary>
            public float Joint(bool kick)
            {
                var m = _views[0].Model;
                Vector3 a = m.GetBoneTransform(kick ? HumanBodyBones.RightUpperLeg : HumanBodyBones.RightUpperArm).position;
                Vector3 b = m.GetBoneTransform(kick ? HumanBodyBones.RightLowerLeg : HumanBodyBones.RightLowerArm).position;
                Vector3 c = m.GetBoneTransform(kick ? HumanBodyBones.RightFoot : HumanBodyBones.RightHand).position;
                return Vector3.Angle(a - b, c - b);
            }

            /// <summary>Metres the limb is past where it should stop in the victim.</summary>
            public float Overshoot(SimHarness h, bool kick)
            {
                var root = _views[0].transform;
                ContactCorrection.BodyLine(_views[1].Model, root, FighterView.HitstopShake(h.P2, FighterView.DefaultHitstopShake), _line);
                return ContactCorrection.Overshoot(root.InverseTransformPoint(Limb(kick)), _line, h.P2.HitZone, kick);
            }

            public void Dispose()
            {
                foreach (var view in _views)
                {
                    var field = typeof(FighterView).GetField("_animator", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                    (field.GetValue(view) as FighterAnimator)?.Dispose();
                    Object.DestroyImmediate(view.gameObject);
                }
            }
        }

        [Test]
        public void Limb_StopsAtTheBody_AtEveryRange_OnBothSides(
            [Values("Kaito", "Ren")] string attacker,
            [Values(InputBits.MP, InputBits.HP, InputBits.HK)] InputBits button,
            [Values(60, 80, 110, 124)] int distance, [Values(false, true)] bool fromRight)
        {
            bool kick = button == InputBits.HK;
            string victim = attacker == "Ren" ? "Kaito" : "Ren";
            var h = new SimHarness(null, TestCharacters.ByName(attacker), TestCharacters.ByName(victim));
            int half = Units.Cm(distance) / 2 * (fromRight ? -1 : 1);
            h.Place(-half, half);
            using var stage = new Stage(attacker, victim);
            for (int i = 0; i < 8; i++) { h.Step(1); stage.Draw(h); }
            h.Step(new InputFrame(button));
            int frozen = 0;
            for (int i = 0; i < 60 && h.P1.InMove; i++, h.Step(1))
            {
                uint before = GameState.Hash(ref h.State);
                stage.Draw(h);
                Assert.AreEqual(before, GameState.Hash(ref h.State), "drawing never touches the sim");
                if (h.P2.Hitstop == 0) continue;
                frozen++;
                Assert.LessOrEqual(stage.Overshoot(h, kick), ContactCorrection.Creep + 0.01f, $"depth with {h.P2.Hitstop} frames of freeze left");
                Assert.GreaterOrEqual(stage.Joint(kick), 70f, "the elbow or knee is not folded up");
            }
            Assert.Greater(frozen, 5, "it hit");
        }

        [Test]
        public void Contact_IsDrawnTheSame_AfterARollback()
        {
            var h = new SimHarness(null, TestCharacters.Kaito, TestCharacters.Ren);
            h.Place(-Units.Cm(30), Units.Cm(30));
            using var stage = new Stage("Kaito", "Ren");
            h.Step(8);
            h.Step(new InputFrame(InputBits.HP));
            GameState early = default;
            for (int i = 0; i < 40 && h.P2.Hitstop != 6; i++)
            {
                if (h.P1.ActionFrame == 7) early = h.State;
                stage.Draw(h);
                h.Step(1);
            }
            stage.Draw(h);
            Vector3 straight = stage.Limb(false);
            var now = h.State;
            h.State = early;
            stage.Draw(h);
            h.State = now;
            stage.Draw(h);
            Assert.Less(Vector3.Distance(straight, stage.Limb(false)), 1e-3f);
        }
    }
}
