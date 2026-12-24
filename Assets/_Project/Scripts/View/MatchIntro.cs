using UnityEngine;

namespace ConceptHaus.Fighting.View
{
    /// <summary>
    /// The match entrance, as a timeline sampled by time: both fighters walk side by side out of the back of the stage
    /// towards the camera, a close-up on each while they do what they are known for, then they call each other out, meet
    /// fists and drop into the guard, cut from all sides, and a VS flash that cuts to the fight. Pure presentation:
    /// it places the fighters and the camera, never the sim.
    /// The clips are made on this clock (ArtSource/Blender/anim/clips_entrance.py): change the times in both places.
    /// </summary>
    public sealed class MatchIntro
    {
        public enum Shot { Feet, Walk, P1Close, P2Close, CallOut, Salute, Behind, Fists, Crane, Versus, Done }

        const float Fps = 60f;
        /// <summary>When the camera cuts to the fight view and the fighters take their fight positions.</summary>
        public const float CutTime = 654f / Fps;
        public const float Length = CutTime + 0.4f;
        /// <summary>When the two fists meet.</summary>
        public const float BumpTime = 536f / Fps;
        /// <summary>When the walk-in clip hands over to the entrance clip, both standing.</summary>
        public const float SplitTime = 200f / Fps;

        /// <summary>When each shot ends, in seconds, in the order of <see cref="Shot"/>. The first close-up is long enough for the headband, the second for the hair.</summary>
        static readonly float[] Ends =
        {
            1.05f, 2.10f,          // feet, low walk
            4.65f, 6.60f,          // the close-ups
            7.62f, 8.25f, 8.78f,   // Ren beckons, Kaito salutes, both from behind
            9.32f, 9.95f, Length,  // fists, crane, guards and VS
        };

        // Walk-in path: from the back of the stage towards the camera, ending in front of the fight line. The distance is that
        // of the clip's footsteps on the fighters' own legs, so a planted foot stays where it is.
        const float StopZ = -0.6f, WalkEnd = 192f / Fps, WalkDistance = 2.55f * LegScale;
        /// <summary>The fighters' legs against those of the rig the clips are made on.</summary>
        const float LegScale = 1.05f;
        /// <summary>Half the distance between the two, set so that the fists touch.</summary>
        public const float HalfGap = 0.68f;
        /// <summary>Where the fists meet.</summary>
        public static readonly Vector3 BumpPoint = new Vector3(0f, 1.26f, StopZ - 0.23f);

        public struct Placement
        {
            public Vector3 Feet;
            public float Yaw;
            /// <summary>Clip key to pose with, and the fallback when the set has no clip for it.</summary>
            public string Key, Fallback;
            public float Seconds;
        }

        static int Index(float t)
        {
            int i = 0;
            while (i < Ends.Length && t >= Ends[i]) i++;
            return i;
        }

        /// <summary>
        /// The shot at time t. The second player's close-up comes first when <paramref name="p2First"/>: the gestures belong
        /// to the characters, whichever side they are on.
        /// </summary>
        public static Shot ShotAt(float t, bool p2First = false)
        {
            var shot = (Shot)Index(t);
            if (p2First && (shot == Shot.P1Close || shot == Shot.P2Close)) return shot == Shot.P1Close ? Shot.P2Close : Shot.P1Close;
            return shot;
        }

        /// <summary>Progress through the current shot, 0 to 1.</summary>
        public static float ShotProgress(float t)
        {
            int i = Index(t);
            if (i == Ends.Length) return 1f;
            float from = i == 0 ? 0f : Ends[i - 1];
            return Mathf.Clamp01((t - from) / (Ends[i] - from));
        }

        /// <summary>
        /// Where fighter <paramref name="player"/> (1 or 2) stands and how it is posed at time t. False from the cut
        /// on, when the sim places the fighters again.
        /// </summary>
        public static bool Fighter(float t, int player, out Placement p)
        {
            p = default;
            if (t >= CutTime) return false;
            float x = player == 1 ? -HalfGap : HalfGap;
            p.Feet = new Vector3(x, 0f, StopZ + WalkDistance - Walked(t));
            // Facing the camera; the two turn in slightly while they step into the guard.
            p.Yaw = 180f + (player == 1 ? -12f : 12f) * Smooth((t - 9.4f) / 0.5f);
            if (t < SplitTime)
            {
                p.Key = FighterAnimationSet.Keys.WalkIn;
                p.Fallback = FighterAnimationSet.Keys.WalkForward;
                p.Seconds = t;
            }
            else
            {
                p.Key = FighterAnimationSet.Keys.Intro;
                p.Fallback = FighterAnimationSet.Keys.Idle;
                p.Seconds = t - SplitTime;
            }
            return true;
        }

        /// <summary>One end of a camera move: where it stands, what it looks at, its lens (vertical field of view) and tilt, in degrees.</summary>
        readonly struct Eye
        {
            public readonly Vector3 From, At;
            public readonly float Lens, Roll;
            public Eye(float x, float y, float z, float atX, float atY, float atZ, float lens, float roll = 0f)
            {
                From = new Vector3(x, y, z);
                At = new Vector3(atX, atY, atZ);
                Lens = lens;
                Roll = roll;
            }
        }

        // Start and end of every shot, for Kaito on the left; mirrored when he is on the right. Depth counts from the pair, so
        // that the camera goes along with the walk.
        static readonly Eye[,] Moves =
        {
            { new Eye(-1.17f, 0.13f, -1.20f, -0.50f, 0.17f, -0.19f, 37f), new Eye(-1.10f, 0.16f, -1.17f, -0.45f, 0.20f, -0.19f, 37f) },            // Feet
            { new Eye(0.16f, 0.15f, -2.10f, 0f, 0.90f, 0f, 57f), new Eye(0.10f, 0.15f, -1.80f, 0f, 0.93f, 0f, 59f) },                              // Walk
            { new Eye(-1.18f, 1.50f, -1.85f, -0.84f, 1.54f, 0f, 40f), new Eye(-0.98f, 1.62f, -1.50f, -0.84f, 1.54f, 0f, 40f) },                    // Kaito's close-up
            { new Eye(1.18f, 1.28f, -1.75f, 0.84f, 1.60f, 0f, 40f), new Eye(0.98f, 1.36f, -1.55f, 0.84f, 1.60f, 0f, 40f) },                        // Ren's close-up
            { new Eye(-1.66f, 1.69f, -1.32f, 0.61f, 1.35f, 0.75f, 27f), new Eye(-1.58f, 1.68f, -1.25f, 0.61f, 1.35f, 0.75f, 25.5f) },              // CallOut
            { new Eye(1.40f, 1.69f, -1.65f, -0.73f, 1.35f, 0.56f, 29f), new Eye(1.32f, 1.68f, -1.58f, -0.73f, 1.33f, 0.56f, 27.5f) },              // Salute
            { new Eye(0f, 0.28f, 2.55f, 0f, 0.91f, -0.10f, 48f), new Eye(0f, 0.32f, 2.35f, 0f, 0.93f, -0.10f, 48f) },                              // Behind
            { new Eye(0f, 1.20f, -2.05f, 0f, 1.26f, -0.23f, 19f), new Eye(0f, 1.21f, -1.90f, 0f, 1.26f, -0.23f, 17f) },                           // Fists
            { new Eye(-0.80f, 3.75f, -2.40f, 0f, 0.95f, 0.15f, 34f, -8f), new Eye(-0.95f, 4.15f, -2.60f, 0f, 0.92f, 0.15f, 34f, -5f) },           // Crane
            { new Eye(1.58f, 1.62f, -1.98f, 0.12f, 1.18f, -0.15f, 36f), new Eye(1.47f, 1.59f, -1.87f, 0.12f, 1.18f, -0.15f, 34.5f) },             // Versus
        };

        /// <summary>The camera at time t, with its vertical field of view; false from the cut on, when the fight camera frames the fighters again.</summary>
        public static bool Camera(float t, bool p2First, out Vector3 position, out Quaternion rotation, out float lens)
        {
            position = default;
            rotation = Quaternion.identity;
            lens = 0f;
            if (t >= CutTime) return false;
            int i = Index(t);
            // A slow move through each shot, already going at its first picture.
            float k = Mathf.Lerp(ShotProgress(t), Smooth(ShotProgress(t)), 0.4f);
            Eye a = Moves[i, 0], b = Moves[i, 1];
            float z = StopZ + WalkDistance - Walked(t);
            position = Vector3.Lerp(a.From, b.From, k);
            Vector3 look = Vector3.Lerp(a.At, b.At, k);
            float roll = Mathf.Lerp(a.Roll, b.Roll, k);
            lens = Mathf.Lerp(a.Lens, b.Lens, k);

            // Held by hand, barely: less through a long lens, where a small turn moves the picture more.
            float hand = lens / 40f;
            look += new Vector3(0.010f * Mathf.Sin(t * 1.9f + i), 0.008f * Mathf.Sin(t * 2.6f + 2f * i), 0f) * hand;
            float since = t - BumpTime;
            if (since >= 0f && since < 0.4f)
            {
                // the knock of the fists
                float fade = (1f - since / 0.4f) * (1f - since / 0.4f);
                var knock = new Vector3(Mathf.Sin(since * 95f) * 0.012f, Mathf.Cos(since * 120f) * 0.018f, 0f) * fade;
                position += knock;
                look += knock * 0.5f;
            }
            if (p2First)
            {
                position.x = -position.x;
                look.x = -look.x;
                roll = -roll;
            }
            position.z += z;
            look.z += z;
            rotation = Quaternion.LookRotation(look - position) * Quaternion.Euler(0f, 0f, roll);
            return true;
        }

        /// <summary>Distance walked by time t, slowing to a stop at the end of the walk; the clip's steps follow the same curve.</summary>
        public static float Walked(float t)
        {
            float u = Mathf.Clamp01(t / WalkEnd);
            // Constant pace for most of the walk, easing out over the last part.
            const float easeFrom = 0.75f;
            const float pace = WalkDistance / (easeFrom + (1f - easeFrom) * 0.5f); // distance per unit u at full pace
            if (u <= easeFrom) return pace * u;
            float e = (u - easeFrom) / (1f - easeFrom);
            return pace * (easeFrom + (1f - easeFrom) * (e - 0.5f * e * e));
        }

        static float Smooth(float x)
        {
            x = Mathf.Clamp01(x);
            return x * x * (3f - 2f * x);
        }
    }
}
