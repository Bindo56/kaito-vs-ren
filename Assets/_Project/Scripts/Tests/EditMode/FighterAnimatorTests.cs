using ConceptHaus.Fighting.Sim;
using ConceptHaus.Fighting.View;
using NUnit.Framework;
using UnityEngine;

namespace ConceptHaus.Fighting.Tests
{
    /// <summary>The model's pose is a pure function of sim state: clip choice and clip time come from the frame.</summary>
    public class FighterAnimatorTests
    {
        GameObject _root;
        Transform _bone;
        FighterAnimationSet _set;
        FighterAnimator _animator;
        AnimationClip _clip;
        static readonly RulesConfig Rules = RulesConfig.Default;

        [SetUp]
        public void SetUp()
        {
            _root = new GameObject("Fighter");
            _bone = new GameObject("Bone").transform;
            _bone.SetParent(_root.transform, false);
            var animator = _root.AddComponent<Animator>();

            // One second, bone x goes 0 -> 1.
            _clip = new AnimationClip { name = "Test" };
            _clip.SetCurve("Bone", typeof(Transform), "localPosition.x", AnimationCurve.Linear(0f, 0f, 1f, 1f));
            _clip.SetCurve("Bone", typeof(Transform), "localPosition.y", AnimationCurve.Constant(0f, 1f, 0f));
            _clip.SetCurve("Bone", typeof(Transform), "localPosition.z", AnimationCurve.Constant(0f, 1f, 0f));

            _set = ScriptableObject.CreateInstance<FighterAnimationSet>();
            _animator = new FighterAnimator(animator, _set);
        }

        [TearDown]
        public void TearDown()
        {
            _animator.Dispose();
            Object.DestroyImmediate(_root);
            Object.DestroyImmediate(_set);
            Object.DestroyImmediate(_clip);
        }

        void Add(string key, bool loop, FighterAnimationSet.Timing timing) =>
            _set.entries.Add(new FighterAnimationSet.Entry { key = key, clip = _clip, loop = loop, timing = timing });

        [Test]
        public void MoveClip_IsStretchedOverTheMoveFrames()
        {
            var kaito = TestCharacters.Kaito;
            int index = kaito.IndexOf("5HP");
            var move = kaito.Moves[index];
            Add("5HP", false, FighterAnimationSet.Timing.MatchFrames);

            var f = new FighterState { Action = CharacterTable.ActionFor(index), ActionFrame = 1 };
            Assert.IsTrue(_animator.Pose(f, kaito, Rules));
            Assert.AreEqual(0f, _bone.localPosition.x, 1e-3f);

            f.ActionFrame = (short)(1 + move.Total / 2);
            _animator.Pose(f, kaito, Rules);
            Assert.AreEqual((move.Total / 2) / (float)move.Total, _bone.localPosition.x, 1e-3f);
            Assert.AreEqual("5HP", _animator.CurrentKey);
        }

        [Test]
        public void LoopingClip_WrapsAtItsOwnSpeed()
        {
            Add(FighterAnimationSet.Keys.Idle, true, FighterAnimationSet.Timing.Native);
            var f = new FighterState { Action = (short)ActionId.Stand, ActionFrame = 1 + 90 }; // 1.5 s
            _animator.Pose(f, TestCharacters.Kaito, Rules);
            Assert.AreEqual(0.5f, _bone.localPosition.x, 1e-3f);
        }

        [Test]
        public void SameState_GivesSamePose_AfterGoingElsewhere()
        {
            Add(FighterAnimationSet.Keys.DashForward, false, FighterAnimationSet.Timing.MatchFrames);
            Add(FighterAnimationSet.Keys.Idle, true, FighterAnimationSet.Timing.Native);
            var dash = new FighterState { Action = (short)ActionId.DashForward, ActionFrame = 7 };
            _animator.Pose(dash, TestCharacters.Kaito, Rules);
            float first = _bone.localPosition.x;

            _animator.Pose(new FighterState { Action = (short)ActionId.Stand, ActionFrame = 40 }, TestCharacters.Kaito, Rules);
            _animator.Pose(dash, TestCharacters.Kaito, Rules); // a rollback lands back on this frame
            Assert.AreEqual(first, _bone.localPosition.x, 1e-5f);
        }

        [Test]
        public void MissingClip_FallsBackToIdle_OrReportsNothing()
        {
            var f = new FighterState { Action = (short)ActionId.Hitstun, ActionFrame = 3, Stun = 10 };
            Assert.IsFalse(_animator.Pose(f, TestCharacters.Kaito, Rules), "no clips at all");
            Add(FighterAnimationSet.Keys.Idle, true, FighterAnimationSet.Timing.Native);
            Assert.IsTrue(_animator.Pose(f, TestCharacters.Kaito, Rules));
        }

        [Test]
        public void JumpDirection_PicksTheMatchingJumpClip()
        {
            Assert.AreEqual(FighterAnimationSet.Keys.JumpForward,
                FighterAnimator.KeyFor(new FighterState { Action = (short)ActionId.Jump, JumpDir = 1 }, TestCharacters.Kaito));
            Assert.AreEqual(FighterAnimationSet.Keys.JumpBack,
                FighterAnimator.KeyFor(new FighterState { Action = (short)ActionId.Jump, JumpDir = -1 }, TestCharacters.Kaito));
        }

        [Test]
        public void FacingLeft_MirrorsThePoseLeftToRight()
        {
            Assert.AreEqual(new Vector3(1f, 1f, 1f), FighterView.PoseScale(Vector3.one, false));
            Assert.AreEqual(new Vector3(-1f, 1f, 1f), FighterView.PoseScale(Vector3.one, true));
            Assert.AreEqual(new Vector3(-2f, 2f, 2f), FighterView.PoseScale(new Vector3(2f, 2f, 2f), true));
            Assert.AreEqual(Vector3.one, FighterView.PoseScale(Vector3.zero, false), "an unset scale reads as one");
        }
    }
}
