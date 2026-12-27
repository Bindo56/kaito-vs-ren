using System;
using System.Linq;

namespace SoundMaker
{
    /// <summary>What sounds are built from: noises, tones and a few instruments. Everything comes from formulas; the same seed gives the same sound.</summary>
    public static class Make
    {
        const double Tau = Math.PI * 2;

        /// <summary>Hertz of a note counted in half steps from A4.</summary>
        public static double Note(double halfSteps) => 440 * Math.Pow(2, halfSteps / 12);
        /// <summary>Falls to a thousandth in so many seconds.</summary>
        public static double Decay(double t, double seconds) => t < 0 ? 0 : Math.Exp(-6.9 * t / seconds);
        /// <summary>Rises in the first seconds given, then decays.</summary>
        public static double Hit(double t, double attack, double decay) => t < attack ? t / attack : Decay(t - attack, decay);

        // ------------------------------------------------------------ raw material

        /// <summary>White noise, different on both sides.</summary>
        public static Clip Noise(double seconds, int seed)
        {
            var r = new Random(seed); var c = new Clip(seconds);
            for (int i = 0; i < c.Length; i++) { c.L[i] = (float)(r.NextDouble() * 2 - 1); c.R[i] = (float)(r.NextDouble() * 2 - 1); }
            return c;
        }

        /// <summary>Noise with more low than high in it, like wind and big fires.</summary>
        public static Clip Pink(double seconds, int seed)
        {
            var c = Noise(seconds, seed);
            foreach (var x in new[] { c.L, c.R })
            {
                double a = 0, b = 0, d = 0;
                for (int i = 0; i < x.Length; i++) { double w = x[i]; a = 0.99765 * a + w * 0.0990460; b = 0.96300 * b + w * 0.2965164; d = 0.57000 * d + w * 1.0526913; x[i] = (float)((a + b + d + w * 0.1848) * 0.2); }
            }
            return c;
        }

        /// <summary>A tone whose pitch moves with the time; partials are (multiple of the pitch, loudness).</summary>
        public static Clip Tone(double seconds, Func<double, double> hz, Func<double, double> loud, params (double times, double gain)[] partials)
        {
            if (partials.Length == 0) partials = new[] { (1.0, 1.0) };
            var c = new Clip(seconds); double phase = 0;
            for (int i = 0; i < c.Length; i++)
            {
                double t = i / (double)Clip.Rate, f = hz(t), x = 0;
                phase += f / Clip.Rate;
                foreach (var (times, gain) in partials) if (f * times < 20000) x += Math.Sin(Tau * phase * times) * gain;
                c.L[i] = c.R[i] = (float)(x * loud(t));
            }
            return c;
        }

        /// <summary>A bright, buzzing tone (a saw), a little out of tune with itself on both sides.</summary>
        public static Clip Saw(double seconds, Func<double, double> hz, Func<double, double> loud, double detune = 0.004)
        {
            var c = new Clip(seconds); double a = 0, b = 0.31, m = 0.7;
            double Edge(double p, double d) { if (p < d) { p /= d; return p + p - p * p - 1; } if (p > 1 - d) { p = (p - 1) / d; return p * p + p + p + 1; } return 0; }
            for (int i = 0; i < c.Length; i++)
            {
                double t = i / (double)Clip.Rate, f = hz(t) / Clip.Rate, g = loud(t), fa = f * (1 - detune), fb = f * (1 + detune);
                a = (a + fa) % 1; b = (b + fb) % 1; m = (m + f) % 1;
                double mid = 2 * m - 1 - Edge(m, f);
                c.L[i] = (float)((2 * a - 1 - Edge(a, fa) + mid * 0.7) * 0.5 * g);
                c.R[i] = (float)((2 * b - 1 - Edge(b, fb) + mid * 0.7) * 0.5 * g);
            }
            return c;
        }

        /// <summary>Something struck: each part is a pitch, a loudness and the seconds it rings. Wood is short, metal long.</summary>
        public static Clip Struck(double seconds, params (double hz, double gain, double ring)[] parts)
        {
            var c = new Clip(seconds);
            for (int k = 0; k < parts.Length; k++)
            {
                var (hz, gain, ring) = parts[k];
                if (hz > 20000) continue;
                for (int i = 0; i < c.Length; i++)
                {
                    double t = i / (double)Clip.Rate, x = Math.Sin(Tau * hz * t) * gain * Decay(t, ring) * Math.Min(1, t * 3000);
                    c.L[i] += (float)(x * ((k & 1) == 0 ? 1 : 0.75)); c.R[i] += (float)(x * ((k & 1) == 0 ? 0.75 : 1));
                }
            }
            return c;
        }

        /// <summary>A moving gust or swing: noise in a band that travels.</summary>
        public static Clip Whoosh(double seconds, int seed, Func<double, double> hz, Func<double, double> loud, double q = 1.4) =>
            Noise(seconds, seed).BandPass(hz, q).Shape(loud);

        /// <summary>A bell curve around a moment, for swings that come and go.</summary>
        public static double Bump(double t, double at, double width) { double x = (t - at) / width; return Math.Exp(-x * x); }

        // ------------------------------------------------------------ instruments

        /// <summary>A plucked string. <paramref name="bright"/> 0 to 1; <paramref name="where"/> it is plucked, as a share of its length.</summary>
        public static Clip Pluck(double seconds, double hz, int seed, double bright = 0.6, double ring = 2, double where = 0.13)
        {
            double period = Clip.Rate / hz; int n = (int)period; double part = period - n - 0.5 * (1 - bright);
            if (part < 0) { n--; part += 1; }
            n = Math.Max(2, n);
            var line = new double[n]; var r = new Random(seed); double low = 0;
            for (int i = 0; i < n; i++) { double w = r.NextDouble() * 2 - 1; low += (w - low) * (0.25 + 0.75 * bright); line[i] = low; }
            int notch = Math.Max(1, (int)(n * where)); var plucked = new double[n];
            for (int i = 0; i < n; i++) plucked[i] = line[i] - line[(i + n - notch) % n];
            line = plucked;
            var c = new Clip(seconds); double keep = Math.Pow(10, -3 / (ring * hz)), last = 0, ap = 0, apIn = 0, k = (1 - part) / (1 + part), s = 0.5 * (1 - bright); int at = 0;
            for (int i = 0; i < c.Length; i++)
            {
                double x = line[at], damped = (x * (1 - s) + last * s) * keep; last = x;
                double y = k * damped + apIn - k * ap; apIn = damped; ap = y; // an all-pass for the fraction of a sample, or it is out of tune
                line[at] = y;
                if (++at == n) at = 0;
                c.L[i] = c.R[i] = (float)x;
            }
            return c.HighPass(40);
        }

        /// <summary>A shamisen: a hard, short string with the slap of the plectrum on the skin.</summary>
        public static Clip Shamisen(double hz, int seed, double loud = 1, double seconds = 0.9) =>
            Pluck(seconds, hz, seed, 0.85, 0.9, 0.07).Peak(1100, 1.8, 1.2).Peak(2600, 1.6, 1.5)
                .Add(Noise(0.03, seed + 1).BandPass(1500, 1.2).Shape(t => Decay(t, 0.025)), 0, 0.7)
                .Add(Struck(0.12, (210, 0.5, 0.08), (430, 0.3, 0.05)), 0, 0.6).Drive(1.4).Gain(loud * 0.5);

        /// <summary>A koto: a long, clear string.</summary>
        public static Clip Koto(double hz, int seed, double loud = 1, double seconds = 2.4) =>
            Pluck(seconds, hz, seed, 0.62, 2.6, 0.2).Peak(900, 1.4, 0.9).Gain(loud * 0.5);

        /// <summary>A big drum. The skin gives way when it is struck, so the pitch falls.</summary>
        public static Clip Taiko(double hz, int seed, double loud = 1, double ring = 1.1)
        {
            double Pitch(double t) => hz * (1 + 0.55 * Math.Exp(-t * 38));
            var body = Tone(ring + 0.3, Pitch, t => Hit(t, 0.0015, ring), (1, 1), (1.59, 0.45), (2.14, 0.28), (2.65, 0.16), (3.16, 0.08));
            var skin = Noise(0.12, seed).LowPass(t => 400 + 5200 * Math.Exp(-t * 90)).Shape(t => Hit(t, 0.0008, 0.07));
            var stick = Struck(0.06, (780, 0.5, 0.03), (1330, 0.35, 0.02));
            return body.Add(skin, 0, 0.8 * loud).Add(stick, 0, 0.35 * loud).Drive(1.2 + loud).Gain(0.75 * loud);
        }

        /// <summary>The rim of a drum, or two sticks: dry wood.</summary>
        public static Clip Wood(double hz, double loud = 1) =>
            Struck(0.2, (hz, 1, 0.07), (hz * 2.57, 0.6, 0.045), (hz * 4.1, 0.35, 0.03), (hz * 6.3, 0.2, 0.02)).Gain(loud * 0.5);

        /// <summary>A gong or bowl: many parts that do not fit together, the high ones gone first.</summary>
        public static Clip Gong(double hz, int seed, double ring = 4, double loud = 1)
        {
            var r = new Random(seed); double[] ratio = { 0.5, 1, 1.48, 1.93, 2.41, 2.83, 3.37, 4.11, 4.89, 5.72, 6.81, 8.13 };
            var body = Struck(ring, ratio.Select((x, i) => (hz * x * (1 + (r.NextDouble() - 0.5) * 0.012), 0.8 / (1 + i * 0.45), ring / (1 + i * 0.33))).ToArray());
            var shimmer = Struck(ring, ratio.Select((x, i) => (hz * x * 1.006, 0.35 / (1 + i * 0.4), ring / (1 + i * 0.4))).ToArray());
            return body.Add(shimmer).Add(Noise(0.2, seed).BandPass(hz * 6, 0.8).Shape(t => Hit(t, 0.002, 0.15)), 0, 0.5).Gain(0.3 * loud);
        }

        /// <summary>A small bell or chime.</summary>
        public static Clip Bell(double hz, double ring = 1.5, double loud = 1) =>
            Struck(ring, (hz, 1, ring), (hz * 2.76, 0.5, ring * 0.55), (hz * 5.4, 0.28, ring * 0.3), (hz * 8.93, 0.14, ring * 0.16)).Gain(loud * 0.4);

        /// <summary>A bamboo flute: a breathy tone that slides into the note and starts to waver.</summary>
        public static Clip Flute(double hz, double seconds, int seed, double loud = 1, double slide = -0.8)
        {
            double Pitch(double t) => hz * Math.Pow(2, (slide * Math.Exp(-t * 16) + 0.22 * Math.Min(1, t * 1.4) * Math.Sin(Tau * 5.1 * t)) / 12);
            double Env(double t) => Math.Min(1, t / 0.07) * Math.Clamp((seconds - t) / 0.14, 0, 1) * (0.88 + 0.12 * Math.Sin(Tau * 5.1 * t + 1));
            var tone = Tone(seconds, Pitch, Env, (1, 1), (2, 0.32), (3, 0.16), (4, 0.05));
            var breath = Noise(seconds, seed).BandPass(Pitch, 9).Shape(t => Env(t) * (0.35 + 0.9 * Decay(t, 0.18)));
            var air = Noise(seconds, seed + 1).BandPass(3200, 0.7).Shape(t => Env(t) * (0.05 + 0.25 * Decay(t, 0.1)));
            return tone.Add(breath, 0, 1.6).Add(air, 0, 0.6).Gain(0.34 * loud);
        }

        /// <summary>A deep synthetic bass note with a hard edge.</summary>
        public static Clip Bass(double hz, double seconds, double loud = 1, double open = 900) =>
            Saw(seconds, t => hz, t => Math.Min(1, t / 0.004) * Math.Clamp((seconds - t) / 0.03, 0, 1) * (0.55 + 0.45 * Decay(t, 0.5)), 0.003)
                .LowPass(t => 90 + open * Math.Exp(-t * 9), 1.1).Add(Tone(seconds, t => hz, t => Math.Min(1, t / 0.004) * Math.Clamp((seconds - t) / 0.03, 0, 1)), 0, 0.7).Drive(1.8).Gain(0.6 * loud);
    }
}
