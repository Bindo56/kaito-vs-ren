using ConceptHaus.Fighting.View;
using ConceptHaus.Fighting.View.Vfx;
using UnityEngine;
using static ConceptHaus.Fighting.Editor.Vfx.DriveImpactEffects;
using static ConceptHaus.Fighting.Editor.Vfx.VfxKit;

namespace ConceptHaus.Fighting.Editor.Vfx
{
    /// <summary>
    /// Hit, counter, block, throw break and projectile clash in the Drive Impact's graffiti paint (meshes:
    /// ArtSource/Blender/vfx/hit_sparks.py). They stand at the contact point, all of them behind both fighters, and are
    /// short: 60 fps frames, each drawing held for two or three. The first frames show only a small star behind the fist
    /// or foot; the paint then leaves the opponent's back the way the strike went (VfxPaintPart.aimed).
    /// </summary>
    static class HitSparkEffects
    {
        /// <summary>Frames an old spark takes to break up when the next one starts.</summary>
        const float BreakUp = 4f;

        /// <summary>Hits are drawn out the way the strike goes, bursts between two fighters upwards.</summary>
        static readonly Vector2 Along = new Vector2(1.14f, 0.8f), Tall = new Vector2(0.84f, 1.16f);

        // ------------------------------------------------------------------ parts

        /// <summary>Paint shown as successive moments, eaten away at the end.</summary>
        static VfxPaintPart Moments(GameObject root, string shape, float scale, float deep, float off0, float off1, Vector2 stretch, params float[] frames)
        {
            var p = Part(root, shape + "1", Splash, new Vector3(0f, 0f, deep), frames[0], off1, scale);
            p.transform.localScale = new Vector3(scale * stretch.x, scale * stretch.y, scale * 0.7f);
            p.CaptureBase();
            p.drawings = new Mesh[frames.Length];
            for (int i = 0; i < frames.Length; i++) p.drawings[i] = Shape(shape + (i + 1));
            p.drawingFrames = frames;
            p.erode = Curve((off0, 0f), (off1, 1f));
            p.boil = 3;
            return Short(p);
        }

        static VfxPaintPart Short(VfxPaintPart p)
        {
            p.breakUp = BreakUp;
            return Pin(p, Vector2.zero);
        }

        /// <summary>Paint thrown the way the strike goes. Near a wall or the floor it swings up instead of leaving the picture.</summary>
        static VfxPaintPart Thrown(VfxPaintPart p)
        {
            p.aimed = true;
            return Fit(p, VfxPaintPart.FitTo.Swing, 0.8f, Vector2.zero, 110f, 0.88f);
        }

        /// <summary>The first frames of the contact: a small star behind the fist, on a dark one for the stronger hits.</summary>
        internal static void Accent(GameObject root, float size, float until, float dark = 0f)
        {
            var star = Short(Part(root, "Star", Flat, new Vector3(0f, 0f, 0.4f), 0f, until, size));
            star.size = Curve((0f, 1.1f), (2f, 1f), (until, 0.6f));
            star.boil = 0;
            if (dark <= 0f) return;
            var core = Short(Part(root, "StarCore", Flat, new Vector3(0f, 0f, 0.5f), 0f, until + 2f, dark));
            core.ink = 1f;
            core.size = Curve((0f, 0.8f), (2f, 1f), (until + 2f, 0.9f));
            core.boil = 0;
        }

        /// <summary>A spiky blot of ink under the paint of the stronger hits, which it sets off from the backdrop.</summary>
        static void Ink(GameObject root, float scale, float from, float off0, float off1)
        {
            var p = Short(Part(root, "StarCore", Flat, new Vector3(0.3f * scale, 0f, 0.62f), from, off1, scale));
            p.name = "Ink";
            p.transform.localScale = new Vector3(scale * 1.25f, scale, scale);
            p.CaptureBase();
            p.aimed = true;
            p.ink = 1f;
            p.size = Curve((from, 0.75f), (from + 3f, 1f), (off1, 1.06f));
            p.erode = Curve((off0, 0f), (off1, 1f));
        }

        /// <summary>Straight wedges through the contact: the sign of a counter.</summary>
        static void Lines(GameObject root, float scale, float until)
        {
            var p = Short(Part(root, "HS_Lines", Flat, new Vector3(0f, 0f, 0.46f), 0f, until, scale));
            p.aimed = true;
            p.boil = 0;
            p.size = Curve((0f, 0.7f), (2f, 1f), (until, 1.12f));
            p.erode = Curve((until - 4f, 0f), (until, 1f));
        }

        // ------------------------------------------------------------------ hits

        public static GameObject Light()
        {
            var root = New(VfxIds.HitLight, 16f);
            root.GetComponent<VfxEffect>().OpenBetween(6f, 9f);
            Accent(root, 0.13f, 4f);
            Thrown(Moments(root, "HS_Flick", 0.66f, 0.5f, 9f, 15f, Along, 2f, 5f));
            return root;
        }

        public static GameObject Medium()
        {
            var root = New(VfxIds.HitMedium, 20f);
            root.GetComponent<VfxEffect>().OpenBetween(6f, 11f);
            Accent(root, 0.17f, 4f);
            Thrown(Moments(root, "HS_Splash", 0.72f, 0.5f, 11f, 18f, Along, 2f, 5f, 10f));
            return root;
        }

        public static GameObject Heavy()
        {
            var root = New(VfxIds.HitHeavy, 28f);
            root.GetComponent<VfxEffect>().OpenBetween(8f, 15f);
            Accent(root, 0.23f, 5f, 0.3f);
            Ink(root, 0.48f, 3f, 9f, 16f);
            Thrown(Moments(root, "HS_Splash", 1.02f, 0.5f, 15f, 25f, Along, 3f, 6f, 14f));
            return root;
        }

        public static GameObject Counter()
        {
            var root = New(VfxIds.HitCounter, 32f);
            root.GetComponent<VfxEffect>().OpenBetween(8f, 15f);
            Accent(root, 0.23f, 5f, 0.32f);
            Lines(root, 0.95f, 12f);
            Thrown(Moments(root, "HS_Splash", 0.86f, 0.5f, 15f, 25f, Along, 3f, 6f, 13f));
            Thrown(Moments(root, "HS_Streak", 1f, 0.42f, 20f, 31f, Along, 4f, 7f, 14f)).name = "Yellow";
            return root;
        }

        public static GameObject Punish()
        {
            var root = New(VfxIds.HitPunish, 52f);
            root.GetComponent<VfxEffect>().OpenBetween(8f, 20f);
            Accent(root, 0.27f, 5f, 0.38f);
            Lines(root, 1.15f, 14f);
            Ink(root, 0.6f, 3f, 12f, 20f);
            Thrown(Moments(root, "HS_Splash", 1.16f, 0.5f, 20f, 31f, Along, 3f, 6f, 13f));
            Thrown(Moments(root, "HS_Streak", 1.2f, 0.42f, 23f, 34f, Along, 4f, 7f, 15f)).name = "Yellow";
            // what lands on the floor stays a moment longer
            var blot = Part(root, "Blot", Splash, new Vector3(0.95f, 0.03f, 0.1f), 14f, 51f, 0.5f);
            Fit(blot, VfxPaintPart.FitTo.Floor, 0.7f);
            blot.breakUp = BreakUp;
            blot.hold = 4;
            blot.size = Curve((14f, 0.4f), (18f, 0.75f), (24f, 1f));
            blot.erode = Curve((38f, 0f), (50f, 1f));
            return root;
        }

        /// <summary>The first hit out of a Drive Rush: a heavy splash carrying the rush's yellow through the opponent.</summary>
        public static GameObject RushHit()
        {
            var root = New(VfxIds.DriveRushHit, 32f);
            root.GetComponent<VfxEffect>().OpenBetween(8f, 16f);
            Accent(root, 0.25f, 5f, 0.33f);
            Ink(root, 0.52f, 3f, 10f, 17f);
            Thrown(Moments(root, "HS_Splash", 1.1f, 0.5f, 16f, 27f, Along, 3f, 6f, 14f));
            Thrown(Moments(root, "HS_Streak", 0.95f, 0.42f, 19f, 31f, Along, 4f, 7f, 14f)).name = "Yellow";
            return root;
        }

        /// <summary>
        /// Yellow brush marks behind the fist of the attack that comes out of a rush. They lie along the way the fist or foot
        /// really takes (<see cref="VfxTrail"/>) and run on the move's own clock, where the contact is <see cref="EventPlayer.SmearContactFrame"/>, so it holds through the hit freeze.
        /// </summary>
        public static GameObject RushFist()
        {
            const float Contact = EventPlayer.SmearContactFrame;
            var root = New(VfxIds.DriveRushFist, Contact + 14f, loop: true, linger: 0.15f);
            var p = Stroke(root, "HS_FistSmear", 1f, Contact - 3f, Contact + 2f, Contact + 10f, 0.4f);
            p.stagger = 0.3f;
            p.breakUp = BreakUp;
            p.GetComponent<MeshRenderer>().sharedMaterial = StrikeTrailEffects.Bent(Brush, "Way");
            var trail = root.AddComponent<VfxTrail>();
            trail.onPath = new[] { p };
            trail.reach = 1.05f;
            trail.lead = 0.1f;
            trail.fitted = trail.oneWay = true;
            trail.from = Contact - 5f;
            trail.to = Contact + 4f;
            // right behind the arm or leg, in front of the body, and broader than the limb so that it shows on both sides
            trail.inFront = 1.2f;
            trail.keepBehind = -0.35f;
            trail.broad = 1.15f;
            trail.closer = 0.4f;
            trail.rise = trail.waver = 0f;
            trail.clearFrames = 0f;
            return root;
        }

        // ------------------------------------------------------------------ guard, throw, projectiles

        public static GameObject Block()
        {
            var root = New(VfxIds.Block, 15f);
            root.GetComponent<VfxEffect>().OpenBetween(5f, 8f);
            var p = Moments(root, "HS_Guard", 0.92f, 0.3f, 8f, 14f, Vector2.one, 0f, 4f);
            p.size = Curve((0f, 0.8f), (2f, 1f));
            return root;
        }

        /// <summary>One fighter's half of a throw break; the other fighter's stands back to back with it.</summary>
        public static GameObject ThrowBreak()
        {
            var root = New(VfxIds.ThrowTech, 22f);
            var p = Moments(root, "HS_Half", 0.72f, 0.5f, 9f, 18f, Tall, 1f, 4f, 11f);
            p.aimed = true;
            Accent(root, 0.18f, 4f);
            return root;
        }
    }
}
