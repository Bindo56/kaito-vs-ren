using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using ConceptHaus.Fighting.AI;
using ConceptHaus.Fighting.Data;
using ConceptHaus.Fighting.Editor;
using ConceptHaus.Fighting.Editor.MoveSets;
using ConceptHaus.Fighting.Editor.Sound;
using ConceptHaus.Fighting.Game;
using ConceptHaus.Fighting.Net;
using ConceptHaus.Fighting.Sim;
using ConceptHaus.Fighting.View.Sound;
using ConceptHaus.Fighting.View.Vfx;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;
using Step = ConceptHaus.Fighting.AI.Step;

namespace ConceptHaus.Fighting.Tests
{
    /// <summary>Every painted effect and word is heard: none is forgotten, loops end with their effect and a word is heard once.</summary>
    public class EffectSoundTests
    {
        const BindingFlags Hidden = BindingFlags.NonPublic | BindingFlags.Instance;
        static readonly string[] Loops = { VfxIds.KaitoKiOrb, VfxIds.RenFlameOrb, VfxIds.KaitoStormFocus, VfxIds.RenGroundFire, VfxIds.RenBurn };

        static VfxLibrary Library => AssetDatabase.LoadAssetAtPath<VfxLibrary>("Assets/_Project/Art/VFX/VfxLibrary.asset");
        static SoundBank Bank => Resources.Load<SoundBank>("Sound/" + SoundArea.Effects);

        GameObject _root;
        [SetUp] public void SetUp() => _root = new GameObject("Effect sounds");
        [TearDown] public void TearDown() => Object.DestroyImmediate(_root);

        // ------------------------------------------------------------------ clips

        [Test]
        public void EveryEffect_HasASound_OrIsSilentOnPurpose()
        {
            var effects = Library.Entries.Select(e => e.id).ToList();
            CollectionAssert.IsEmpty(effects.Where(id => Bank.Get(id) == null && !EffectsSheet.Silent.Contains(id)), "neither a clip nor on the list of the silent ones");
            CollectionAssert.IsEmpty(EffectsSheet.Silent.Where(id => Bank.Get(id) != null), "silent on purpose, but there is a clip");
            CollectionAssert.IsSubsetOf(EffectsSheet.Silent, effects, "no such effect any more");
        }

        [Test]
        public void EveryClip_HasARow_AndIsPlayedBySomething()
        {
            var ids = Bank.entries.Select(e => e.id).ToList();
            CollectionAssert.AreEquivalent(EffectsSheet.Rows.Select(r => r.Id), ids);
            CollectionAssert.IsSubsetOf(EffectSounds.All, ids);
            CollectionAssert.IsEmpty(ids.Where(id => Library.Get(id) == null && !EffectSounds.All.Contains(id)), "nothing asks for it");
        }

        [Test]
        public void Settings_KeepTheBalanceOfTheClips_AndFollowTheFight()
        {
            // the clips are level with each other already; only what always peaks together with other loud sounds is taken down
            string[] together = { VfxIds.KoBurst, VfxIds.KaitoKiHit, VfxIds.RenFlameHit };
            float level = Bank.entries.First(e => e.id == VfxIds.HitHeavy).volume;
            foreach (var e in Bank.entries)
                if (together.Contains(e.id)) Assert.Less(e.volume, level, e.id);
                else Assert.AreEqual(level, e.volume, e.id);
            Assert.AreEqual(Bank.entries.First(e => e.id == VfxIds.KaitoKiHit).volume, Bank.entries.First(e => e.id == VfxIds.RenFlameHit).volume, "both fighters alike");
            CollectionAssert.AreEquivalent(Loops, Bank.entries.Where(e => e.loop).Select(e => e.id));
            foreach (var e in Bank.entries)
            {
                Assert.AreEqual(!e.id.StartsWith("Word_"), e.slows, $"{e.id}: only the fight gets lower in slow motion");
                Assert.AreEqual(3, e.voices, e.id);
            }
        }

        [Test]
        public void Blows_AreImportedWithoutLoss_LoopsArePacked()
        {
            foreach (var e in Bank.entries)
                foreach (var clip in e.clips)
                {
                    var s = ((AudioImporter)AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(clip))).defaultSampleSettings;
                    bool packed = e.loop || clip.length > 2.55f;
                    Assert.AreEqual(packed ? AudioClipLoadType.CompressedInMemory : AudioClipLoadType.DecompressOnLoad, s.loadType, clip.name);
                    if (!packed) Assert.AreEqual(AudioCompressionFormat.PCM, s.compressionFormat, clip.name);
                    Assert.AreEqual(48000, clip.frequency, clip.name);
                    Assert.AreEqual(2, clip.channels, clip.name);
                }
        }

        // ------------------------------------------------------------------ loops

        (VfxEffect fx, SoundVoice voice) Playing(VfxSpawner spawner, string id)
        {
            var source = _root.AddComponent<AudioSource>();
            var voice = new SoundVoice { Source = source };
            var entry = Bank.Get(id);
            voice.Begin(entry, SoundArea.Effects, entry.clips[0], null, 1f, 0f, 0f);
            var fx = spawner.Spawn(id, Vector3.zero, silent: true);
            fx.Sound = new SoundHandle(voice);
            return (fx, voice);
        }

        static bool Ending(SoundVoice v) => !v.Busy || (float)typeof(SoundVoice).GetField("_fadePerSecond", Hidden).GetValue(v) < 0f;

        [Test]
        public void Loop_EndsWithItsEffect([ValueSource(nameof(Loops))] string id, [Values] bool cut)
        {
            var spawner = _root.AddComponent<VfxSpawner>();
            spawner.Library = Library;
            var (fx, voice) = Playing(spawner, id);
            Assert.IsTrue(fx.Loop);
            Assert.IsFalse(Ending(voice), "it plays while the effect does");
            if (cut) fx.Cut(); else fx.Stop();
            Assert.IsTrue(Ending(voice), "it goes on without its effect");
            if (!cut) Assert.IsTrue(fx.IsPlaying, "the paint is still leaving: the sound has not waited for it");
        }

        [Test]
        public void Blow_RingsOutAfterItsEffect()
        {
            var spawner = _root.AddComponent<VfxSpawner>();
            spawner.Library = Library;
            var (fx, voice) = Playing(spawner, VfxIds.HitHeavy);
            fx.Stop();
            Assert.IsFalse(Ending(voice));
        }

        // ------------------------------------------------------------------ words

        /// <summary>The text over a fight that is really played, one picture per frame, with an ear on it.</summary>
        sealed class Board
        {
            public readonly List<string> Heard = new List<string>();
            readonly MatchRunner _runner;
            readonly FightTextBoard _board;
            readonly FieldInfo _state = typeof(MatchRunner).GetField("_state", Hidden);
            readonly MethodInfo _picture = typeof(FightTextBoard).GetMethod("LateUpdate", Hidden);

            public Board(Transform root, SimData data)
            {
                var eye = new GameObject("Eye") { tag = "MainCamera" }.AddComponent<Camera>();
                eye.transform.SetParent(root);
                eye.transform.position = new Vector3(0f, 1.6f, -7f);
                eye.aspect = 16f / 9f;
                _runner = new GameObject("Runner").AddComponent<MatchRunner>();
                _runner.transform.SetParent(root);
                Set("_rules", data.Rules);
                Set("_data", data);
                Set("p1Character", AssetDatabase.LoadAssetAtPath<CharacterData>(MoveSetGenerator.KaitoCharacterPath));
                Set("p2Character", AssetDatabase.LoadAssetAtPath<CharacterData>(MoveSetGenerator.RenCharacterPath));
                _board = FightTextBoard.Create(_runner, Library.TextStyle);
                _board.transform.SetParent(root);
                typeof(FightTextBoard).GetField("_warm", Hidden).SetValue(_board, 3); // no graphics card to be warmed up
                typeof(FightTextBoard).GetField("_cam", Hidden).SetValue(_board, eye);
                _board.Heard = (id, at) => Heard.Add(id);
            }

            void Set(string field, object value) => typeof(MatchRunner).GetField(field, Hidden).SetValue(_runner, value);

            public void Show(GameState s)
            {
                _state.SetValue(_runner, s);
                _picture.Invoke(_board, null);
            }

            public int Count(string id) => Heard.Count(h => h == id);
        }

        const int Ticks = 170;

        /// <summary>Kaito does a move, and Ren one of his own if there is one: how it begins and the inputs of every tick.</summary>
        static (GameState begin, InputFrame[] one, InputFrame[] two) Fight(SimData data, string move, string answer, int apart)
        {
            const int Rest = 14;
            var c = data.Rules.Config;
            var begin = GameState.CreateFighting(data.Rules);
            begin.P1.X = -Units.Cm(apart) / 2;
            begin.P2.X = Units.Cm(apart) / 2;
            begin.P1.Super = c.SuperBar * c.SuperBars;
            InputScript hands = new InputScript(), others = new InputScript();
            var steps = new[] { Step.Press(new ActionLibrary(data.P1, c).Find(move)) };
            InputFrame[] one = new InputFrame[Ticks], two = new InputFrame[Ticks];
            var s = begin;
            var events = new SimEvents();
            uint rng = 1;
            for (int i = 0; i < Ticks; i++)
            {
                if (i == Rest) hands.Begin(steps, steps.Length, 0);
                if (i == Rest && answer != null) others.Begin(Step.Press(new ActionLibrary(data.P2, c).Find(answer)));
                if (i >= Rest) one[i] = hands.Next(s.P1, s.P2, data.P1, c, ref rng, 0);
                if (i >= Rest && answer != null) two[i] = others.Next(s.P2, s.P1, data.P2, c, ref rng, 0);
                events.Clear();
                Simulation.Step(ref s, one[i], two[i], data, events);
            }
            return (begin, one, two);
        }

        List<string> Offline(SimData data, GameState s, InputFrame[] one, InputFrame[] two)
        {
            var board = new Board(_root.transform, data);
            var events = new SimEvents();
            for (int i = 0; i < Ticks; i++)
            {
                events.Clear();
                Simulation.Step(ref s, one[i], two[i], data, events);
                board.Show(s);
            }
            return board.Heard;
        }

        /// <summary>What Ren's machine plays, to which Kaito's inputs come late and out of order.</summary>
        List<string> Online(SimData data, GameState begin, InputFrame[] one, InputFrame[] two, uint seed, out int rollbacks)
        {
            var net = new LoopbackNetwork(140, 20, 0.03, seed);
            var runners = new[] { new SimRunner(begin, data), new SimRunner(begin, data) };
            var peers = new[] { new RollbackSession(net.A, 1, RollbackSettings.Default, runners[0]), new RollbackSession(net.B, 2, RollbackSettings.Default, runners[1]) };
            InputFrame At(InputFrame[] inputs, int frame) => frame < Ticks ? inputs[frame] : InputFrame.Neutral;
            var board = new Board(_root.transform, data);
            while (peers[1].Frame < Ticks)
            {
                net.Advance(1000.0 / Simulation.TicksPerSecond);
                peers[0].Advance(At(one, peers[0].NextLocalFrame));
                peers[1].Advance(At(two, peers[1].NextLocalFrame));
                board.Show(runners[1].State);
            }
            rollbacks = peers[1].Stats.Rollbacks;
            return board.Heard;
        }

        [TestCase("236MP", null, 500, EffectSounds.Move)]
        [TestCase("623HP", null, 500, EffectSounds.Move)]
        [TestCase("DI", null, 600, EffectSounds.Move)]
        [TestCase("SA3", null, 500, EffectSounds.Super)]
        [TestCase("5HP", "5HK", 105, EffectSounds.Counter)]
        [TestCase("5HP", "5LP", 122, EffectSounds.Punish)]
        [TestCase("5HP", null, 105, EffectSounds.Number)]
        public void Word_IsHeardOnce_OnlineToo(string move, string answer, int apart, string word)
        {
            var data = new SimData(RulesTable.CreateDefault(), TestCharacters.Kaito, TestCharacters.Ren);
            var (begin, one, two) = Fight(data, move, answer, apart);
            void Once(List<string> heard, string where)
            {
                string all = $"{where}: {string.Join(" ", heard)}";
                Assert.AreEqual(1, heard.Count(h => h == word), all);
                int calls = heard.Count(h => h != EffectSounds.Number && h != EffectSounds.Hits);
                Assert.AreEqual(word == EffectSounds.Number ? 0 : 1, calls, all);
            }
            Once(Offline(data, begin, one, two), "offline");
            int rollbacks = 0;
            for (uint seed = 1; seed <= 5; seed++)
            {
                Once(Online(data, begin, one, two, seed, out int some), $"online {seed}");
                rollbacks += some;
            }
            Assert.Greater(rollbacks, 0, "nothing was played again, so this shows nothing");
        }

        [Test]
        public void Hits_AreHeardWhenTheCountGoesUp_NotWhenItIsPutRight()
        {
            var sim = new SimHarness(null, TestCharacters.Kaito, TestCharacters.Ren);
            var board = new Board(_root.transform, sim.Data);
            void Show(int frame, int hits, int damage)
            {
                var s = sim.State;
                s.Frame = frame;
                s.P2.ComboHits = (byte)hits;
                s.P2.ComboDamage = damage;
                if (hits > 0) s.P2.Action = (short)ActionId.Hitstun;
                board.Show(s);
            }
            Show(10, 0, 0);
            Show(11, 1, 600);
            CollectionAssert.AreEqual(new[] { EffectSounds.Number }, board.Heard, "one hit is no combo");
            Show(30, 2, 1100);
            Assert.AreEqual((2, 1), (board.Count(EffectSounds.Number), board.Count(EffectSounds.Hits)));
            Show(32, 2, 1180); // after a rollback the second hit has done more
            Show(33, 2, 1180);
            Assert.AreEqual((2, 1), (board.Count(EffectSounds.Number), board.Count(EffectSounds.Hits)), "put right, not heard again");
            Show(50, 3, 1500);
            Assert.AreEqual((3, 2), (board.Count(EffectSounds.Number), board.Count(EffectSounds.Hits)));
            Assert.AreEqual(5, board.Heard.Count);
        }
    }
}
