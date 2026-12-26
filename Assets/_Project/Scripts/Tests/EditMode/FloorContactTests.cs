using System.Collections.Generic;
using System.Linq;
using ConceptHaus.Fighting.Editor;
using ConceptHaus.Fighting.Sim;
using NUnit.Framework;
using UnityEngine;

namespace ConceptHaus.Fighting.Tests
{
    /// <summary>
    /// Every way of going down, played on the real models from the hit until the fighter is up again: skin and clothes stay on
    /// top of the floor in every picture, a body that lies there rests on it, and one that is out does not slide about.
    /// </summary>
    public class FloorContactTests
    {
        /// <summary>How far skin or clothes may be under the floor, and the loose ends of belt and headband as they whip round, in metres.</summary>
        const float MaxDeep = 0.02f, MaxTailDeep = 0.05f;
        /// <summary>Highest that hips, back and heels may be above the floor when they lie on it, in metres.</summary>
        const float MaxGap = 0.02f, MaxHeelGap = 0.03f;
        /// <summary>Furthest a hand or foot of somebody who is out may move in one picture, in metres.</summary>
        const float MaxSlide = 0.003f;
        /// <summary>A hand on its way to where it props the body up: this fast in one picture, it is at least this high, in metres.</summary>
        const float Travels = 0.045f, MinLift = 0.01f;

        static readonly Dictionary<string, List<StrikeSweep.DepthPicture>> Played = new Dictionary<string, List<StrikeSweep.DepthPicture>>();

        static List<StrikeSweep.DepthPicture> Falls(string fighter) =>
            Played.TryGetValue(fighter, out var all) ? all : Played[fighter] = StrikeSweep.Depths($"only=^{fighter}_");

        [OneTimeTearDown]
        public void Forget() => Played.Clear();

        static float Low(in StrikeSweep.DepthPicture p, string part) => p.Low[System.Array.IndexOf(StrikeSweep.BodyParts, part)];

        static string Where(in StrikeSweep.DepthPicture p) => $"{p.Fall}, {p.Clip} {p.Frame}";

        [Test]
        public void NothingGoesThroughTheFloor([Values("Kaito", "Ren")] string fighter)
        {
            var all = Falls(fighter);
            CollectionAssert.AreEquivalent(StrikeSweep.WaysDown, all.Where(p => p.Action == ActionId.Knockdown || p.Action == ActionId.KO).Select(p => p.Fall).Distinct());
            CollectionAssert.IsEmpty(all.Where(p => p.Lowest < -MaxDeep).Select(p => $"{Where(p)}: {p.LowestPart} {-p.Lowest * 100f:0.0} cm deep"));
            CollectionAssert.IsEmpty(all.Where(p => Low(p, "Tails") < -MaxTailDeep).Select(p => $"{Where(p)}: loose end {-Low(p, "Tails") * 100f:0.0} cm deep"));
        }

        /// <summary>Not kept out of the floor by floating above it.</summary>
        [Test]
        public void ALyingBodyRestsOnTheFloor([Values("Kaito", "Ren")] string fighter)
        {
            var bad = new List<string>();
            int looked = 0;
            foreach (var p in Falls(fighter))
            {
                void Rests(string part, float most) { if (Low(p, part) > most) bad.Add($"{Where(p)}: {part} {Low(p, part) * 100f:0.0} cm above the floor"); }
                bool out_ = p.Action == ActionId.KO && !p.Airborne && p.Frame >= 40;
                bool back = p.Action == ActionId.Knockdown && (p.Clip == "Knockdown" || p.Clip == "KnockdownBody" || p.Clip == "KnockdownLand") && p.Frame >= 20 && p.Frame <= 21;
                bool front = p.Clip == "KnockdownSlump" && p.Frame >= 17 && p.Frame <= 26;
                if (!out_ && !back && !front) continue;
                looked++;
                Rests("Hips", MaxGap);
                if (front) { Rests("LThigh", MaxGap); Rests("RThigh", MaxGap); continue; }
                Rests("Shoulders", MaxGap);
                if (!out_) continue;
                Rests("LFoot", MaxHeelGap);
                Rests("RFoot", MaxHeelGap);
            }
            CollectionAssert.IsEmpty(bad);
            Assert.Greater(looked, 100);
        }

        /// <summary>The hand that goes behind the body to push it up is carried there, not dragged along the floor.</summary>
        [Test]
        public void TheProppingHandIsLifted([Values("Kaito", "Ren")] string fighter)
        {
            var bad = new List<string>();
            int looked = 0;
            const int hand = 3;  // left foot, right foot, left hand, right hand
            var up = Falls(fighter).Where(p => p.Action == ActionId.Knockdown && !p.Airborne && p.Frame >= 20 && p.Frame <= 40 && p.Clip != "KnockdownSlump" && p.Clip != "KnockdownWall").ToList();
            foreach (var (a, b) in up.Zip(up.Skip(1), (a, b) => (a, b)))
            {
                if (a.Fall != b.Fall || a.Frame == b.Frame) continue;
                if (new Vector2(b.Ends[hand].x - a.Ends[hand].x, b.Ends[hand].z - a.Ends[hand].z).magnitude < Travels) continue;
                looked++;
                if (Low(b, "RHand") < MinLift) bad.Add($"{Where(b)}: {Low(b, "RHand") * 100f:0.0} cm above the floor");
            }
            CollectionAssert.IsEmpty(bad);
            Assert.Greater(looked, 30);
        }

        /// <summary>Furthest a planted foot may creep before it is lifted again, on the way up and while a crumple goes down, in metres.</summary>
        const float MaxCreep = 0.05f, MaxCreepDown = 0.08f;

        /// <summary>
        /// On the way up the feet take steps: from the moment one is put down until it leaves the floor it stays where it is,
        /// also on into the fighting stance.
        /// </summary>
        [Test]
        public void PlantedFeetDoNotSlide([Values("Kaito", "Ren")] string fighter)
        {
            var bad = new List<string>();
            int looked = 0;
            foreach (var fall in Falls(fighter).GroupBy(p => p.Fall))
                for (int foot = 0; foot < 2; foot++)
                {
                    float way = 0f;
                    string last = "";
                    bool down = false, falling = false;
                    foreach (var p in fall.Append(default))
                    {
                        // Thrown, flying and bouncing bodies are carried by the blow, not by their feet.
                        bool counts = p.Slid != null && !p.Airborne && p.Slid[foot] >= 0f && p.Action != ActionId.KO && p.Action != ActionId.Thrown;
                        if (counts)
                        {
                            falling |= p.Action == ActionId.Crumple;
                            if (down) way += p.Slid[foot];
                            down = true;
                            looked++;
                            last = Where(p);
                            continue;
                        }
                        if (way > (falling ? MaxCreepDown : MaxCreep)) bad.Add($"{last}: {(foot == 0 ? "left" : "right")} foot {way * 100f:0.0} cm since it was put down");
                        way = 0f;
                        down = falling = false;
                    }
                }
            CollectionAssert.IsEmpty(bad);
            Assert.Greater(looked, 500);
        }

        [Test]
        public void SomebodyWhoIsOutLiesStill([Values("Kaito", "Ren")] string fighter)
        {
            var bad = new List<string>();
            var lying = Falls(fighter).Where(p => p.Action == ActionId.KO && !p.Airborne && p.Frame >= 32).ToList();
            foreach (var (a, b) in lying.Zip(lying.Skip(1), (a, b) => (a, b)))
            {
                if (a.Fall != b.Fall) continue;
                float moved = a.Ends.Zip(b.Ends, (from, to) => new Vector2(to.x - from.x, to.z - from.z).magnitude).Max();
                if (moved > MaxSlide) bad.Add($"{Where(b)}: {moved * 100f:0.0} cm");
            }
            CollectionAssert.IsEmpty(bad);
            Assert.Greater(lying.Count, 100);
        }
    }
}
