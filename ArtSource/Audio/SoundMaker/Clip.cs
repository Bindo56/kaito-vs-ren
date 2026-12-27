using System;
using System.IO;

namespace SoundMaker
{
    /// <summary>A piece of stereo sound at 48 kHz, with everything that can be done to it. Methods change the clip and return it, so they chain.</summary>
    public sealed class Clip
    {
        public const int Rate = 48000;
        public float[] L, R;
        public int Length => L.Length;
        public double Seconds => Length / (double)Rate;

        public Clip(double seconds) { int n = Math.Max(1, (int)Math.Round(seconds * Rate)); L = new float[n]; R = new float[n]; }

        /// <summary>A clip from a function of the time in seconds.</summary>
        public static Clip Of(double seconds, Func<double, double> f)
        {
            var c = new Clip(seconds);
            for (int i = 0; i < c.Length; i++) c.L[i] = c.R[i] = (float)f(i / (double)Rate);
            return c;
        }

        public Clip Copy() { var c = new Clip(0); c.L = (float[])L.Clone(); c.R = (float[])R.Clone(); return c; }

        // ------------------------------------------------------------ putting together

        /// <summary>Lays another clip over this one; what reaches past the end is cut off, or goes on at the start in a loop.</summary>
        public Clip Add(Clip other, double at = 0, double gain = 1, double pan = 0, bool wrap = false)
        {
            int from = (int)Math.Round(at * Rate);
            double a = (Math.Clamp(pan, -1, 1) + 1) * Math.PI / 4, l = Math.Cos(a) * Math.Sqrt(2) * gain, r = Math.Sin(a) * Math.Sqrt(2) * gain;
            for (int i = 0; i < other.Length; i++)
            {
                int to = from + i;
                if (wrap) to = ((to % Length) + Length) % Length;
                else if (to < 0) continue;
                else if (to >= Length) break;
                L[to] += (float)(other.L[i] * l);
                R[to] += (float)(other.R[i] * r);
            }
            return this;
        }

        public Clip Each(Func<double, double, double> f)
        {
            for (int i = 0; i < Length; i++) { double t = i / (double)Rate; L[i] = (float)f(L[i], t); R[i] = (float)f(R[i], t); }
            return this;
        }

        public Clip Gain(double g) => Each((x, t) => x * g);
        /// <summary>Multiplies by a curve over the time in seconds.</summary>
        public Clip Shape(Func<double, double> curve) => Each((x, t) => x * curve(t));
        public Clip FadeIn(double s) => Shape(t => Math.Min(1, t / s));
        public Clip FadeOut(double s) { double end = Seconds; return Shape(t => Math.Clamp((end - t) / s, 0, 1)); }

        /// <summary>Played faster (higher) or slower (lower).</summary>
        public Clip Speed(double by)
        {
            var c = new Clip(Seconds / by);
            for (int i = 0; i < c.Length; i++)
            {
                double p = i * by; int k = (int)p; double f = p - k;
                if (k + 1 >= Length) break;
                c.L[i] = (float)(L[k] * (1 - f) + L[k + 1] * f);
                c.R[i] = (float)(R[k] * (1 - f) + R[k + 1] * f);
            }
            return c;
        }

        public Clip Reverse() { Array.Reverse(L); Array.Reverse(R); return this; }

        // ------------------------------------------------------------ tone

        public Clip LowPass(double hz, double q = 0.707) => Filter(0, t => hz, q);
        public Clip HighPass(double hz, double q = 0.707) => Filter(1, t => hz, q);
        public Clip BandPass(double hz, double q = 1) => Filter(2, t => hz, q);
        /// <summary>Filters whose frequency moves with the time in seconds.</summary>
        public Clip LowPass(Func<double, double> hz, double q = 0.707) => Filter(0, hz, q);
        public Clip HighPass(Func<double, double> hz, double q = 0.707) => Filter(1, hz, q);
        public Clip BandPass(Func<double, double> hz, double q = 1) => Filter(2, hz, q);

        // state variable filter, which stays stable while its frequency moves
        Clip Filter(int kind, Func<double, double> hz, double q)
        {
            foreach (var x in new[] { L, R })
            {
                double a = 0, b = 0, g = 0, k = 1 / q;
                for (int i = 0; i < x.Length; i++)
                {
                    if ((i & 15) == 0) g = Math.Tan(Math.PI * Math.Clamp(hz(i / (double)Rate), 10, Rate * 0.45) / Rate);
                    double v = (x[i] - a * (k + g) - b) / (1 + g * (g + k)), band = g * v + a, low = g * band + b;
                    a = g * v + band; b = g * band + low;
                    x[i] = (float)(kind == 0 ? low : kind == 1 ? v : band * k);
                }
            }
            return this;
        }

        /// <summary>Raises or lowers the range around a frequency, by a gain (1 leaves it alone).</summary>
        public Clip Peak(double hz, double gain, double q = 1)
        {
            var band = Copy().BandPass(hz, q);
            return Add(band, 0, gain - 1);
        }

        /// <summary>Soft overload: warmer and denser the higher it is.</summary>
        public Clip Drive(double by) { double m = Math.Tanh(by); return Each((x, t) => Math.Tanh(x * by) / m); }

        /// <summary>A room: a network of eight delays that feed each other.</summary>
        /// <param name="tail">Seconds until it has died away.</param>
        /// <param name="mix">Share of the room against the sound itself.</param>
        /// <param name="wrap">For loops: what rings past the end is heard at the start.</param>
        public Clip Room(double tail, double mix, double dampHz = 5000, double size = 1, bool wrap = false, double pre = 0.012)
        {
            int[] d = { 1423, 1777, 2137, 2473, 2819, 3181, 3559, 3907 };
            int n = d.Length, extra = wrap ? Length : 0, delay = (int)(pre * Rate);
            var lines = new double[n][]; var damp = new double[n]; var at = new int[n]; var fb = new double[n];
            for (int i = 0; i < n; i++) { lines[i] = new double[Math.Max(8, (int)(d[i] * size))]; fb[i] = Math.Pow(10, -3.0 * lines[i].Length / (tail * Rate)); }
            double a = 1 - Math.Exp(-2 * Math.PI * dampHz / Rate);
            var wl = new float[Length]; var wr = new float[Length]; var o = new double[n];
            for (int i = -extra; i < Length; i++)
            {
                int from = i - delay; double inL = 0, inR = 0;
                if (from >= 0) { inL = L[from]; inR = R[from]; }
                else if (wrap) { from = ((from % Length) + Length) % Length; inL = L[from]; inR = R[from]; }
                double sum = 0;
                for (int k = 0; k < n; k++) { damp[k] += a * (lines[k][at[k]] - damp[k]); o[k] = damp[k] * fb[k]; sum += o[k]; }
                sum *= 2.0 / n;
                double outL = 0, outR = 0;
                for (int k = 0; k < n; k++)
                {
                    lines[k][at[k]] = o[k] - sum + ((k & 1) == 0 ? inL : inR) * 0.5;
                    if (++at[k] == lines[k].Length) at[k] = 0;
                    double s = (k & 2) == 0 ? 1 : -1;
                    if ((k & 1) == 0) outL += o[k] * s; else outR += o[k] * s;
                }
                if (i >= 0) { wl[i] = (float)outL; wr[i] = (float)outR; }
            }
            for (int i = 0; i < Length; i++) { L[i] = (float)(L[i] * (1 - mix * 0.4) + wl[i] * mix); R[i] = (float)(R[i] * (1 - mix * 0.4) + wr[i] * mix); }
            return this;
        }

        /// <summary>Echoes that get quieter by a share each time.</summary>
        public Clip Echo(double seconds, double share, double mix, bool wrap = false)
        {
            var dry = Copy();
            for (int i = 1; i < 12 && Math.Pow(share, i) > 0.02; i++) Add(dry, seconds * i, mix * Math.Pow(share, i - 1), (i & 1) == 0 ? 0.5 : -0.5, wrap);
            return this;
        }

        // ------------------------------------------------------------ finishing

        /// <summary>Cuts the end off where it can no longer be heard, with a short fade.</summary>
        public Clip Trim(double floorDb = -60)
        {
            double floor = Math.Pow(10, floorDb / 20) * PeakLevel();
            int end = Length - 1;
            while (end > 480 && Math.Abs(L[end]) < floor && Math.Abs(R[end]) < floor) end--;
            Array.Resize(ref L, end + 1); Array.Resize(ref R, end + 1);
            return FadeOut(Math.Min(0.01, Seconds / 4));
        }

        /// <summary>Makes a loop out of a longer clip: its last part fades over into its first.</summary>
        public Clip Loop(double overlap)
        {
            int o = (int)(overlap * Rate), n = Length - o;
            var c = new Clip(0) { L = new float[n], R = new float[n] };
            for (int i = 0; i < n; i++)
            {
                double k = i < o ? i / (double)o : 1, a = Math.Sin(k * Math.PI / 2), b = i < o ? Math.Cos(k * Math.PI / 2) : 0;
                c.L[i] = (float)(L[i] * a + (i < o ? L[n + i] * b : 0));
                c.R[i] = (float)(R[i] * a + (i < o ? R[n + i] * b : 0));
            }
            return c;
        }

        public double PeakLevel() { double p = 0; for (int i = 0; i < Length; i++) p = Math.Max(p, Math.Max(Math.Abs(L[i]), Math.Abs(R[i]))); return p; }

        /// <summary>The loudest 50 ms, in dB: closer to what the ear takes for loud than the peak.</summary>
        public double LoudnessDb()
        {
            int w = Math.Min(Length, Rate / 20); double best = 0, sum = 0;
            for (int i = 0; i < Length; i++)
            {
                sum += L[i] * (double)L[i] + R[i] * (double)R[i];
                if (i >= w) sum -= L[i - w] * (double)L[i - w] + R[i - w] * (double)R[i - w];
                best = Math.Max(best, sum / (2 * w));
            }
            return 10 * Math.Log10(best + 1e-12);
        }

        /// <summary>Holds peaks under a ceiling without a crackle: it turns down a moment ahead and lets go slowly.</summary>
        public Clip Limit(double ceilingDb = -1)
        {
            double c = Math.Pow(10, ceilingDb / 20), g = 1; const int ahead = 144;
            var need = new double[Length];
            for (int i = 0; i < Length; i++) { double p = Math.Max(Math.Abs(L[i]), Math.Abs(R[i])); need[i] = p > c ? c / p : 1; }
            var hold = new double[Length]; double min = 1; var q = new System.Collections.Generic.LinkedList<int>();
            for (int i = 0; i < Length + ahead; i++)
            {
                if (i < Length) { while (q.Count > 0 && need[q.Last.Value] >= need[i]) q.RemoveLast(); q.AddLast(i); }
                while (q.Count > 0 && q.First.Value < i - ahead) q.RemoveFirst();
                if (i >= ahead) { min = q.Count > 0 ? need[q.First.Value] : 1; hold[i - ahead] = min; }
            }
            for (int i = 0; i < Length; i++)
            {
                g = hold[i] < g ? g + (hold[i] - g) * 0.06 : g + (hold[i] - g) * 0.0002;
                double use = Math.Min(g, need[i]);
                L[i] = (float)(L[i] * use); R[i] = (float)(R[i] * use);
            }
            return this;
        }

        /// <summary>Brings the loudest part to a loudness, then holds the peaks at -1 dB. All sounds of one area should be made this way.</summary>
        public Clip Level(double loudnessDb) => Gain(Math.Pow(10, (loudnessDb - LoudnessDb()) / 20)).Limit();

        public void Save(string path)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            using var w = new BinaryWriter(File.Create(path));
            int bytes = Length * 4; var dither = new Random(1);
            w.Write("RIFF"u8); w.Write(36 + bytes); w.Write("WAVEfmt "u8); w.Write(16); w.Write((short)1); w.Write((short)2);
            w.Write(Rate); w.Write(Rate * 4); w.Write((short)4); w.Write((short)16); w.Write("data"u8); w.Write(bytes);
            short To(float x) => (short)Math.Clamp(Math.Round(x * 32767 + dither.NextDouble() - dither.NextDouble()), -32768, 32767);
            for (int i = 0; i < Length; i++) { w.Write(To(L[i])); w.Write(To(R[i])); }
        }
    }
}
