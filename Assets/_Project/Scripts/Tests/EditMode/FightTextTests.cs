using System.Collections.Generic;
using System.Linq;
using ConceptHaus.Fighting.Data;
using ConceptHaus.Fighting.Game;
using ConceptHaus.Fighting.Net;
using ConceptHaus.Fighting.Sim;
using ConceptHaus.Fighting.View.Vfx;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace ConceptHaus.Fighting.Tests
{
    /// <summary>The on-screen text: right numbers, one call at a time, and nothing wrong or double when frames are played again.</summary>
    public class FightTextTests
    {
        static FightTextStyle Style => AssetDatabase.LoadAssetAtPath<VfxLibrary>("Assets/_Project/Art/VFX/VfxLibrary.asset").TextStyle;

        static FighterState Hit(int hits, int damage) => new FighterState { ComboHits = (byte)hits, ComboDamage = damage, Action = (short)ActionId.Hitstun };

        // ------------------------------------------------------------------ damage

        [Test]
        public void Damage_ShowsEachHitOnce_AndTheRunningTotal()
        {
            var r = new DamageReader();
            Assert.AreEqual(TextChange.None, r.Read(Hit(0, 0), 10));
            Assert.AreEqual(TextChange.New, r.Read(Hit(1, 600), 11));
            Assert.AreEqual(600, r.Damage);
            Assert.IsTrue(r.First);
            Assert.AreEqual(TextChange.None, r.Read(Hit(1, 600), 12));
            Assert.AreEqual(TextChange.New, r.Read(Hit(2, 1280), 30));
            Assert.AreEqual((680, 1280, 2, false), (r.Damage, r.Total, r.Hit, r.First));
            Assert.AreEqual(TextChange.None, r.Read(Hit(0, 0), 80));
            Assert.AreEqual(TextChange.New, r.Read(Hit(1, 300), 90));
            Assert.AreEqual((300, true), (r.Damage, r.First));
        }

        [Test]
        public void Damage_AddsUpHitsBetweenTwoPictures()
        {
            var r = new DamageReader();
            r.Read(Hit(1, 500), 10);
            Assert.AreEqual(TextChange.New, r.Read(Hit(3, 1100), 13));
            Assert.AreEqual((600, 1100, 3), (r.Damage, r.Total, r.Hit));
        }

        [Test]
        public void Damage_SeesANewCombo_ThatTookThePlaceOfTheOldOneBetweenPictures()
        {
            var r = new DamageReader();
            r.Read(Hit(1, 500), 10);
            Assert.AreEqual(TextChange.New, r.Read(Hit(1, 800), 60));
            Assert.AreEqual((800, true), (r.Damage, r.First));
        }

        [Test]
        public void Damage_AfterARollback_IsCorrectedOrTakenBack()
        {
            var r = new DamageReader();
            r.Read(Hit(1, 500), 20);
            Assert.AreEqual(TextChange.Corrected, r.Read(Hit(1, 600), 22), "it was a counter after all");
            Assert.AreEqual(600, r.Damage);
            r.Read(Hit(2, 900), 40);
            Assert.AreEqual(TextChange.Withdrawn, r.Read(Hit(1, 600), 41), "it was blocked after all");
            Assert.AreEqual(600, r.Total);
            Assert.AreEqual(TextChange.New, r.Read(Hit(2, 1000), 44));
            Assert.AreEqual((400, 1000), (r.Damage, r.Total));
        }

        // ------------------------------------------------------------------ what begins

        static short Row(CharacterTable t, string id) => CharacterTable.ActionFor(t.IndexOf(id));
        static FighterState Doing(short action, int frame, int stun = 0) => new FighterState { Action = action, ActionFrame = (short)frame, Stun = (short)stun };

        [Test]
        public void Names_AreCalledOnce_ForSpecialsAndSupersOnly()
        {
            var t = TestCharacters.Kaito;
            var special = t.Moves.First(m => m.Kind == MoveKind.Special && m.Id != "DI");
            var normal = t.Moves.First(m => m.Kind == MoveKind.Normal);
            var r = new ActionReader();
            r.Read(Doing((short)ActionId.Stand, 5), t, 10, false);
            Assert.AreEqual(TextChange.None, r.Read(Doing(Row(t, normal.Id), 1), t, 11, false));
            Assert.AreEqual(TextChange.New, r.Read(Doing(Row(t, special.Id), 1), t, 20, false));
            Assert.AreEqual(ActionReader.Call.Special, r.Kind);
            Assert.AreEqual(special.Id, t.Moves[r.Move].Id);
            Assert.AreEqual(TextChange.None, r.Read(Doing(Row(t, special.Id), 3), t, 22, false));
            Assert.AreEqual(TextChange.None, r.Read(Doing(Row(t, special.Id), 2), t, 23, false), "played again two frames later");
            Assert.AreEqual(TextChange.None, r.Read(Doing(Row(t, special.Id), 40), t, 61, false));
            Assert.AreEqual(TextChange.New, r.Read(Doing(Row(t, special.Id), 1), t, 62, false), "the same move once more");
        }

        [Test]
        public void Names_OfMovesThatDidNotHappen_AreTakenBack()
        {
            var t = TestCharacters.Kaito;
            short special = Row(t, t.Moves.First(m => m.Kind == MoveKind.Special).Id);
            var r = new ActionReader();
            r.Read(Doing(special, 2), t, 20, false);
            Assert.AreEqual(TextChange.Withdrawn, r.Read(Doing((short)ActionId.Stand, 30), t, 21, false));
            Assert.AreEqual(TextChange.None, r.Read(Doing((short)ActionId.Stand, 31), t, 22, false));
        }

        [Test]
        public void Reversal_IsOnlyTheFirstFrameAfterStun()
        {
            var t = TestCharacters.Kaito;
            short special = Row(t, t.Moves.First(m => m.Kind == MoveKind.Special).Id);
            var r = new ActionReader();
            r.Read(Doing((short)ActionId.Blockstun, 10, 1), t, 30, false);
            r.Read(Doing(special, 1), t, 31, false);
            Assert.IsTrue(r.Reversal);
            r.Reset();
            r.Read(Doing((short)ActionId.Blockstun, 10, 1), t, 30, false);
            r.Read(Doing((short)ActionId.Stand, 1), t, 31, false);
            r.Read(Doing(special, 1), t, 36, false);
            Assert.IsFalse(r.Reversal);
        }

        [Test]
        public void ThrowEscape_BelongsToTheOneWhoWasThrown()
        {
            var r = new ActionReader();
            Assert.AreEqual(TextChange.New, r.Read(Doing((short)ActionId.ThrowTech, 1, 20), CharacterTable.Empty, 5, true));
            Assert.AreEqual(ActionReader.Call.ThrowEscape, r.Kind);
            Assert.AreEqual(TextChange.None, new ActionReader().Read(Doing((short)ActionId.ThrowTech, 1, 20), CharacterTable.Empty, 5, false));
        }

        // ------------------------------------------------------------------ order

        [Test]
        public void OneCallAtATime_TheStrongerStays()
        {
            var o = new CallOrder();
            Assert.IsTrue(o.Take(CallOrder.Rank.Special, 1));
            Assert.IsTrue(o.Take(CallOrder.Rank.Counter, 2));
            Assert.IsFalse(o.Take(CallOrder.Rank.Special, 1));
            Assert.AreEqual(2, o.Player);
            Assert.IsTrue(o.Take(CallOrder.Rank.Super, 1));
            Assert.IsFalse(o.Take(CallOrder.Rank.Counter, 1));
            Assert.IsTrue(o.Take(CallOrder.Rank.Round, 0));
            Assert.IsFalse(o.Take(CallOrder.Rank.Super, 2));
            o.Free();
            Assert.IsTrue(o.Take(CallOrder.Rank.Small, 2));
        }

        // ------------------------------------------------------------------ online

        static InputFrame Mash(int side, int frame)
        {
            uint x = (uint)(frame / 5) * 0x9E3779B1u ^ (uint)side * 0x85EBCA6Bu;
            x ^= x >> 15; x *= 0x2C1B3C6Du; x ^= x >> 12; x *= 0x297A2D39u; x ^= x >> 15;
            var bits = (InputBits)(x & 0x3FF);
            // keep them close to each other, or nobody is ever hit
            if ((x >> 14) % 3 != 0) bits = (bits & ~InputBits.Directions) | (side == 1 ? InputBits.Right : InputBits.Left);
            return InputFrame.Clean(bits);
        }

        sealed class Screen
        {
            public readonly List<(int damage, int total)> Numbers = new List<(int, int)>();
            public readonly DamageReader Reader = new DamageReader();
            public int Withdrawn, Corrected;

            public void Look(in FighterState victim, int frame)
            {
                switch (Reader.Read(victim, frame))
                {
                    case TextChange.New: Numbers.Add((Reader.Damage, Reader.Total)); break;
                    case TextChange.Corrected: Corrected++; Numbers[Numbers.Count - 1] = (Reader.Damage, Reader.Total); break;
                    case TextChange.Withdrawn: Withdrawn++; Numbers.RemoveAt(Numbers.Count - 1); break;
                }
            }
        }

        [Test]
        public void Online_TheNumbersAreThoseOfTheSameMatchOffline([Values(0, 60, 120)] int roundTripMs)
        {
            const int Frames = 7500, Rest = 60;
            var rules = RulesTable.CreateDefault();
            var data = new SimData(rules, TestCharacters.Kaito, TestCharacters.Ren);
            var settings = RollbackSettings.Default;
            var net = new LoopbackNetwork(roundTripMs, roundTripMs > 0 ? 10 : 0, roundTripMs > 0 ? 0.02f : 0f, 3);
            var runners = new[] { new SimRunner(GameState.Create(rules, 1), data), new SimRunner(GameState.Create(rules, 1), data) };
            var peers = new[] { new RollbackSession(net.A, 1, settings, runners[0]), new RollbackSession(net.B, 2, settings, runners[1]) };
            InputFrame At(int side, int frame) => frame < settings.InputDelay || frame > Frames ? InputFrame.Neutral : Mash(side, frame);
            var online = new[] { new Screen(), new Screen() };
            while (peers[0].Frame < Frames + Rest)
            {
                net.Advance(1000.0 / Simulation.TicksPerSecond);
                for (int i = 0; i < 2; i++) peers[i].Advance(At(i + 1, peers[i].NextLocalFrame));
                ref readonly var s = ref runners[0].State;
                online[0].Look(s.P1, s.Frame);
                online[1].Look(s.P2, s.Frame);
            }
            var offline = new[] { new Screen(), new Screen() };
            var state = GameState.Create(rules, 1);
            var events = new SimEvents();
            for (int f = 0; f < peers[0].Frame; f++)
            {
                events.Clear();
                Simulation.Step(ref state, At(1, f), At(2, f), data, events);
                offline[0].Look(state.P1, state.Frame);
                offline[1].Look(state.P2, state.Frame);
            }
            Assert.Greater(offline[0].Numbers.Count + offline[1].Numbers.Count, 15, "the match has too few hits to show anything");
            for (int i = 0; i < 2; i++) CollectionAssert.AreEqual(offline[i].Numbers, online[i].Numbers, $"numbers on player {i + 1}");
            if (roundTripMs > 60) Assert.Greater(peers[0].Stats.Rollbacks, 20);
        }

        // ------------------------------------------------------------------ the words

        [Test]
        public void EveryMoveName_HasAllItsLetters_AndNoStrengthInIt()
        {
            int named = 0;
            foreach (var path in AssetDatabase.FindAssets("t:CharacterData").Select(AssetDatabase.GUIDToAssetPath))
                foreach (var move in AssetDatabase.LoadAssetAtPath<CharacterData>(path).moves)
                {
                    if (move.kind != MoveKind.Special && move.kind != MoveKind.Super) continue;
                    string name = FightTextBoard.Shout(move.displayName);
                    Assert.IsNotEmpty(name, move.id);
                    Assert.IsFalse(name.Contains("("), name);
                    foreach (char c in name) Assert.IsTrue(c == ' ' || Style.Get(c) != null, $"no letter {c} for {name}");
                    Assert.LessOrEqual(FightTextBoard.Lines(name).Length, 4, name);
                    named++;
                }
            Assert.Greater(named, 20);
            foreach (char c in "ROUND 0123456789 FINAL FIGHT! K.O. DOUBLE PERFECT TIME OVER WINS DRAW VS BURNOUT HITS DAMAGE KAITO REN".Where(c => c != ' '))
                Assert.IsNotNull(Style.Get(c), c.ToString());
        }

        [Test]
        public void SupersAreCutIntoLines_WithShortWordsKeptTogether()
        {
            CollectionAssert.AreEqual(new[] { "GREAT", "KI BLAST" }, FightTextBoard.Lines("GREAT KI BLAST"));
            CollectionAssert.AreEqual(new[] { "INFERNO", "DRAGON" }, FightTextBoard.Lines("INFERNO DRAGON"));
        }

        [Test]
        public void Word_StaysInItsPlace_IsNeverMirrored_AndBreaksUpInTime([Values(16f / 9f, 16f / 10f)] float aspect)
        {
            var root = new GameObject("Text");
            try
            {
                var cam = new GameObject("Eye").AddComponent<Camera>();
                cam.transform.SetParent(root.transform);
                cam.transform.position = new Vector3(5f, 1.6f, -7f);
                cam.fieldOfView = 40f;
                cam.aspect = aspect;
                var w = PaintWord.Create(root.transform, Style, "Word");
                w.Clear().Line("HEAVENLY RISING FIST").Build(Style.kaito, 1f);
                w.Pivot = 1f;
                w.Place = new Vector2(0.96f, 0.75f);
                w.Height = 0.07f;
                w.MaxWidth = 0.46f;
                w.Life = 40f;
                w.SetClock(0f);
                w.Show();
                w.SetClock(0.3f);
                w.Draw(cam, 7.36f);
                Assert.AreEqual(18, w.LetterCount);
                Assert.LessOrEqual(w.Covers.width, 0.4601f);
                Assert.AreEqual(0.96f, w.Covers.xMax, 1e-3f);
                Assert.Greater(w.transform.lossyScale.x, 0f);
                Assert.Greater(Vector3.Dot(w.transform.right, cam.transform.right), 0.9f);
                Assert.AreEqual(PaintWord.Behind, w.transform.position.z, 1e-3f);
                w.SetClock(41f / 60f);
                w.Draw(cam, 7.36f);
                Assert.IsTrue(w.Visible && !w.Holding);
                w.SetClock(55f / 60f);
                w.Draw(cam, 7.36f);
                Assert.IsFalse(w.Visible);
            }
            finally { Object.DestroyImmediate(root); }
        }

        [TestCase(0.95f, 0.2f)]
        [TestCase(0.03f, 0.16f)]
        [TestCase(0.5f, 0.2f)]
        [TestCase(0.9f, 1.4f)]
        public void ANumberThatSlamsIn_IsWholeInThePicture(float middle, float wide)
        {
            float at = PaintWord.Inside(middle, wide * 0.5f, wide * 0.5f);
            if (wide >= 1f) { Assert.AreEqual(0.5f, at, 1e-4f); return; }
            Assert.GreaterOrEqual(at - wide * 0.5f, 0f);
            Assert.LessOrEqual(at + wide * 0.5f, 1f);
            if (middle - wide * 0.5f > 0.02f && middle + wide * 0.5f < 0.98f) Assert.AreEqual(middle, at, 1e-4f);
        }

        [Test]
        public void ACallAtTheEdge_IsWholeInThePicture_WhileItSlamsIn(
            [Values("COUNTER", "PUNISH|COUNTER", "DRIVE IMPACT", "REVERSAL|HEAVENLY RISING FIST", "12 HITS")] string text, [Values] bool left,
            [Values(16f / 9f, 16f / 10f)] float aspect)
        {
            var root = new GameObject("Text");
            try
            {
                var cam = new GameObject("Eye").AddComponent<Camera>();
                cam.transform.SetParent(root.transform);
                cam.fieldOfView = 40f;
                cam.aspect = aspect;
                var w = PaintWord.Create(root.transform, Style, "Word");
                w.Clear();
                foreach (string line in text.Split('|')) w.Line(line);
                w.Build(Style.ren, left ? -1f : 1f);
                float edge = left ? 0.035f : 0.965f;
                w.Pivot = left ? -1f : 1f;
                w.Place = new Vector2(edge, 0.765f);
                w.Height = 0.1f;
                w.MaxWidth = 0.46f;
                w.Tilt = 5f;
                w.SetClock(0f);
                w.Show();
                // everything that is drawn of the letters, their block and ink included
                var letters = w.GetComponentsInChildren<MeshFilter>(true).First(m => m.name == "Letters");
                var corners = letters.sharedMesh.vertices;
                var parts = new List<Vector4>();
                letters.sharedMesh.GetUVs(1, parts);
                float widest = 0f;
                for (int frame = 0; frame <= 20; frame++)
                {
                    w.SetClock(frame / 60f);
                    w.Draw(cam, 7f);
                    float from = 1f, to = 0f;
                    for (int i = 0; i < corners.Length; i++)
                    {
                        if (parts[i].x > 3.5f) continue; // a drop, not to be seen yet
                        float x = cam.WorldToViewportPoint(letters.transform.TransformPoint(corners[i])).x;
                        from = Mathf.Min(from, x);
                        to = Mathf.Max(to, x);
                    }
                    Assert.GreaterOrEqual(from, 0f, $"left edge, frame {frame}");
                    Assert.LessOrEqual(to, 1f, $"right edge, frame {frame}");
                    widest = Mathf.Max(widest, to - from);
                }
                Assert.Greater(widest, w.Covers.width * 1.5f, "it still slams in");
                Assert.AreEqual(edge, left ? w.Covers.xMin : w.Covers.xMax, 1e-3f, "it comes to rest in its place");
                Assert.AreEqual(w.Covers.center.x, cam.WorldToViewportPoint(w.transform.position).x, 1e-3f, "it comes to rest in its place");
            }
            finally { Object.DestroyImmediate(root); }
        }

        [Test]
        public void ChangingAWord_AllocatesNothing()
        {
            var root = new GameObject("Text");
            try
            {
                var w = PaintWord.Create(root.transform, Style, "Word");
                var colors = Style.ren;
                for (int i = 0; i < 3; i++) w.Clear().Number(1234, " DAMAGE").Build(colors);
                var counter = UnityEngine.Profiling.Recorder.Get("GC.Alloc");
                counter.FilterToCurrentThread();
                counter.enabled = false;
                counter.enabled = true;
                for (int i = 0; i < 20; i++) w.Clear().Number(100 + i, " DAMAGE").Build(colors);
                counter.enabled = false;
                Assert.AreEqual(0, counter.sampleBlockCount);
            }
            finally { Object.DestroyImmediate(root); }
        }
    }
}
