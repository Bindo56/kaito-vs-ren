using System.Collections.Generic;
using System.Reflection;
using ConceptHaus.Fighting.Data;
using ConceptHaus.Fighting.Editor;
using ConceptHaus.Fighting.Game;
using ConceptHaus.Fighting.Net;
using ConceptHaus.Fighting.View;
using ConceptHaus.Fighting.View.Outfit;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace ConceptHaus.Fighting.Tests
{
    /// <summary>The second match entrance, and which of the two plays.</summary>
    public class KicksIntroTests
    {
        const float Step = 1f / 60f;
        static readonly KicksIntro Intro = MatchIntro.Second;

        /// <summary>A little inside each picture, so that rounding never lands it in the shot before.</summary>
        static float At(int frame) => (frame + 0.01f) * Step;

        sealed class Stage : System.IDisposable
        {
            readonly GameObject[] _go = new GameObject[2];
            readonly bool _p2First;
            public readonly FighterView[] View = new FighterView[2];
            public readonly MatchIntro.Placement[] Place = new MatchIntro.Placement[2];

            public Stage(bool p2First)
            {
                _p2First = p2First;
                for (int i = 0; i < 2; i++)
                {
                    bool kaito = i == (p2First ? 1 : 0);
                    _go[i] = new GameObject(kaito ? "Kaito" : "Ren");
                    View[i] = _go[i].AddComponent<FighterView>();
                    View[i].SetCharacter(AssetDatabase.LoadAssetAtPath<GameObject>(kaito ? TestStageBuilder.KaitoModel : TestStageBuilder.RenModel),
                        AssetDatabase.LoadAssetAtPath<FighterAnimationSet>(AnimationSetGenerator.PathFor(_go[i].name)), Color.white, Color.white);
                    View[i].Model.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                }
            }

            public FighterView Kaito => View[_p2First ? 1 : 0];
            public FighterView Ren => View[_p2First ? 0 : 1];

            public void Show(int frame)
            {
                for (int i = 0; i < 2; i++)
                {
                    Assert.IsTrue(Intro.Fighter(At(frame), i + 1, out Place[i], _p2First));
                    View[i].RenderStaged(Place[i]);
                }
            }

            public static Vector3 Bone(FighterView view, HumanBodyBones bone) => view.Model.GetBoneTransform(bone).position;
            public void Dispose() { foreach (var go in _go) Object.DestroyImmediate(go); }
        }

        [Test]
        public void Cuts_ComeInOrder_AndTheCardsBelongToTheirFighters([Values(false, true)] bool kaitoRight)
        {
            var seen = new List<MatchIntro.Shot>();
            for (int f = 0; At(f) < Intro.Length; f++)
            {
                var shot = Intro.ShotAt(At(f), kaitoRight);
                if (seen.Count == 0 || seen[seen.Count - 1] != shot) seen.Add(shot);
                int card = Intro.Card(At(f), kaitoRight, out float progress);
                int kaito = kaitoRight ? 2 : 1;
                bool his = shot == MatchIntro.Shot.EyesOpen || shot == MatchIntro.Shot.WaterRises;
                Assert.AreEqual(his ? kaito : shot == MatchIntro.Shot.NoHurry ? 3 - kaito : 0, card, $"frame {f}");
                Assert.That(progress, Is.InRange(0f, 1f));
            }
            CollectionAssert.AreEqual(new[] { MatchIntro.Shot.Alone, MatchIntro.Shot.BehindHim, MatchIntro.Shot.EyesClosed, MatchIntro.Shot.HearsHim, MatchIntro.Shot.NoHurry,
                MatchIntro.Shot.FireKick, MatchIntro.Shot.EyesOpen, MatchIntro.Shot.WaterRises, MatchIntro.Shot.FromAbove, MatchIntro.Shot.FaceToFace, MatchIntro.Shot.KicksCross,
                MatchIntro.Shot.ThrownBack, MatchIntro.Shot.Versus }, seen);
            Assert.AreEqual(MatchIntro.Shot.Done, Intro.ShotAt(Intro.Length));
        }

        [Test]
        public void Clips_AreAsLongAsTheStageExpects([Values("Kaito", "Ren")] string fighter)
        {
            var set = AssetDatabase.LoadAssetAtPath<FighterAnimationSet>(AnimationSetGenerator.PathFor(fighter));
            Assert.IsTrue(set.TryGet(FighterAnimationSet.Keys.Intro2, out var entry));
            Intro.Fighter(Intro.CutTime - 0.001f, fighter == "Kaito" ? 1 : 2, out var p);
            Assert.AreEqual(p.Seconds, entry.clip.length, 0.03f);
            Assert.IsFalse(entry.loop);
        }

        [Test]
        public void NothingJumpsOrFreezes_WithinAShot()
        {
            using var stage = new Stage(false);
            var bones = new[] { HumanBodyBones.Hips, HumanBodyBones.Chest, HumanBodyBones.Head, HumanBodyBones.LeftHand, HumanBodyBones.RightHand, HumanBodyBones.LeftLowerArm, HumanBodyBones.RightLowerArm,
                HumanBodyBones.LeftUpperLeg, HumanBodyBones.RightUpperLeg, HumanBodyBones.LeftLowerLeg, HumanBodyBones.RightLowerLeg, HumanBodyBones.LeftFoot, HumanBodyBones.RightFoot };
            var last = new Vector3[2, bones.Length];
            var turned = new Quaternion[2, bones.Length];
            var shown = new int[2];
            for (int f = 0; At(f) < Intro.CutTime; f++)
            {
                stage.Show(f);
                for (int i = 0; i < 2; i++)
                {
                    bool on = stage.Place[i].Take != 0 && stage.Place[i].Take == shown[i];
                    float moved = 0f;
                    for (int n = 0; n < bones.Length; n++)
                    {
                        var bone = stage.View[i].Model.GetBoneTransform(bones[n]);
                        if (on)
                        {
                            Assert.Less(Vector3.Distance(bone.position, last[i, n]), 0.22f, $"{stage.View[i].name} {bones[n]} at frame {f}"); // a kick is that fast
                            Assert.Less(Quaternion.Angle(bone.rotation, turned[i, n]), 42f, $"{stage.View[i].name} {bones[n]} flips over at frame {f}");
                            moved = Mathf.Max(moved, Vector3.Distance(bone.position, last[i, n]));
                        }
                        last[i, n] = bone.position;
                        turned[i, n] = bone.rotation;
                    }
                    if (on) Assert.Greater(moved, 1e-6f, $"{stage.View[i].name} stands frozen at frame {f}");
                    shown[i] = stage.Place[i].Take;
                }
            }
        }

        [Test]
        public void Fighters_AreOnTheFloor()
        {
            using var stage = new Stage(false);
            var mesh = new Mesh();
            for (int f = 6; At(f) < Intro.CutTime; f += 12)
            {
                stage.Show(f);
                for (int i = 0; i < 2; i++)
                {
                    if (stage.Place[i].Take == 0 || stage.Place[i].Feet.y < -1f) continue;
                    float low = float.MaxValue;
                    foreach (var skin in stage.View[i].Model.GetComponentsInChildren<SkinnedMeshRenderer>())
                    {
                        if (skin.name != "Body" && !skin.name.StartsWith("Trousers") && !skin.name.StartsWith("Wraps")) continue;
                        skin.BakeMesh(mesh, true);
                        foreach (var v in mesh.vertices) low = Mathf.Min(low, skin.transform.TransformPoint(v).y);
                    }
                    Assert.That(low, Is.InRange(-0.018f, 0.035f), $"{stage.View[i].name} at frame {f}");
                }
            }
            Object.DestroyImmediate(mesh);
        }

        [Test]
        public void Shins_MeetWhereThePaintIs([Values(false, true)] bool kaitoRight)
        {
            using var stage = new Stage(kaitoRight);
            stage.Show(Mathf.RoundToInt(KicksIntro.ContactTime * 60f));
            // Kaito kicks with the left leg, Ren with the right
            Vector3 a = Stage.Bone(stage.Kaito, HumanBodyBones.LeftLowerLeg), b = Stage.Bone(stage.Kaito, HumanBodyBones.LeftFoot);
            Vector3 c = Stage.Bone(stage.Ren, HumanBodyBones.RightLowerLeg), d = Stage.Bone(stage.Ren, HumanBodyBones.RightFoot);
            float best = float.MaxValue;
            Vector3 where = default;
            for (int i = 0; i <= 50; i++)
                for (int k = 0; k <= 50; k++)
                {
                    Vector3 p = Vector3.Lerp(a, b, i / 50f), q = Vector3.Lerp(c, d, k / 50f);
                    if (Vector3.Distance(p, q) < best) { best = Vector3.Distance(p, q); where = (p + q) * 0.5f; }
                }
            Assert.That(best, Is.InRange(0.06f, 0.13f), "shin on shin: bone from bone as far as two shins are thick");
            Assert.Less(Vector2.Distance(where, KicksIntro.CrossPoint), 0.06f, $"they meet at {where}");
        }

        [Test]
        public void EverythingIsMirrored_WhenKaitoIsOnTheRight()
        {
            for (int f = 0; At(f) < Intro.CutTime; f += 5)
            {
                float t = At(f);
                for (int player = 1; player <= 2; player++)
                {
                    Intro.Fighter(t, player, out var p);
                    Intro.Fighter(t, 3 - player, out var q, true);
                    Assert.Less(Vector3.Distance(new Vector3(-p.Feet.x, p.Feet.y, p.Feet.z), q.Feet), 1e-4f);
                    Assert.AreEqual(p.Seconds, q.Seconds);
                    Assert.IsTrue(!p.Mirrored && q.Mirrored);
                }
                Assert.IsTrue(Intro.Camera(t, false, out var from, out _, out float lens));
                Assert.IsTrue(Intro.Camera(t, true, out var other, out _, out float otherLens));
                Assert.AreEqual(lens, otherLens, 0.001f);
                Assert.Less(Vector3.Distance(new Vector3(-from.x, from.y, from.z), other), 0.04f);
            }
        }

        [Test]
        public void LastPose_IsTheFightStance([Values(false, true)] bool kaito)
        {
            using var stage = new Stage(false);
            stage.Show(Mathf.RoundToInt(Intro.CutTime * 60f) - 1);
            var view = kaito ? stage.Kaito : stage.Ren;
            var hips = view.Model.GetBoneTransform(HumanBodyBones.Hips);
            var bones = new[] { HumanBodyBones.Head, HumanBodyBones.LeftHand, HumanBodyBones.RightHand, HumanBodyBones.LeftFoot, HumanBodyBones.RightFoot };
            var at = new Vector3[bones.Length];
            for (int i = 0; i < bones.Length; i++) at[i] = view.transform.InverseTransformPoint(Stage.Bone(view, bones[i]));
            view.RenderStaged(Vector3.zero, 90f, FighterAnimationSet.Keys.Idle, null, 0f);
            for (int i = 0; i < bones.Length; i++)
                Assert.Less(Vector3.Distance(at[i], view.transform.InverseTransformPoint(Stage.Bone(view, bones[i]))), 0.09f, $"{view.name} {bones[i]}");
        }

        [Test]
        public void Lids_CloseAndOpenAgain()
        {
            using var stage = new Stage(false);
            var body = stage.Kaito.Model.GetComponent<ModularOutfit>().body;
            float Weight(string shape) => body.GetBlendShapeWeight(body.sharedMesh.GetBlendShapeIndex(shape));
            stage.Show(160);
            Assert.AreEqual(100f, Weight(ModularOutfit.LidsClosed), 0.5f, "eyes closed");
            stage.Show(428);
            Assert.AreEqual(0f, Weight(ModularOutfit.LidsClosed) + Weight(ModularOutfit.LidsHalf), 0.5f, "eyes open");
            stage.Show(Mathf.RoundToInt(KicksIntro.SplitScreenTime * 60f) + 36);
            Assert.Greater(stage.Ren.Model.GetComponent<ModularOutfit>().body.GetBlendShapeWeight(body.sharedMesh.GetBlendShapeIndex(ModularOutfit.Grin)), 50f);
            stage.Ren.SetFace(0f, 0f);
            Assert.AreEqual(0f, stage.Ren.Model.GetComponent<ModularOutfit>().body.GetBlendShapeWeight(body.sharedMesh.GetBlendShapeIndex(ModularOutfit.Grin)));
        }

        [Test]
        public void StageAndLight_AreGivenBack_WheneverItEnds([Values(false, true)] bool kaitoRight)
        {
            var go = new GameObject("Eye");
            var sun = new GameObject("Sun").AddComponent<Light>();
            var stage = new GameObject("Stage");
            var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            var wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            floor.name = "Floor";
            wall.name = "Backdrop";
            floor.transform.SetParent(stage.transform);
            wall.transform.SetParent(stage.transform);
            floor.transform.localScale = new Vector3(20f, 1f, 6f);
            sun.intensity = 1.3f;
            sun.transform.rotation = Quaternion.Euler(50f, 30f, 0f);
            var room = new IntroRoom();
            int lights = Object.FindObjectsByType<Light>(FindObjectsSortMode.None).Length; // the test scene may have one of its own
            Color sky = RenderSettings.ambientSkyColor, ground = RenderSettings.ambientGroundColor;
            float shine = RenderSettings.reflectionIntensity;
            try
            {
                var eye = go.AddComponent<Camera>();
                eye.backgroundColor = Color.red;
                foreach (float stop in new[] { 0.5f, 2f, 4f, 6f, 8f, 9f, 10.5f, 11.5f, 12.5f, Intro.CutTime })
                {
                    for (float t = 0.01f; t < stop; t += 0.05f)
                    {
                        room.Show(Intro.Look(t), eye, sun, kaitoRight);
                        Assert.IsFalse(wall.activeSelf);
                        Assert.AreNotEqual(Color.red, eye.backgroundColor);
                    }
                    room.Clear();
                    Assert.IsTrue(wall.activeSelf && floor.activeSelf, $"after {stop} s");
                    Assert.AreEqual(new Vector3(20f, 1f, 6f), floor.transform.localScale);
                    Assert.AreEqual(Color.red, eye.backgroundColor);
                    Assert.AreEqual(1.3f, sun.intensity);
                    Assert.Less(Quaternion.Angle(Quaternion.Euler(50f, 30f, 0f), sun.transform.rotation), 0.1f);
                    Assert.AreEqual(sky, RenderSettings.ambientSkyColor);
                    Assert.AreEqual(ground, RenderSettings.ambientGroundColor);
                    Assert.AreEqual(shine, RenderSettings.reflectionIntensity);
                    Assert.AreEqual(lights, Object.FindObjectsByType<Light>(FindObjectsSortMode.None).Length, "the lamps are out");
                }
            }
            finally
            {
                room.Dispose();
                Object.DestroyImmediate(go);
                Object.DestroyImmediate(sun.gameObject);
                Object.DestroyImmediate(stage);
            }
        }

        [Test]
        public void Card_NeverCoversTheEyes_NorRensElbow([Values(false, true)] bool kaitoRight)
        {
            const BindingFlags Private = BindingFlags.NonPublic | BindingFlags.Instance;
            var hudObject = new GameObject("HUD");
            var eye = new GameObject("Eye").AddComponent<Camera>();
            using var stage = new Stage(kaitoRight);
            try
            {
                var hud = hudObject.AddComponent<FightHud>();
                typeof(FightHud).GetMethod("Build", Private).Invoke(hud, null);
                var roster = AssetDatabase.LoadAssetAtPath<CharacterRoster>(TestStageBuilder.RosterPath).entries;
                int left = kaitoRight ? 1 : 0, right = 1 - left;
                hud.SetNames(roster[left].character.name.ToUpperInvariant(), roster[right].character.name.ToUpperInvariant(), roster[left].tagline, roster[right].tagline);
                hud.SetProfiles(roster[left].profile, roster[right].profile);
                var show = typeof(FightHud).GetMethod("ShowCard", Private);
                var card = (RectTransform)typeof(FightHud).GetField("_introCard", Private).GetValue(hud);
                eye.aspect = 16f / 9f;
                for (int f = 258; f < 510; f += 3)
                {
                    int player = Intro.Card(At(f), kaitoRight, out float k);
                    if (player == 0) continue;
                    stage.Show(f);
                    show.Invoke(hud, new object[] { player == 1, k });
                    Intro.Camera(At(f), kaitoRight, out var from, out var turn, out float lens);
                    eye.fieldOfView = lens;
                    eye.transform.SetPositionAndRotation(from, turn);
                    float side = player == 1 ? 1f : -1f, inner = 960f + card.anchoredPosition.x * side - card.sizeDelta.x;
                    var head = Stage.Bone(stage.View[player - 1], HumanBodyBones.Head);
                    foreach (float x in new[] { -0.045f, 0.045f })
                        Assert.Less((eye.WorldToViewportPoint(head + new Vector3(x, 0.10f, -0.08f)).x - 0.5f) * 1920f * side, inner, $"frame {f}");
                    if (Intro.ShotAt(At(f), kaitoRight) != MatchIntro.Shot.NoHurry) continue;
                    foreach (var elbow in new[] { HumanBodyBones.LeftLowerArm, HumanBodyBones.RightLowerArm }) // with the arm around it, and some air
                        Assert.Less((eye.WorldToViewportPoint(Stage.Bone(stage.View[player - 1], elbow) + new Vector3(0.08f * side, 0f, 0f)).x - 0.5f) * 1920f * side, inner - 20f, $"{elbow} at frame {f}");
                }
            }
            finally
            {
                Object.DestroyImmediate(hudObject);
                Object.DestroyImmediate(eye.gameObject);
            }
        }

        // ---------------------------------------------------------------- which one plays

        [Test]
        public void Offline_TheyTakeTurns([Values(false, true)] bool chance)
        {
            var first = MatchIntro.For(MatchIntro.Choice.Automatic, true, null, null, chance);
            Assert.AreNotEqual(first, MatchIntro.For(MatchIntro.Choice.Automatic, true, null, null, !chance), "the first of all is up to chance");
            MatchIntro last = first;
            for (int i = 0; i < 6; i++)
            {
                var next = MatchIntro.For(MatchIntro.Choice.Automatic, true, null, last, chance);
                Assert.AreNotEqual(last, next);
                last = next;
            }
            Assert.AreEqual(MatchIntro.First, MatchIntro.For(MatchIntro.Choice.First, true, null, MatchIntro.First, chance));
            Assert.AreEqual(MatchIntro.Second, MatchIntro.For(MatchIntro.Choice.Second, true, null, MatchIntro.Second, chance));
            Assert.AreEqual(MatchIntro.First, MatchIntro.For(MatchIntro.Choice.Second, false, null, null, chance), "two of a kind");
        }

        [Test]
        public void Online_BothMachinesPlayTheSame_AndTwoInARowDiffer()
        {
            var random = new System.Random(7);
            uint? last = null;
            MatchIntro before = null;
            for (int match = 0; match < 40; match++)
            {
                uint seed = MatchTicket.NextSeed((uint)random.Next(), last);
                last = seed;
                uint read = MatchTicket.Decode(new MatchTicket(seed, "a", "b", "Kaito", "Ren").Encode()).Seed;
                // whatever each machine played last, and whatever it is set to
                var host = MatchIntro.For(MatchIntro.Choice.Automatic, true, seed, MatchIntro.First, true);
                var guest = MatchIntro.For(MatchIntro.Choice.First, true, read, MatchIntro.Second, false);
                Assert.AreEqual(host, guest);
                Assert.AreNotEqual(before, host);
                before = host;
            }
        }
    }
}
