using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using ConceptHaus.Fighting.Editor;
using ConceptHaus.Fighting.Game;
using ConceptHaus.Fighting.Sim;
using ConceptHaus.Fighting.View;
using ConceptHaus.Fighting.View.Outfit;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace ConceptHaus.Fighting.Tests
{
    /// <summary>
    /// The one-knee landing after a jumping punch or a hit in the air: who gets it, that anything pressed lets go of it while
    /// a held direction lets the fighter get up first, that knee, foot and fist meet the floor and stay there, and that it is
    /// drawn from the sim state alone.
    /// </summary>
    public class KneelLandingTests
    {
        const string Kneel = FighterAnimationSet.Keys.LandingKneel;
        static readonly string[] Fighters = { "Kaito", "Ren" };
        static readonly InputBits[] Punches = { InputBits.LP, InputBits.MP, InputBits.HP };

        // ------------------------------------------------------------------ driving

        /// <summary>P1 jumps in and, unless none, presses the button on the way down. Stops on the first grounded frame.</summary>
        static SimHarness JumpIn(string fighter, InputBits button, int distanceCm = 190, bool guard = false, bool fromRight = false,
                                 Stage stage = null, List<GameState> states = null, int dir = 9)
            => JumpIn(fighter, button, distanceCm, guard, fromRight, stage, states, dir, out _);

        /// <summary>Also tells what the strike did to the opponent.</summary>
        static SimHarness JumpIn(string fighter, InputBits button, int distanceCm, bool guard, bool fromRight, Stage stage, List<GameState> states, int dir, out string outcome)
        {
            outcome = "whiff";
            var h = new SimHarness(null, TestCharacters.ByName(fighter), TestCharacters.ByName(Other(fighter)));
            int half = Units.Cm(distanceCm) / 2 * (fromRight ? -1 : 1);
            h.Place(-half, half);
            for (int i = 0; i < 80 && h.P1.ActionId != ActionId.Landing; i++)
            {
                var input = i < 6 ? h.P1Dir(dir) : i == 27 && button != InputBits.None ? h.P1Dir(5, button) : default;
                h.Step(input, guard && h.P1.InMove ? h.P2Dir(4) : default);
                if (h.P2.ActionId.IsBlockstun()) outcome = "block";
                else if (h.P2.ActionId.IsReaction()) outcome = "hit";
                states?.Add(h.State);
                stage?.Draw(h);
            }
            Assert.AreEqual(ActionId.Landing, h.P1.ActionId);
            return h;
        }

        static string Other(string fighter) => fighter == "Ren" ? "Kaito" : "Ren";

        static FighterAnimationSet SetOf(string fighter) =>
            AssetDatabase.LoadAssetAtPath<FighterAnimationSet>(AnimationSetGenerator.PathFor(fighter));

        /// <summary>Frames from touchdown of the kneeling landing for this state, or null when it has none.</summary>
        static int? Offset(string fighter, SimHarness h) =>
            FighterAnimator.TryLanding(SetOf(fighter), h.P1, h.Data.P1, h.Rules.Config, out int entry, out int offset)
            && SetOf(fighter).entries[entry].key == Kneel ? offset : (int?)null;

        /// <summary>Both fighters drawn from the sim with their real models, as the match runner does.</summary>
        sealed class Stage : System.IDisposable
        {
            static readonly FieldInfo AnimatorField = typeof(FighterView).GetField("_animator", BindingFlags.NonPublic | BindingFlags.Instance);
            readonly FighterView[] _views;
            readonly Mesh _baked = new Mesh();
            readonly List<Vector3> _verts = new List<Vector3>();

            public Stage(string fighter) => _views = new[] { Make(fighter), Make(Other(fighter)) };

            static FighterView Make(string fighter)
            {
                var entry = AssetDatabase.LoadAssetAtPath<CharacterRoster>(TestStageBuilder.RosterPath).entries.First(e => e.character.name == fighter);
                var view = new GameObject(fighter).AddComponent<FighterView>();
                view.SetCharacter(entry.model, entry.animations, Color.white, Color.white);
                view.Model.cullingMode = AnimatorCullingMode.AlwaysAnimate; // nothing renders here, or the pose is not written
                var outfit = view.Model.GetComponent<ModularOutfit>();
                if (outfit != null) outfit.Refresh();
                foreach (var smr in view.GetComponentsInChildren<SkinnedMeshRenderer>()) smr.forceMatrixRecalculationPerRender = true;
                return view;
            }

            public FighterAnimator Animator => (FighterAnimator)AnimatorField.GetValue(_views[0]);
            public string Key => _views[0].CurrentClipKey;

            public void Draw(SimHarness h)
            {
                uint before = GameState.Hash(ref h.State);
                FighterView.Pair(_views[0], _views[1], h.State);
                _views[0].Render(h.P1, h.Data.P1, h.Rules.Config);
                _views[1].Render(h.P2, h.Data.P2, h.Rules.Config);
                FighterView.Interact(_views[0], _views[1], h.State, h.Data);
                Assert.AreEqual(before, GameState.Hash(ref h.State), "drawing never touches the sim");
            }

            public Vector3 Bone(HumanBodyBones bone) => _views[0].Model.GetBoneTransform(bone).position;

            /// <summary>How deep the head is in the opponent's trunk or head, in metres.</summary>
            public float HeadInOther()
            {
                Vector3 head = BodyClearance.Shape.Of(_views[0].Model).HeadMiddle;
                var other = BodyClearance.Shape.Of(_views[1].Model);
                return Mathf.Max(other.OutOfTrunk(head, 0.11f).magnitude, other.OutOfHead(head, 0.11f).magnitude);
            }

            public Vector3[] Pose() => new[]
            {
                Bone(HumanBodyBones.Hips), Bone(HumanBodyBones.Head), Bone(HumanBodyBones.RightLowerLeg), Bone(HumanBodyBones.LeftFoot),
                Bone(HumanBodyBones.RightMiddleProximal), Bone(HumanBodyBones.LeftHand),
            };

            /// <summary>Lowest point of the skin and clothes that follow this bone, or anything below it too, in metres over the floor.</summary>
            public float Lowest(HumanBodyBones bone, bool andBelow = true)
            {
                var top = _views[0].Model.GetBoneTransform(bone);
                float low = float.MaxValue;
                foreach (var smr in _views[0].Model.GetComponentsInChildren<SkinnedMeshRenderer>())
                {
                    if (smr.sharedMesh == null || !smr.enabled) continue;
                    var ours = smr.bones.Select(b => b != null && (andBelow ? b.IsChildOf(top) : b == top)).ToArray();
                    if (!ours.Contains(true)) continue;
                    var weights = smr.sharedMesh.boneWeights;
                    smr.BakeMesh(_baked, true);
                    _baked.GetVertices(_verts);
                    var toWorld = smr.transform.localToWorldMatrix;
                    for (int i = 0; i < weights.Length; i++)
                        if (weights[i].weight0 > 0.5f && ours[weights[i].boneIndex0]) low = Mathf.Min(low, toWorld.MultiplyPoint3x4(_verts[i]).y);
                }
                return low;
            }

            public void Dispose()
            {
                foreach (var view in _views)
                {
                    ((FighterAnimator)AnimatorField.GetValue(view))?.Dispose();
                    Object.DestroyImmediate(view.gameObject);
                }
                Object.DestroyImmediate(_baked);
            }
        }

        // ------------------------------------------------------------------ which jumps

        [Test]
        public void EveryJumpingPunch_AsksForIt_AndNothingElse([ValueSource(nameof(Fighters))] string fighter)
        {
            var asking = SetOf(fighter).entries.Where(e => !string.IsNullOrEmpty(e.landing)).ToArray();
            CollectionAssert.AreEquivalent(new[] { "j.LP", "j.MP", "j.HP" }, asking.Select(e => e.key).ToArray());
            var punches = TestCharacters.ByName(fighter).Moves.Where(m => m.Posture == Posture.Airborne && m.IsPunch).Select(m => m.Id);
            CollectionAssert.AreEquivalent(punches, asking.Select(e => e.key).ToArray(), "the ones the sim waits for");
            foreach (var entry in asking) Assert.AreEqual(Kneel, entry.landing);
            Assert.IsTrue(SetOf(fighter).TryGet(Kneel, out var clip));
            Assert.Greater(clip.startFrame, 0, "the clip has airborne frames before its touchdown");
        }

        [Test]
        public void JumpingPunch_LandsOnOneKnee_OnHitBlockAndWhiff_FromBothSides([ValueSource(nameof(Fighters))] string fighter,
            [ValueSource(nameof(Punches))] InputBits punch, [Values("hit", "block", "whiff")] string outcome, [Values(false, true)] bool fromRight)
        {
            var h = JumpIn(fighter, punch, outcome == "whiff" ? 400 : 190, outcome == "block", fromRight, null, null, 9, out string happened);
            Assert.AreEqual(outcome, happened);
            for (int i = 0; i < 30; i++, h.Step(1))
                Assert.AreEqual(i, Offset(fighter, h), "counts on through the recovery and the standing after it");
        }

        /// <summary>A direction held through the landing: on the knee and up from it, then walking; crouched, down there and into the crouch.</summary>
        [Test]
        public void AHeldDirection_StillLandsOnTheKnee_AndGetsUpFirst([ValueSource(nameof(Fighters))] string fighter,
            [ValueSource(nameof(Punches))] InputBits punch, [Values(6, 4, 2)] int dir, [Values(false, true)] bool fromRight)
        {
            using var stage = new Stage(fighter);
            var h = JumpIn(fighter, punch, 190, fromRight: fromRight, stage: stage);
            int kneels = dir == 2 ? FighterLogic.KneelFrames : h.Rules.Config.KneelLandingFrames;
            for (int frame = 1; frame <= kneels; frame++)
            {
                Assert.AreEqual(Kneel, stage.Key, $"frame {frame}");
                Assert.AreEqual(frame - 1, stage.Animator.LandingOffset, $"frame {frame}");
                h.Step(h.P1Dir(dir));
                stage.Draw(h);
            }
            Assert.AreEqual(dir == 2 ? ActionId.Crouch : dir == 6 ? ActionId.WalkForward : ActionId.WalkBack, h.P1.ActionId);
            Assert.AreNotEqual(Kneel, stage.Key);
        }

        [Test]
        public void OtherJumps_KeepThePlainLanding([ValueSource(nameof(Fighters))] string fighter,
            [Values(InputBits.None, InputBits.LK, InputBits.MK, InputBits.HK)] InputBits button)
        {
            var h = JumpIn(fighter, button);
            using var stage = new Stage(fighter);
            for (int i = 0; i < 12; i++, h.Step(1))
            {
                Assert.IsNull(Offset(fighter, h));
                stage.Draw(h);
                Assert.AreNotEqual(Kneel, stage.Key);
            }
        }

        [Test]
        public void AnEarlierJumpingMediumPunch_IsForgotten([ValueSource(nameof(Fighters))] string fighter)
        {
            var h = JumpIn(fighter, InputBits.MP, 400);
            h.Step(6);
            Assert.IsNotNull(Offset(fighter, h));
            h.Step(6, h.P1Dir(8));
            Assert.IsTrue(h.StepUntil(x => x.P1.ActionId == ActionId.Landing, 80), "a plain jump after it");
            Assert.IsNull(Offset(fighter, h));
        }

        // ------------------------------------------------------------------ letting go

        [TestCase("jump", 8, InputBits.None)]
        [TestCase("attack", 5, InputBits.LP)]
        [TestCase("low attack", 2, InputBits.MK)]
        [TestCase("heavy", 5, InputBits.HP)]
        public void AnythingPressed_LetsGoOfTheKneel_WithinAFewFrames(string what, int dir, InputBits buttons)
        {
            foreach (string fighter in Fighters)
            foreach (var punch in Punches)
            foreach (int wait in new[] { 0, 3, 12 })
            {
                using var stage = new Stage(fighter);
                var h = JumpIn(fighter, punch, 400, stage: stage);
                for (int i = 0; i < wait; i++) { h.Step(1); stage.Draw(h); }
                Assert.AreEqual(Kneel, stage.Key);
                int frames = 0;
                do { h.Step(h.P1Dir(dir, buttons)); stage.Draw(h); frames++; }
                while ((stage.Key == Kneel || stage.Animator.BlendWeight < 1f) && frames < 30);
                Assert.LessOrEqual(frames, h.Rules.Config.LandingFrames + 5, $"{fighter} {punch} {what} after {wait}: only the stance is on screen");
                Assert.IsNull(stage.Animator.LandingOffset);
            }
        }

        [Test]
        public void ComboStraightAfterLanding_IsClearBeforeItsFirstActiveFrame([ValueSource(nameof(Fighters))] string fighter)
        {
            using var stage = new Stage(fighter);
            var h = JumpIn(fighter, InputBits.MP, 190, stage: stage);
            bool struck = false;
            for (int i = 0; i < 25 && !struck; i++)
            {
                h.Step((i & 1) == 0 ? h.P1Dir(5, InputBits.MP) : default);
                stage.Draw(h);
                if (!h.P1InMove("5MP")) continue;
                struck = h.P1.ActionFrame >= h.Data.P1.Moves[h.P1.MoveIndex].Startup;
                Assert.AreEqual("5MP", stage.Key);
                if (struck) Assert.AreEqual(1f, stage.Animator.BlendWeight, 1e-4f);
            }
            Assert.IsTrue(struck);
        }

        [Test]
        public void BeingHit_SnapsOutOfIt([ValueSource(nameof(Fighters))] string fighter)
        {
            using var stage = new Stage(fighter);
            var h = JumpIn(fighter, InputBits.MP, 160, guard: true, stage: stage);
            bool hit = false;
            for (int i = 0; i < 60 && !hit; i++)
            {
                h.Step(default, (i & 1) == 0 ? h.P2Dir(5, InputBits.LP) : default);
                stage.Draw(h);
                hit = h.P1.ActionId.IsReaction();
                if (!hit) continue;
                Assert.AreNotEqual(Kneel, stage.Key);
                Assert.AreEqual(1f, stage.Animator.BlendWeight, 1e-4f);
            }
            Assert.IsTrue(hit);
        }

        // ------------------------------------------------------------------ the floor

        [Test]
        public void KneeFootAndFist_MeetTheFloor_AndStayPut([ValueSource(nameof(Fighters))] string fighter, [ValueSource(nameof(Punches))] InputBits punch, [Values(190, 400)] int distance,
                                                            [Values(false, true)] bool fromRight)
        {
            using var stage = new Stage(fighter);
            var h = JumpIn(fighter, punch, distance, fromRight: fromRight, stage: stage);
            Vector3 knee = default, foot = default, fist = default;
            for (int offset = 0; offset <= 13; offset++)
            {
                if (offset > 0) { h.Step(1); stage.Draw(h); }
                Assert.AreEqual(offset, stage.Animator.LandingOffset);
                if (offset < 4) continue;
                float a = stage.Lowest(HumanBodyBones.RightLowerLeg, false), b = stage.Lowest(HumanBodyBones.LeftFoot), c = stage.Lowest(HumanBodyBones.RightHand);
                Assert.That(a, Is.InRange(-0.03f, 0.03f), $"knee on frame {offset}");
                Assert.That(stage.Lowest(HumanBodyBones.RightToes), Is.InRange(-0.03f, 0.03f), $"rear toes on frame {offset}");
                Assert.That(b, Is.InRange(-0.03f, 0.03f), $"front foot on frame {offset}");
                Assert.That(c, Is.InRange(-0.03f, 0.03f), $"fist on frame {offset}");
                Vector3 k = stage.Bone(HumanBodyBones.RightLowerLeg), f = stage.Bone(HumanBodyBones.LeftFoot), p = stage.Bone(HumanBodyBones.RightMiddleProximal);
                if (offset == 4) { knee = k; foot = f; fist = p; }
                Assert.Less(Vector3.Distance(knee, k), 0.015f, $"knee slides on frame {offset}");
                Assert.Less(Vector3.Distance(foot, f), 0.015f, $"front foot slides on frame {offset}");
                Assert.Less(Vector3.Distance(fist, p), 0.02f, $"fist slides on frame {offset}");
                Assert.Less(stage.Bone(HumanBodyBones.Hips).y, 0.62f, "down, not standing");
            }
        }

        /// <summary>The bowed head stays out of the opponent, from the touchdown until the fighter is up again.</summary>
        [Test]
        public void HeadStaysClear_OfTheOpponent([ValueSource(nameof(Fighters))] string fighter, [ValueSource(nameof(Punches))] InputBits punch, [Values(false, true)] bool fromRight,
            [Values(5, 6)] int dir)
        {
            using var stage = new Stage(fighter);
            var h = JumpIn(fighter, punch, 190, fromRight: fromRight, stage: stage);
            for (int i = 0; i < 42; i++)
            {
                if (i > 0) { h.Step(h.P1Dir(dir)); stage.Draw(h); }
                Assert.Less(stage.HeadInOther(), 0.03f, $"head in the opponent {i} frames after landing");
            }
        }

        [Test]
        public void Rising_GoesOnWithoutAJump([ValueSource(nameof(Fighters))] string fighter, [ValueSource(nameof(Punches))] InputBits punch, [Values(5, 6, 4, 2)] int dir)
        {
            using var stage = new Stage(fighter);
            var h = JumpIn(fighter, punch, 400, stage: stage);
            var last = stage.Pose();
            for (int i = 1; i < 60; i++)
            {
                h.Step(h.P1Dir(dir));
                stage.Draw(h);
                var now = stage.Pose();
                float limit = i < 3 ? 0.32f : i == 3 || dir == 2 ? 0.2f : 0.16f; // the drop is as fast as the fall it comes out of, and throws the head on down; a crouch takes the hands down with it
                for (int p = 0; p < now.Length; p++) Assert.Less(Vector3.Distance(last[p], now[p]), limit, $"point {p} on frame {i}, {stage.Key}");
                last = now;
            }
            if (dir == 5) Assert.AreEqual(FighterAnimationSet.Keys.Idle, stage.Key);
            Assert.AreNotEqual(Kneel, stage.Key);
        }

        /// <summary>
        /// A crossfade mixes these values, so an arm that ends a whole turn (4) away from the stance would spin on the way
        /// into the next pose although both poses look alike.
        /// </summary>
        [Test]
        public void Arms_AreNeverAWholeTurnAwayFromTheStance([ValueSource(nameof(Fighters))] string fighter)
        {
            SetOf(fighter).TryGet(Kneel, out var kneel);
            SetOf(fighter).TryGet(FighterAnimationSet.Keys.Idle, out var idle);
            foreach (string side in new[] { "Left", "Right" })
            foreach (string part in new[] { "Arm", "Forearm" })
            {
                string muscle = $"{side} {part} Twist In-Out";
                AnimationCurve Curve(AnimationClip clip) => AnimationUtility.GetEditorCurve(clip, EditorCurveBinding.FloatCurve("", typeof(Animator), muscle));
                var curve = Curve(kneel.clip);
                float stance = Curve(idle.clip).Evaluate(0f);
                Assert.AreEqual(stance, curve.Evaluate(kneel.clip.length), 0.05f, $"{muscle} ends in the stance");
                for (float t = 0f; t < kneel.clip.length; t += 1f / 60f) Assert.Less(Mathf.Abs(curve.Evaluate(t) - stance), 2f, $"{muscle} on frame {t * 60f:0}");
            }
        }

        // ------------------------------------------------------------------ rollback

        [Test]
        public void AfterARollback_ItIsDrawnTheSame([ValueSource(nameof(Fighters))] string fighter, [Values(190, 400)] int distance)
        {
            var states = new List<GameState>();
            using var straight = new Stage(fighter);
            using var rolled = new Stage(fighter);
            var h = JumpIn(fighter, InputBits.MP, distance, stage: straight, states: states);
            int touchdown = states.Count - 1;
            for (int i = 0; i < 12; i++) { h.Step(1); states.Add(h.State); straight.Draw(h); }

            void Draw(GameState s) { h.State = s; rolled.Draw(h); }
            for (int i = 0; i <= touchdown + 1; i++) Draw(states[i]);
            // guessed wrong: strikes after landing, and the correction arrives five frames later
            for (int i = 0; i < 5; i++) { h.Step(h.P1Dir(5, InputBits.LP)); rolled.Draw(h); }
            Assert.AreNotEqual(Kneel, rolled.Key);
            Draw(states[touchdown - 2]);
            for (int i = touchdown + 6; i < states.Count; i++) Draw(states[i]);

            Assert.AreEqual(straight.Key, rolled.Key);
            Assert.AreEqual(straight.Animator.CurrentTime, rolled.Animator.CurrentTime, 1e-9);
            var a = straight.Pose();
            var b = rolled.Pose();
            for (int p = 0; p < a.Length; p++) Assert.Less(Vector3.Distance(a[p], b[p]), 2e-3f, $"point {p}");
        }

        [Test]
        public void HowCloseItCameDown_IsForDrawing_AndNotInTheHash()
        {
            var h = JumpIn("Kaito", InputBits.MP);
            Assert.Greater(h.P1.LandGap, 0);
            uint before = GameState.Hash(ref h.State);
            var plain = h.State;
            plain.P1.LandGap = 0;
            Assert.AreEqual(before, GameState.Hash(ref plain));
            for (int i = 0; i < 60; i++)
            {
                var input = h.P1Dir(i % 9 + 1, i % 7 == 0 ? InputBits.MP : InputBits.None);
                h.Step(input);
                h.Events.Clear();
                do Simulation.Step(ref plain, input, default, h.Data, h.Events); while (plain.Slow.Held);
                Assert.AreEqual(GameState.Hash(ref h.State), GameState.Hash(ref plain), "the sim never reads it");
            }
        }

        // ------------------------------------------------------------------ hit out of the air

        /// <summary>P1 jumps in and P2's strike meets them in the air. Stops on the first frame of the hit.</summary>
        static SimHarness MeetInTheAir(string fighter, int dir, InputBits button, Stage stage)
        {
            for (int at = 8; at < 44; at++)
            {
                var h = new SimHarness(null, TestCharacters.ByName(fighter), TestCharacters.ByName(Other(fighter)));
                h.Place(-Units.Cm(75), Units.Cm(75));
                for (int i = 0; i < 60; i++)
                {
                    h.Step(i < 6 ? h.P1Dir(9) : default, i == at ? h.P2Dir(dir, button) : default);
                    if (h.P1.ActionId != ActionId.AirHit) continue;
                    stage.Draw(h);
                    return h;
                }
            }
            Assert.Fail("never met");
            return null;
        }

        [Test]
        public void HitOutOfTheAir_TurnsUpright_AndLandsOnTheKnee([ValueSource(nameof(Fighters))] string fighter,
            [Values(InputBits.LP, InputBits.HP)] InputBits button, [Values(5, 6, 4)] int held)
        {
            using var stage = new Stage(fighter);
            var h = MeetInTheAir(fighter, 5, button, stage);
            Vector3[] last = null;
            int down = 0;
            for (int i = 0; i < 140 && down < 60; i++)
            {
                bool still = h.P1.Hitstop > 0;
                h.Step(h.P1Dir(held));
                stage.Draw(h);
                var now = stage.Pose();
                if (last != null && !still)
                    for (int p = 0; p < now.Length; p++) Assert.Less(Vector3.Distance(last[p], now[p]), 0.37f, $"point {p}, {down} frames down, {stage.Key}");
                last = now;
                Assert.AreNotEqual(ActionId.Knockdown, h.P1.ActionId);
                if (!h.P1.Airborne && ++down == 1)
                {
                    Assert.AreEqual(Kneel, stage.Key);
                    Assert.Greater(stage.Bone(HumanBodyBones.Head).y, stage.Bone(HumanBodyBones.Hips).y + 0.2f, "comes down head up");
                    Assert.Less(stage.Bone(HumanBodyBones.LeftFoot).y, stage.Bone(HumanBodyBones.Hips).y, "feet first");
                }
                if (down > 0 && down <= h.Rules.Config.KneelLandingFrames) Assert.AreEqual(down - 1, stage.Animator.LandingOffset, "through the whole rise");
            }
            Assert.AreEqual(60, down);
            Assert.AreNotEqual(Kneel, stage.Key);
        }

        // ------------------------------------------------------------------ getting up from the floor

        /// <summary>Whatever the victim holds or mashes, a fall is followed by its own clip from the floor to the stance, all of it.</summary>
        [Test]
        public void AfterAKnockdown_TheWholeGetUpIsDrawn([ValueSource(nameof(Fighters))] string fighter, [Values("none", "back", "down", "forward", "mash")] string what)
        {
            var other = Other(fighter);
            using var stage = new Stage(fighter);
            var h = new SimHarness(null, TestCharacters.ByName(fighter), TestCharacters.ByName(other));
            h.Place(-Units.Cm(50), Units.Cm(50));
            int frames = 0, first = -1, last = -1;
            string key = null;
            for (int i = 0; i < 160; i++)
            {
                int dir = what == "back" ? 4 : what == "down" ? 2 : what == "forward" ? 6 : 5;
                var mash = what == "mash" && i > 30 && (i & 1) == 0 ? InputBits.LP | InputBits.HK : InputBits.None;
                h.Step(i < 20 ? h.P1Dir(6) : h.P1Dir(dir, mash), i == 0 ? h.P2Dir(2, InputBits.HK) : default);
                stage.Draw(h);
                if (h.P1.ActionId != ActionId.Knockdown) { if (frames > 0) break; continue; }
                if (h.P1.Hitstop > 0) continue;
                int at = Mathf.RoundToInt((float)(stage.Animator.CurrentTime * Simulation.TicksPerSecond));
                if (frames == 0) { key = stage.Key; first = at; }
                Assert.AreEqual(key, stage.Key, "one clip from the floor to the stance");
                Assert.GreaterOrEqual(at, last, "never back");
                last = at;
                frames++;
            }
            Assert.AreEqual(FighterAnimationSet.Keys.KnockdownLeg, key);
            Assert.AreEqual(h.Rules.Config.KnockdownFrames, frames);
            Assert.LessOrEqual(first, 1);
            Assert.GreaterOrEqual(last, h.Rules.Config.KnockdownFrames - 2, "to its last frame");
        }
    }
}
