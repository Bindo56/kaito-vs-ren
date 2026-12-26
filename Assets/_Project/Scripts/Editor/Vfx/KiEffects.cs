using ConceptHaus.Fighting.View;
using ConceptHaus.Fighting.View.Vfx;
using UnityEngine;
using static ConceptHaus.Fighting.Editor.Vfx.DriveImpactEffects;
using static ConceptHaus.Fighting.Editor.Vfx.FireEffects;
using static ConceptHaus.Fighting.Editor.Vfx.VfxKit;

namespace ConceptHaus.Fighting.Editor.Vfx
{
    /// <summary>
    /// Kaito's ki as painted 3D shapes (meshes: ArtSource/Blender/vfx/ki.py, textures and shader those of the fire kit in
    /// <see cref="FireEffects"/>). Fire licks upwards and tears; ki turns, streams and rolls over like a wave, and what comes
    /// off it are wet drops that fall. Everything is timed in 60 fps frames.
    /// </summary>
    static class KiEffects
    {
        static readonly Color Blue = new Color(0.03f, 0.3f, 1f), Pale = new Color(0.72f, 0.93f, 1f), White = new Color(0.97f, 1f, 1f),
            Yellow = new Color(1f, 0.84f, 0.05f), Navy = new Color(0.02f, 0.03f, 0.14f), Cool = new Color(0.6f, 0.8f, 1f);

        // ------------------------------------------------------------------ materials

        static Material Ki(string name, float outline = 0.007f, float dry = 0.2f, float flow = 1.6f, float brush = 0.2f) =>
            SaveMaterial(name, Shader.Find("ConceptHaus/VFX/Fire"), m =>
            {
                m.SetTexture("_PaintTex", VfxTextures.Load(Paint_));
                m.SetTexture("_SlopeTex", VfxTextures.Load("T_FireNormal"));
                m.SetColor("_ColorA", Blue);
                m.SetColor("_ColorB", Pale);
                m.SetColor("_ColorC", Yellow);
                m.SetColor("_Ink", Navy);
                m.SetColor("_White", White);
                m.SetFloat("_Cool", 1f);
                m.SetFloat("_Outline", outline);
                m.SetFloat("_Dry", dry);
                m.SetFloat("_Flow", flow);
                m.SetFloat("_Brush", brush);
                m.SetFloat("_Hairs", 0.26f);
                m.SetFloat("_Round", 0.3f);
                m.SetFloat("_Hatch", 0.5f);
                m.renderQueue = -1;
            });

        internal static Material Body => Ki("M_Ki");
        internal static Material Ribbons => Ki("M_KiRibbons", outline: 0.005f, dry: 0.35f, flow: 2.2f);

        static Material Wet(string name, float rim, float marks, float lift) => SaveMaterial(name, Shader.Find("ConceptHaus/VFX/Ember"), m =>
        {
            m.SetTexture("_PaintTex", VfxTextures.Load(Paint_));
            m.SetColor("_Ink", Navy);
            m.SetFloat("_Rim", rim);
            m.SetFloat("_Marks", marks);
            m.SetFloat("_Lift", lift);
            m.renderQueue = -1;
        });

        static Material Drops_ => Wet("M_KiDrop", 0.4f, 0f, 0f);
        static Material Streaks_ => Wet("M_KiStreak", 0f, 0.35f, -1f);

        public static Material BodyKi => SaveMaterial("M_BodyKi", Shader.Find("ConceptHaus/VFX/BodyKi"), m =>
        {
            m.SetTexture("_PaintTex", VfxTextures.Load(Paint_));
            m.renderQueue = -1;
        });

        /// <summary>Both fighters while a finisher plays.</summary>
        public static Material FinisherBody => SaveMaterial("M_FinisherBody", Shader.Find("ConceptHaus/VFX/FinisherBody"), m => m.renderQueue = -1);

        // ------------------------------------------------------------------ what comes off it

        /// <summary>Drops of paint that are thrown off and fall; one in twenty is yellow.</summary>
        internal static ParticleSystem Drops(GameObject root, Vector3 at, float scale = 1f, float lifeMin = 0.25f, float lifeMax = 0.55f, float fall = 0.6f)
        {
            var ps = Pieces(root, "Drops", Drops_, at, 0.07f * scale, 0.2f * scale, lifeMin, lifeMax, Blue);
            var g = new Gradient { mode = GradientMode.Fixed };
            g.SetKeys(new[] { new GradientColorKey(Blue, 0.4f), new GradientColorKey(Color.Lerp(Blue, Pale, 0.45f), 0.8f), new GradientColorKey(Pale, 0.96f), new GradientColorKey(Yellow, 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 1f) });
            ps.ColorRandom(g);
            ps.GetComponent<ParticleSystemRenderer>().SetMeshes(new[] { Shape("KI_Drop1"), Shape("KI_Drop1"), Shape("KI_Drop2") });
            ps.Drag(0.07f);
            var m = ps.main;
            m.gravityModifier = fall;
            return ps;
        }

        static UnityEngine.Gradient Two(Color first, Color second)
        {
            var g = new Gradient { mode = GradientMode.Fixed };
            g.SetKeys(new[] { new GradientColorKey(first, 0.6f), new GradientColorKey(second, 1f) }, new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 1f) });
            return g;
        }

        /// <summary>Small sickles that spin as they fly.</summary>
        static ParticleSystem Curls(GameObject root, Vector3 at, float scale = 1f)
        {
            var ps = Drops(root, at, 1.5f * scale, 0.18f, 0.34f, 0f);
            ps.name = "Curls";
            ps.GetComponent<ParticleSystemRenderer>().SetMeshes(new[] { Shape("KI_Curl1") });
            ps.ColorRandom(Two(Blue, Pale));
            ps.Spin(-900f, -400f);
            return ps;
        }

        /// <summary>Cool light on the floor, the backdrop and round the edges of the fighters, from behind them: cloth keeps its colour.</summary>
        internal static void Glow(GameObject root, Vector3 at, float range, float peak, float decay, float sustain = 0f, float delay = 0f)
        {
            at.z = BehindFighters;
            LightFlash(root, at, Cool, range, peak * 0.26f, decay, delay, sustain, sustain > 0f ? 0.12f : 0f);
            foreach (var flash in root.GetComponentsInChildren<VfxLightFlash>()) flash.ownColor = true;
        }

        // ------------------------------------------------------------------ the ball

        /// <summary>In flight, for as long as the projectile lives: it turns once in sixteen frames.</summary>
        public static GameObject Orb()
        {
            var root = New(VfxIds.KaitoKiOrb, 60f, loop: true, linger: 0.7f);
            var ball = Loop(root, "KI_Ball", Body, Vector3.zero, 1f, hold: 2);
            ball.breakUp = 5f; // out of the way of the hit
            ball.size = Curve((0f, 0.85f), (3f, 1.1f), (7f, 1f));
            var trail = Loop(root, "KI_Trail", Ribbons, new Vector3(-0.04f, 0f, 0.05f), 1f, hold: 2, from: 3f);
            trail.head = Curve((2f, 0.1f), (26f, 1f)); // no longer than the way it has come

            var drops = Drops(root, new Vector3(-0.35f, 0f, 0.03f), 0.8f);
            drops.Looping(26f);
            drops.ShapeSphere(0.2f);
            drops.Speed(0.3f, 1.3f);

            // on the floor below: a wet streak of paint that dries up behind it
            var floor = Child(root, "Floor", Vector3.zero);
            floor.AddComponent<VfxOnFloor>();
            var wet = Sys(floor, "Wet", Streaks_);
            wet.World();
            wet.Looping(0f);
            var rate = wet.emission;
            rate.rateOverDistance = 1.9f;
            wet.Life(0.55f, 0.8f);
            wet.Size(0.6f, 0.9f);
            var g = new Gradient { mode = GradientMode.Fixed };
            g.SetKeys(new[] { new GradientColorKey(Blue, 0.7f), new GradientColorKey(Color.Lerp(Blue, Pale, 0.6f), 1f) }, new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 1f) });
            wet.ColorRandom(g);
            wet.ShapeBox(new Vector3(0.1f, 0.001f, 0.2f));
            var look = wet.GetComponent<ParticleSystemRenderer>();
            look.renderMode = ParticleSystemRenderMode.Mesh;
            look.alignment = ParticleSystemRenderSpace.World;
            look.SetMeshes(new[] { Shape("KI_Wet1"), Shape("KI_Wet2") });
            wet.OverLife(Fade((1f, 0f), (1f, 0.3f), (0f, 1f)));
            wet.SizeOverLife((0f, 0.5f), (0.12f, 1f), (1f, 1f));

            Glow(root, new Vector3(0f, 0.1f, 0f), 3.4f, 1.6f, 0.1f, sustain: 0.8f);
            return root;
        }

        /// <summary>Energy that is drawn in between the palms, on the move's own frames; it goes with the launch.</summary>
        public static GameObject Charge()
        {
            const float Go = EventPlayer.ThrowReleaseFrame;
            var root = New(VfxIds.KaitoKiCharge, 60f, loop: true, linger: 0.3f);
            var gather = Loop(root, "KI_Gather", Body, new Vector3(0.06f, 0.01f, -0.02f), 0.95f, hold: 2, from: 1f, to: Go);
            gather.size = Curve((1f, 0.55f), (5f, 0.85f), (Go - 2f, 1.1f), (Go, 0.85f));
            gather.head = Curve((1f, 0.4f), (8f, 1f));
            Glow(root, new Vector3(0.05f, 0.1f, 0f), 3f, 1f, 0.4f, sustain: 0.7f);
            return root;
        }

        /// <summary>The ball leaves the hands: a turning ring opens round its way, behind the arms and the face.</summary>
        public static GameObject Launch()
        {
            const float Go = EventPlayer.ThrowReleaseFrame;
            var root = New(VfxIds.KaitoKiMuzzle, 60f, loop: true, linger: 0.6f);
            var burst = Moments(root, "KI_Burst", Ribbons, new Vector3(0.12f, -0.02f, 0.26f), new Vector3(0.95f, 0.95f, 0.6f), Go + 9f, Go + 17f, Go, Go + 2f, Go + 5f, Go + 8f, Go + 12f);
            burst.hold = 1;
            var drops = Drops(root, new Vector3(0.1f, 0f, 0.3f));
            drops.AddBurst(10, Go / 60f);
            drops.ShapeConeX(50f, 0.12f);
            drops.Speed(1.5f, 5.5f);
            var curls = Curls(root, new Vector3(0.05f, 0f, 0.2f));
            curls.AddBurst(3, (Go + 1f) / 60f);
            curls.ShapeConeX(65f, 0.15f);
            curls.Speed(1.2f, 3f);
            Glow(root, new Vector3(0.2f, 0.1f, 0f), 4f, 2.4f, 0.12f, delay: Go / 60f);
            return root;
        }

        /// <summary>It ends in the air: the bands unwind into ribbons and drip away.</summary>
        public static GameObject Unwind()
        {
            var root = New(VfxIds.KaitoKiDissipate, 54f);
            Moments(root, "KI_Fade", Ribbons, Vector3.zero, Vector3.one, 16f, 27f, 0f, 3f, 7f, 12f, 18f).hold = 1;
            var drops = Drops(root, Vector3.zero, 0.9f, 0.3f, 0.6f);
            drops.AddBurst(16, 2f / 60f);
            drops.ShapeSphere(0.2f);
            drops.Speed(0.5f, 2.2f);
            Glow(root, new Vector3(0f, 0.1f, 0f), 3.2f, 2f, 0.16f);
            return root;
        }

        /// <summary>
        /// On the opponent, at the front of the body. The first frames are left to the contact; then a wave breaks out of the
        /// back and rolls over, all of it behind the fighters.
        /// </summary>
        public static GameObject Hit()
        {
            const float Hold = 4f;
            var root = New(VfxIds.KaitoKiHit, 60f);
            root.GetComponent<VfxEffect>().OpenBetween(9f, 12.9f); // the pause holds the wave while it is whole
            HitSparkEffects.Accent(root, 0.3f, 6f, 0.42f);
            var wave = Moments(root, "KI_Splash", Body, new Vector3(0.05f, 0f, 0.8f), new Vector3(1f, 1f, 0.7f), 18f, 30f, Hold - 1f, Hold + 1f, Hold + 4f, Hold + 9f, Hold + 15f, Hold + 21f);
            wave.hold = 1;
            wave.aimed = true;
            Pin(Fit(wave, VfxPaintPart.FitTo.Swing, 0.78f, Vector2.zero, 100f, 0.8f), Vector2.zero);

            var drops = Drops(root, new Vector3(0.3f, 0.1f, 0.4f), 1.2f, 0.35f, 0.75f, 0.9f);
            drops.AddBurst(26, Hold / 60f);
            drops.ShapeConeX(42f, 0.18f);
            drops.Speed(2f, 7f);
            var front = Drops(root, new Vector3(0f, 0f, -0.3f), 0.7f, 0.18f, 0.34f); // a few come back at the thrower, in front
            front.name = "DropsInFront";
            front.AddBurst(7, Hold / 60f);
            front.ShapeConeX(60f, 0.05f, backwards: true);
            front.Speed(1.5f, 4f);
            var curls = Curls(root, new Vector3(0.35f, 0.1f, 0.5f), 1.2f);
            curls.AddBurst(6, (Hold + 2f) / 60f);
            curls.ShapeConeX(50f, 0.2f);
            curls.Speed(1.5f, 4f);
            Glow(root, new Vector3(0.2f, 0.2f, 0f), 4.2f, 3f, 0.2f);
            return root;
        }

        /// <summary>
        /// The last hit of a super. While it stops the fight there is only a star and a ring pressed round the contact; the wave
        /// breaks as the fighters are let go, and has the slow motion to itself.
        /// </summary>
        public static GameObject SuperHit()
        {
            const float Go = EventPlayer.SuperReleaseFrame;
            var root = New(VfxIds.KaitoSuperHit, Go + 58f);
            root.GetComponent<VfxEffect>().OpenBetween(Go - 2f, Go);
            HitSparkEffects.Accent(root, 0.36f, Go + 1f, 0.5f);
            var ring = Moments(root, "KI_Guard", Body, new Vector3(-0.03f, 0f, 0.5f), new Vector3(1.25f, 1.25f, 0.6f), Go + 5f, Go + 13f, 3f, 5f, Go, Go + 3f, Go + 7f);
            ring.hold = 1;
            Pin(ring, Vector2.zero);
            var wave = Moments(root, "KI_Splash", Body, new Vector3(0.05f, 0f, 0.95f), new Vector3(1.55f, 1.5f, 0.8f), Go + 14f, Go + 28f, Go, Go + 2f, Go + 5f, Go + 11f, Go + 16f, Go + 22f);
            wave.hold = 1;
            wave.aimed = true;
            Pin(Fit(wave, VfxPaintPart.FitTo.Swing, 0.78f, Vector2.zero, 100f, 0.8f), Vector2.zero);

            var drops = Drops(root, new Vector3(0.3f, 0.1f, 0.5f), 1.4f, 0.45f, 0.9f, 0.9f);
            drops.AddBurst(34, Go / 60f);
            drops.ShapeConeX(50f, 0.2f);
            drops.Speed(2.5f, 8.5f);
            var curls = Curls(root, new Vector3(0.35f, 0.1f, 0.6f), 1.3f);
            curls.AddBurst(7, (Go + 2f) / 60f);
            curls.ShapeConeX(55f, 0.2f);
            curls.Speed(1.5f, 4.5f);
            Glow(root, new Vector3(0.2f, 0.2f, 0f), 5.4f, 4.4f, 0.26f, delay: Go / 60f);
            return root;
        }

        /// <summary>Pressed flat on the guard: a turning ring runs out along it.</summary>
        public static GameObject Blocked()
        {
            var root = New(VfxIds.KaitoKiBlock, 54f);
            root.GetComponent<VfxEffect>().OpenBetween(8f, 15f);
            HitSparkEffects.Accent(root, 0.24f, 5f, 0.34f);
            Pin(Ring(root, 2f, 1.12f), Vector2.zero);
            Spray(root, 14, 3f, 1f);
            Glow(root, new Vector3(-0.2f, 0.1f, 0f), 3.6f, 2.4f, 0.14f);
            return root;
        }

        /// <summary>Its half of a clash: the same ring, larger, thrown back from the other force.</summary>
        public static GameObject Clash()
        {
            var root = New(VfxIds.KaitoKiClash, 54f);
            HitSparkEffects.Accent(root, 0.3f, 5f, 0.42f);
            var ring = Ring(root, 0f, 1.42f);
            ring.aimed = true;
            Pin(ring, Vector2.zero);
            Spray(root, 20, 2f, 1.15f);
            Glow(root, new Vector3(-0.4f, 0.1f, 0f), 3.4f, 2.4f, 0.14f);
            return root;
        }

        static VfxPaintPart Ring(GameObject root, float start, float size)
        {
            var ring = Moments(root, "KI_Guard", Body, new Vector3(-0.03f, 0f, 0.36f), new Vector3(size, size, size * 0.6f), start + 13f, start + 24f,
                start, start + 2f, start + 6f, start + 11f, start + 17f);
            ring.hold = 1;
            return ring;
        }

        static void Spray(GameObject root, int count, float at, float scale)
        {
            var drops = Drops(root, new Vector3(-0.05f, 0f, 0.05f), scale);
            drops.AddBurst(count, at / 60f);
            drops.ShapeConeX(75f, 0.1f, backwards: true);
            drops.Speed(1.5f, 5f);
        }
    }
}
