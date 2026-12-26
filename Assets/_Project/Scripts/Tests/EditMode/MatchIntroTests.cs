using ConceptHaus.Fighting.Editor;
using ConceptHaus.Fighting.View;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace ConceptHaus.Fighting.Tests
{
    /// <summary>The match entrance: clips and stage run on one clock, planted feet stay put, the fists meet, nothing jumps.</summary>
    public class MatchIntroTests
    {
        const float Step = 1f / 60f;

        static FighterAnimationSet Set(string fighter) =>
            AssetDatabase.LoadAssetAtPath<FighterAnimationSet>(AnimationSetGenerator.PathFor(fighter));

        static GameObject Model(string fighter)
        {
            string path = fighter == "Kaito" ? TestStageBuilder.KaitoModel : TestStageBuilder.RenModel;
            return AssetDatabase.LoadAssetAtPath<GameObject>(path);
        }

        /// <summary>Both fighters on the stage at a time of the entrance.</summary>
        sealed class Stage : System.IDisposable
        {
            readonly GameObject[] _go = new GameObject[2];
            public readonly FighterView[] View = new FighterView[2];

            public Stage(string p1, string p2)
            {
                for (int i = 0; i < 2; i++)
                {
                    string who = i == 0 ? p1 : p2;
                    _go[i] = new GameObject(who);
                    View[i] = _go[i].AddComponent<FighterView>();
                    View[i].SetCharacter(Model(who), Set(who), Color.white, Color.white);
                    View[i].Model.cullingMode = AnimatorCullingMode.AlwaysAnimate; // off screen the pose is not written otherwise
                }
            }

            public void At(float t)
            {
                for (int i = 0; i < 2; i++)
                {
                    Assert.IsTrue(MatchIntro.First.Fighter(t, i + 1, out var p));
                    View[i].RenderStaged(p.Feet, p.Yaw, p.Key, p.Fallback, p.Seconds, i == 0);
                }
            }

            public Vector3 Bone(int player, HumanBodyBones bone) => View[player].Model.GetBoneTransform(bone).position;
            public void Dispose() { foreach (var go in _go) Object.DestroyImmediate(go); }
        }

        [Test]
        public void Clips_AreAsLongAsTheStageExpects([Values("Kaito", "Ren")] string fighter)
        {
            var set = Set(fighter);
            Assert.IsTrue(set.TryGet(FighterAnimationSet.Keys.WalkIn, out var walk));
            Assert.IsTrue(set.TryGet(FighterAnimationSet.Keys.Intro, out var intro));
            Assert.AreEqual(WalkInIntro.SplitTime, walk.clip.length, 0.01f);
            Assert.AreEqual(MatchIntro.First.CutTime - WalkInIntro.SplitTime, intro.clip.length, 0.01f);
            Assert.IsFalse(walk.loop, "the walk-in is one walk to a stop");
        }

        [Test]
        public void PlantedFeet_DoNotSlide([Values("Kaito", "Ren")] string fighter)
        {
            using var stage = new Stage(fighter, fighter);
            foreach (var foot in new[] { HumanBodyBones.LeftFoot, HumanBodyBones.RightFoot })
            {
                float low = float.MaxValue;
                for (float t = 0.1f; t < WalkInIntro.SplitTime; t += Step) { stage.At(t); low = Mathf.Min(low, stage.Bone(1, foot).y); }
                Vector3? planted = null;
                float worst = 0f;
                int steps = 0;
                for (float t = 0.1f; t < WalkInIntro.SplitTime; t += Step)
                {
                    stage.At(t);
                    var at = stage.Bone(1, foot);
                    if (at.y > low + 0.015f) { planted = null; continue; }
                    if (planted == null) { planted = at; steps++; }
                    worst = Mathf.Max(worst, Mathf.Abs(at.z - planted.Value.z));
                }
                Assert.GreaterOrEqual(steps, 3, $"{fighter} {foot} steps");
                Assert.Less(worst, 0.02f, $"{fighter} {foot} slides while it stands");
            }
        }

        [Test]
        public void Fists_MeetInTheMiddle([Values("Kaito", "Ren")] string p1, [Values("Kaito", "Ren")] string p2)
        {
            using var stage = new Stage(p1, p2);
            stage.At(WalkInIntro.BumpTime);
            // Both authored right hands are the inner ones; player 1 is mirrored by scale, which keeps the bone's name.
            var a = stage.Bone(0, HumanBodyBones.RightMiddleProximal);
            var b = stage.Bone(1, HumanBodyBones.RightMiddleProximal);
            Assert.Less(a.x, b.x);
            Assert.That(FistFront(stage.View[1], -1f) - FistFront(stage.View[0], 1f), Is.InRange(-0.01f, 0.005f), "skin to skin, not one fist in the other");
            Assert.Less(Mathf.Abs(a.y - b.y) + Mathf.Abs(a.z - b.z), 0.03f);
            Assert.Less(Vector3.Distance((a + b) * 0.5f, WalkInIntro.BumpPoint), 0.08f, "the splash is where the fists are");
        }

        /// <summary>How far the skin of the right fist reaches along x, to the right (1) or to the left (-1).</summary>
        static float FistFront(FighterView view, float side)
        {
            var hand = view.Model.GetBoneTransform(HumanBodyBones.RightHand);
            float front = float.MinValue;
            var mesh = new Mesh();
            foreach (var skin in view.Model.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                if (skin.name != "Body") continue;
                skin.BakeMesh(mesh, true);
                var points = mesh.vertices;
                var weights = skin.sharedMesh.boneWeights;
                var bones = skin.bones;
                for (int i = 0; i < points.Length; i++)
                {
                    var bone = bones[weights[i].boneIndex0];
                    if (bone != null && bone.IsChildOf(hand)) front = Mathf.Max(front, side * skin.transform.TransformPoint(points[i]).x);
                }
            }
            Object.DestroyImmediate(mesh);
            return side * front;
        }

        [Test]
        public void NothingJumps_FromTheFirstStepToTheCut([Values("Kaito", "Ren")] string fighter)
        {
            using var stage = new Stage(fighter, fighter);
            var bones = new[] { HumanBodyBones.Hips, HumanBodyBones.Head, HumanBodyBones.LeftHand, HumanBodyBones.RightHand, HumanBodyBones.LeftFoot, HumanBodyBones.RightFoot,
                HumanBodyBones.LeftLowerArm, HumanBodyBones.RightLowerArm };
            var last = new Vector3[bones.Length];
            var turned = new Quaternion[bones.Length];
            for (int i = 0; i * Step < MatchIntro.First.CutTime - Step; i++)
            {
                stage.At(i * Step);
                for (int n = 0; n < bones.Length; n++)
                {
                    var at = stage.Bone(1, bones[n]);
                    if (i > 0) Assert.Less(Vector3.Distance(at, last[n]), 0.10f, $"{fighter} {bones[n]} at frame {i}");
                    last[n] = at;
                    var turn = stage.View[1].Model.GetBoneTransform(bones[n]).localRotation;
                    if (i > 0) Assert.Less(Quaternion.Angle(turn, turned[n]), 30f, $"{fighter} {bones[n]} flips over at frame {i}");
                    turned[n] = turn;
                }
            }
        }

        [Test]
        public void SecondPlayersCloseUp_ComesFirstWhenTheyAreKaito()
        {
            Assert.AreEqual(MatchIntro.Shot.P1Close, MatchIntro.First.ShotAt(3f));
            Assert.AreEqual(MatchIntro.Shot.P2Close, MatchIntro.First.ShotAt(3f, true));
            Assert.AreEqual(MatchIntro.Shot.P2Close, MatchIntro.First.ShotAt(5.5f));
            Assert.AreEqual(MatchIntro.Shot.P1Close, MatchIntro.First.ShotAt(5.5f, true));
            Assert.AreEqual(MatchIntro.Shot.Silhouette, MatchIntro.First.ShotAt(WalkInIntro.BumpTime));
        }

        [Test]
        public void Cuts_ComeInOrder_AndHoldTheirGestures([Values(false, true)] bool p2First)
        {
            var seen = new System.Collections.Generic.List<MatchIntro.Shot>();
            float before = 0f;
            for (int i = 0; i * Step < MatchIntro.First.Length; i++)
            {
                var shot = MatchIntro.First.ShotAt(i * Step, p2First);
                if (seen.Count == 0 || seen[seen.Count - 1] != shot) { seen.Add(shot); before = -1f; }
                float progress = MatchIntro.First.ShotProgress(i * Step);
                Assert.Greater(progress, before, $"{shot} runs through once, also over a cut within it");
                before = progress;
            }
            var first = p2First ? MatchIntro.Shot.P2Close : MatchIntro.Shot.P1Close;
            var second = p2First ? MatchIntro.Shot.P1Close : MatchIntro.Shot.P2Close;
            CollectionAssert.AreEqual(new[] { MatchIntro.Shot.Feet, MatchIntro.Shot.Walk, first, second, MatchIntro.Shot.CallOut, MatchIntro.Shot.Salute,
                MatchIntro.Shot.Behind, MatchIntro.Shot.Silhouette, MatchIntro.Shot.Crane, MatchIntro.Shot.Versus }, seen);
            Assert.AreEqual(MatchIntro.Shot.Done, MatchIntro.First.ShotAt(MatchIntro.First.Length, p2First));
            Assert.AreEqual(MatchIntro.Shot.CallOut, MatchIntro.First.ShotAt(456f / 60f), "Ren beckons");
            Assert.AreEqual(MatchIntro.Shot.Salute, MatchIntro.First.ShotAt(480f / 60f), "Kaito salutes");
        }

        /// <summary>The bump is seen from so far away that nobody can make out a fist, with both fighters whole in the picture.</summary>
        [Test]
        public void Bump_IsSeenFromFarAway([Values("Kaito", "Ren")] string p1)
        {
            using var stage = new Stage(p1, p1 == "Kaito" ? "Ren" : "Kaito");
            var eye = new GameObject("Eye").AddComponent<Camera>();
            try
            {
                eye.aspect = 16f / 9f;
                for (float t = WalkInIntro.BumpTime; MatchIntro.First.ShotAt(t) == MatchIntro.Shot.Silhouette; t += Step)
                {
                    stage.At(t);
                    MatchIntro.First.Camera(t, p1 != "Kaito", out var from, out var turn, out float lens);
                    eye.fieldOfView = lens;
                    eye.transform.SetPositionAndRotation(from, turn);
                    for (int i = 0; i < 2; i++)
                    {
                        float wrist = eye.WorldToViewportPoint(stage.Bone(i, HumanBodyBones.RightHand)).y, finger = eye.WorldToViewportPoint(stage.Bone(i, HumanBodyBones.RightMiddleProximal)).y;
                        Assert.Less(Mathf.Abs(wrist - finger), 0.02f, "a fist is a speck");
                        foreach (var bone in new[] { HumanBodyBones.LeftToes, HumanBodyBones.RightToes, HumanBodyBones.Head })
                        {
                            var at = eye.WorldToViewportPoint(stage.Bone(i, bone));
                            Assert.That(at.y, Is.InRange(0.12f, 0.85f), $"{bone} between the bars");
                            Assert.That(at.x, Is.InRange(0.2f, 0.8f));
                        }
                    }
                }
            }
            finally { Object.DestroyImmediate(eye.gameObject); }
        }

        [Test]
        public void Camera_IsMirroredWithTheFighters()
        {
            for (float t = 0f; t < MatchIntro.First.CutTime; t += Step)
            {
                Assert.IsTrue(MatchIntro.First.Camera(t, false, out var from, out var turn, out float lens));
                Assert.IsTrue(MatchIntro.First.Camera(t, true, out var other, out var otherTurn, out float otherLens));
                float knock = t >= WalkInIntro.BumpTime && t < WalkInIntro.BumpTime + 0.4f ? 0.03f : 0.001f; // the shake is not mirrored
                Assert.AreEqual(lens, otherLens, 0.001f);
                Assert.Less(Vector3.Distance(new Vector3(-from.x, from.y, from.z), other), knock);
                Vector3 ahead = turn * Vector3.forward, otherAhead = otherTurn * Vector3.forward;
                Assert.Less(Vector3.Distance(new Vector3(-ahead.x, ahead.y, ahead.z), otherAhead), Mathf.Max(0.03f * lens / 40f, knock));
            }
        }

        [Test]
        public void FightCamera_GetsItsLensAndPictureBack()
        {
            var go = new GameObject("Eye");
            var backlight = new IntroBacklight();
            var silhouette = new IntroSilhouette();
            var sunBefore = RenderSettings.sun;
            var skyBefore = RenderSettings.ambientSkyColor;
            float reflectionBefore = RenderSettings.reflectionIntensity;
            try
            {
                var eye = go.AddComponent<Camera>();
                var fight = go.AddComponent<FightCamera>();
                eye.fieldOfView = 40f;
                eye.backgroundColor = Color.red;
                bool wide = false, lit = false, dark = false;
                foreach (float stop in new[] { 2.5f, 3.6f, 5f, 8.5f, 9f, MatchIntro.First.CutTime }) // skipped in different shots, and played to the end
                {
                    for (float t = 0f; t < stop; t += Step)
                    {
                        MatchIntro.First.Camera(t, false, out var from, out var turn, out float lens);
                        fight.SetOverride(from, turn, lens);
                        Assert.AreEqual(lens, eye.fieldOfView, 0.001f);
                        if (MatchIntro.First.Backlit(t)) backlight.Show(eye, null, false); else backlight.Clear();
                        Assert.AreEqual(MatchIntro.First.Backlit(t), eye.backgroundColor != Color.red);
                        if (MatchIntro.First.Silhouette(t)) silhouette.Show(); else silhouette.Clear();
                        dark |= silhouette.Shown && RenderSettings.ambientSkyColor != skyBefore;
                        wide |= lens != 40f;
                        lit |= backlight.Shown;
                    }
                    fight.ClearOverride();
                    backlight.Clear();
                    silhouette.Clear();
                    Assert.AreEqual(skyBefore, RenderSettings.ambientSkyColor, "the stage light is back");
                    Assert.AreEqual(reflectionBefore, RenderSettings.reflectionIntensity);
                    Assert.AreEqual(40f, eye.fieldOfView, $"the fight camera's lens after {stop} s");
                    Assert.AreEqual(Color.red, eye.backgroundColor);
                    Assert.AreEqual(sunBefore, RenderSettings.sun);
                    var data = go.GetComponent("UniversalAdditionalCameraData");
                    if (data != null) Assert.AreEqual(false, data.GetType().GetProperty("renderPostProcessing").GetValue(data), "the blur is off");
                }
                Assert.IsTrue(wide && lit && dark);
            }
            finally
            {
                backlight.Dispose();
                silhouette.Dispose();
                Object.DestroyImmediate(go);
            }
        }
    }
}
