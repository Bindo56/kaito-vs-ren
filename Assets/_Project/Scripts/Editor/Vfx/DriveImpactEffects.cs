using ConceptHaus.Fighting.View.Vfx;
using Unity.Collections;
using UnityEditor;
using UnityEngine;
using static ConceptHaus.Fighting.Editor.Vfx.VfxKit;

namespace ConceptHaus.Fighting.Editor.Vfx
{
    /// <summary>
    /// The Drive Impact as 3D graffiti: solid brush strokes and splashes modelled in Blender
    /// (ArtSource/Blender/vfx/drive_impact.py), drawn on and torn off again in held steps like hand animation.
    /// Everything is timed in 60 fps frames. The aura stands at the attacker's feet and runs on the move's own frames
    /// (contact is frame 27); the others stand on the floor under the contact point, 1.25 m up.
    /// </summary>
    static class DriveImpactEffects
    {
        public const string MeshFolder = Root + "/Meshes/DriveImpact";
        public const string RushMeshFolder = Root + "/Meshes/DriveRush";
        public const string SparkMeshFolder = Root + "/Meshes/HitSparks";
        public const string FireMeshFolder = Root + "/Meshes/Fire";
        public const string KiMeshFolder = Root + "/Meshes/Ki";
        public const string MoveMeshFolder = Root + "/Meshes/Moves";
        public const string TextMeshFolder = Root + "/Meshes/Lettering";
        public const string Mask = "T_PaintMask";
        const string PalettePath = Root + "/PaintPalette.asset";
        static readonly Vector3 Contact = new Vector3(0f, 1.25f, 0f);
        /// <summary>Frames after the contact that show only the fighters and the contact accent (EventPlayer.ContactSeconds).</summary>
        const float Hold = 4f;

        // ------------------------------------------------------------------ materials

        internal static Material Paint(string name, float dry, float wear, float streaks, float shade, float inkEdge, float outline, float fly = 0f, float bright = 1f, float mute = 0f, bool noAccent = false)
        {
            return SaveMaterial(name, Shader.Find("ConceptHaus/VFX/Paint"), m =>
            {
                m.SetTexture("_MaskTex", VfxTextures.Load(Mask));
                m.SetFloat("_Dry", dry);
                m.SetFloat("_EdgeWear", wear);
                m.SetFloat("_Streaks", streaks);
                m.SetFloat("_Shade", shade);
                m.SetFloat("_InkEdge", inkEdge);
                m.SetFloat("_Outline", outline);
                m.SetFloat("_Fly", fly);
                m.SetFloat("_Bright", bright);
                m.SetFloat("_Mute", mute);
                m.SetFloat("_NoAccent", noAccent ? 1f : 0f);
                m.SetFloat("_Dots", 0f);
                m.SetFloat("_Rough", 0.12f);
                m.renderQueue = -1;
            });
        }

        // Three depth steps: the back paint a little darker and duller, the hit splash clean, the accents in front.
        internal static Material Brush => Paint("M_PaintBrush", 0.5f, 0.2f, 0.2f, 0.32f, 0.05f, 0.012f);
        static Material Back => Paint("M_PaintBack", 0.45f, 0.15f, 0.15f, 0.2f, 0.04f, 0.014f, bright: 0.74f, mute: 0.16f);
        static Material BackSheet => Paint("M_PaintBackSheet", 0f, 0f, 0.15f, 0.15f, 0.04f, 0.012f, bright: 0.74f, mute: 0.16f, noAccent: true);
        static Material Backdrop => Paint("M_PaintBackdrop", 0.5f, 0.2f, 0f, 0.3f, 0.05f, 0.02f, bright: 0.72f);
        internal static Material DryBrush => Paint("M_PaintDryBrush", 0.8f, 0.5f, 0f, 0.3f, 0.06f, 0.006f);
        internal static Material Splash => Paint("M_PaintSplash", 0f, 0f, 0f, 0.15f, 0.03f, 0.007f);
        internal static Material Flat => Paint("M_PaintFlat", 0f, 0f, 0f, 0.05f, 0f, 0.02f, bright: 1.25f);
        static Material Flying => Paint("M_PaintDrops", 0f, 0f, 0f, 0.3f, 0f, 0.008f, fly: 1f);

        public static Material BodyPaint => SaveMaterial("M_BodyPaint", Shader.Find("ConceptHaus/VFX/BodyPaint"), m =>
        {
            m.SetTexture("_MaskTex", VfxTextures.Load(Mask));
            m.renderQueue = -1;
        });

        /// <summary>The palette asset; made once, then edited by hand.</summary>
        public static PaintPalette Palette()
        {
            var palette = AssetDatabase.LoadAssetAtPath<PaintPalette>(PalettePath);
            if (palette != null) return palette;
            palette = ScriptableObject.CreateInstance<PaintPalette>();
            AssetDatabase.CreateAsset(palette, PalettePath);
            return palette;
        }

        // ------------------------------------------------------------------ parts

        internal static Mesh Shape(string name)
        {
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(name.StartsWith("DR_") ? $"{RushMeshFolder}/VFX_{name}.fbx" : name.StartsWith("HS_") ? $"{SparkMeshFolder}/VFX_{name}.fbx" : name.StartsWith("MV_") ? $"{MoveMeshFolder}/VFX_{name}.fbx" : name.StartsWith("KI_") ? $"{KiMeshFolder}/VFX_{name}.fbx" : name.StartsWith("FI_") ? $"{FireMeshFolder}/VFX_{name}.fbx" : $"{MeshFolder}/VFX_DI_{name}.fbx");
            if (mesh == null) throw new System.IO.FileNotFoundException($"Paint mesh {name} is missing: run ArtSource/Blender/vfx/run.ps1");
            return mesh;
        }

        internal static VfxPaintPart Part(GameObject root, string shape, Material mat, Vector3 at, float from, float to, float scale = 1f)
        {
            var go = Child(root, shape, at);
            go.transform.localScale = Vector3.one * scale;
            go.AddComponent<MeshFilter>().sharedMesh = Shape(shape);
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
            var part = go.AddComponent<VfxPaintPart>();
            part.from = from;
            part.to = to;
            part.CaptureBase();
            return part;
        }

        /// <summary>A brush stroke painted on between two frames and wiped off after its start between two others.</summary>
        internal static VfxPaintPart Stroke(GameObject root, string shape, float on0, float on1, float off0, float off1, float erodeTo = 0f)
        {
            var p = Part(root, shape, Brush, Vector3.zero, on0, off1 + 2f);
            p.head = Curve((on0, 0.12f), (on1, 1f));
            p.tail = Curve((off0, 0f), (off1, 1f));
            if (erodeTo > 0f) p.erode = Curve((off0 - 3f, 0f), (off1, erodeTo));
            return p;
        }

        /// <summary>A splash drawn as successive moments; it is eaten away at the end.</summary>
        internal static VfxPaintPart Splashes(GameObject root, Vector3 at, float scale, float off0, float off1, params (int drawing, float frame)[] steps)
        {
            var p = Part(root, "Splash" + steps[0].drawing, Splash, at, steps[0].frame, off1, scale);
            p.drawings = new Mesh[steps.Length];
            p.drawingFrames = new float[steps.Length];
            for (int i = 0; i < steps.Length; i++)
            {
                p.drawings[i] = Shape("Splash" + steps[i].drawing);
                p.drawingFrames[i] = steps[i].frame;
            }
            p.erode = Curve((off0, 0f), (off1, 1f));
            return p;
        }

        /// <summary>Drops thrown up and out behind the victim, flat in depth so that none crosses in front of a fighter.</summary>
        static void Drops(GameObject root, float from, float to, float density, float scale = 1f)
        {
            var p = Part(root, "Drops", Flying, Contact + new Vector3(0.6f, 0.1f, 0.9f), from, to);
            Place(p, null, p.transform.localPosition, new Vector3(scale, scale, 0.2f));
            Pin(Fit(p, VfxPaintPart.FitTo.Squeeze, 0.35f), Contact);
            p.extent = new Bounds(new Vector3(0.95f, 0f, 0f), new Vector3(1.9f, 0.1f, 0.1f)); // as far as drag lets them fly
            p.density = density;
            p.erode = Curve((from + (to - from) * 0.55f, 0f), (to, 1f));
        }

        /// <summary>
        /// Shows only the first pieces of a stroke mesh: those whose appearance delay (0 to 1) is at most
        /// <paramref name="last"/>. The rest never start.
        /// </summary>
        static VfxPaintPart Only(VfxPaintPart p, float last)
        {
            p.stagger = 8f;
            // the shader paints a piece once head * (1 + stagger) - delay * stagger reaches 0.92
            float full = (0.95f + last * p.stagger) / (1f + p.stagger);
            var k = p.head.keys;
            p.head = Curve((k[0].time, 0f), (k[k.Length - 1].time, full));
            return p;
        }

        /// <summary>Keeps paint out of an oval around a fighter.</summary>
        static VfxPaintPart Gap(VfxPaintPart p, float x, float y, float halfWidth, float halfHeight)
        {
            p.clearAt = new Vector2(x, y);
            p.clearSize = new Vector2(halfWidth, halfHeight);
            return p;
        }

        internal static VfxPaintPart Place(VfxPaintPart p, Material mat, Vector3 at, Vector3 scale, float turn = 0f)
        {
            if (mat != null) p.GetComponent<MeshRenderer>().sharedMaterial = mat;
            p.transform.localPosition = at;
            p.transform.localRotation = Quaternion.Euler(0f, 0f, turn);
            p.transform.localScale = scale;
            p.CaptureBase();
            return p;
        }

        /// <summary>How a part suits itself to the picture when a stage wall is close (VfxPaintPart.Fit).</summary>
        internal static VfxPaintPart Fit(VfxPaintPart p, VfxPaintPart.FitTo how, float minSize = 1f, Vector2 pivot = default, float swing = 0f, float wanted = 0.8f)
        {
            p.fit = how;
            p.minSize = minSize;
            p.pivot = pivot;
            p.maxSwing = swing;
            p.wanted = wanted;
            var mesh = p.drawings != null && p.drawings.Length > 0 ? p.drawings[p.drawings.Length - 1] : p.GetComponent<MeshFilter>().sharedMesh;
            p.extent = mesh.bounds;
            if (how == VfxPaintPart.FitTo.Swing) p.samples = SpreadOver(p.drawings != null && p.drawings.Length > 1 ? p.drawings[1] : mesh, 48);
            return p;
        }

        /// <summary>Hangs a part on a point of the fighters' plane, so depth never pulls the two apart in the picture.</summary>
        internal static VfxPaintPart Pin(VfxPaintPart p, Vector2 at)
        {
            p.pinned = true;
            p.pivot = at;
            return p;
        }

        /// <summary>Points spread evenly over a mesh by its area as seen from the camera.</summary>
        static Vector3[] SpreadOver(Mesh mesh, int count)
        {
            using var all = MeshUtility.AcquireReadOnlyMeshData(mesh);
            using var v = new NativeArray<Vector3>(all[0].vertexCount, Allocator.Temp);
            using var t = new NativeArray<int>((int)mesh.GetIndexCount(0), Allocator.Temp);
            all[0].GetVertices(v);
            all[0].GetIndices(t, 0);
            float Area(int i)
            {
                Vector3 a = v[t[i]], b = v[t[i + 1]], c = v[t[i + 2]];
                return Mathf.Abs((b.x - a.x) * (c.y - a.y) - (c.x - a.x) * (b.y - a.y));
            }
            float total = 0f, run = 0f;
            for (int i = 0; i + 2 < t.Length; i += 3) total += Area(i);
            var points = new Vector3[count];
            int next = 0;
            for (int i = 0; i + 2 < t.Length && next < count; i += 3)
            {
                run += Area(i);
                while (next < count && run >= (next + 0.5f) / count * total) points[next++] = (v[t[i]] + v[t[i + 1]] + v[t[i + 2]]) / 3f;
            }
            return points;
        }

        /// <summary>Paint on the floor behind the victim: lands small, spreads in held steps and settles.</summary>
        static void Puddle(GameObject root, float scale, float from, float off0, float off1)
        {
            var blot = Part(root, "Blot", Splash, new Vector3(0.75f, 0.03f, 0f), from, off1, scale);
            Fit(blot, VfxPaintPart.FitTo.Floor, 0.7f);
            blot.hold = 4;
            blot.size = Curve((from, 0.4f), (from + 4f, 0.7f), (from + 8f, 0.88f), (from + 16f, 1f));
            blot.erode = Curve((off0, 0f), (off1, 1f));
        }

        /// <summary>
        /// All there is to see in the first frames of the contact: a small spiky star behind the fist. Its dark core
        /// stays through the hit freeze as a calm patch that the arm stands out from.
        /// </summary>
        static void ContactAccent(GameObject root, float calmUntil)
        {
            var star = Part(root, "Star", Flat, Contact + new Vector3(-0.08f, -0.12f, 0.5f), 0f, Hold + 1f, 0.42f);
            Pin(star, Contact);
            star.size = Curve((0f, 0.85f), (Hold, 1.1f));
            var calm = Part(root, "StarCore", Flat, Contact + new Vector3(-0.1f, -0.12f, 0.42f), 0f, calmUntil, 0.62f);
            Pin(calm, Contact);
            calm.ink = 1f;
            calm.size = Curve((0f, 0.7f), (Hold, 1f));
            calm.erode = Curve((calmUntil - 6f, 0f), (calmUntil, 1f));
        }

        internal static GameObject New(string id, float frames, bool loop = false, float linger = 0f)
        {
            var root = Begin(id, frames / 60f, loop, linger);
            root.GetComponent<VfxEffect>().Mirror = true;
            return root;
        }

        // ------------------------------------------------------------------ effects

        public static GameObject Aura()
        {
            var root = New(VfxIds.DriveImpactAura, 64f, loop: true, linger: 0.2f);

            // furthest back: the sheet of paint thrown against the attacker's back, held through the whole wind-up.
            // The point of its fan is hidden behind the body, so it grows out of the back.
            var sheet = Splashes(root, Vector3.zero, 1f, 21f, 31f, (1, 1f), (2, 4f), (3, 14f));
            Place(sheet, BackSheet, new Vector3(-0.15f, 1.1f, 1f), new Vector3(-0.95f, 0.95f, 0.8f));
            Pin(Fit(sheet, VfxPaintPart.FitTo.Swing, 0.7f, new Vector2(-0.15f, 1.1f), -62f, 0.85f), new Vector2(-0.15f, 1.1f));

            // one turn round the waist, one round the feet
            var wrap = Only(Stroke(root, "BodyWrap", 3f, 11f, 13f, 21f), 0f);
            Place(wrap, null, Vector3.zero, new Vector3(1f, 0.72f, 1f));
            Fit(Only(Stroke(root, "FootSweep", 8f, 16f, 18f, 27f), 0f), VfxPaintPart.FitTo.Floor, 0.65f);

            // the ribbons whip out and are already tearing when the fist arrives, with one ink ribbon over them
            var ribbons = Only(Stroke(root, "BackRibbons", 13f, 20f, 23f, 32f, 0.6f), 0.45f);
            Place(ribbons, Back, new Vector3(0f, 0f, 0.55f), Vector3.one);
            Gap(ribbons, 0.4f, 1.05f, 0.5f, 0.97f);
            Pin(Fit(ribbons, VfxPaintPart.FitTo.Swing, 0.55f, new Vector2(0f, 1.2f), -85f, 0.65f), new Vector2(0f, 1.2f));
            var ink = Only(Stroke(root, "InkRibbon", 14f, 21f, 22f, 31f, 0.5f), 0f);
            ink.ink = 1f;
            Place(ink, null, new Vector3(0f, 0f, 0.3f), Vector3.one);
            Gap(ink, 0.1f, 1f, 0.3f, 0.95f);
            Pin(Fit(ink, VfxPaintPart.FitTo.Swing, 0.55f, new Vector2(0f, 1.3f), -85f, 0.7f), new Vector2(0f, 1.3f));
            var hook = Only(Stroke(root, "FistSmear", 17f, 21f, 21f, 25f), 0f);
            Place(hook, DryBrush, new Vector3(-0.1f, 0.05f, 0.45f), Vector3.one * 0.8f);
            Pin(hook, new Vector2(0.7f, 1.3f));

            LightFlash(root, new Vector3(-0.3f, 1.2f, -0.6f), Color.white, 3f, 0.7f, 0.2f, sustain: 0.55f);
            return root;
        }

        public static GameObject Hit()
        {
            var root = New(VfxIds.DriveImpactSplash, 74f);
            root.GetComponent<VfxEffect>().OpenBetween(8f, 22f);
            ContactAccent(root, 26f);
            // smaller, flatter and thrown lower than the back paint, and wholly behind both fighters
            var splash = Splashes(root, Vector3.zero, 1f, 34f, 46f, (1, Hold), (3, Hold + 2f), (4, 22f), (5, 28f));
            // the point of the fan is hidden behind the victim, so it leaves the back as one narrow root
            Place(splash, null, Contact + new Vector3(0.04f, 0.02f, 0.6f), new Vector3(0.68f, 0.44f, 0.4f), -14f);
            Pin(Fit(splash, VfxPaintPart.FitTo.Swing, 0.7f, Contact + new Vector3(0.04f, 0.02f, 0f), 125f, 0.8f), Contact + new Vector3(0.04f, 0.02f, 0f));
            Drops(root, Hold + 1f, 46f, 0.22f);
            Puddle(root, 0.85f, 14f, 56f, 74f);
            LightFlash(root, new Vector3(0f, 1.3f, -0.6f), Color.white, 4f, 0.25f, 0.25f);
            return root;
        }

        /// <summary>Blocked or absorbed: a short, narrow splash that stays off the fighters. Stands at the contact point.</summary>
        public static GameObject Blocked()
        {
            var root = New(VfxIds.DriveImpactBlock, 40f);
            root.GetComponent<VfxEffect>().OpenBetween(7f, 14f);
            var body = Child(root, "Contact", -Contact);
            ContactAccent(body, 22f);
            var splash = Splashes(body, Vector3.zero, 1f, 14f, 24f, (1, Hold), (3, Hold + 2f));
            Place(splash, null, Contact + new Vector3(0.1f, 0f, 0.85f), new Vector3(0.45f, 0.32f, 0.3f), -20f);
            Pin(Fit(splash, VfxPaintPart.FitTo.Swing, 0.7f, Contact + new Vector3(0.1f, 0f, 0f), 125f, 0.9f), Contact + new Vector3(0.1f, 0f, 0f));
            Drops(body, Hold + 1f, 30f, 0.12f, 0.7f);
            LightFlash(root, new Vector3(0f, 0f, -0.6f), Color.white, 3.5f, 0.8f, 0.15f);
            return root;
        }

        /// <summary>The punish: after the contact frames, beams of paint fill the screen behind both fighters.</summary>
        public static GameObject Punish()
        {
            var root = New(VfxIds.DriveImpactPunish, 112f);
            root.GetComponent<VfxEffect>().OpenBetween(16f, 50f);
            ContactAccent(root, 14f); // the dark wash takes over as the calm ground
            var wash = Stroke(root, "BackWash", Hold, 10f, 52f, 62f);
            wash.ink = 1f;
            Place(wash, null, new Vector3(0f, -0.9f, 0f), new Vector3(1.4f, 1.6f, 1f));
            Fit(wash, VfxPaintPart.FitTo.Backdrop);
            // a second coat, the other way up, closes the gaps between the first one's strokes
            var under = Stroke(root, "BackWash", Hold, 10f, 52f, 62f);
            under.ink = 1f;
            Place(under, null, new Vector3(0f, 0f, 0.1f), new Vector3(1.4f, 1.6f, 1f), 180f);
            Fit(under, VfxPaintPart.FitTo.Backdrop);
            var beams = Stroke(root, "Beams", 7f, 16f, 50f, 60f, 0.6f);
            beams.stagger = 0.7f;
            Place(beams, Backdrop, Vector3.zero, Vector3.one);
            Gap(beams, 0.05f, 1.08f, 0.8f, 0.97f);
            Pin(Fit(beams, VfxPaintPart.FitTo.Rays, 1f, Contact), Contact);
            Drops(root, Hold + 1f, 46f, 0.2f, 1.1f);
            Puddle(root, 1.2f, 14f, 90f, 112f);
            LightFlash(root, new Vector3(0f, 1.3f, -0.6f), Color.white, 5f, 0.35f, 0.4f, sustain: 0.3f);
            return root;
        }
    }
}
