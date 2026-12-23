using System.Collections.Generic;
using ConceptHaus.Fighting.Sim;
using NUnit.Framework;

namespace ConceptHaus.Fighting.Tests
{
    /// <summary>
    /// The four-hit supers land all of their hits from every distance they reach, on a standing, crouching or airborne
    /// opponent, at midscreen, mirrored and in the corner; blocked ones keep each hit on its own frame.
    /// </summary>
    public class SuperSequenceTests
    {
        public enum Place { Midscreen, Mirrored, Corner }

        sealed class Run
        {
            public int Hits, Damage, Blocks;
            public readonly List<uint> Hashes = new List<uint>();
        }

        static SimHarness Start(string fighter, string id, int millimetres, Place place, bool crouch)
        {
            var h = new SimHarness(null, TestCharacters.ByName(fighter), TestCharacters.ByName(fighter == "Ren" ? "Kaito" : "Ren"));
            var c = h.Rules.Config;
            int apart = Units.Cm(1) / 10 * millimetres, wall = c.StageHalfWidth - c.StandPushHalfWidth;
            if (place == Place.Corner) h.Place(wall - apart, wall);
            else if (place == Place.Mirrored) h.Place(apart - apart / 2, -apart / 2);
            else h.Place(-apart / 2, apart - apart / 2);
            h.P1.Super = c.SuperBar * c.SuperBars;
            if (id == "CA") h.P1.Health = c.CriticalArtHealth;
            h.Step(3, default, crouch ? h.P2Dir(2) : default);
            return h;
        }

        static Run Play(SimHarness h, string id, bool crouch = false, bool block = false)
        {
            var run = new Run();
            int health = h.P2.Health;
            FighterLogic.StartMove(ref h.P1, h.MoveIndex(0, id), 0, h.State.Frame, h.Data.P1, h.Rules.Config, h.Events);
            int startup = h.Data.P1.MoveFor(h.P1.Action).Startup;
            for (int i = 0; i < 220 && (h.P1.InMove || h.P2.Airborne); i++)
            {
                bool guards = block && (h.P2.ActionId.IsBlockstun() || h.P1.ActionFrame >= startup - 1);
                h.Step(default, h.P2Dir(guards ? crouch ? 1 : 4 : crouch ? 2 : 5));
                for (int e = 0; e < h.Events.Count; e++)
                {
                    if (h.Events[e].Type == SimEventType.Hit) run.Hits++;
                    if (h.Events[e].Type == SimEventType.Block) run.Blocks++;
                }
                run.Hashes.Add(GameState.Hash(ref h.State));
            }
            run.Damage = health - h.P2.Health;
            return run;
        }

        /// <summary>Move, full damage, and the furthest it reaches a standing and a crouching opponent, in cm.</summary>
        static readonly object[] Supers =
        {
            new object[] { "Kaito", "SA3", 4000, 143, 148 }, new object[] { "Kaito", "CA", 4500, 143, 148 },
            new object[] { "Ren", "SA1", 2000, 229, 234 },
            new object[] { "Ren", "SA3", 4000, 147, 152 }, new object[] { "Ren", "CA", 4500, 147, 152 },
        };

        [TestCaseSource(nameof(Supers))]
        public void EveryHitLands_FromEveryDistance(string fighter, string id, int damage, int standReach, int crouchReach)
        {
            foreach (Place place in System.Enum.GetValues(typeof(Place)))
            foreach (bool crouch in new[] { false, true })
            {
                int reach = 0;
                for (int mm = 600; mm <= 2500; mm += mm < 1200 ? 50 : 5)
                {
                    var run = Play(Start(fighter, id, mm, place, crouch), id, crouch);
                    if (run.Hits == 0) continue;
                    reach = mm;
                    Assert.AreEqual(4, run.Hits, $"hits at {mm} mm, {place}, crouching {crouch}");
                    Assert.AreEqual(damage, run.Damage, $"damage at {mm} mm, {place}, crouching {crouch}");
                }
                Assert.AreEqual(crouch ? crouchReach : standReach, reach / 10, $"reach, {place}, crouching {crouch}");
            }
        }

        [TestCaseSource(nameof(Supers))]
        public void EveryHitLands_OnAnAirborneOpponent(string fighter, string id, int damage, int standReach, int crouchReach)
        {
            int landed = 0;
            foreach (int fly in new[] { -4, 0, 4 })
            foreach (int rise in new[] { -8, -4, 0, 5 })
            for (int height = 10; height <= 160; height += 15)
            for (int cm = 60; cm <= standReach + 20; cm += 5)
            {
                var h = Start(fighter, id, cm * 10, Place.Midscreen, false);
                h.P2.Start(ActionId.Jump);
                h.P2.Flags |= FighterFlags.Airborne | FighterFlags.AirActionUsed;
                h.P2.Y = Units.Cm(height);
                h.P2.VelX = Units.Cm(fly);
                h.P2.VelY = Units.Cm(rise);
                var run = Play(h, id);
                if (run.Hits == 0) continue;
                landed++;
                Assert.AreEqual(4, run.Hits, $"hits at {cm} cm, {height} cm up, moving {fly}, {rise}");
                Assert.AreEqual(damage, run.Damage);
            }
            Assert.Greater(landed, 100);
        }

        [TestCase("Kaito", "SA3", 1425, 2000)]
        [TestCase("Ren", "SA1", 2285, 600)]
        public void LateHits_AreScaledLikeTheFirst(string fighter, string id, int mm, int guaranteed)
        {
            var h = Start(fighter, id, mm, Place.Midscreen, false);
            h.P2.ComboHits = 9; // deep in a combo: 10% scaling, so the guaranteed share decides
            h.P2.Start(ActionId.Hitstun);
            h.P2.Stun = 60;
            var run = Play(h, id);
            Assert.AreEqual(4, run.Hits);
            Assert.AreEqual(guaranteed, run.Damage);
        }

        [TestCase("Kaito", "SA3", 1000, 4)]
        [TestCase("Kaito", "SA3", 1420, 2)]
        [TestCase("Kaito", "SA3", 1470, 1)]
        [TestCase("Ren", "SA1", 1700, 4)]
        [TestCase("Ren", "SA1", 1900, 3)]
        [TestCase("Ren", "SA1", 2300, 1)]
        public void Blocked_EachHitKeepsItsOwnFrame(string fighter, string id, int mm, int blocks)
        {
            var run = Play(Start(fighter, id, mm, Place.Midscreen, true), id, crouch: true, block: true);
            Assert.AreEqual(blocks, run.Blocks);
            Assert.AreEqual(0, run.Hits);
        }

        [TestCase("Kaito", "SA3", 1425)]
        [TestCase("Ren", "SA1", 2285)]
        public void LateSequence_ReplaysTheSame_FromAnyFrame(string fighter, string id, int mm)
        {
            var h = Start(fighter, id, mm, Place.Midscreen, false);
            FighterLogic.StartMove(ref h.P1, h.MoveIndex(0, id), 0, h.State.Frame, h.Data.P1, h.Rules.Config, h.Events);
            var saved = new List<GameState>();
            for (int i = 0; i < 120; i++) { saved.Add(h.State); h.Step(1); }
            uint end = GameState.Hash(ref h.State);
            for (int from = 0; from < saved.Count; from++)
            {
                h.State = saved[from];
                h.Step(120 - from);
                Assert.AreEqual(end, GameState.Hash(ref h.State), $"replayed from tick {from}");
            }
        }
    }
}
