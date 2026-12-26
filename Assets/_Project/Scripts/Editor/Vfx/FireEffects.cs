using ConceptHaus.Fighting.View;
using ConceptHaus.Fighting.View.Vfx;
using UnityEngine;
using static ConceptHaus.Fighting.Editor.Vfx.DriveImpactEffects;
using static ConceptHaus.Fighting.Editor.Vfx.VfxKit;

namespace ConceptHaus.Fighting.Editor.Vfx
{
    /// <summary>
    /// Ren's fire as painted 3D flames (meshes and textures: ArtSource/Blender/vfx/fire.py, colours: VfxFire.shader). The
    /// first part of this class is the kit that every fire effect is put together from: looping flames, flames as
    /// successive moments, embers, flakes, scorch marks, firelight. Everything is timed in 60 fps frames.
    /// </summary>
    static class FireEffects
    {
        internal const string Paint_ = "T_FirePaint", Slope = "T_FireNormal";
        const float Always = 1e6f;
        const int LoopDrawings = 8;
        internal const float BehindFighters = 0.75f;

        static readonly Color Yellow = new Color(1f, 0.9f, 0.25f), Orange = new Color(1f, 0.5f, 0.02f), Red = new Color(0.95f, 0.13f, 0.02f),
            Smoke = new Color(0.13f, 0.03f, 0.05f), Light = new Color(1f, 0.74f, 0.52f);

        // ------------------------------------------------------------------ materials

        static Material Fire(string name, float heat = 0f, float outline = 0.007f, float dry = 0.35f, float flow = 0.9f)
        {
            return SaveMaterial(name, Shader.Find("ConceptHaus/VFX/Fire"), m =>
            {
                m.SetTexture("_PaintTex", VfxTextures.Load(Paint_));
                m.SetTexture("_SlopeTex", VfxTextures.Load(Slope));
                m.SetFloat("_Heat", heat);
                m.SetFloat("_Outline", outline);
                m.SetFloat("_Dry", dry);
                m.SetFloat("_Flow", flow);
                m.SetFloat("_Brush", 0.26f);
                m.SetFloat("_Hairs", 0.34f);
                m.renderQueue = -1;
            });
        }

        internal static Material Flames => Fire("M_Fire", heat: 0.04f);
        static Material Trail => Fire("M_FireTrail", outline: 0.005f, dry: 0.7f, flow: 1.4f);
        internal static Material Licks => Fire("M_FireLicks", heat: 0.12f, outline: 0.005f, dry: 0.3f, flow: 1.2f);
        static Material Pool => Fire("M_FirePool", outline: 0f, dry: 0.5f, flow: 0.4f);

        static Material Ember(string name, float rim, float marks, float lift) => SaveMaterial(name, Shader.Find("ConceptHaus/VFX/Ember"), m =>
        {
            m.SetTexture("_PaintTex", VfxTextures.Load(Paint_));
            m.SetFloat("_Rim", rim);
            m.SetFloat("_Marks", marks);
            m.SetFloat("_Lift", lift);
            m.renderQueue = -1;
        });

        static Material Embers_ => Ember("M_FireEmber", 0.38f, 0f, 0f);
        static Material Flakes_ => Ember("M_FireFlake", 0.45f, 0.6f, 0f);
        static Material Scorch_ => Ember("M_FireScorch", 0f, 0.5f, -1f);

        public static Material BodyFire => SaveMaterial("M_BodyFire", Shader.Find("ConceptHaus/VFX/BodyFire"), m =>
        {
            m.SetTexture("_PaintTex", VfxTextures.Load(Paint_));
            m.SetFloat("_Patches", 12f);
            m.renderQueue = -1;
        });

        // ------------------------------------------------------------------ the kit

        /// <summary>Flames that burn on: eight drawings, round and round.</summary>
        internal static VfxPaintPart Loop(GameObject root, string shape, Material mat, Vector3 at, float scale, int hold = 3, int first = 0, float from = 0f, float to = Always)
        {
            var p = Part(root, shape + "1", mat, at, from, to, scale);
            p.name = shape;
            p.drawings = Drawings(shape, LoopDrawings);
            p.loopDrawings = true;
            p.firstDrawing = first;
            p.hold = hold;
            p.breakUp = 8f;
            return p;
        }

        /// <summary>Flames as successive moments, one drawing after another, burnt away between two frames.</summary>
        internal static VfxPaintPart Moments(GameObject root, string shape, Material mat, Vector3 at, Vector3 scale, float off0, float off1, params float[] frames)
        {
            var p = Part(root, shape + "1", mat, at, frames[0], off1);
            p.name = shape;
            p.transform.localScale = scale;
            p.CaptureBase();
            p.drawings = Drawings(shape, frames.Length);
            p.drawingFrames = frames;
            p.erode = Curve((off0, 0f), (off1, 1f));
            p.breakUp = 8f;
            return p;
        }

        static Mesh[] Drawings(string shape, int count)
        {
            var all = new Mesh[count];
            for (int i = 0; i < count; i++) all[i] = Shape(shape + (i + 1));
            return all;
        }

        /// <summary>Solid pieces that fly on by themselves, left behind in the world. The caller sets how they are thrown.</summary>
        internal static ParticleSystem Pieces(GameObject root, string name, Material mat, Vector3 at, float sizeMin, float sizeMax, float lifeMin, float lifeMax, params Color[] colors)
        {
            var ps = Sys(root, name, mat, at);
            ps.World();
            ps.Life(lifeMin, lifeMax);
            ps.Size(sizeMin, sizeMax);
            var m = ps.main;
            m.startRotation3D = true;
            m.startRotationX = m.startRotationY = new ParticleSystem.MinMaxCurve(-0.6f, 0.6f);
            m.startRotationZ = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            var keys = new GradientColorKey[colors.Length];
            for (int i = 0; i < colors.Length; i++) keys[i] = new GradientColorKey(colors[i], (i + 1f) / colors.Length);
            var g = new Gradient { mode = GradientMode.Fixed };
            g.SetKeys(keys, new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 1f) });
            ps.ColorRandom(g);
            var r = ps.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Mesh;
            r.SetMeshes(new[] { Shape("FI_Flake1"), Shape("FI_Flake2"), Shape("FI_Flake3") });
            r.alignment = ParticleSystemRenderSpace.World;
            ps.SizeOverLife((0f, 0.6f), (0.15f, 1f), (0.6f, 0.75f), (1f, 0f));
            return ps;
        }

        /// <summary>Glowing specks that ride the hot air: up, round in eddies, cooling as they go.</summary>
        internal static ParticleSystem Embers(GameObject root, Vector3 at, float lifeMin = 0.35f, float lifeMax = 0.8f, float scale = 1f)
        {
            var ps = Pieces(root, "Embers", Embers_, at, 0.045f * scale, 0.13f * scale, lifeMin, lifeMax, Yellow, Orange, Yellow, Red);
            ps.Noise(1.5f, 1.1f);
            ps.Velocity(new Vector3(0f, 0.9f, 0f));
            ps.Drag(0.06f);
            return ps;
        }

        /// <summary>Bigger torn pieces of paint and soot that tumble and burn away.</summary>
        internal static ParticleSystem Flakes(GameObject root, Vector3 at, float scale = 1f)
        {
            var ps = Pieces(root, "Flakes", Flakes_, at, 0.12f * scale, 0.3f * scale, 0.28f, 0.55f, Red, Smoke, Orange, Smoke);
            ps.Noise(0.8f, 0.8f);
            ps.Velocity(new Vector3(0f, 0.6f, 0f));
            ps.Drag(0.1f);
            ps.Spin(-220f, 220f);
            ps.OverLife(Fade((1f, 0f), (1f, 0.45f), (0f, 1f)));
            return ps;
        }

        /// <summary>
        /// Warm light on the floor and the backdrop and round the edges of the fighters. It stands behind them, so the side
        /// they show keeps its own colours and white cloth stays white.
        /// </summary>
        internal static void Firelight(GameObject root, Vector3 at, float range, float peak, float decay, float sustain = 0f, float delay = 0f)
        {
            at.z = BehindFighters;
            LightFlash(root, at, Light, range, peak * 0.26f, decay, delay, sustain, sustain > 0f ? 0.25f : 0f);
            foreach (var flash in root.GetComponentsInChildren<VfxLightFlash>()) flash.ownColor = true;
        }

        internal static VfxPaintPart Tilt(VfxPaintPart p, float degrees)
        {
            p.transform.localRotation = Quaternion.Euler(0f, 0f, degrees);
            return p;
        }

        // ------------------------------------------------------------------ the fireball

        /// <summary>In flight, for as long as the projectile lives. Its middle is the projectile's.</summary>
        public static GameObject Orb()
        {
            var root = New(VfxIds.RenFlameOrb, 60f, loop: true, linger: 0.9f);
            var ball = Loop(root, "FI_Ball", Flames, Vector3.zero, 1f);
            ball.head = Curve((0f, 0.3f), (10f, 1f)); // the flames grow out of it as it leaves the hands
            ball.size = Curve((0f, 0.8f), (3f, 1.12f), (7f, 1f));
            var trail = Loop(root, "FI_Trail", Trail, new Vector3(0f, 0f, 0.06f), 1f, hold: 2, from: 3f);
            trail.head = Curve((2f, 0.1f), (26f, 1f)); // no longer than the way it has come

            var embers = Embers(root, new Vector3(-0.15f, 0f, 0f));
            embers.Looping(62f);
            embers.ShapeSphere(0.2f);
            embers.Speed(0.2f, 1.2f);
            var flakes = Flakes(root, new Vector3(-0.45f, 0f, 0.05f));
            flakes.Looping(15f);
            flakes.ShapeSphere(0.14f);
            flakes.Speed(0.1f, 0.5f);

            // on the floor below: firelight that goes along, and scorch marks that stay for a moment
            var floor = Child(root, "Floor", Vector3.zero);
            floor.AddComponent<VfxOnFloor>();
            var scorch = Sys(floor, "Scorch", Scorch_);
            scorch.World();
            scorch.Looping(0f);
            var rate = scorch.emission;
            rate.rateOverDistance = 2.6f;
            scorch.Life(0.7f, 1f);
            scorch.Size(0.7f, 1.25f);
            scorch.Tint(Smoke);
            scorch.ShapeBox(new Vector3(0.1f, 0.001f, 0.22f));
            var look = scorch.GetComponent<ParticleSystemRenderer>();
            look.renderMode = ParticleSystemRenderMode.Mesh;
            look.alignment = ParticleSystemRenderSpace.World;
            look.SetMeshes(new[] { Shape("FI_Scorch1"), Shape("FI_Scorch2") });
            scorch.OverLife(Fade((1f, 0f), (1f, 0.35f), (0f, 1f)));
            scorch.SizeOverLife((0f, 0.5f), (0.12f, 1f), (1f, 1f));

            Firelight(root, new Vector3(0f, 0.1f, -0.7f), 3.4f, 1.7f, 0.1f, sustain: 0.8f);
            return root;
        }

        /// <summary>
        /// Between the hands, on the move's own frames: fire gathers through the startup and bursts as the ball leaves
        /// (EventPlayer.ThrowReleaseFrame), with long licks back along the arms.
        /// </summary>
        public static GameObject Throw()
        {
            const float Go = EventPlayer.ThrowReleaseFrame;
            var root = New(VfxIds.RenFlameMuzzle, 60f, loop: true, linger: 0.8f);
            // the ball lies on its back here, so that its flames stand up out of the hands
            var gather = Tilt(Loop(root, "FI_Ball", Flames, new Vector3(0.05f, -0.03f, 0.14f), 0.52f, hold: 2, from: 2f, to: Go), -68f);
            gather.size = Curve((2f, 0.25f), (6f, 0.5f), (11f, 0.78f), (Go - 2f, 1.05f), (Go, 0.85f));
            gather.head = Curve((2f, 0.4f), (9f, 1f));
            var burst = Moments(root, "FI_Burst", Flames, new Vector3(0.05f, 0f, 0.12f), new Vector3(0.95f, 0.85f, 0.8f), Go + 7f, Go + 17f, Go, Go + 2f, Go + 5f, Go + 9f, Go + 14f);
            burst.hold = 1;

            var embers = Embers(root, Vector3.zero);
            embers.AddBurst(30, Go / 60f);
            embers.ShapeConeX(55f, 0.1f);
            embers.Speed(1.5f, 6f);
            var flakes = Flakes(root, new Vector3(0f, 0f, 0.1f));
            flakes.AddBurst(9, Go / 60f);
            flakes.ShapeSphere(0.12f);
            flakes.Speed(1f, 3.2f);
            Firelight(root, new Vector3(0.1f, 0.1f, -0.7f), 3.2f, 1f, 0.4f, sustain: 0.7f);
            Firelight(root, new Vector3(0.2f, 0.1f, -0.8f), 4f, 2.6f, 0.12f, delay: Go / 60f);
            return root;
        }

        /// <summary>It ends in the air: it opens, rolls up and leaves smoke.</summary>
        public static GameObject BurnOut()
        {
            var root = New(VfxIds.RenFlameDissipate, 64f);
            Moments(root, "FI_Fade", Flames, Vector3.zero, Vector3.one, 15f, 27f, 0f, 3f, 7f, 12f, 18f).hold = 1;
            var embers = Embers(root, Vector3.zero);
            embers.AddBurst(26);
            embers.ShapeSphere(0.2f);
            embers.Speed(0.6f, 2.6f);
            var flakes = Flakes(root, Vector3.zero);
            flakes.AddBurst(7, 0.05f);
            flakes.ShapeSphere(0.16f);
            flakes.Speed(0.5f, 1.6f);
            Firelight(root, new Vector3(0f, 0.1f, -0.7f), 3.4f, 2.6f, 0.16f);
            return root;
        }

        /// <summary>
        /// On the opponent, at the front of the body. The first four frames are left to the contact; then the fire comes
        /// out of the back, all of it behind the fighters.
        /// </summary>
        public static GameObject Hit()
        {
            const float Hold = 4f;
            var root = New(VfxIds.RenFlameHit, 66f);
            root.GetComponent<VfxEffect>().OpenBetween(9f, 14f);
            HitSparkEffects.Accent(root, 0.3f, 6f, 0.42f);
            var splash = Moments(root, "FI_Splash", Fire("M_FireHit", heat: 0.16f), new Vector3(0.08f, 0f, 0.8f), new Vector3(1f, 0.92f, 0.7f), 13f, 28f, Hold - 1f, Hold + 1f, Hold + 4f, Hold + 8f, Hold + 14f, Hold + 21f);
            splash.hold = 1;
            splash.aimed = true;
            Pin(Fit(splash, VfxPaintPart.FitTo.Swing, 0.78f, Vector2.zero, 110f, 0.85f), Vector2.zero);

            var embers = Embers(root, new Vector3(0.2f, 0f, 0.3f), 0.4f, 0.95f, 1.15f);
            embers.AddBurst(38, Hold / 60f);
            embers.ShapeConeX(38f, 0.15f);
            embers.Speed(2f, 7.5f);
            var sparks = Embers(root, new Vector3(0f, 0f, -0.3f), 0.2f, 0.4f, 0.8f); // a few come back at the thrower, in front
            sparks.name = "EmbersInFront";
            sparks.AddBurst(9, Hold / 60f);
            sparks.ShapeConeX(60f, 0.05f, backwards: true);
            sparks.Speed(1.5f, 4f);
            var flakes = Flakes(root, new Vector3(0.35f, 0f, 0.45f), 1.2f);
            flakes.AddBurst(12, (Hold + 2f) / 60f);
            flakes.ShapeConeX(42f, 0.2f);
            flakes.Speed(1.5f, 4.5f);
            Firelight(root, new Vector3(0.2f, 0.2f, -0.9f), 4.2f, 3.2f, 0.2f);
            return root;
        }

        /// <summary>
        /// The last hit of a super. While it stops the fight there is only a star and fire pressed round the contact; the blaze
        /// breaks out as the fighters are let go, and has the slow motion to itself.
        /// </summary>
        public static GameObject SuperHit()
        {
            const float Go = EventPlayer.SuperReleaseFrame;
            var root = New(VfxIds.RenSuperHit, Go + 60f);
            root.GetComponent<VfxEffect>().OpenBetween(Go - 2f, Go);
            HitSparkEffects.Accent(root, 0.36f, Go + 1f, 0.5f);
            var ring = Moments(root, "FI_Guard", Flames, new Vector3(-0.02f, 0f, 0.5f), new Vector3(1.2f, 1.2f, 0.7f), Go + 4f, Go + 12f, 3f, 5f, Go, Go + 3f, Go + 7f);
            ring.hold = 1;
            Pin(ring, Vector2.zero);
            var blaze = Moments(root, "FI_Splash", Fire("M_FireHit", heat: 0.16f), new Vector3(0.08f, 0f, 0.95f), new Vector3(1.4f, 1.3f, 0.8f), Go + 13f, Go + 28f, Go, Go + 2f, Go + 5f, Go + 10f, Go + 16f, Go + 22f);
            blaze.hold = 1;
            blaze.aimed = true;
            Pin(Fit(blaze, VfxPaintPart.FitTo.Swing, 0.78f, Vector2.zero, 110f, 0.85f), Vector2.zero);

            var embers = Embers(root, new Vector3(0.2f, 0f, 0.5f), 0.5f, 1.1f, 1.25f);
            embers.AddBurst(48, Go / 60f);
            embers.ShapeConeX(46f, 0.18f);
            embers.Speed(2.5f, 8.5f);
            var flakes = Flakes(root, new Vector3(0.35f, 0f, 0.6f), 1.3f);
            flakes.AddBurst(14, (Go + 2f) / 60f);
            flakes.ShapeConeX(48f, 0.2f);
            flakes.Speed(1.5f, 5f);
            Firelight(root, new Vector3(0.2f, 0.2f, -0.9f), 5.4f, 4.4f, 0.26f, delay: Go / 60f);
            return root;
        }

        /// <summary>Flattened on the guard: the flames run up, down and back round it.</summary>
        public static GameObject Blocked()
        {
            var root = New(VfxIds.RenFlameBlock, 60f);
            root.GetComponent<VfxEffect>().OpenBetween(7f, 11f);
            HitSparkEffects.Accent(root, 0.24f, 5f, 0.34f);
            var guard = Moments(root, "FI_Guard", Flames, new Vector3(-0.02f, 0f, 0.3f), new Vector3(0.95f, 0.95f, 0.75f), 10f, 23f, 2f, 4f, 7f, 11f, 17f);
            guard.hold = 1;
            Pin(guard, Vector2.zero);
            var embers = Embers(root, Vector3.zero, 0.25f, 0.6f, 0.9f);
            embers.AddBurst(22, 3f / 60f);
            embers.ShapeConeX(75f, 0.08f, backwards: true);
            embers.Speed(1.5f, 5f);
            var flakes = Flakes(root, new Vector3(-0.05f, 0f, 0.15f), 0.8f);
            flakes.AddBurst(5, 5f / 60f);
            flakes.ShapeConeX(70f, 0.1f, backwards: true);
            flakes.Speed(1f, 2.6f);
            Firelight(root, new Vector3(-0.2f, 0.1f, -0.8f), 3.6f, 2.6f, 0.14f);
            return root;
        }

        /// <summary>Its half of a clash: the fire is pressed flat against the other force and thrown back.</summary>
        public static GameObject Clash()
        {
            var root = New(VfxIds.RenFlameClash, 60f);
            HitSparkEffects.Accent(root, 0.3f, 5f, 0.42f);
            var half = Moments(root, "FI_Guard", Flames, new Vector3(-0.03f, 0f, 0.3f), new Vector3(1.3f, 1.12f, 0.75f), 10f, 23f, 0f, 3f, 6f, 10f, 16f);
            half.hold = 1;
            half.aimed = true;
            Pin(half, Vector2.zero);
            var embers = Embers(root, Vector3.zero, 0.25f, 0.6f);
            embers.AddBurst(18, 2f / 60f);
            embers.ShapeConeX(70f, 0.08f, backwards: true);
            embers.Speed(1.5f, 5f);
            Firelight(root, new Vector3(-0.4f, 0.1f, -0.8f), 3.4f, 2.4f, 0.14f);
            return root;
        }

        // ------------------------------------------------------------------ the burning body

        /// <summary>
        /// Flames on the limbs of a burning fighter (VfxBoneFire hangs them on the bones), lit from the feet up. The char on
        /// the body itself is FighterTint.Ignite.
        /// </summary>
        public static GameObject Burning()
        {
            var root = New(VfxIds.RenBurn, 60f, loop: true, linger: 0.9f);
            var fire = root.AddComponent<VfxBoneFire>();
            // bones, where between them, size per metre of limb, metres behind it, limbs to the side (positive: the way they face
            // away from), slim, frame it is lit
            var spots = new (HumanBodyBones a, HumanBodyBones b, float along, float size, float depth, float side, bool slim, float lit)[]
            {
                (HumanBodyBones.LeftFoot, HumanBodyBones.LeftLowerLeg, 0.25f, 1.35f, 0.12f, 0.1f, true, 0f),
                (HumanBodyBones.RightFoot, HumanBodyBones.RightLowerLeg, 0.3f, 1.35f, 0.12f, -0.1f, true, 1f),
                (HumanBodyBones.LeftLowerLeg, HumanBodyBones.LeftUpperLeg, 0.1f, 1.5f, 0.14f, 0.15f, false, 3f),
                (HumanBodyBones.RightLowerLeg, HumanBodyBones.RightUpperLeg, 0.15f, 1.5f, 0.14f, 0.15f, false, 4f),
                (HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftLowerLeg, 0.35f, 1.4f, 0.12f, 0.25f, false, 5f),
                (HumanBodyBones.Hips, HumanBodyBones.LeftUpperLeg, 1f, 2.3f, 0.12f, 0.2f, true, 7f),
                (HumanBodyBones.Hips, HumanBodyBones.Chest, 0.1f, 4.2f, 0.2f, 0.7f, false, 6f),
                (HumanBodyBones.Hips, HumanBodyBones.Chest, 0.8f, 4.4f, 0.22f, 0.75f, false, 8f),
                (HumanBodyBones.Chest, HumanBodyBones.Neck, 0.3f, 4.2f, 0.24f, 0.55f, false, 10f),
                (HumanBodyBones.Chest, HumanBodyBones.Neck, 0.2f, 2.8f, 0.3f, -0.25f, false, 10f),
                (HumanBodyBones.LeftUpperArm, HumanBodyBones.RightUpperArm, 0f, 1.7f, 0.2f, 0.2f, false, 11f),
                (HumanBodyBones.LeftUpperArm, HumanBodyBones.RightUpperArm, 1f, 1.7f, 0.2f, 0.2f, true, 12f),
                (HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, 0.7f, 1.7f, 0.18f, 0.15f, true, 10f),
                (HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, 0.7f, 1.7f, 0.18f, 0.15f, true, 11f),
                (HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand, 0.4f, 1.4f, 0.16f, 0.1f, true, 9f),
                (HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand, 0.4f, 1.4f, 0.16f, 0.1f, true, 10f),
            };
            fire.flames = new VfxBoneFire.Flame[spots.Length];
            for (int i = 0; i < spots.Length; i++)
            {
                var s = spots[i];
                var holder = Child(root, $"{s.b}", new Vector3(0f, 1f, 0f));
                var p = Loop(holder, s.slim ? "FI_Wisp" : "FI_Lick", Licks, Vector3.zero, 1f, hold: 3, first: i * 3, from: s.lit);
                p.size = Curve((s.lit, 0.35f), (s.lit + 3f, 1.1f), (s.lit + 7f, 1f));
                p.breakUp = 14f + i % 4 * 3f;
                fire.flames[i] = new VfxBoneFire.Flame { holder = holder.transform, from = s.a, to = s.b, along = s.along, size = s.size, depth = s.depth, side = s.side };
            }
            var embers = Embers(root, new Vector3(0f, 0.95f, 0f), 0.45f, 1f);
            embers.Looping(46f);
            embers.ShapeBox(new Vector3(0.5f, 1.5f, 0.35f));
            embers.Speed(0f, 0.6f);
            var flakes = Flakes(root, new Vector3(0f, 1.1f, 0.2f), 0.8f);
            flakes.Looping(10f);
            flakes.ShapeBox(new Vector3(0.45f, 1.3f, 0.2f));
            flakes.Speed(0f, 0.5f);
            Firelight(root, new Vector3(0f, 0.9f, -0.9f), 3f, 2f, 0.1f, sustain: 0.8f);
            return root;
        }
    }
}
