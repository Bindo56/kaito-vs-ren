using System;
using System.Collections.Generic;

namespace SoundMaker
{
    /// <summary>
    /// The two tunes, both in D minor, as stems of one length that loop in step. The fight: 128 beats a minute, 32 bars. The menu: 96, 16 bars.
    /// Notes are half steps from A4.
    /// </summary>
    public sealed class MusicTunes : Recipes
    {
        public override string Area => "Music";

        /// <summary>A stem that is written beat by beat; what rings past its end is heard at its start.</summary>
        sealed class Stem
        {
            public readonly Clip C;
            readonly double _beat;
            readonly Dictionary<string, Clip> _made = new Dictionary<string, Clip>();
            public Stem(double bpm, int bars) { _beat = 60 / bpm; C = new Clip(bars * 4 * _beat); }
            public double Beats(double n) => n * _beat;
            public void Put(double beat, string name, Func<Clip> make, double gain = 1, double pan = 0)
            {
                if (!_made.TryGetValue(name, out var clip)) _made[name] = clip = make();
                C.Add(clip, beat * _beat, gain, pan, true);
            }
        }

        const int D2 = -31, F2 = -28, G2 = -26, A2 = -24, Bb1 = -35, C2 = -33, A1 = -36, G1 = -38;
        /// <summary>The bass note of every bar.</summary>
        static readonly int[] Roots =
        {
            D2, D2, D2, D2, Bb1, Bb1, C2, C2,   D2, D2, D2, D2, Bb1, C2, D2, D2,
            G1, G1, Bb1, Bb1, D2, D2, A1, A1,   Bb1, Bb1, C2, C2, G1, Bb1, A1, A1,
        };

        // (beat in the phrase, note, length in beats)
        static readonly (double at, int note, double len)[] LeadA =
        {
            (0, 5, 1.5), (1.5, 3, 0.5), (2, 0, 1), (3, 3, 1), (4, 5, 2.5), (6.5, 8, 0.5), (7, 5, 1),
            (8, 3, 1.5), (9.5, 0, 0.5), (10, -2, 1), (11, 0, 1), (12, -7, 3.5),
            (16, 5, 1.5), (17.5, 8, 0.5), (18, 10, 1), (19, 8, 1), (20, 5, 2.5), (22.5, 3, 0.5), (23, 5, 1), (24, 10, 1.5), (25.5, 8, 0.5), (26, 5, 1), (27, 3, 1), (28, 5, 3.5),
        };
        static readonly (double at, int note, double len)[] LeadB =
        {
            (0, 10, 2), (2, 8, 1), (3, 5, 1), (4, 3, 3), (7, 5, 1), (8, 8, 2), (10, 5, 1), (11, 3, 1), (12, 1, 3.5),
            (16, 12, 2), (18, 10, 1), (19, 8, 1), (20, 10, 3), (23, 8, 1), (24, 5, 1), (25, 8, 1), (26, 10, 1), (27, 12, 1), (28, 13, 2), (30, 12, 1.75),
        };

        static Clip Hat(int seed, double ring) => Make.Noise(ring * 1.3, seed).HighPass(6500).Shape(t => Make.Hit(t, 0.001, ring)).Gain(0.35);
        static Clip Snare(int seed) => Make.Taiko(196, seed, 0.9, 0.22).Add(Make.Noise(0.3, seed + 1).BandPass(2600, 0.5).Shape(t => Make.Hit(t, 0.001, 0.2)), 0, 0.55).Drive(1.5).Gain(0.7);
        static Clip Kick() => Make.Tone(0.4, t => 46 + 120 * Math.Exp(-t * 45), t => Make.Hit(t, 0.001, 0.32)).Add(Make.Noise(0.02, 5).LowPass(3500).Shape(t => Make.Decay(t, 0.015)), 0, 0.4).Drive(2).Gain(0.9);
        /// <summary>A hard chord without a third.</summary>
        static Clip Power(int root, double seconds)
        {
            var c = new Clip(seconds + 0.1);
            foreach (int step in new[] { 0, 7, 12 }) c.Add(Make.Saw(seconds, t => Make.Note(root + step), t => Math.Min(1, t / 0.004) * Math.Clamp((seconds - t) / 0.04, 0, 1), 0.006), 0, 0.5);
            return c.Drive(3).LowPass(t => 1300 + 2600 * Math.Exp(-t * 6), 0.8).HighPass(130).Gain(0.32);
        }

        static Clip Calm()
        {
            var s = new Stem(128, 32);
            int[] motif = { -7, 0, 3, 5, 3, 0, -2, 0 };
            for (int bar = 0; bar < 32; bar++)
            {
                double b = bar * 4; int root = Roots[bar];
                s.Put(b, "low", () => Make.Taiko(54, 1, 0.9, 1.0), 0.85);
                s.Put(b + 2.5, "low", null, 0.5);
                if (bar % 4 == 3) { s.Put(b + 3, "mid", () => Make.Taiko(82, 2, 0.7, 0.5), 0.45, -0.2); s.Put(b + 3.5, "mid", null, 0.55, 0.2); }
                for (int i = 0; i < 8; i++) s.Put(b + i * 0.5, "hat" + i % 3, () => Hat(10 + i % 3, 0.05), i % 2 == 0 ? 0.10 : 0.2, 0.35);
                s.Put(b, "drone" + root, () => Make.Tone(s.Beats(4.4), t => Make.Note(root), t => Math.Min(1, t / 0.05) * Math.Clamp((s.Beats(4.4) - t) / 0.3, 0, 1), (1, 0.8), (2, 0.35), (3, 0.14), (4, 0.06)), 0.3);
                if (bar % 4 < 2)
                    for (int i = 0; i < 4; i++) { int n = motif[(i + bar % 2 * 4) % 8] - (bar >= 16 && bar < 24 ? 5 : 0) - 12; s.Put(b + i * 0.75 + 0.5, "koto" + n, () => Make.Koto(Make.Note(n), 40 + n, 1, 1.8), 0.34, i % 2 == 0 ? -0.35 : 0.1); }
            }
            return s.C.Room(1.5, 0.22, 4500, 1, true).Level(-17);
        }

        static Clip Drive()
        {
            var s = new Stem(128, 32);
            int[] riff = { 0, 0, 12, 0, 10, 0, 7, 5 };
            for (int bar = 0; bar < 32; bar++)
            {
                double b = bar * 4; int root = Roots[bar]; bool fill = bar % 8 == 7;
                foreach (double at in new[] { 0, 1.5, 2, 2.75 }) s.Put(b + at, "kick", Kick, at == 0 ? 0.95 : 0.75);
                s.Put(b + 1, "snare", () => Snare(20), 0.62);
                s.Put(b + 3, "snare", null, 0.68);
                for (int i = 0; i < 16; i++) s.Put(b + i * 0.25, i % 4 == 2 ? "open" : "tick", i % 4 == 2 ? () => Hat(31, 0.12) : () => Hat(30, 0.035), i % 4 == 2 ? 0.34 : i % 2 == 0 ? 0.26 : 0.16, 0.25);
                foreach (double at in new[] { 0.75, 1.75, 3.25, 3.75 }) s.Put(b + at, "stick", () => Make.Wood(840, 1), 0.3, -0.4);
                for (int i = 0; i < 8; i++)
                {
                    int n = root + (riff[i] == 0 || riff[i] == 12 || bar % 2 == 1 ? riff[i] : 0);
                    s.Put(b + i * 0.5, "bass" + n, () => Make.Bass(Make.Note(n), s.Beats(0.42)), i == 0 ? 0.62 : 0.5);
                }
                // the shamisen answers on the off beats
                double[] when = { 0.5, 1, 1.5, 2.25, 2.5, 3.5 }; int[] what = { 24, 24, 27, 31, 29, 24 };
                for (int i = 0; i < when.Length; i++)
                {
                    int n = root + what[i] - (root < -34 && what[i] == 27 ? -1 : 0);
                    s.Put(b + when[i], "sham" + n, () => Make.Shamisen(Make.Note(n), 60 + n, 1, 0.5), 0.34, 0.3);
                }
                if (fill) for (int i = 0; i < 6; i++) s.Put(b + 2.5 + i * 0.25, "tom" + i, () => Make.Taiko(150 - i * 13, 70 + i, 0.9, 0.35), 0.45, -0.5 + i * 0.2);
            }
            return s.C.Room(0.7, 0.13, 5500, 0.8, true).Drive(1.3).Level(-15);
        }

        static Clip Peak()
        {
            var s = new Stem(128, 32);
            for (int bar = 0; bar < 32; bar++)
            {
                double b = bar * 4; int root = Roots[bar] + 12;
                foreach (double at in new[] { 0, 0.75, 1.5, 2, 2.5, 3, 3.5 }) s.Put(b + at, at == 0 || at == 2 ? "big" : "high", at == 0 || at == 2 ? () => Make.Taiko(63, 80, 1.2, 0.8) : () => Make.Taiko(118, 81, 0.9, 0.3), at == 0 ? 0.8 : 0.48, at == 0 ? 0 : at % 1 == 0 ? -0.3 : 0.3);
                foreach (var (at, len) in new[] { (0.0, 1.4), (1.5, 0.45), (2.0, 1.0), (3.0, 0.9) }) s.Put(b + at, "power" + root + len, () => Power(root, s.Beats(len)), 0.62);
                for (int i = 0; i < 8; i++) s.Put(b + i * 0.5 + 0.25, "ride", () => Hat(90, 0.09), 0.28, -0.3);
                if (bar % 8 == 0) s.Put(b, "gong", () => Make.Gong(147, 91, 4, 1), 0.6);
            }
            for (int half = 0; half < 2; half++)
                foreach (var (at, note, len) in half == 0 ? LeadA : LeadB)
                    for (int again = 0; again < 2; again++)
                    {
                        // 32 beats a phrase, played twice; the second time an octave of strings goes along
                        double when = half * 64 + again * 32 + at;
                        s.Put(when, "flute" + note + len, () => Make.Flute(Make.Note(note), s.Beats(len) + 0.06, 100 + note), 0.62, 0.12);
                        s.Put(when, "lead" + note + len, () => Make.Saw(s.Beats(len) + 0.05, t => Make.Note(note - 12) * (1 + 0.004 * Math.Sin(t * 34) * Math.Min(1, t * 3)), t => Math.Min(1, t / 0.01) * Math.Clamp((s.Beats(len) + 0.05 - t) / 0.05, 0, 1)).LowPass(3400).Gain(0.4), again == 1 ? 0.34 : 0.2, -0.15);
                    }
            return s.C.Room(1.1, 0.18, 6000, 1, true).Drive(1.3).Level(-14);
        }

        static Clip MenuCalm()
        {
            var s = new Stem(96, 16);
            int[] roots = { D2, D2, Bb1, C2, D2, D2, G1, A1, D2, D2, Bb1, C2, G1, Bb1, A1, D2 };
            int[] up = { 0, 7, 12, 14, 19, 14, 12, 7 };
            for (int bar = 0; bar < 16; bar++)
            {
                double b = bar * 4; int root = roots[bar];
                s.Put(b, "pad" + root, () =>
                {
                    double len = s.Beats(4.8); var c = new Clip(len);
                    foreach (int step in new[] { 0, 7, 12, 19 }) c.Add(Make.Saw(len, t => Make.Note(root + 12 + step), t => Math.Min(1, t / 0.7) * Math.Clamp((len - t) / 0.6, 0, 1), 0.005), 0, 0.3);
                    return c.LowPass(t => 480 + 260 * Math.Sin(t * 1.2)).Gain(0.5);
                }, 0.42);
                for (int i = 0; i < 8; i++) { int n = root + 12 + up[(i + bar % 2 * 2) % 8]; if (i != 5 || bar % 2 == 0) s.Put(b + i * 0.5, "koto" + n, () => Make.Koto(Make.Note(n), 130 + n), i == 0 ? 0.55 : 0.4, -0.4 + i * 0.1); }
                if (bar % 4 == 0) s.Put(b, "drum", () => Make.Taiko(56, 131, 0.7, 1.2), 0.5);
            }
            foreach (var (at, note, len) in new (double, int, double)[] { (16, 0, 2), (18, 3, 1), (19, 5, 3), (24, 3, 1), (25, 0, 1), (26, -2, 1), (27, 0, 3.5), (48, 5, 2), (50, 8, 1), (51, 10, 3), (56, 8, 1), (57, 5, 1), (58, 4, 2), (60, 5, 3) })
                s.Put(at, "flute" + note + len, () => Make.Flute(Make.Note(note), s.Beats(len) + 0.1, 150 + note), 0.42, 0.2);
            return s.C.Room(2.2, 0.3, 4200, 1.1, true).Level(-18);
        }

        static Clip MenuBeat()
        {
            var s = new Stem(96, 16);
            int[] roots = { D2, D2, Bb1, C2, D2, D2, G1, A1, D2, D2, Bb1, C2, G1, Bb1, A1, D2 };
            for (int bar = 0; bar < 16; bar++)
            {
                double b = bar * 4; int root = roots[bar];
                foreach (double at in new[] { 0, 1.75, 2.5 }) s.Put(b + at, "kick", Kick, at == 0 ? 0.8 : 0.6);
                s.Put(b + 1, "snare", () => Snare(160), 0.42);
                s.Put(b + 3, "snare", null, 0.46);
                for (int i = 0; i < 16; i++) s.Put(b + (i + (i % 2 == 1 ? 0.18 : 0)) * 0.25, "tick", () => Hat(161, 0.04), i % 4 == 2 ? 0.34 : 0.17, 0.3);
                foreach (var (at, step) in new[] { (0.0, 0), (0.75, 0), (1.5, 12), (2.5, 7), (3.25, 10) }) { int n = root + step; s.Put(b + at, "bass" + n, () => Make.Bass(Make.Note(n), s.Beats(0.5), 1, 600), 0.5); }
                foreach (double at in new[] { 0.5, 2.25, 3.5 }) s.Put(b + at, "stick", () => Make.Wood(720, 1), 0.32, -0.4);
                if (bar % 2 == 1) foreach (var (at, step) in new[] { (2.0, 24), (2.5, 27), (3.0, 31) }) { int n = root + step; s.Put(b + at, "sham" + n, () => Make.Shamisen(Make.Note(n), 170 + n), 0.3, 0.35); }
            }
            return s.C.Room(0.8, 0.14, 5000, 0.8, true).Level(-17);
        }

        public override IEnumerable<(string, Func<Clip>)> All()
        {
            yield return ("Fight_Calm", Calm);
            yield return ("Fight_Drive", Drive);
            yield return ("Fight_Peak", Peak);
            yield return ("Menu_Calm", MenuCalm);
            yield return ("Menu_Beat", MenuBeat);
        }
    }
}
