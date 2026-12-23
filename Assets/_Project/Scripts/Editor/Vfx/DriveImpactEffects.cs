using ConceptHaus.Fighting.View.Vfx;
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
        public const string Mask = "T_PaintMask";
        const string PalettePath = Root + "/PaintPalette.asset";
        static readonly Vector3 Contact = new Vector3(0f, 1.25f, 0f);

        // ------------------------------------------------------------------ materials

        static Material Paint(string name, float dry, float wear, float streaks, float shade, float inkEdge, float outline, float fly = 0f, float bright = 1f)
        {
            return SaveMaterial(name, Shader.Find("ConceptHaus/VFX/Paint"), m =>
            {
                m.SetTexture("_MaskTex", VfxTextureGen.Load(Mask));
                m.SetFloat("_Dry", dry);
                m.SetFloat("_EdgeWear", wear);
                m.SetFloat("_Streaks", streaks);
                m.SetFloat("_Shade", shade);
                m.SetFloat("_InkEdge", inkEdge);
                m.SetFloat("_Outline", outline);
                m.SetFloat("_Fly", fly);
                m.SetFloat("_Bright", bright);
                m.renderQueue = -1;
            });
        }

        static Material Brush => Paint("M_PaintBrush", 0.6f, 0.35f, 0.35f, 0.4f, 0.07f, 0.012f);
        static Material Backdrop => Paint("M_PaintBackdrop", 0.6f, 0.35f, 0.25f, 0.4f, 0.07f, 0.02f, bright: 0.72f);
        static Material DryBrush => Paint("M_PaintDryBrush", 0.95f, 0.8f, 0.35f, 0.4f, 0.1f, 0.006f);
        static Material Splash => Paint("M_PaintSplash", 0f, 0f, 0.2f, 0.4f, 0.05f, 0.014f);
        static Material Flat => Paint("M_PaintFlat", 0f, 0f, 0f, 0.05f, 0f, 0.02f, bright: 1.25f);
        static Material Flying => Paint("M_PaintDrops", 0f, 0f, 0f, 0.35f, 0f, 0.008f, fly: 1f);

        public static Material BodyPaint => SaveMaterial("M_BodyPaint", Shader.Find("ConceptHaus/VFX/BodyPaint"), m =>
        {
            m.SetTexture("_MaskTex", VfxTextureGen.Load(Mask));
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

        static Mesh Shape(string name)
        {
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>($"{MeshFolder}/VFX_DI_{name}.fbx");
            if (mesh == null) throw new System.IO.FileNotFoundException($"Paint mesh {name} is missing: run ArtSource/Blender/vfx/run.ps1");
            return mesh;
        }

        static VfxPaintPart Part(GameObject root, string shape, Material mat, Vector3 at, float from, float to, float scale = 1f)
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
        static VfxPaintPart Stroke(GameObject root, string shape, float on0, float on1, float off0, float off1, float erodeTo = 0f)
        {
            var p = Part(root, shape, Brush, Vector3.zero, on0, off1 + 2f);
            p.head = Curve((on0, 0.12f), (on1, 1f));
            p.tail = Curve((off0, 0f), (off1, 1f));
            if (erodeTo > 0f) p.erode = Curve((off0 - 3f, 0f), (off1, erodeTo));
            return p;
        }

        /// <summary>A splash drawn as successive moments; it is eaten away at the end.</summary>
        static VfxPaintPart Splashes(GameObject root, Vector3 at, float scale, float off0, float off1, params (int drawing, float frame)[] steps)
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

        static void Drops(GameObject root, string shape, Vector3 at, float from, float to, float scale = 1f)
        {
            var p = Part(root, shape, Flying, at, from, to, scale);
            p.erode = Curve((from + (to - from) * 0.55f, 0f), (to, 1f));
        }

        /// <summary>The spiky two-frame star of the contact, with a dark core.</summary>
        static void StarFlash(GameObject root, float scale, float frames)
        {
            var star = Part(root, "Star", Flat, Contact, 0f, frames, scale);
            star.size = Curve((0f, 1f), (frames, 1.25f));
            var core = Part(root, "StarCore", Flat, Contact + new Vector3(0f, 0f, -0.12f), 0f, frames + 1f, scale);
            core.ink = 1f;
        }

        static GameObject New(string id, float frames, bool loop = false, float linger = 0f)
        {
            var root = Begin(id, frames / 60f, loop, linger);
            root.GetComponent<VfxEffect>().Mirror = true;
            return root;
        }

        // ------------------------------------------------------------------ effects

        public static GameObject Aura()
        {
            var root = New(VfxIds.DriveImpactAura, 64f, loop: true, linger: 0.2f);

            // the sheet of paint thrown against the attacker's back, held through the whole wind-up
            var sheet = Splashes(root, new Vector3(-0.1f, 1.1f, 0.35f), 1f, 34f, 44f, (1, 1f), (2, 4f), (3, 16f));
            sheet.transform.localScale = new Vector3(-0.95f, 0.95f, 0.8f);
            sheet.CaptureBase();
            var fleck = Part(root, "Dashes", Flying, new Vector3(-0.1f, 1.1f, 0.2f), 1f, 18f);
            fleck.transform.localScale = new Vector3(-1f, 1f, 1f);
            fleck.CaptureBase();
            fleck.erode = Curve((9f, 0f), (18f, 1f));

            Stroke(root, "BodyWrap", 3f, 11f, 13f, 21f);
            Stroke(root, "FootSweep", 8f, 16f, 18f, 27f);

            // the ribbons whip out just before the contact and trail off behind
            Stroke(root, "BackRibbons", 15f, 23f, 34f, 46f, 0.5f);
            Stroke(root, "InkRibbon", 17f, 25f, 33f, 44f, 0.4f).ink = 1f;
            Stroke(root, "Accents", 18f, 24f, 32f, 41f);
            var hook = Stroke(root, "FistSmear", 22f, 27f, 30f, 37f);
            hook.GetComponent<MeshRenderer>().sharedMaterial = DryBrush;
            hook.transform.localPosition = new Vector3(-0.1f, 0.05f, 0f);
            hook.transform.localScale = Vector3.one * 0.8f;
            hook.CaptureBase();

            LightFlash(root, new Vector3(-0.3f, 1.2f, -0.6f), Color.white, 3f, 0.7f, 0.2f, sustain: 0.55f);
            return root;
        }

        public static GameObject Hit()
        {
            var root = New(VfxIds.DriveImpactSplash, 72f);
            StarFlash(root, 1f, 3f);
            Splashes(root, Contact + new Vector3(0.1f, 0f, 0.1f), 0.85f, 30f, 42f, (1, 2f), (2, 4f), (3, 12f), (4, 24f), (5, 30f));
            Drops(root, "Drops", Contact, 2f, 50f);
            Drops(root, "Dashes", Contact, 1f, 16f);
            var blot = Part(root, "Blot", Splash, new Vector3(0.7f, 0.03f, 0f), 12f, 72f);
            blot.size = Curve((12f, 0.35f), (20f, 0.85f), (26f, 1f));
            blot.erode = Curve((52f, 0f), (72f, 1f));
            LightFlash(root, new Vector3(0f, 1.3f, -0.6f), Color.white, 4f, 1.6f, 0.25f);
            return root;
        }

        /// <summary>Blocked or absorbed: a short, narrow splash that stays off the fighters. Stands at the contact point.</summary>
        public static GameObject Blocked()
        {
            var root = New(VfxIds.DriveImpactBlock, 40f);
            var body = Child(root, "Contact", -Contact);
            StarFlash(body, 0.6f, 2f);
            Splashes(body, Contact, 0.38f, 10f, 19f, (1, 1f), (2, 3f), (3, 7f));
            Drops(body, "Drops", Contact, 1f, 34f, 0.7f);
            LightFlash(root, new Vector3(0f, 0f, -0.6f), Color.white, 3.5f, 4f, 0.15f);
            return root;
        }

        /// <summary>The punish: beams of paint fill the screen behind both fighters, a floor stroke sweeps past in front.</summary>
        public static GameObject Punish()
        {
            var root = New(VfxIds.DriveImpactPunish, 112f);
            StarFlash(root, 1.35f, 4f);
            var wash = Stroke(root, "BackWash", 3f, 10f, 52f, 62f);
            wash.ink = 1f;
            wash.transform.localPosition = new Vector3(0f, -0.9f, 0f);
            wash.transform.localScale = new Vector3(1.4f, 1.6f, 1f);
            wash.CaptureBase();
            var beams = Stroke(root, "Beams", 1f, 11f, 50f, 60f, 0.6f);
            beams.stagger = 0.7f;
            beams.GetComponent<MeshRenderer>().sharedMaterial = Backdrop;
            var swoosh = Stroke(root, "Swoosh", 14f, 23f, 38f, 48f);
            swoosh.transform.localPosition = new Vector3(0f, -0.08f, -0.1f);
            swoosh.transform.localScale = new Vector3(1.1f, 0.65f, 1f);
            swoosh.CaptureBase();
            Splashes(root, Contact + new Vector3(0.35f, 0f, 0.5f), 0.85f, 52f, 68f, (1, 2f), (2, 4f), (3, 12f), (4, 30f), (5, 40f));
            Drops(root, "Drops", Contact, 2f, 56f, 1.1f);
            Drops(root, "Dashes", Contact, 1f, 18f, 1.3f);
            var blot = Part(root, "Blot", Splash, new Vector3(0.7f, 0.03f, 0f), 14f, 112f, 1.35f);
            blot.size = Curve((14f, 0.35f), (24f, 0.85f), (34f, 1f));
            blot.erode = Curve((88f, 0f), (112f, 1f));
            LightFlash(root, new Vector3(0f, 1.3f, -0.6f), Color.white, 5f, 1.4f, 0.4f, sustain: 0.3f);
            return root;
        }
    }
}
