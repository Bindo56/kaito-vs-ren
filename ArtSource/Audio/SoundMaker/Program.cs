using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;

namespace SoundMaker
{
    /// <summary>The sounds of one area. Add a class to Recipes and it is found by itself.</summary>
    public abstract class Recipes
    {
        /// <summary>The folder under Assets/_Project/Audio.</summary>
        public abstract string Area { get; }
        /// <summary>Every sound by the name of its file. Takes of the same sound end in _1, _2, _3.</summary>
        public abstract IEnumerable<(string name, Func<Clip> make)> All();

        /// <summary>A sound in several takes; the recipe gets the number of the take for its seed.</summary>
        protected static IEnumerable<(string, Func<Clip>)> Takes(string id, int count, Func<int, Clip> make) =>
            Enumerable.Range(1, count).Select(i => ($"{id}_{i}", (Func<Clip>)(() => make(i))));
    }

    /// <summary>
    /// dotnet run --project ArtSource/Audio/SoundMaker -c Release -- [area] [part of a name]
    /// Writes the wav files and prints what can be measured about each of them.
    /// </summary>
    static class Program
    {
        static int Main(string[] args)
        {
            var root = new DirectoryInfo(Directory.GetCurrentDirectory());
            while (root != null && !Directory.Exists(Path.Combine(root.FullName, "Assets", "_Project"))) root = root.Parent;
            if (root == null) { Console.Error.WriteLine("Run it from inside the project."); return 1; }
            var work = Assembly.GetExecutingAssembly().GetTypes().Where(t => t.IsSubclassOf(typeof(Recipes)) && !t.IsAbstract).Select(t => (Recipes)Activator.CreateInstance(t))
                .Where(r => args.Length == 0 || r.Area.Equals(args[0], StringComparison.OrdinalIgnoreCase)).SelectMany(r => r.All().Select(s => (r.Area, s.name, s.make)))
                .Where(s => args.Length < 2 || s.name.Contains(args[1], StringComparison.OrdinalIgnoreCase)).ToList();
            var lines = new string[work.Count]; int bad = 0;
            Parallel.For(0, work.Count, new ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, Environment.ProcessorCount / 2) }, i =>
            {
                var (area, name, make) = work[i];
                var c = make();
                c.Save(Path.Combine(root.FullName, "Assets", "_Project", "Audio", area, name + ".wav"));
                double peak = 20 * Math.Log10(c.PeakLevel() + 1e-9), dc = Math.Abs(c.L.Average(x => (double)x)), seam = Math.Max(Math.Abs(c.L[0] - c.L[^1]), Math.Abs(c.R[0] - c.R[^1]));
                bool wrong = !double.IsFinite(peak) || peak > -0.5 || peak < -30 || dc > 0.01;
                if (wrong) System.Threading.Interlocked.Increment(ref bad);
                lines[i] = $"{(wrong ? "BAD " : "    ")}{area,-10}{name,-26}{c.Seconds,7:0.00} s  peak {peak,6:0.0}  loud {c.LoudnessDb(),6:0.0}  bright {Bright(c),6:0} Hz  seam {seam:0.000}";
            });
            foreach (var l in lines) Console.WriteLine(l);
            Console.WriteLine($"{work.Count} clips, {bad} bad");
            return bad == 0 ? 0 : 2;
        }

        /// <summary>The frequency at the middle of the sound's changes: low for thuds, high for hisses.</summary>
        static double Bright(Clip c)
        {
            double sum = 0, change = 0;
            for (int i = 1; i < c.Length; i++) { double x = c.L[i], d = x - c.L[i - 1]; sum += x * x; change += d * d; }
            return sum <= 0 ? 0 : Math.Sqrt(change / sum) * Clip.Rate / (2 * Math.PI);
        }
    }
}
