using System;
using System.Collections.Generic;

namespace SoundMaker
{
    /// <summary>A small street in Tokyo by day: air, people, shops, a tram.</summary>
    public sealed class StreetSounds : Recipes
    {
        public override string Area => "Street";

        /// <summary>One person talking, too far away to be understood: syllables of a voice through the shape of a mouth that moves.</summary>
        static Clip Voice(double seconds, int seed, bool shout = false)
        {
            var r = new Random(seed); var c = new Clip(seconds);
            double hz = r.NextDouble() < 0.5 ? 105 + r.NextDouble() * 40 : 185 + r.NextDouble() * 60, t0 = r.NextDouble() * 0.6;
            double[][] mouths = { new[] { 750.0, 1200 }, new[] { 320.0, 2300 }, new[] { 330.0, 1300 }, new[] { 480.0, 1900 }, new[] { 500.0, 900 } };
            while (t0 < seconds - 0.3)
            {
                double len = shout ? 0.5 + r.NextDouble() * 0.9 : 0.09 + r.NextDouble() * 0.12, from = hz * (shout ? 1.5 : 1) * (0.9 + r.NextDouble() * 0.3), bend = shout ? 0.25 : 0.1 * (r.NextDouble() - 0.6);
                var m = shout ? mouths[r.Next(2) * 4] : mouths[r.Next(5)];
                var raw = Make.Saw(len, t => from * (1 + bend * Math.Sin(Math.PI * t / len)) * (1 + 0.012 * Math.Sin(t * 37)), t => Math.Pow(Math.Sin(Math.PI * Math.Min(1, t / len)), 0.7), 0.002).Add(Make.Noise(len, r.Next()).Shape(t => 0.12 * Math.Sin(Math.PI * t / len)));
                c.Add(raw.Copy().BandPass(m[0], 5).Add(raw.BandPass(m[1], 7), 0, 0.5), t0, 0.6 + r.NextDouble() * 0.4);
                t0 += len + 0.02 + (r.NextDouble() < 0.16 ? 0.5 + r.NextDouble() * 1.4 : r.NextDouble() * 0.05);
            }
            return c;
        }

        static Clip People(double seconds, int count, int seed, bool shout)
        {
            var c = new Clip(seconds); var r = new Random(seed);
            for (int i = 0; i < count; i++) { double far = r.NextDouble(); c.Add(Voice(seconds, seed * 100 + i, shout).LowPass(3600 - 2200 * far), 0, 1 - 0.7 * far, r.NextDouble() * 1.7 - 0.85); }
            return c;
        }

        public override IEnumerable<(string, Func<Clip>)> All()
        {
            yield return ("Air", () => Make.Pink(23, 1).LowPass(t => 420 + 160 * Math.Sin(t * 0.55) + 90 * Math.Sin(t * 1.3)).Shape(t => 0.75 + 0.25 * Math.Sin(t * 0.41))
                .Add(Make.Pink(23, 2).BandPass(t => 1500 + 500 * Math.Sin(t * 0.7), 1.2).Shape(t => 0.12 + 0.1 * Math.Sin(t * 0.63)), 0, 0.5).HighPass(45).Loop(3).Level(-26));
            yield return ("Crowd", () => People(19, 26, 3, false).Room(1.1, 0.4, 2800).HighPass(160).Loop(3).Level(-24));
            yield return ("Shops", () =>
            {
                // a griddle in front of one shop and the hum of the lit signs
                var c = Make.Noise(17, 4).HighPass(3800).LowPass(9000).Shape(t => 0.10 + 0.05 * Math.Sin(t * 1.1)); var r = new Random(5);
                for (int i = 0; i < 700; i++) c.Add(Make.Noise(0.012, r.Next()).BandPass(2500 + r.NextDouble() * 4500, 2).Shape(t => Make.Decay(t, 0.008)), r.NextDouble() * 16.9, 0.1 + 0.5 * Math.Pow(r.NextDouble(), 4), 0.45);
                c.Add(Make.Tone(17, t => 100, t => 0.03, (1, 1), (2, 0.6), (3, 0.3), (5, 0.15)), 0, 1, -0.4);
                return c.Room(0.5, 0.25).Loop(2).Level(-31);
            });
            foreach (var s in Takes("Cheer", 3, i => People(2.6, 22, 6 + i, true).Add(Make.Pink(2.6, 20 + i).BandPass(1300, 0.7), 0, 0.35).Shape(t => Math.Min(1, t / 0.25) * Math.Clamp((2.6 - t) / 1.5, 0, 1)).Room(1.2, 0.35, 3500).HighPass(180).Trim().Level(-19))) yield return s;
            yield return ("Birds", () =>
            {
                var c = new Clip(3); var r = new Random(30);
                for (int bird = 0; bird < 9; bird++)
                {
                    double at = 0.05 + r.NextDouble() * 0.35, rate = 0.075 + r.NextDouble() * 0.03, side = r.NextDouble() * 1.6 - 0.8, hz = 700 + r.NextDouble() * 900;
                    for (int k = 0; k < 18; k++) c.Add(Make.Noise(0.06, r.Next()).BandPass(hz, 0.9).Shape(t => Make.Hit(t, 0.008, 0.045)), at + k * rate, 0.8 * Math.Exp(-k * 0.13), side);
                }
                return c.Room(0.9, 0.25).Trim().Level(-21);
            });
            foreach (var s in Takes("Rattle", 3, i =>
            {
                var c = new Clip(1.4); var r = new Random(40 + i);
                for (int k = 0; k < 14; k++) { double hz = 480 + r.NextDouble() * 700; c.Add(Make.Struck(0.3, (hz, 1, 0.16), (hz * 2.3, 0.6, 0.12), (hz * 3.9, 0.4, 0.08)), 0.6 * Math.Pow(r.NextDouble(), 1.4), Math.Exp(-k * 0.12), r.NextDouble() * 1.2 - 0.6); }
                return c.Room(0.6, 0.25).Trim().Level(-21);
            })) yield return s;
            yield return ("Tram", () =>
            {
                var c = Make.Pink(9, 50).LowPass(260).Shape(t => 0.9 + 0.1 * Math.Sin(t * 13)).Drive(1.6);
                c.Add(Make.Pink(9, 51).BandPass(850, 0.8), 0, 0.3).Add(Make.Tone(9, t => 212, t => 0.05 + 0.02 * Math.Sin(t * 3), (1, 1), (2, 0.6), (3.02, 0.35)), 0, 0.9);
                for (int k = 0; k < 7; k++) // both axles of a bogie over a joint in the rails; the beat fits the length of the loop
                    foreach (double d in new[] { 0, 0.21 })
                        c.Add(Make.Struck(0.25, (92, 1, 0.12), (310, 0.5, 0.08), (1240, 0.3, 0.05)).Drive(2).Add(Make.Noise(0.04, 52).LowPass(1800).Shape(t => Make.Decay(t, 0.03)), 0, 0.5), 0.4 + k * 1.2 + d, 0.55);
                return c.Room(0.7, 0.2).Loop(0.6).Level(-19);
            });
            yield return ("Tram_Bell", () => new Clip(2.4).Add(Make.Bell(1318, 1.1)).Add(Make.Bell(1318, 1.4), 0.26).Room(1, 0.28).Trim().Level(-21));
            // now and then: a wind chime, a shop door, a bicycle, wooden clappers, a shutter
            yield return ("Shop_1", () => { var c = new Clip(3); double[] hz = { 2093, 2489, 2793, 3136 }; var r = new Random(60); for (int k = 0; k < 6; k++) c.Add(Make.Bell(hz[r.Next(4)], 1.4, 0.7), r.NextDouble() * 1.1, 0.4 + 0.5 * r.NextDouble()); return c.Room(1, 0.25).Trim().Level(-27); });
            yield return ("Shop_2", () => new Clip(2.4).Add(Make.Bell(Make.Note(7), 1.2)).Add(Make.Bell(Make.Note(3), 1.5), 0.42).LowPass(3200).Room(0.8, 0.3).Trim().Level(-27));
            yield return ("Shop_3", () => { var c = new Clip(1.6); for (int k = 0; k < 14; k++) c.Add(Make.Bell(2350, 0.25, 0.6), (k < 7 ? 0 : 0.45) + k % 7 * 0.042, 0.7); return c.Room(0.8, 0.28).Trim().Level(-27); });
            yield return ("Shop_4", () => new Clip(1.6).Add(Make.Wood(1250, 1)).Add(Make.Wood(1250, 1), 0.5).Room(1.1, 0.35).Trim().Level(-26));
            yield return ("Shop_5", () => { var c = new Clip(2); for (int k = 0; k < 22; k++) c.Add(Make.Struck(0.12, (340 + 9 * k, 1, 0.05), (1180 + 20 * k, 0.6, 0.035), (2700, 0.3, 0.02)), 0.05 * k, 0.5 + 0.02 * k); return c.Room(0.7, 0.3).LowPass(3500).Trim().Level(-27); });
        }
    }
}
