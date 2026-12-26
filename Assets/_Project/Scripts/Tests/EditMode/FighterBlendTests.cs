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
    /// Crossfades, phase retiming and the view-only extras: blends are timed in sim frames, never cover an active
    /// frame, and reactions snap; strike poses land on the first active frame for both fighters.
    /// </summary>
    public class FighterBlendTests
    {
        static readonly RulesConfig Rules = RulesConfig.Default;

        static readonly BlendCategory[] AllFrom =
        {
            BlendCategory.Neutral, BlendCategory.Guard, BlendCategory.Attack, BlendCategory.Reaction, BlendCategory.Air,
            BlendCategory.Landing, BlendCategory.Dash, BlendCategory.Down, BlendCategory.Pose, BlendCategory.Kneel,
        };

        static FighterAnimationSet LoadSet(string fighter)
        {
            var set = AssetDatabase.LoadAssetAtPath<FighterAnimationSet>(AnimationSetGenerator.PathFor(fighter));
            Assert.IsNotNull(set, $"{fighter} animation set");
            return set;
        }

        static FighterState InMove(CharacterTable t, string id, int actionFrame) =>
            new FighterState { Action = CharacterTable.ActionFor(t.IndexOf(id)), ActionFrame = (short)actionFrame };

        // ------------------------------------------------------------------ blend weight and table

        [Test]
        public void BlendWeight_RisesOneStepPerSimFrame()
        {
            Assert.AreEqual(0.25f, FighterAnimator.BlendWeightAt(1, 4), 1e-6f);
            Assert.AreEqual(0.5f, FighterAnimator.BlendWeightAt(2, 4), 1e-6f);
            Assert.AreEqual(0.75f, FighterAnimator.BlendWeightAt(3, 4), 1e-6f);
            Assert.AreEqual(1f, FighterAnimator.BlendWeightAt(4, 4), 1e-6f);
            Assert.AreEqual(1f, FighterAnimator.BlendWeightAt(9, 4), 1e-6f);
            Assert.AreEqual(1f, FighterAnimator.BlendWeightAt(1, 0), 1e-6f, "0 frames snaps");
        }

        [Test]
        public void IntoReactions_AlwaysSnaps()
        {
            var table = AnimationBlendTable.Defaults;
            foreach (var from in AllFrom)
            {
                Assert.AreEqual(0, table.FramesFor(from, "5HK", BlendCategory.Reaction, FighterAnimationSet.Keys.HitStand), $"{from} > hit");
                Assert.AreEqual(0, table.FramesFor(from, "Idle", BlendCategory.Reaction, FighterAnimationSet.Keys.HitCrouch), $"{from} > crouch hit");
            }
            foreach (var a in new[] { ActionId.Hitstun, ActionId.CrouchHitstun, ActionId.AirHit, ActionId.Thrown, ActionId.KO, ActionId.Crumple, ActionId.WallSplat })
                Assert.AreEqual(BlendCategory.Reaction, AnimationBlendTable.CategoryOf(a), a.ToString());
        }

        [Test]
        public void IntoAKnockdown_AHitSnaps_AndALandingFlows()
        {
            var shipped = AssetDatabase.LoadAssetAtPath<AnimationBlendTable>("Assets/_Project/ScriptableObjects/Animation/BlendTable.asset");
            Assert.IsNotNull(shipped, "shipped blend table");
            foreach (var table in new[] { AnimationBlendTable.Defaults, shipped })
            {
                foreach (var from in AllFrom)
                    foreach (string key in new[] { FighterAnimationSet.Keys.Knockdown, FighterAnimationSet.Keys.KnockdownBody, FighterAnimationSet.Keys.KnockdownLeg })
                        Assert.AreEqual(0, table.FramesFor(from, "Idle", BlendCategory.Down, key), $"{from} > {key}");
                Assert.AreEqual(3, table.FramesFor(BlendCategory.Reaction, "AirHit", BlendCategory.Down, FighterAnimationSet.Keys.KnockdownLand), "juggle > floor");
                Assert.AreEqual(5, table.FramesFor(BlendCategory.Attack, "ThrowHold", BlendCategory.Reaction, FighterAnimationSet.Keys.ThrowTech), "grip > escape");
                Assert.AreEqual(5, table.FramesFor(BlendCategory.Reaction, "ThrowVictim", BlendCategory.Down, FighterAnimationSet.Keys.KnockdownLand), "throw > floor");
            }
        }

        [Test]
        public void Table_StartingValues()
        {
            var t = AnimationBlendTable.Defaults;
            Assert.AreEqual(4, t.FramesFor(BlendCategory.Neutral, "Idle", BlendCategory.Neutral, "Crouch"), "stand > crouch");
            Assert.AreEqual(5, t.FramesFor(BlendCategory.Neutral, "WalkForward", BlendCategory.Neutral, "Idle"), "walk > idle");
            Assert.AreEqual(2, t.FramesFor(BlendCategory.Neutral, "Idle", BlendCategory.Guard, "BlockStand"), "block in");
            Assert.AreEqual(4, t.FramesFor(BlendCategory.Guard, "BlockStand", BlendCategory.Neutral, "Idle"), "block out");
            Assert.AreEqual(2, t.FramesFor(BlendCategory.Attack, "5LP", BlendCategory.Attack, "5LP"), "chain");
            Assert.AreEqual(3, t.FramesFor(BlendCategory.Attack, "5HK", BlendCategory.Neutral, "Idle"), "recovery > idle");
            Assert.AreEqual(3, t.FramesFor(BlendCategory.Landing, "Landing", BlendCategory.Neutral, "Idle"), "landing > idle");
            Assert.AreEqual(2, t.FramesFor(BlendCategory.Air, "PreJump", BlendCategory.Air, "JumpNeutral"), "takeoff");
            Assert.AreEqual(2, t.FramesFor(BlendCategory.Air, "JumpNeutral", BlendCategory.Landing, "Landing"), "land");
        }

        [Test]
        public void EntryOverride_WinsOverTheTable_ButNotOverTheStartupClamp()
        {
            var kaito = TestCharacters.Kaito;
            var f = InMove(kaito, "5HP", 1);
            var entry = new FighterAnimationSet.Entry { key = "5HP", overrideBlend = true, blendIn = 30 };
            int frames = FighterAnimator.BlendFramesFor(BlendCategory.Neutral, "Idle", BlendCategory.Attack, "5HP", entry, f, kaito, AnimationBlendTable.Defaults);
            Assert.AreEqual(kaito.MoveFor(f.Action).Startup - 1, frames);

            entry.blendIn = 0;
            Assert.AreEqual(0, FighterAnimator.BlendFramesFor(BlendCategory.Neutral, "Idle", BlendCategory.Attack, "5HP", entry, f, kaito, AnimationBlendTable.Defaults));
        }

        // ------------------------------------------------------------------ markers on the real sets

        [TestCase("Kaito")]
        [TestCase("Ren")]
        public void EveryMarkedMove_HasFullWeight_AndTheStrikeKey_OnItsFirstActiveFrame(string fighter)
        {
            var t = TestCharacters.ByName(fighter);
            var set = LoadSet(fighter);
            int checkedMoves = 0;
            foreach (var entry in set.entries)
            {
                if (!entry.HasStrikeMarkers || entry.clip == null || t.IndexOf(entry.key) < 0) continue;
                var move = t.Moves[t.IndexOf(entry.key)];
                var first = InMove(t, entry.key, move.Startup);
                var last = InMove(t, entry.key, move.Startup + move.Active - 1);

                foreach (var from in AllFrom)
                {
                    int n = FighterAnimator.BlendFramesFor(from, "Idle", BlendCategory.Attack, entry.key, entry, first, t, set.blendTable != null ? set.blendTable : AnimationBlendTable.Defaults);
                    Assert.AreEqual(1f, FighterAnimator.BlendWeightAt(move.Startup, n), $"{fighter} {entry.key} from {from}: blend {n}f");
                }
                Assert.AreEqual(entry.strikeStart, FighterAnimator.ClipTime(entry, first, t, Rules) * 60.0, 1e-3,
                                $"{fighter} {entry.key}: first active frame shows clip frame {entry.strikeStart}");
                Assert.AreEqual(entry.strikeEnd, FighterAnimator.ClipTime(entry, last, t, Rules) * 60.0, 1e-3,
                                $"{fighter} {entry.key}: last active frame shows clip frame {entry.strikeEnd}");
                checkedMoves++;
            }
            Assert.GreaterOrEqual(checkedMoves, 30, "normals, jump attacks, specials, supers and throws carry markers");
        }

        [TestCase("5MP")]
        [TestCase("5MK")]
        [TestCase("2HP")]
        [TestCase("2HK")]
        public void Ren_StrikePose_HoldsThroughEveryActiveFrame(string id)
        {
            var ren = TestCharacters.Ren;
            Assert.IsTrue(LoadSet("Ren").TryGet(id, out var entry));
            Assert.IsTrue(entry.HasStrikeMarkers, $"{id} has markers");
            var move = ren.Moves[ren.IndexOf(id)];
            for (int frame = move.Startup; frame < move.Startup + move.Active; frame++)
            {
                double clipFrame = FighterAnimator.ClipTime(entry, InMove(ren, id, frame), ren, Rules) * 60.0;
                Assert.That(clipFrame, Is.InRange(entry.strikeStart - 1e-3, entry.strikeEnd + 1e-3), $"Ren {id} frame {frame}");
            }
            double beforeStrike = FighterAnimator.ClipTime(entry, InMove(ren, id, move.Startup - 1), ren, Rules) * 60.0;
            Assert.Less(beforeStrike, entry.strikeStart, "still winding up on the last startup frame");
        }

        [Test]
        public void StrikePhase_FitsEachPhaseToItsSpan()
        {
            // 8 startup, 3 active, 10 recovery onto a 20-frame clip struck at 5 to 7.
            const int s = 8, a = 3, r = 10, total = s + a - 1 + r;
            Assert.AreEqual(0.0, FighterAnimator.StrikePhaseFrame(0, s, a, total, 5, 7, 20), 1e-9);
            Assert.AreEqual(5.0, FighterAnimator.StrikePhaseFrame(s - 1, s, a, total, 5, 7, 20), 1e-9);
            Assert.AreEqual(6.0, FighterAnimator.StrikePhaseFrame(s, s, a, total, 5, 7, 20), 1e-9);
            Assert.AreEqual(7.0, FighterAnimator.StrikePhaseFrame(s + a - 2, s, a, total, 5, 7, 20), 1e-9);
            Assert.AreEqual(20.0, FighterAnimator.StrikePhaseFrame(total, s, a, total, 5, 7, 20), 1e-9);
            // 1-frame startup and 1 active frame: struck at once, no division by zero.
            Assert.AreEqual(5.0, FighterAnimator.StrikePhaseFrame(0, 1, 1, 10, 5, 5, 20), 1e-9);
        }

        [TestCase("Kaito")]
        [TestCase("Ren")]
        public void Clips_MatchTheTimingTheMarkersAssume(string fighter)
        {
            var set = LoadSet(fighter);
            var t = TestCharacters.ByName(fighter);
            int found = 0;
            foreach (var timing in AnimationPhaseMarkers.For(fighter))
            {
                if (t.IndexOf(timing.Key) < 0) continue; // a shared clip this fighter has no move for
                Assert.IsTrue(set.TryGet(timing.Key, out var e), $"{fighter} {timing.Key} has a clip");
                Assert.AreEqual(timing.Frames, Mathf.RoundToInt(e.clip.length * 60f), $"{fighter} {timing.Key} clip frames");
                Assert.IsTrue(e.HasStrikeMarkers, timing.Key);
                Assert.AreEqual(timing.StrikeStart, e.strikeStart, timing.Key);
                Assert.AreEqual(timing.StrikeEnd, e.strikeEnd, timing.Key);
                found++;
            }
            TestContext.WriteLine($"{fighter}: {found} marked clips");
            Assert.GreaterOrEqual(found, 30);
        }

        [TestCase("Kaito")]
        [TestCase("Ren")]
        public void EveryMoveWithAClip_HasMarkers(string fighter)
        {
            var set = LoadSet(fighter);
            var t = TestCharacters.ByName(fighter);
            var missing = t.Moves.Where(m => set.TryGet(m.Id, out var e) && !e.HasStrikeMarkers).Select(m => m.Id).ToArray();
            Assert.IsEmpty(missing, $"{fighter} moves with a clip but no strike markers");
        }

        [TestCase("Kaito")]
        [TestCase("Ren")]
        public void HitReactions_OpenOnTheImpactKey_DuringHitstop(string fighter)
        {
            var set = LoadSet(fighter);
            var t = TestCharacters.ByName(fighter);
            foreach (var key in AnimationPhaseMarkers.Reactions)
            {
                Assert.IsTrue(set.TryGet(key, out var e), key);
                var action = key == FighterAnimationSet.Keys.HitStand ? ActionId.Hitstun : ActionId.CrouchHitstun;
                // Frame 1 of a 40-frame stun, frozen there by hitstop.
                var f = new FighterState { Action = (short)action, ActionFrame = 1, Stun = 40, Hitstop = 10 };
                Assert.AreEqual(AnimationPhaseMarkers.ReactionSnapFrame, FighterAnimator.ClipTime(e, f, t, Rules) * 60.0, 1e-3, key);
                // and it reaches the end of the clip as the stun runs out
                f.ActionFrame = 40; f.Stun = 1; f.Hitstop = 0;
                Assert.Greater(FighterAnimator.ClipTime(e, f, t, Rules) * 60.0, 18.0, key);
            }
        }

        // ------------------------------------------------------------------ the sampler on a test rig

        GameObject _root;
        Transform _bone;
        FighterAnimationSet _set;
        FighterAnimator _animator;
        AnimationClip _at0, _at1;

        [SetUp]
        public void SetUp()
        {
            _root = new GameObject("Fighter");
            _bone = new GameObject("Bone").transform;
            _bone.SetParent(_root.transform, false);
            var animator = _root.AddComponent<Animator>();
            _at0 = Constant("Zero", 0f);
            _at1 = Constant("One", 1f);
            _set = ScriptableObject.CreateInstance<FighterAnimationSet>();
            Add(FighterAnimationSet.Keys.Idle, _at0, true, FighterAnimationSet.Timing.Native);
            Add(FighterAnimationSet.Keys.Crouch, _at1, true, FighterAnimationSet.Timing.Native);
            Add(FighterAnimationSet.Keys.HitStand, _at1, false, FighterAnimationSet.Timing.MatchFrames);
            Add("5LP", _at1, false, FighterAnimationSet.Timing.MatchFrames);
            Add(FighterAnimationSet.Keys.Win, _at1, false, FighterAnimationSet.Timing.MatchFrames);
            _animator = new FighterAnimator(animator, _set);
        }

        [TearDown]
        public void TearDown()
        {
            _animator.Dispose();
            Object.DestroyImmediate(_root);
            Object.DestroyImmediate(_set);
            Object.DestroyImmediate(_at0);
            Object.DestroyImmediate(_at1);
        }

        static AnimationClip Constant(string name, float x)
        {
            var clip = new AnimationClip { name = name };
            clip.SetCurve("Bone", typeof(Transform), "localPosition.x", AnimationCurve.Constant(0f, 1f, x));
            clip.SetCurve("Bone", typeof(Transform), "localPosition.y", AnimationCurve.Constant(0f, 1f, 0f));
            clip.SetCurve("Bone", typeof(Transform), "localPosition.z", AnimationCurve.Constant(0f, 1f, 0f));
            return clip;
        }

        void Add(string key, AnimationClip clip, bool loop, FighterAnimationSet.Timing timing) =>
            _set.entries.Add(new FighterAnimationSet.Entry { key = key, clip = clip, loop = loop, timing = timing });

        void Pose(ActionId action, int frame, byte hitstop = 0) =>
            _animator.Pose(new FighterState { Action = (short)action, ActionFrame = (short)frame, Stun = 20, Hitstop = hitstop },
                           TestCharacters.Kaito, Rules);

        [Test]
        public void StandToCrouch_CrossfadesOverFourSimFrames()
        {
            Pose(ActionId.Stand, 30);
            Assert.AreEqual(0f, _bone.localPosition.x, 1e-4f);
            for (int frame = 1; frame <= 5; frame++)
            {
                Pose(ActionId.Crouch, frame);
                Assert.AreEqual(Mathf.Min(1f, frame / 4f), _bone.localPosition.x, 1e-3f, $"crouch frame {frame}");
                Assert.AreEqual(Mathf.Min(1f, frame / 4f), _animator.BlendWeight, 1e-5f);
            }
            Assert.IsNull(_animator.FromKey, "blend finished");
        }

        [Test]
        public void AFlow_BeginsAndEndsSoftly()
        {
            Assert.AreEqual(0f, FighterAnimator.FlowWeight(0f), 1e-6f);
            Assert.AreEqual(0.5f, FighterAnimator.FlowWeight(0.5f), 1e-6f);
            Assert.AreEqual(1f, FighterAnimator.FlowWeight(1f), 1e-6f);
            Assert.Less(FighterAnimator.FlowWeight(0.1f), 0.03f);
            Assert.Greater(FighterAnimator.FlowWeight(0.9f), 0.97f);

            Pose(ActionId.Stand, 30);
            Assert.IsTrue(_animator.PoseAt(FighterAnimationSet.Keys.Win, 0f));
            Assert.Less(_bone.localPosition.x, 0.03f, "the victory pose does not jump out of the stance");
            Assert.IsTrue(_animator.PoseAt(FighterAnimationSet.Keys.Win, 0.5f));
            Assert.AreEqual(1f, _bone.localPosition.x, 1e-3f);
        }

        [Test]
        public void Hitstop_FreezesTheBlend()
        {
            Pose(ActionId.Stand, 30);
            Pose(ActionId.Crouch, 2);
            float held = _bone.localPosition.x;
            for (int i = 0; i < 5; i++) Pose(ActionId.Crouch, 2); // same sim frame rendered again
            Assert.AreEqual(held, _bone.localPosition.x, 1e-5f);
            Assert.AreEqual(0.5f, held, 1e-3f);
        }

        [Test]
        public void GettingHit_SnapsOnTheContactFrame()
        {
            Pose(ActionId.Stand, 30);
            Pose(ActionId.Hitstun, 1, hitstop: 12);
            Assert.AreEqual(0, _animator.BlendFrames);
            Assert.AreEqual(1f, _bone.localPosition.x, 1e-4f);
        }

        [Test]
        public void ComboReHit_RestartsTheReaction_WithoutBlending()
        {
            Pose(ActionId.Stand, 30);
            Pose(ActionId.Hitstun, 1);
            Pose(ActionId.Hitstun, 6);
            Pose(ActionId.Hitstun, 1); // the next hit of the combo
            Assert.AreEqual(0, _animator.BlendFrames);
            Assert.AreEqual(1f, _animator.BlendWeight);
        }

        [Test]
        public void ChainIntoTheSameMove_StartsANewBlend_ClampedUnderStartup()
        {
            var kaito = TestCharacters.Kaito;
            _animator.Pose(InMove(kaito, "5LP", 8), kaito, Rules);
            _animator.Pose(InMove(kaito, "5LP", 1), kaito, Rules); // chained: same move from frame 1
            int startup = kaito.MoveFor(InMove(kaito, "5LP", 1).Action).Startup;
            Assert.AreEqual(Mathf.Min(2, startup - 1), _animator.BlendFrames);
            Assert.AreEqual("5LP", _animator.FromKey, "fading out of the extended fist");
            Assert.AreEqual(0.5f, _animator.BlendWeight, 1e-5f);
        }

        [Test]
        public void StagedPose_StillSamples_AndTheFightBlendsOutOfIt()
        {
            Assert.IsTrue(_animator.PoseAt(FighterAnimationSet.Keys.Win, 0.5f));
            Assert.AreEqual(1f, _bone.localPosition.x, 1e-4f);
            Assert.AreEqual(FighterAnimationSet.Keys.Win, _animator.CurrentKey);
            Assert.AreEqual(0, _animator.BlendFrames, "staged poses snap");

            Pose(ActionId.Stand, 1);
            Assert.AreEqual(4, _animator.BlendFrames, "pose > fight uses the table");
            Assert.AreEqual(0.75f, _bone.localPosition.x, 1e-3f);
            Assert.IsFalse(_animator.PoseAt("NoSuchKey", 0f));
        }

        [Test]
        public void RollbackToADifferentState_BlendsFromWhatWasShown()
        {
            Pose(ActionId.Stand, 30);
            Pose(ActionId.Crouch, 4); // fully crouched
            Pose(ActionId.Stand, 2);  // a rollback corrects the state: stood up two frames ago
            Assert.AreEqual(4, _animator.BlendFrames);
            Assert.AreEqual(0.5f, _bone.localPosition.x, 1e-3f, "half way out of the crouch that was on screen");
        }

        // ------------------------------------------------------------------ blending off, and the viewer's demo

        [TestCase("Kaito")]
        [TestCase("Ren")]
        public void BlendingOff_StretchesEveryClipEvenly_LikeBefore(string fighter)
        {
            var t = TestCharacters.ByName(fighter);
            var set = LoadSet(fighter);
            int compared = 0;
            foreach (var f in BlendDemo.Build(t).Concat(AnimationPhaseMarkers.Normals.SelectMany(n =>
                         Enumerable.Range(1, t.Moves[t.IndexOf(n.Key)].Total).Select(i => InMove(t, n.Key, i)))))
            {
                if (!set.TryGet(FighterAnimator.KeyFor(f, t), out var e)) continue;
                // The formula the sampler had before markers existed.
                float length = Mathf.Max(e.clip.length, 1f / 60f);
                int elapsed = Mathf.Max(0, f.ActionFrame - 1);
                double old = e.timing == FighterAnimationSet.Timing.Native
                    ? elapsed / 60.0
                    : elapsed / (double)Mathf.Max(1, FighterAnimator.DurationFrames(f, t, Rules)) * length;
                old = e.loop ? old % length : old < length ? old : length - 1e-4;
                Assert.AreEqual(old, FighterAnimator.ClipTime(e, f, t, Rules, retime: false), 1e-6, $"{fighter} {e.key} frame {f.ActionFrame}");
                compared++;
            }
            Assert.Greater(compared, 300);
        }

        [Test]
        public void BlendingOff_Cuts_AndSwitchesLive()
        {
            Assert.IsTrue(_animator.Blending, "on by default");
            Pose(ActionId.Stand, 30);
            Pose(ActionId.Crouch, 1);
            Assert.AreEqual(0.25f, _bone.localPosition.x, 1e-3f);
            _animator.Blending = false;
            Pose(ActionId.Crouch, 2); // switched off in the middle of a blend
            Assert.AreEqual(1f, _bone.localPosition.x, 1e-4f);
            Pose(ActionId.Stand, 1);
            Assert.AreEqual(0f, _bone.localPosition.x, 1e-4f);
            Assert.AreEqual(0f, _animator.BreathWeight);
            _animator.Blending = true;
            Pose(ActionId.Crouch, 1);
            Assert.AreEqual(0.25f, _bone.localPosition.x, 1e-3f);
        }

        [Test]
        public void ViewerScene_HasFrameDataForTheDemo_AndItRunsBothWays()
        {
            var scene = UnityEditor.SceneManagement.EditorSceneManager.OpenPreviewScene(AnimationViewerBuilder.ScenePath);
            try
            {
                var viewer = scene.GetRootGameObjects().Select(g => g.GetComponent<AnimationViewer>()).First(v => v != null);
                var list = new SerializedObject(viewer).FindProperty("fighters");
                Assert.AreEqual(2, list.arraySize);
                for (int i = 0; i < 2; i++)
                {
                    var el = list.GetArrayElementAtIndex(i);
                    var animator = (Animator)el.FindPropertyRelative("animator").objectReferenceValue;
                    var set = (FighterAnimationSet)el.FindPropertyRelative("animations").objectReferenceValue;
                    var character = (ConceptHaus.Fighting.Data.CharacterData)el.FindPropertyRelative("character").objectReferenceValue;
                    Assert.IsNotNull(character, "character data");
                    animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                    var table = character.Bake();
                    float on = LargestHandStep(animator, set, table, true), off = LargestHandStep(animator, set, table, false);
                    TestContext.WriteLine($"{table.Name}: largest neutral hand step on {on * 100f:0.0} cm, off {off * 100f:0.0} cm");
                    Assert.Greater(off, 0.1f, "the model is animated, and it pops with blending off");
                    Assert.Less(on, off * 0.6f, "blending spreads the pop over several frames");
                }
            }
            finally { UnityEditor.SceneManagement.EditorSceneManager.ClosePreviewScene(scene); }
        }

        /// <summary>Largest one-frame move of the right hand between neutral states of the demo.</summary>
        static float LargestHandStep(Animator animator, FighterAnimationSet set, CharacterTable t, bool blending)
        {
            var sampler = new FighterAnimator(animator, set) { Blending = blending };
            var hand = animator.GetBoneTransform(HumanBodyBones.RightHand);
            float largest = 0f;
            Vector3 last = Vector3.zero;
            bool wasNeutral = false;
            foreach (var f in BlendDemo.Build(t))
            {
                sampler.Pose(f, t, Rules);
                bool neutral = f.ActionId == ActionId.Stand || f.ActionId == ActionId.Crouch;
                if (neutral && wasNeutral) largest = Mathf.Max(largest, Vector3.Distance(hand.position, last));
                last = hand.position;
                wasNeutral = neutral;
            }
            sampler.Dispose();
            return largest;
        }

        // ------------------------------------------------------------------ re-hit flinch

        [Test]
        public void Rehit_OnlyWhenAlreadyInStun()
        {
            var hit = new FighterState { Action = (short)ActionId.Hitstun, ActionFrame = 1, ComboHits = 2 };
            Assert.IsTrue(FighterAnimator.IsRehit((short)ActionId.Hitstun, hit));
            Assert.IsTrue(FighterAnimator.IsRehit((short)ActionId.CrouchHitstun, hit));
            Assert.IsTrue(FighterAnimator.IsRehit((short)ActionId.Blockstun, new FighterState { Action = (short)ActionId.Blockstun }));
            Assert.IsFalse(FighterAnimator.IsRehit((short)ActionId.Stand, hit), "first hit");
            Assert.IsFalse(FighterAnimator.IsRehit(CharacterTable.ActionFor(0), hit), "hit out of a move");
            Assert.IsFalse(FighterAnimator.IsRehit((short)ActionId.Hitstun, new FighterState { Action = (short)ActionId.Knockdown }));
            Assert.IsFalse(FighterAnimator.IsRehit(-1, hit), "after a staged pose");
        }

        [Test]
        public void Rehit_PeaksOnTheImpactFrame_AndEndsAfterEightFrames()
        {
            Assert.AreEqual(FighterAnimator.RehitClipPeak, FighterAnimator.RehitClipFrame(1), "frame 1, held through hitstop");
            Assert.AreEqual(FighterAnimator.RehitClipPeak + 1, FighterAnimator.RehitClipFrame(2));
            Assert.AreEqual(FighterAnimator.RehitClipEnd, FighterAnimator.RehitClipFrame(FighterAnimator.RehitFrames));
            Assert.AreEqual(FighterAnimator.RehitClipEnd, FighterAnimator.RehitClipFrame(40));
        }

        [Test]
        public void RehitSide_AlternatesByHitCount_AndPerBlock()
        {
            var hit = new FighterState { Action = (short)ActionId.Hitstun };
            hit.ComboHits = 2; int a = FighterAnimator.RehitSideFor(hit, 0);
            hit.ComboHits = 3; int b = FighterAnimator.RehitSideFor(hit, 0);
            hit.ComboHits = 4; int c = FighterAnimator.RehitSideFor(hit, 7);
            Assert.AreNotEqual(a, b); Assert.AreEqual(a, c, "the hit count decides, nothing else");
            var block = new FighterState { Action = (short)ActionId.Blockstun };
            Assert.AreNotEqual(FighterAnimator.RehitSideFor(block, 0), FighterAnimator.RehitSideFor(block, 1));
        }

        [Test]
        public void Rehit_OnTheRig_PlaysOnLaterHits_FreezesInHitstop_AndRepeats()
        {
            var jolt = new AnimationClip { name = "Jolt" };
            jolt.SetCurve("Bone", typeof(Transform), "localPosition.y", new AnimationCurve(
                new Keyframe(0f, 0f), new Keyframe(FighterAnimator.RehitClipPeak / 60f, 1f), new Keyframe(FighterAnimator.RehitClipEnd / 60f, 0f)));
            var animator = _root.GetComponent<Animator>();
            _set.rehitJolts = new[] { jolt };
            _animator.Dispose(); // one graph per Animator
            var sampler = _animator = new FighterAnimator(animator, _set);
            try
            {
                float[] Run()
                {
                    var ys = new System.Collections.Generic.List<float>();
                    sampler.Pose(new FighterState { Action = (short)ActionId.Stand, ActionFrame = 30 }, TestCharacters.Kaito, Rules);
                    foreach (var f in BlendDemo.Build(TestCharacters.Kaito))
                    {
                        if (!f.ActionId.IsHitstun()) continue;
                        sampler.Pose(f, TestCharacters.Kaito, Rules);
                        ys.Add(_bone.localPosition.y);
                    }
                    return ys.ToArray();
                }
                var first = Run();
                Assert.AreEqual(0f, first[0], 1e-4f, "the first hit has no flinch");
                Assert.Greater(first.Count(y => y > 0.99f), 2 * 12 - 1, "both later hits hold the peak through their hitstop");
                Assert.AreEqual(first, Run(), "same states, same flinches");

                sampler.Blending = false;
                Assert.IsTrue(Run().All(y => Mathf.Abs(y) < 1e-4f), "no flinch with blending off");
            }
            finally { Object.DestroyImmediate(jolt); } // the sampler is disposed in TearDown
        }

        [TestCase("Kaito")]
        [TestCase("Ren")]
        public void Sets_HaveBothFlinches(string fighter)
        {
            var set = LoadSet(fighter);
            Assert.AreEqual(2, set.rehitJolts.Length);
            Assert.IsTrue(set.rehitJolts.All(c => c != null && c.humanMotion), "humanoid muscle clips");
        }

        // ------------------------------------------------------------------ breathing and hitstop shake

        [Test]
        public void Breathing_OnlyOnWalkLongRecoveriesAndTheFloor()
        {
            var kaito = TestCharacters.Kaito;
            Assert.AreEqual(0f, FighterAnimator.BreathFor(new FighterState { Action = (short)ActionId.Stand }, kaito));
            Assert.AreEqual(0f, FighterAnimator.BreathFor(new FighterState { Action = (short)ActionId.Crouch }, kaito));
            Assert.AreEqual(0f, FighterAnimator.BreathFor(new FighterState { Action = (short)ActionId.Hitstun }, kaito));
            Assert.AreEqual(FighterAnimator.WalkBreath, FighterAnimator.BreathFor(new FighterState { Action = (short)ActionId.WalkForward }, kaito));
            Assert.AreEqual(FighterAnimator.RecoveryBreath, FighterAnimator.BreathFor(new FighterState { Action = (short)ActionId.Knockdown }, kaito));

            var hk = kaito.MoveFor(InMove(kaito, "5HK", 1).Action);
            Assert.GreaterOrEqual(hk.Recovery, FighterAnimator.LongRecoveryFrames);
            Assert.AreEqual(0f, FighterAnimator.BreathFor(InMove(kaito, "5HK", hk.Startup), kaito), "active");
            float mid = FighterAnimator.BreathFor(InMove(kaito, "5HK", hk.Startup + hk.Active - 1 + hk.Recovery / 4), kaito);
            Assert.That(mid, Is.GreaterThan(0f).And.LessThan(FighterAnimator.RecoveryBreath));
            Assert.AreEqual(FighterAnimator.RecoveryBreath, FighterAnimator.BreathFor(InMove(kaito, "5HK", hk.Total), kaito), 1e-5f);

            var lp = kaito.MoveFor(InMove(kaito, "5LP", 1).Action);
            Assert.Less(lp.Recovery, FighterAnimator.LongRecoveryFrames);
            Assert.AreEqual(0f, FighterAnimator.BreathFor(InMove(kaito, "5LP", lp.Total), kaito), "short recovery stays clean");
        }

        [Test]
        public void BreathingSlot_IsOptional()
        {
            Assert.IsNull(_set.breathing);
            Pose(ActionId.WalkForward, 10); // no clip for the key: falls back to idle, no breathing layer
            Assert.AreEqual(0f, _bone.localPosition.x, 1e-4f);
        }

        [Test]
        public void HitstopShake_OnlyOnTheVictim_AlternatesAndIsRepeatable()
        {
            var victim = new FighterState { Action = (short)ActionId.Hitstun, Hitstop = 8 };
            var a = FighterView.HitstopShake(victim, 0.02f);
            Assert.AreEqual(a, FighterView.HitstopShake(victim, 0.02f), "same frame, same offset");
            victim.Hitstop = 7;
            var b = FighterView.HitstopShake(victim, 0.02f);
            Assert.Less(a.x * b.x, 0f, "alternates sides each frame");
            Assert.AreEqual(0f, a.y); Assert.AreEqual(0f, a.z);

            victim.Hitstop = 0;
            Assert.AreEqual(Vector3.zero, FighterView.HitstopShake(victim, 0.02f));
            var attacker = new FighterState { Action = (short)ActionId.FirstMove, Hitstop = 8 };
            Assert.AreEqual(Vector3.zero, FighterView.HitstopShake(attacker, 0.02f));
            var blocker = new FighterState { Action = (short)ActionId.Blockstun, Hitstop = 6 };
            Assert.AreNotEqual(Vector3.zero, FighterView.HitstopShake(blocker, 0.02f));
        }

        // ------------------------------------------------------------------ the sim stays animation-free

        [Test]
        public void SimAssembly_DoesNotReferenceAnimation()
        {
            var refs = typeof(Simulation).Assembly.GetReferencedAssemblies().Select(r => r.Name).ToArray();
            Assert.IsFalse(refs.Any(n => n.StartsWith("UnityEngine")), "sim references: " + string.Join(", ", refs));
            Assert.IsFalse(typeof(Simulation).Assembly.GetTypes().Any(t => t.Namespace != null && t.Namespace.StartsWith("UnityEngine.Animations")));
        }
    }
}
