using ConceptHaus.Fighting.View.Vfx;
using UnityEngine;
using static ConceptHaus.Fighting.Editor.Vfx.DriveImpactEffects;
using static ConceptHaus.Fighting.Editor.Vfx.VfxKit;

namespace ConceptHaus.Fighting.Editor.Vfx
{
    /// <summary>
    /// The Drive Rush in the Drive Impact's graffiti paint (meshes: ArtSource/Blender/vfx/drive_rush.py). The trail hangs on
    /// the runner's back and follows the rush's own frames; the ink cloud and the kick-off stay where the rush began.
    /// Timed in 60 fps frames: a rush moves for 30 of its 45 and can turn into an attack from frame 9 or 10.
    /// </summary>
    static class DriveRushEffects
    {
        static readonly Vector2 Back = new Vector2(0.15f, 1f);

        public static GameObject Trail()
        {
            var root = New(VfxIds.DriveRush, 46f, loop: true, linger: 0.2f);

            // four bands streaming off the back, wiped away from the body outwards as the run slows down
            var trail = Stroke(root, "DR_Trail", 4f, 11f, 28f, 38f, 0.4f);
            trail.hold = 3;
            Pin(trail, Back);

            // thin strokes that cross in front once, early, and are gone before an attack can come out
            var wraps = Stroke(root, "DR_Wraps", 1f, 7f, 8f, 15f);
            wraps.stagger = 0.4f;

            // paint knocked loose by the sprint, over the place where the bands leave the back
            var splat = Part(root, "DR_Splat", Splash, new Vector3(0.1f, 1f, 0.3f), 8f, 25f, 0.75f);
            splat.size = Curve((8f, 0.5f), (10f, 0.85f), (14f, 1f));
            splat.erode = Curve((16f, 0f), (24f, 1f));
            Pin(splat, new Vector2(0.1f, 1f));
            return root;
        }

        public static GameObject Kick()
        {
            var root = New(VfxIds.DriveRushKick, 24f);
            var cloud = Part(root, "DR_Cloud", Flat, new Vector3(0.3f, 1.12f, 0.8f), 0f, 20f);
            cloud.ink = 0.8f;
            cloud.size = Curve((0f, 0.65f), (2f, 0.95f), (6f, 1.05f));
            cloud.erode = Curve((8f, 0f), (18f, 1f));
            Pin(cloud, new Vector2(0.3f, 1.12f));
            Stroke(root, "DR_Kick", 0f, 5f, 7f, 16f);
            LightFlash(root, new Vector3(-0.3f, 1.1f, -0.6f), Color.white, 2.5f, 0.5f, 0.15f);
            return root;
        }
    }
}
