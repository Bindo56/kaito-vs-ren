using ConceptHaus.Fighting.View;
using ConceptHaus.Fighting.View.Vfx;
using UnityEngine;
using static ConceptHaus.Fighting.Editor.Vfx.DriveImpactEffects;
using static ConceptHaus.Fighting.Editor.Vfx.FireEffects;
using static ConceptHaus.Fighting.Editor.Vfx.VfxKit;

namespace ConceptHaus.Fighting.Editor.Vfx
{
    /// <summary>
    /// The paint of the moves and moments that both fighters share: the Drive Parry's guard, Burnout, dust, the brush ring of a
    /// K.O., and the walk-in, the VS card and the win poses. Meshes: ArtSource/Blender/vfx/moves.py; the rest is put together
    /// from the fire and ki kits. Timed in 60 fps frames.
    /// </summary>
    static class MoveEffects
    {
        // ------------------------------------------------------------------ materials: the fire shader in other paints

        static Material Mixed(string name, Color ink, Color main, Color second, Color accent, Color white, float outline = 0.007f, float flow = 0.7f, float hatch = 0.6f)
        {
            var like = Flames;
            return SaveMaterial(name, like.shader, m =>
            {
                m.CopyPropertiesFromMaterial(like);
                m.SetColor("_Ink", ink);
                m.SetColor("_ColorA", main);
                m.SetColor("_ColorB", second);
                m.SetColor("_ColorC", accent);
                m.SetColor("_White", white);
                m.SetFloat("_Heat", 0f);
                m.SetFloat("_Outline", outline);
                m.SetFloat("_Flow", flow);
                m.SetFloat("_Hatch", hatch);
                m.renderQueue = -1;
            });
        }

        /// <summary>Paint in the fighter's own colours, which the game hands over when it is spawned.</summary>
        internal static Material Drive => Mixed("M_MovePaint", new Color(0.02f, 0.03f, 0.14f), new Color(0.03f, 0.3f, 1f), new Color(0.72f, 0.93f, 1f), new Color(1f, 0.84f, 0.05f), Color.white, flow: 1.6f);
        internal static Material Dust => Mixed("M_Dust", new Color(0.17f, 0.13f, 0.12f), new Color(0.46f, 0.38f, 0.31f), new Color(0.72f, 0.64f, 0.53f), new Color(0.9f, 0.85f, 0.75f), new Color(0.98f, 0.96f, 0.9f), flow: 0.3f, hatch: 0.12f);
        internal static Material Soot => Mixed("M_Soot", new Color(0.07f, 0.07f, 0.09f), new Color(0.3f, 0.31f, 0.36f), new Color(0.52f, 0.54f, 0.6f), new Color(0.74f, 0.76f, 0.8f), new Color(0.9f, 0.91f, 0.94f), outline: 0.005f, flow: 0.5f);
        internal static Material Mist => Mixed("M_Mist", new Color(0.13f, 0.14f, 0.2f), new Color(0.27f, 0.3f, 0.41f), new Color(0.44f, 0.49f, 0.62f), new Color(0.66f, 0.71f, 0.82f), new Color(0.86f, 0.89f, 0.96f), outline: 0.006f, flow: 0.25f, hatch: 0.4f);

        static Material Bits(string name, Color ink, float rim, float marks) => SaveMaterial(name, Shader.Find("ConceptHaus/VFX/Ember"), m =>
        {
            m.SetTexture("_PaintTex", VfxTextureGen.Load(Paint_));
            m.SetColor("_Ink", ink);
            m.SetFloat("_Rim", rim);
            m.SetFloat("_Marks", marks);
            m.SetFloat("_Lift", 0f);
            m.renderQueue = -1;
        });

        static VfxPaintPart Held(VfxPaintPart part) { part.hold = 1; return part; }

        // ------------------------------------------------------------------ Drive

        /// <summary>For as long as the parry is held: brush strokes that sweep up in front of the fighter, outside the reach of the hands.</summary>
        public static GameObject Parry()
        {
            var root = New(VfxIds.DriveParry, 60f, loop: true, linger: 0.4f);
            var guard = Loop(root, "MV_Parry", Drive, new Vector3(0.02f, 1.02f, 0.34f), 1f, hold: 2);
            guard.size = Curve((0f, 0.72f), (3f, 1.07f), (6f, 1f));
            guard.head = Curve((0f, 0.35f), (5f, 1f));
            guard.breakUp = 9f;
            Pin(guard, new Vector2(0f, 1.02f));
            KiEffects.Glow(root, new Vector3(0.5f, 1f, 0f), 2.6f, 1f, 0.1f, sustain: 0.7f);
            return root;
        }

        /// <summary>A strike runs into the parry: its force is turned aside in a ring along the guard.</summary>
        public static GameObject Parried()
        {
            var root = New(VfxIds.DriveParryHit, 46f);
            HitSparkEffects.Accent(root, 0.3f, 6f, 0.42f);
            var ring = Held(Moments(root, "KI_Guard", Drive, new Vector3(-0.03f, 0f, 0.36f), new Vector3(-1.15f, 1.15f, 0.8f), 11f, 24f, 2f, 4f, 7f, 11f, 17f));
            Pin(ring, Vector2.zero);
            var drops = KiEffects.Drops(root, new Vector3(0f, 0f, 0.2f), 0.9f);
            drops.AddBurst(16, 3f / 60f);
            drops.ShapeConeX(75f, 0.1f);
            drops.Speed(1.5f, 5f);
            KiEffects.Glow(root, Vector3.zero, 3.4f, 2.4f, 0.14f);
            return root;
        }

        /// <summary>The Drive gauge is empty: soot leaves the shoulders and dry paint flakes off. The grey patches on the cloth are FighterTint's.</summary>
        public static GameObject Burnout()
        {
            var root = New(VfxIds.Burnout, 60f, loop: true, linger: 1f);
            var bones = root.AddComponent<VfxBoneFire>();
            var spots = new (HumanBodyBones a, HumanBodyBones b, float along, float size, float depth, float side)[]
            {
                (HumanBodyBones.Chest, HumanBodyBones.Neck, 0.5f, 3f, 0.24f, 0.7f),
                (HumanBodyBones.LeftUpperArm, HumanBodyBones.RightUpperArm, 0f, 1.3f, 0.22f, 0.2f),
                (HumanBodyBones.LeftUpperArm, HumanBodyBones.RightUpperArm, 1f, 1.2f, 0.22f, 0.3f),
            };
            bones.flames = new VfxBoneFire.Flame[spots.Length];
            for (int i = 0; i < spots.Length; i++)
            {
                var s = spots[i];
                var holder = Child(root, $"Soot{i}", new Vector3(0f, 1.4f, 0f));
                var p = Loop(holder, "FI_Wisp", Soot, Vector3.zero, 1f, hold: 5, first: i * 3, from: i * 4f);
                p.breakUp = 20f;
                bones.flames[i] = new VfxBoneFire.Flame { holder = holder.transform, from = s.a, to = s.b, along = s.along, size = s.size, depth = s.depth, side = s.side };
            }
            var flakes = Pieces(root, "Flakes", Bits("M_SootFlake", new Color(0.07f, 0.07f, 0.09f), 0.4f, 0.6f), new Vector3(0f, 1.05f, 0.1f), 0.07f, 0.17f, 0.5f, 0.9f,
                new Color(0.3f, 0.31f, 0.36f), new Color(0.52f, 0.54f, 0.6f), new Color(0.2f, 0.2f, 0.25f), new Color(0.74f, 0.76f, 0.8f));
            flakes.Looping(9f);
            flakes.ShapeBox(new Vector3(0.55f, 1.2f, 0.3f));
            flakes.Speed(0f, 0.4f);
            flakes.Spin(-200f, 200f);
            var fall = flakes.main;
            fall.gravityModifier = 0.35f;
            return root;
        }

        // ------------------------------------------------------------------ dust

        static ParticleSystem Crumbs(GameObject root, int count, float up)
        {
            var ps = Pieces(root, "Crumbs", Bits("M_DustCrumb", new Color(0.17f, 0.13f, 0.12f), 0.35f, 0.4f), new Vector3(0f, 0.06f, 0.2f), 0.05f, 0.13f, 0.3f, 0.6f,
                new Color(0.46f, 0.38f, 0.31f), new Color(0.72f, 0.64f, 0.53f), new Color(0.32f, 0.26f, 0.22f));
            ps.AddBurst(count, 1f / 60f);
            ps.ShapeConeUp(55f, 0.35f);
            ps.Speed(up * 0.4f, up);
            var m = ps.main;
            m.gravityModifier = 1.6f;
            return ps;
        }

        /// <summary>Feet set down after a jump, a dash or a throw: ankle high, to both sides, gone in a third of a second.</summary>
        public static GameObject Land()
        {
            var root = New(VfxIds.DustLand, 40f);
            Held(Moments(root, "MV_Land", Dust, new Vector3(0f, 0.01f, 0.24f), Vector3.one * 0.82f, 14f, 24f, 0f, 3f, 7f, 12f, 18f));
            Crumbs(root, 5, 2.2f);
            return root;
        }

        /// <summary>A body hits the floor.</summary>
        public static GameObject Knockdown()
        {
            var root = New(VfxIds.DustKnockdown, 60f);
            Held(Moments(root, "MV_Fall", Dust, new Vector3(0f, 0.01f, 0.42f), Vector3.one * 0.86f, 22f, 36f, 0f, 3f, 7f, 12f, 19f, 27f));
            Crumbs(root, 12, 4.4f);
            return root;
        }

        // ------------------------------------------------------------------ the end of a round

        /// <summary>
        /// One big stroke of the winner's brush round the one who falls. The first frames are left to the blow itself.
        /// </summary>
        public static GameObject Ko()
        {
            const float On = 5f;
            var root = New(VfxIds.KoBurst, 110f);
            HitSparkEffects.Accent(root, 0.42f, 8f, 0.6f);
            var ring = Held(Moments(root, "MV_Ko", Drive, new Vector3(0f, 0f, 0.95f), Vector3.one * 1.02f, 52f, 74f, On, On + 3f, On + 6f, On + 20f, On + 40f, On + 54f));
            Pin(ring, Vector2.zero);
            var drops = KiEffects.Drops(root, new Vector3(0f, 0f, 0.6f), 1.5f, 0.45f, 0.95f, 1.1f);
            drops.name = "Flung";
            drops.AddBurst(26, On / 60f);
            drops.ShapeConeX(70f, 0.4f);
            drops.Speed(3f, 9f);
            drops.gameObject.AddComponent<VfxInColors>();
            KiEffects.Glow(root, Vector3.zero, 6f, 5f, 0.35f);
            return root;
        }

        // ------------------------------------------------------------------ the walk-in, the VS card and the win poses

        /// <summary>Behind the two who walk in: long strokes of mist along the floor and a few flakes of paint in the air.</summary>
        public static GameObject Haze()
        {
            var root = Begin(VfxIds.IntroHaze, 1f, loop: true, linger: 1.5f);
            foreach (var (x, y, z, scale, hold, first) in new[] { (-1.9f, 0f, 1.6f, 1.25f, 6, 0), (1.7f, 0.05f, 1.9f, 1.4f, 7, 4), (0f, 0f, 2.6f, 1.7f, 8, 2) })
            {
                var mist = Loop(root, "MV_Mist", Mist, new Vector3(x, y, z), scale, hold: hold, first: first);
                mist.breakUp = 40f;
            }
            var flakes = Pieces(root, "Flakes", Bits("M_MistFlake", new Color(0.13f, 0.14f, 0.2f), 0.3f, 0.3f), new Vector3(0f, 1.3f, 1f), 0.03f, 0.09f, 1.6f, 2.8f,
                new Color(0.44f, 0.49f, 0.62f), new Color(0.66f, 0.71f, 0.82f), new Color(0.27f, 0.3f, 0.41f));
            flakes.Looping(9f);
            flakes.ShapeBox(new Vector3(5f, 2.4f, 1.2f));
            flakes.Noise(0.25f, 0.5f);
            return root;
        }

        /// <summary>One fighter's half of the VS card: their paint hits the wall behind them.</summary>
        public static GameObject Versus()
        {
            var root = New(VfxIds.VsFireworks, 60f);
            var splash = Held(Splashes(root, Vector3.zero, 1.15f, 34f, 48f, (1, 0f), (3, 3f), (4, 7f), (5, 24f)));
            splash.transform.localPosition = new Vector3(0f, 0f, 0f);
            var drops = KiEffects.Drops(root, new Vector3(0.3f, 1.2f, -0.1f), 1.3f, 0.4f, 0.8f, 1f);
            drops.name = "Flung";
            drops.AddBurst(18, 2f / 60f);
            drops.ShapeConeX(60f, 0.3f);
            drops.Speed(2f, 7f);
            drops.gameObject.AddComponent<VfxInColors>();
            return root;
        }

        static VfxPaintPart WinStorm(GameObject root, string shape, Material mat)
        {
            var storm = Loop(root, shape, mat, new Vector3(0f, 0f, 0.8f), 1f, hold: 3, to: 92f);
            storm.head = Curve((0f, 0.16f), (4f, 0.5f), (12f, 1f));
            storm.size = Curve((0f, 0.8f), (8f, 1.06f), (14f, 1f));
            storm.erode = Curve((66f, 0f), (92f, 1f));
            return storm;
        }

        public static GameObject WinKaito()
        {
            var root = New(VfxIds.WinKaito, 120f);
            WinStorm(root, "KI_Storm", KiEffects.Body);
            Held(Moments(root, "KI_Foot", KiEffects.Body, new Vector3(0f, 0.02f, 0.5f), Vector3.one * 1.25f, 12f, 25f, 0f, 3f, 7f, 12f, 18f));
            var drops = KiEffects.Drops(root, new Vector3(0f, 0.3f, 0.6f), 1.2f, 0.5f, 0.95f, 1.1f);
            drops.Stream(24f, 1.1f);
            drops.ShapeConeUp(30f, 0.6f);
            drops.Speed(3f, 7f);
            KiEffects.Glow(root, new Vector3(0f, 1.1f, 0f), 4.6f, 3.4f, 0.7f);
            return root;
        }

        public static GameObject WinRen()
        {
            var root = New(VfxIds.WinRen, 120f);
            WinStorm(root, "FI_Storm", Flames);
            Held(Moments(root, "FI_Foot", Flames, new Vector3(0f, 0.02f, 0.5f), Vector3.one * 1.25f, 12f, 25f, 0f, 3f, 7f, 12f, 18f));
            var embers = Embers(root, new Vector3(0f, 0.5f, 0.6f), 0.6f, 1.2f, 1.2f);
            embers.Stream(55f, 1.2f);
            embers.ShapeBox(new Vector3(1.4f, 0.8f, 0.2f));
            embers.Speed(0.5f, 2f);
            Firelight(root, new Vector3(0f, 1.1f, 0f), 4.8f, 3.6f, 0.7f);
            return root;
        }
    }
}
