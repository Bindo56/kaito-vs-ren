using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using ConceptHaus.Fighting.View.Vfx;
using UnityEditor;
using UnityEngine;

namespace ConceptHaus.Fighting.Editor.Vfx
{
    /// <summary>
    /// Reads from every effect of the library when its paint comes, stands and goes, in 60 fps frames at full speed, without
    /// playing it: a table to time sound with. The amount is the area of all paint on screen, as painted on, wiped and eaten away.
    /// </summary>
    public static class VfxTimingSheet
    {
        const int Longest = 240;

        [MenuItem("Concept Haus/VFX/Write Timing Sheet")]
        public static void Write() => Write("Temp/vfx_timing.jsonl");

        /// <summary>For batch mode: writes to CH_OUT.</summary>
        public static void WriteBatch() => Write(System.Environment.GetEnvironmentVariable("CH_OUT"));

        static string N(float v) => v.ToString("0.###", CultureInfo.InvariantCulture);

        static void Write(string file)
        {
            var library = AssetDatabase.LoadAssetAtPath<VfxLibrary>(VfxLibraryBuilder.LibraryPath);
            var text = new StringBuilder();
            foreach (var entry in library.Entries)
            {
                var fx = entry.prefab;
                var parts = fx.GetComponentsInChildren<VfxPaintPart>(true);
                var lights = fx.GetComponentsInChildren<VfxLightFlash>(true);
                var systems = fx.GetComponentsInChildren<ParticleSystem>(true);
                int frames = Mathf.Min(Longest, Mathf.CeilToInt(fx.Duration * 60f));
                var amount = new float[frames + 1];
                for (int f = 0; f <= frames; f++) foreach (var p in parts) amount[f] += Amount(p, f);
                float most = amount.Length > 0 ? amount.Max() : 0f;
                int From(float share) => System.Array.FindIndex(amount, a => a > 0f && a >= most * share);
                int Last(float share) => System.Array.FindLastIndex(amount, a => a > 0f && a >= most * share);
                string flash = string.Join(",", lights.Select(l => $"{{\"at\":{N(l.delay * 60f)},\"decay\":{N(l.decay * 60f)},\"sustain\":{N(l.sustain)}}}"));
                string drops = string.Join(",", systems.Where(s => s.emission.enabled || s.GetComponentInParent<VfxTrail>(true) != null).Select(s =>
                    $"{{\"at\":{N((s.main.startDelay.constantMax + (s.emission.burstCount > 0 ? s.emission.GetBurst(0).time : 0f)) * 60f)},\"loop\":{(s.main.loop ? "true" : "false")},\"life\":{N(s.main.startLifetime.constantMax * 60f)}}}"));
                text.AppendLine($"{{\"id\":\"{entry.id}\",\"loop\":{(fx.Loop ? "true" : "false")},\"duration\":{N(fx.Duration * 60f)},\"opened\":{N(fx.Open.x)},\"leaves\":{N(fx.Open.y)}," +
                    $"\"parts\":{parts.Length},\"trail\":{(fx.GetComponent<VfxTrail>() != null ? "true" : "false")},\"first\":{From(0f)},\"tenth\":{From(0.1f)},\"full\":{From(0.9f)},\"peak\":{System.Array.IndexOf(amount, most)}," +
                    $"\"fullUntil\":{Last(0.9f)},\"half\":{Last(0.5f)},\"last\":{Last(0.02f)},\"flashes\":[{flash}],\"drops\":[{drops}],\"amount\":[{string.Join(",", amount.Select(a => N(most > 0f ? a / most : 0f)))}]}}");
            }
            File.WriteAllText(file, text.ToString());
            Debug.Log($"Timing sheet: {library.Entries.Count} effects, {file}");
        }

        /// <summary>Square metres of paint of one part at a frame.</summary>
        static float Amount(VfxPaintPart p, float frame)
        {
            if (frame < p.from || frame >= p.to) return 0f;
            float held = Mathf.Floor(frame / p.hold) * p.hold, size = p.size.Evaluate(held);
            var mesh = p.GetComponent<MeshFilter>().sharedMesh;
            var box = p.extent.size.sqrMagnitude > 0f ? p.extent.size : mesh != null ? mesh.bounds.size : Vector3.one;
            var scale = p.transform.localScale;
            float drawn = Mathf.Clamp01(p.head.Evaluate(held)) - Mathf.Clamp01(p.tail.Evaluate(held));
            return Mathf.Abs(box.x * scale.x * box.y * scale.y) * size * size * Mathf.Max(0f, drawn) * (1f - Mathf.Clamp01(p.erode.Evaluate(held)));
        }
    }
}
