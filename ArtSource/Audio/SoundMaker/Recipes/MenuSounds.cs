using System;
using System.Collections.Generic;
using System.Linq;

namespace SoundMaker
{
    /// <summary>The menus and the calls of a match: brush, wood, paper and drums, to go with the ink on the screen.</summary>
    public sealed class MenuSounds : Recipes
    {
        public override string Area => "Menu";

        /// <summary>A stroke of a wet brush on paper.</summary>
        static Clip Brush(double seconds, int seed, double from, double to) =>
            Make.Noise(seconds, seed).BandPass(t => from + (to - from) * t / seconds, 0.9).Shape(t => Math.Sin(Math.PI * Math.Pow(Math.Min(1, t / seconds), 0.6)) * (0.75 + 0.25 * Math.Sin(t * 260 + 3 * Math.Sin(t * 41))));

        static Clip Empty(double s) => new Clip(s);

        public override IEnumerable<(string, Func<Clip>)> All()
        {
            foreach (var s in Takes("Move", 4, i => Empty(0.3).Add(Make.Wood(620 + 35 * i, 0.8)).Add(Brush(0.09, i, 2600, 4200), 0, 0.35).Room(0.25, 0.12).Trim().Level(-21))) yield return s;
            foreach (var s in Takes("Select", 2, i => Empty(0.8).Add(Make.Taiko(118, i, 0.7, 0.35)).Add(Brush(0.2, 20 + i, 3200, 1100), 0.01, 0.8).Add(Make.Wood(880, 0.5)).Room(0.6, 0.18).Trim().Level(-16))) yield return s;
            yield return ("Back", () => Empty(0.6).Add(Brush(0.16, 31, 1200, 3000), 0, 0.7).Add(Make.Wood(410, 0.9), 0.06).Room(0.4, 0.15).Trim().Level(-19));
            foreach (var s in Takes("Type", 3, i => Empty(0.12).Add(Make.Wood(1150 + 90 * i, 0.6)).Trim().Level(-25))) yield return s;
            yield return ("Pause", () => Empty(1.2).Add(Make.Taiko(82, 41, 0.8, 0.6)).Add(Make.Wood(520, 0.8)).Add(Make.Wood(520, 0.55), 0.11).Room(0.8, 0.22).Trim().Level(-17));
            yield return ("Level", () => Empty(0.5).Add(Make.Shamisen(Make.Note(-5), 51, 0.9, 0.45)).Add(Make.Wood(700, 0.4)).Room(0.4, 0.14).Trim().Level(-19));

            // ---- the slot machine
            yield return ("Lever", () =>
            {
                var c = Empty(1.0);
                c.Add(Make.Whoosh(0.25, 61, t => 500 + 2200 * t, t => Make.Bump(t, 0.12, 0.07)), 0, 0.5);
                for (int i = 0; i < 6; i++) c.Add(Make.Struck(0.05, (1700 + 120 * i, 0.6, 0.03), (3900, 0.3, 0.02)), 0.02 + 0.028 * i, 0.5); // the ratchet
                c.Add(Make.Struck(0.5, (148, 1, 0.3), (392, 0.5, 0.22), (911, 0.3, 0.15), (2210, 0.2, 0.1)).Drive(2), 0.2, 0.8); // the stop
                c.Add(Make.Noise(0.06, 62).LowPass(2500).Shape(t => Make.Decay(t, 0.05)), 0.2, 0.7);
                c.Add(Make.Tone(0.5, t => 330 + 90 * Math.Sin(t * 60) * Make.Decay(t, 0.4), t => Make.Hit(t, 0.005, 0.4), (1, 1), (2.7, 0.4)), 0.24, 0.12); // the spring
                return c.Room(0.5, 0.18).Trim().Level(-16);
            });
            foreach (var s in Takes("Reel_Tick", 3, i => Empty(0.1).Add(Make.Struck(0.07, (1500 + 60 * i, 0.9, 0.035), (2900, 0.5, 0.02), (5200, 0.25, 0.012))).Add(Make.Noise(0.012, 70 + i).HighPass(2500).Shape(t => Make.Decay(t, 0.01)), 0, 0.5).Trim().Level(-24))) yield return s;
            yield return ("Reel_Roll", () =>
            {
                // two seconds of a drum roll that gets denser, over the rumble of the machine; the last reel stops at 2.05
                var c = Empty(2.4); var r = new Random(81);
                for (double t = 0; t < 2.02; t += 0.085 - 0.022 * t) c.Add(Make.Taiko(150 + r.NextDouble() * 8, r.Next(), 0.5, 0.16), t, 0.3 + 0.32 * t, r.NextDouble() * 0.6 - 0.3);
                c.Add(Make.Pink(2.05, 82).LowPass(320).Shape(t => Math.Min(1, t / 0.1) * (0.7 + 0.3 * Math.Sin(t * 85)) * Math.Clamp((2.05 - t) / 0.08, 0, 1)), 0, 0.9);
                c.Add(Make.Tone(2.05, t => 140 + 190 * t, t => 0.12 * t * Math.Clamp((2.05 - t) / 0.03, 0, 1), (1, 1), (2, 0.5), (3, 0.3)), 0, 0.6);
                return c.Room(0.5, 0.16).Trim().Level(-19);
            });
            yield return ("Reel_Stop", () => Empty(0.7).Add(Make.Struck(0.4, (176, 1, 0.22), (467, 0.6, 0.16), (1240, 0.35, 0.1), (3100, 0.2, 0.05)).Drive(2.2)).Add(Make.Taiko(95, 91, 0.7, 0.35), 0, 0.8)
                .Add(Make.Noise(0.04, 92).LowPass(4500).Shape(t => Make.Decay(t, 0.03)), 0, 0.6).Room(0.45, 0.16).Trim().Level(-16));
            // who it is: Kaito's koto and water, Ren's shamisen and fire
            yield return ("Name_Kaito", () =>
            {
                var c = Empty(2.2); int[] n = { -12, -7, -5, 0, 2 };
                for (int i = 0; i < n.Length; i++) c.Add(Make.Koto(Make.Note(n[i]), 100 + i, 0.8), 0.05 + 0.055 * i, 0.8, -0.3 + 0.15 * i);
                c.Add(Make.Whoosh(0.9, 106, t => 500 + 900 * Math.Sin(t * 5), t => Make.Bump(t, 0.25, 0.2), 2.5), 0, 0.5);
                return c.Room(1.4, 0.26).Trim().Level(-18);
            });
            yield return ("Name_Ren", () =>
            {
                var c = Empty(1.8); int[] n = { -12, -5, 0, 3 }; double[] at = { 0.04, 0.12, 0.2, 0.26 };
                for (int i = 0; i < n.Length; i++) c.Add(Make.Shamisen(Make.Note(n[i]), 110 + i, 1), at[i], 0.8, 0.3 - 0.15 * i);
                c.Add(Make.Pink(0.8, 116).BandPass(t => 700 + 1600 * Make.Bump(t, 0.15, 0.2), 0.8).Shape(t => Make.Bump(t, 0.16, 0.17)), 0, 1.6);
                return c.Room(1.0, 0.22).Trim().Level(-18);
            });
            yield return ("Drawn", () =>
            {
                var c = Empty(2.6).Add(Make.Taiko(66, 121, 1, 1.1)).Add(Make.Gong(196, 122, 2.2, 0.7), 0, 0.6);
                int[] n = { 0, 3, 5, 7, 12 };
                for (int i = 0; i < n.Length; i++) c.Add(Make.Bell(Make.Note(n[i] + 3), 1.1, 0.7), 0.05 * i, 0.4, -0.4 + 0.2 * i);
                return c.Room(1.2, 0.24).Trim().Level(-16);
            });
            yield return ("Flip", () => Empty(0.9).Add(Make.Whoosh(0.4, 131, t => 700 + 5200 * t, t => Make.Bump(t, 0.16, 0.09)), 0, 1, -0.4).Add(Make.Whoosh(0.4, 132, t => 2800 - 4500 * t, t => Make.Bump(t, 0.24, 0.09)), 0.04, 1, 0.4)
                .Add(Make.Wood(560, 0.7), 0.02).Add(Make.Wood(740, 0.7), 0.3).Room(0.4, 0.14).Trim().Level(-18));
            yield return ("Versus", () =>
            {
                var c = Empty(3.2);
                c.Add(Make.Whoosh(0.4, 141, t => 400 + 3800 * t, t => Math.Pow(Math.Min(1, t / 0.3), 2) * Math.Clamp((0.36 - t) / 0.05, 0, 1)), 0, 0.9);
                c.Add(Make.Taiko(58, 142, 1.2, 1.5), 0.34, 1.1).Add(Make.Taiko(87, 143, 1, 0.9), 0.35, 0.7);
                c.Add(Make.Gong(131, 144, 2.8, 1), 0.34, 0.8).Add(Make.Noise(0.5, 145).BandPass(2400, 0.6).Shape(t => Make.Hit(t, 0.002, 0.3)), 0.34, 0.35);
                c.Add(Make.Shamisen(Make.Note(-24), 146, 1.2), 0.34, 0.8, -0.3).Add(Make.Shamisen(Make.Note(-17), 147, 1.2), 0.35, 0.7, 0.3);
                return c.Room(1.6, 0.26).Trim().Level(-13);
            });

            // ---- the big words of a match
            yield return ("Call_Round", () => Empty(2.6).Add(Make.Taiko(70, 151, 1, 1.2)).Add(Make.Wood(480, 1), 0.36).Add(Make.Wood(480, 1.1), 0.62).Add(Make.Taiko(84, 152, 0.6, 0.6), 0.62, 0.6).Room(1.2, 0.24).Trim().Level(-16));
            yield return ("Call_Fight", () => Empty(3).Add(Make.Taiko(60, 161, 1.3, 1.3)).Add(Make.Taiko(121, 162, 1, 0.5), 0.004, 0.7).Add(Make.Gong(208, 163, 2.5, 1), 0, 0.75)
                .Add(Make.Noise(0.3, 164).HighPass(3000).Shape(t => Make.Hit(t, 0.001, 0.2)), 0, 0.25).Room(1.4, 0.24).Trim().Level(-13));
            yield return ("Call_KO", () => Empty(4).Add(Make.Gong(98, 171, 3.8, 1.3), 0.05).Add(Make.Taiko(50, 172, 1.3, 1.8), 0.05).Add(Make.Tone(1.6, t => 34 + 70 * Math.Exp(-t * 3.5), t => Make.Hit(t, 0.01, 1.6)), 0.05, 0.7).Room(2.2, 0.3).Trim().Level(-13));
            yield return ("Call_Time", () => Empty(2.6).Add(Make.Gong(262, 181, 2.4, 1)).Add(Make.Gong(262, 182, 2, 0.7), 0.3).Room(1.2, 0.22).Trim().Level(-16));
            yield return ("Call_EndIt", () =>
            {
                var c = Empty(3.4).Add(Make.Tone(2.6, t => 55, t => 0.5 * Math.Min(1, t / 0.4) * Math.Clamp((2.6 - t) / 1.2, 0, 1), (1, 1), (2.01, 0.5), (3.02, 0.25)));
                foreach (double at in new[] { 0.0, 0.28, 1.0, 1.28, 2.0, 2.28 }) c.Add(Make.Taiko(52, 190, 0.9, 0.4), at, at % 1 < 0.1 ? 0.9 : 0.6); // a heart
                return c.Room(1.4, 0.25).Trim().Level(-16);
            });
            yield return ("Timer", () => Empty(0.4).Add(Make.Wood(900, 1)).Add(Make.Wood(600, 0.5), 0.004).Room(0.3, 0.12).Trim().Level(-20));
            yield return ("Timer_Last", () => Empty(0.9).Add(Make.Wood(1100, 1)).Add(Make.Taiko(92, 201, 0.8, 0.4)).Room(0.5, 0.16).Trim().Level(-16));
            yield return ("Win", () =>
            {
                var c = Empty(6.5); // D minor pentatonic, up to the octave, with the flute on top
                (double at, int note)[] line = { (0, -19), (0.16, -12), (0.32, -7), (0.48, -4), (0.64, 0), (0.96, 5) };
                foreach (var (at, note) in line) c.Add(Make.Koto(Make.Note(note), 210 + note, 1), at, 0.8, note / 24.0).Add(Make.Shamisen(Make.Note(note - 12), 240 + note, 0.8), at, 0.5, -note / 24.0);
                c.Add(Make.Taiko(62, 251, 1.1, 1.3), 0).Add(Make.Taiko(62, 252, 0.8, 0.6), 0.64).Add(Make.Taiko(55, 253, 1.3, 1.8), 0.96).Add(Make.Gong(147, 254, 4, 0.9), 0.96, 0.7);
                c.Add(Make.Flute(Make.Note(5), 2.6, 255, 1, -2), 0.98, 0.75);
                return c.Room(2, 0.3).Trim().Level(-14);
            });
        }
    }
}
