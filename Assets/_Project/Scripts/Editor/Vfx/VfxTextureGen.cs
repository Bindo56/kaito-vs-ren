using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace ConceptHaus.Fighting.Editor.Vfx
{
    /// <summary>
    /// Generates every VFX texture procedurally (glows, stars, rings, smoke, flame flipbook, paint splats,
    /// shards, hex grid, slash profile, noise) so the effects use only original art. Output: Art/VFX/Textures.
    /// </summary>
    public static class VfxTextureGen
    {
        public const string Folder = "Assets/_Project/Art/VFX/Textures";

        public static void GenerateAll()
        {
            Directory.CreateDirectory(Folder);
            Save("T_Glow", 128, (x, y) => Mono(Glow(x, y, 2.2f)));
            Save("T_Spark", 64, (x, y) => Mono(Mathf.Clamp01(Glow(x, y, 4f) * 1.4f)));
            Save("T_Star4", 256, (x, y) => Mono(Star(x, y, 4, 0f)));
            Save("T_Star8", 256, (x, y) => Mono(Star(x, y, 8, 0.45f)));
            Save("T_Ring", 256, (x, y) => Mono(Ring(x, y)));
            Save("T_Beam", 64, (x, y) => Mono(Mathf.Exp(-Sq((y - 0.5f) * 2f) * 6f) * 0.7f + Mathf.Exp(-Sq((y - 0.5f) * 2f) * 60f) * 0.6f));
            Save("T_Noise", 256, (x, y) => { float n = Fbm(x * 6f, y * 6f, 6, 6, 11); return new Color(n, n, n, n); }, wrap: true);
            Save("T_Hex", 256, (x, y) => Mono(Hex(x, y)), wrap: true);
            Save("T_SlashProfile", 64, (x, y) => Mono(SlashProfile(y)));
            Save("T_Smoke", 256, Sheet(2, (x, y, i) => Mono(Smoke(x, y, i))));
            Save("T_Flame", 512, Sheet(4, (x, y, i) => Flame(x, y, i)));
            Save("T_Splat", 256, Sheet(2, (x, y, i) => Mono(Splat(x, y, i))));
            Save("T_Shard", 128, Sheet(2, (x, y, i) => Mono(Shard(x, y, i))));
            Save("T_Ink", 256, Sheet(2, (x, y, i) => Mono(Ink(x, y, i))));
            Save("T_InkWipe", 512, InkWipe, linear: true);
            Save("T_SpeedLines", 512, (x, y) => Mono(SpeedLines(x, y)));
            AssetDatabase.Refresh();
        }

        // ------------------------------------------------------------------ shapes (u, v in 0..1)

        static float Sq(float v) => v * v;
        static Color Mono(float a) => new Color(1f, 1f, 1f, Mathf.Clamp01(a));

        static float R(float x, float y) => Mathf.Sqrt(Sq(x - 0.5f) + Sq(y - 0.5f)) * 2f;

        static float Glow(float x, float y, float power) => Mathf.Pow(Mathf.Clamp01(1f - R(x, y)), power);

        static float Star(float x, float y, int points, float alternate)
        {
            float r = R(x, y);
            float th = Mathf.Atan2(y - 0.5f, x - 0.5f);
            float c = Mathf.Abs(Mathf.Cos(th * points * 0.5f));
            float spike = Mathf.Pow(c, 90f) * Mathf.Pow(Mathf.Clamp01(1f - r), 1.3f);
            if (alternate > 0f)
            {
                // every other spike shorter
                float c2 = Mathf.Abs(Mathf.Cos(th * points * 0.25f));
                float len = Mathf.Lerp(1f - alternate, 1f, Mathf.Round(c2));
                spike = Mathf.Pow(c, 90f) * Mathf.Pow(Mathf.Clamp01(1f - r / len), 1.3f);
            }
            float core = Mathf.Exp(-r * r * 30f);
            float halo = Mathf.Pow(Mathf.Clamp01(1f - r), 4f) * 0.35f;
            return spike + core + halo;
        }

        static float Ring(float x, float y)
        {
            float r = R(x, y);
            return Mathf.Exp(-Sq(r - 0.8f) * 600f) + Mathf.Exp(-Sq(r - 0.8f) * 60f) * 0.35f;
        }

        static float SlashProfile(float v)
        {
            float body = Mathf.SmoothStep(0f, 1f, v / 0.7f) * (1f - Mathf.SmoothStep(0f, 1f, (v - 0.9f) / 0.1f));
            float edge = Mathf.Exp(-Sq(v - 0.84f) * 400f);
            return Mathf.Clamp01(body * 0.55f + edge);
        }

        static float Hex(float x, float y)
        {
            // Hex grid, 4 cells across, tiles in both axes.
            float sx = x * 4f, sy = y * 2f * 1.7320508f;
            Vector2 p = new Vector2(sx, sy);
            Vector2 s = new Vector2(1f, 1.7320508f);
            Vector2 a = Mod(p, s) - s * 0.5f;
            Vector2 b = Mod(p - s * 0.5f, s) - s * 0.5f;
            Vector2 g = a.sqrMagnitude < b.sqrMagnitude ? a : b;
            g = new Vector2(Mathf.Abs(g.x), Mathf.Abs(g.y));
            float d = Mathf.Max(Vector2.Dot(g, new Vector2(0.5f, 0.8660254f)), g.x);
            float edge = 0.5f - d;
            return Mathf.Exp(-edge * edge * 900f);
        }

        static Vector2 Mod(Vector2 p, Vector2 m) => new Vector2(p.x - m.x * Mathf.Floor(p.x / m.x), p.y - m.y * Mathf.Floor(p.y / m.y));

        static float Smoke(float x, float y, int i)
        {
            float r = R(x, y);
            float n = Fbm(x * 4f + i * 3.1f, y * 4f + i * 1.7f, 5, 0, 23 + i);
            return Mathf.Clamp01((n * 1.5f - 0.15f) - Mathf.Pow(r, 1.6f) * 1.1f) * 1.6f;
        }

        static Color Flame(float x, float y, int frame)
        {
            // Teardrop flame licking upward; noise advects up with the frame index.
            float t = frame / 16f;
            float cx = x - 0.5f;
            float h = y;                                       // 0 bottom, 1 top
            float width = 0.40f * Mathf.Pow(Mathf.Clamp01(1f - h), 0.6f) * Mathf.Sqrt(Mathf.Clamp01(h * 4f + 0.15f));
            float n = Fbm(x * 5f, y * 3f - t * 6f, 5, 0, 41);
            float n2 = Fbm(x * 9f + 7f, y * 6f - t * 11f, 4, 0, 43);
            float wob = (n - 0.5f) * 0.25f * h;
            float d = Mathf.Abs(cx + wob) / Mathf.Max(0.001f, width);
            float shape = Mathf.Pow(Mathf.Clamp01(1f - d), 1.4f) * Mathf.Clamp01((1f - h) * 2f);
            float baseFade = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(h / 0.22f));
            float a = Mathf.Clamp01((shape * (0.35f + n2 * 1.1f) * 1.5f - h * 0.3f) * baseFade);
            a = Mathf.Pow(a, 1.15f);
            // colour by heat: white-yellow core -> orange -> deep red edges
            Color hot = new Color(1f, 0.97f, 0.8f), mid = new Color(1f, 0.62f, 0.18f), cool = new Color(0.85f, 0.18f, 0.05f);
            Color c = a > 0.6f ? Color.Lerp(mid, hot, (a - 0.6f) / 0.4f) : Color.Lerp(cool, mid, a / 0.6f);
            c.a = a;
            return c;
        }

        static float Splat(float x, float y, int i)
        {
            var rng = new System.Random(101 + i * 17);
            float field = 0f;
            int blobs = 7 + i;
            for (int b = 0; b < blobs; b++)
            {
                float bx = 0.5f + ((float)rng.NextDouble() - 0.5f) * (b == 0 ? 0.05f : 0.55f);
                float by = 0.5f + ((float)rng.NextDouble() - 0.5f) * (b == 0 ? 0.05f : 0.55f);
                float br = b == 0 ? 0.22f : 0.03f + (float)rng.NextDouble() * 0.09f;
                field += br * br / Mathf.Max(0.0001f, Sq(x - bx) + Sq(y - by));
            }
            // droplets flung outward
            for (int d = 0; d < 10; d++)
            {
                float ang = (float)rng.NextDouble() * Mathf.PI * 2f;
                float dist = 0.3f + (float)rng.NextDouble() * 0.16f;
                float dr = 0.012f + (float)rng.NextDouble() * 0.02f;
                float dx = 0.5f + Mathf.Cos(ang) * dist, dy = 0.5f + Mathf.Sin(ang) * dist;
                field += dr * dr / Mathf.Max(0.0001f, Sq(x - dx) + Sq(y - dy));
            }
            float n = Fbm(x * 8f, y * 8f, 3, 0, 61 + i);
            float v = field * (0.8f + n * 0.4f);
            float edge = Mathf.Clamp01((v - 1f) / 0.25f);
            return edge * Mathf.Clamp01((1f - R(x, y)) * 6f);
        }

        static float Shard(float x, float y, int i)
        {
            var rng = new System.Random(7 + i * 31);
            Vector2[] p = new Vector2[3];
            for (int k = 0; k < 3; k++)
            {
                float ang = (k / 3f + (float)rng.NextDouble() * 0.15f) * Mathf.PI * 2f;
                float rad = 0.25f + (float)rng.NextDouble() * 0.22f;
                p[k] = new Vector2(0.5f + Mathf.Cos(ang) * rad, 0.5f + Mathf.Sin(ang) * rad);
            }
            Vector2 q = new Vector2(x, y);
            float d = float.MaxValue;
            bool inside = true;
            for (int k = 0; k < 3; k++)
            {
                Vector2 a = p[k], b = p[(k + 1) % 3];
                Vector2 e = b - a, w = q - a;
                float cross = e.x * w.y - e.y * w.x;
                if (cross < 0f) inside = false;
                float t = Mathf.Clamp01(Vector2.Dot(w, e) / e.sqrMagnitude);
                d = Mathf.Min(d, (w - e * t).magnitude);
            }
            float edgeGlow = Mathf.Exp(-d * d * 3000f);
            return inside ? 0.75f + 0.25f * edgeGlow : edgeGlow * 0.8f;
        }

        static float Ink(float x, float y, int i)
        {
            // A dry brush stroke along X with ragged edges and bristle streaks.
            float cx = (x - 0.5f) * 2f, cy = (y - 0.5f) * 2f;
            float bend = Mathf.Sin(cx * 1.6f + i) * 0.18f;
            float thick = 0.42f * (1f - Mathf.Pow(Mathf.Abs(cx), 2.5f));
            float n = Fbm(x * 3f + i * 5f, y * 18f, 4, 0, 71 + i);
            float body = Mathf.Clamp01(1f - Mathf.Abs(cy - bend) / Mathf.Max(0.001f, thick));
            float bristle = Mathf.Clamp01(Fbm(x * 2f, y * 40f + i, 3, 0, 81) * 1.8f - 0.4f);
            float a = body * (0.55f + n * 0.7f) * (0.6f + bristle * 0.6f);
            return Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((a - 0.25f) * 2.2f));
        }

        // ------------------------------------------------------------------ noise

        static float Hash(int x, int y, int seed)
        {
            unchecked
            {
                uint h = (uint)(x * 374761393 + y * 668265263 + seed * 2147483647);
                h = (h ^ (h >> 13)) * 1274126177u;
                h ^= h >> 16;
                return (h & 0xFFFFFF) / 16777215f;
            }
        }

        /// <summary>Screen-wide brush band for the round-start wipe. R: ink coverage (ragged top and bottom,
        /// dry-brush streaks). G: when each pixel is reached by the sweep (x with a ragged leading edge).</summary>
        static Color InkWipe(float x, float y)
        {
            float edgeN = Fbm(x * 6f, y * 2f, 4, 0, 151);
            float top = 0.93f - edgeN * 0.12f, bottom = 0.07f + Fbm(x * 6f + 9f, 3f, 4, 0, 157) * 0.12f;
            float body = Mathf.Clamp01((y - bottom) * 25f) * Mathf.Clamp01((top - y) * 25f);
            float streak = Fbm(x * 1.5f, y * 55f, 3, 0, 163);
            float r = Mathf.Clamp01(body * (0.55f + streak * 0.8f));
            float g = Mathf.Clamp01(x * 0.85f + (Fbm(x * 3f, y * 9f, 4, 0, 167) - 0.5f) * 0.22f + 0.075f);
            return new Color(r, g, 0f, 1f);
        }

        /// <summary>Radial speed lines for the super backdrop: thin spokes, clear in the middle.</summary>
        static float SpeedLines(float x, float y)
        {
            float cx = x - 0.5f, cy = y - 0.5f;
            float r = Mathf.Sqrt(cx * cx + cy * cy) * 2f;
            float th = (Mathf.Atan2(cy, cx) / (2f * Mathf.PI) + 0.5f) * 180f;
            int bin = Mathf.FloorToInt(th);
            float f = th - bin;
            float h = Hash(bin, 7, 173);
            float width = 0.15f + h * 0.35f;
            float line = Mathf.Clamp01(1f - Mathf.Abs(f - 0.5f) / (width * 0.5f));
            float start = 0.3f + Hash(bin, 3, 179) * 0.35f;
            float radial = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((r - start) * 4f));
            return h > 0.35f ? line * radial : 0f;
        }

        static float ValueNoise(float x, float y, int period, int seed)
        {
            int x0 = Mathf.FloorToInt(x), y0 = Mathf.FloorToInt(y);
            float fx = x - x0, fy = y - y0;
            fx = fx * fx * (3f - 2f * fx);
            fy = fy * fy * (3f - 2f * fy);
            int Wrap(int v) => period > 0 ? ((v % period) + period) % period : v;
            float a = Hash(Wrap(x0), Wrap(y0), seed), b = Hash(Wrap(x0 + 1), Wrap(y0), seed);
            float c = Hash(Wrap(x0), Wrap(y0 + 1), seed), d = Hash(Wrap(x0 + 1), Wrap(y0 + 1), seed);
            return Mathf.Lerp(Mathf.Lerp(a, b, fx), Mathf.Lerp(c, d, fx), fy);
        }

        /// <param name="basePeriod">Lattice period of the first octave for tiling (0 = no tiling).</param>
        static float Fbm(float x, float y, int octaves, int basePeriod, int seed)
        {
            float sum = 0f, amp = 0.5f, norm = 0f;
            int period = basePeriod;
            float scale = 1f;
            for (int o = 0; o < octaves; o++)
            {
                sum += ValueNoise(x * scale, y * scale, period > 0 ? period * (1 << o) : 0, seed + o * 13) * amp;
                norm += amp;
                amp *= 0.5f;
                scale *= 2f;
            }
            return sum / norm;
        }

        // ------------------------------------------------------------------ output

        static Func<float, float, Color> Sheet(int cells, Func<float, float, int, Color> cell)
        {
            return (x, y) =>
            {
                int cx = Mathf.Min(cells - 1, Mathf.FloorToInt(x * cells));
                int cy = Mathf.Min(cells - 1, Mathf.FloorToInt(y * cells));
                float u = x * cells - cx, v = y * cells - cy;
                // Unity texture sheet animation counts frames from the top-left.
                int index = (cells - 1 - cy) * cells + cx;
                return cell(u, v, index);
            };
        }

        static void Save(string name, int size, Func<float, float, Color> pixel, bool wrap = false, bool linear = false)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            var px = new Color[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                    px[y * size + x] = pixel((x + 0.5f) / size, (y + 0.5f) / size);
            tex.SetPixels(px);
            tex.Apply();
            string path = $"{Folder}/{name}.png";
            File.WriteAllBytes(path, tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);

            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = TextureImporterType.Default;
            importer.alphaIsTransparency = !linear;
            importer.sRGBTexture = !linear;
            importer.mipmapEnabled = true;
            importer.wrapMode = wrap ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
            importer.textureCompression = TextureImporterCompression.CompressedHQ;
            importer.SaveAndReimport();
        }

        public static Texture2D Load(string name) => AssetDatabase.LoadAssetAtPath<Texture2D>($"{Folder}/{name}.png");
    }
}
