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
        public enum Shot { Feet, Walk, P1Close, P2Close, CallOut, Salute, Behind, Silhouette, Crane, Versus, Done }

        const float Fps = 60f;
        /// <summary>When the camera cuts to the fight view and the fighters take their fight positions.</summary>
        public const float CutTime = 654f / Fps;
        public const float Length = CutTime + 0.4f;
        /// <summary>When the two fists meet.</summary>
        public const float BumpTime = 536f / Fps;
        /// <summary>When the walk-in clip hands over to the entrance clip, both standing.</summary>
        public const float SplitTime = 200f / Fps;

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
            while (i < Cuts.Length && t >= Cuts[i].End) i++;
            return i;
        }

        /// <summary>
        /// The shot at time t. The second player's close-up comes first when <paramref name="p2First"/>: the gestures belong
        /// to the characters, whichever side they are on.
        /// </summary>
        public static Shot ShotAt(float t, bool p2First = false)
        {
            int i = Index(t);
            if (i == Cuts.Length) return Shot.Done;
            var shot = Cuts[i].Shot;
            if (p2First && (shot == Shot.P1Close || shot == Shot.P2Close)) return shot == Shot.P1Close ? Shot.P2Close : Shot.P1Close;
            return shot;
        }

        /// <summary>Progress through the current shot, 0 to 1; cuts within one close-up count as one shot.</summary>
        public static float ShotProgress(float t)
        {
            int i = Index(t);
            if (i == Cuts.Length) return 1f;
            int first = i, last = i;
            while (first > 0 && Cuts[first - 1].Shot == Cuts[i].Shot) first--;
            while (last < Cuts.Length - 1 && Cuts[last + 1].Shot == Cuts[i].Shot) last++;
            return Share(t, first, last);
        }

        static float Share(float t, int first, int last)
        {
            float from = first == 0 ? 0f : Cuts[first - 1].End;
            return Mathf.Clamp01((t - from) / (Cuts[last].End - from));
        }

        /// <summary>True in the shots that look out past the stage wall, which need a backdrop and light of their own.</summary>
        public static bool Backlit(float t)
        {
            int i = Index(t);
            return t < CutTime && i < Cuts.Length && Cuts[i].Backlit;
        }

        /// <summary>True in the far shot of the fist bump, where the fighters are two dark shapes before a glow.</summary>
        public static bool Silhouette(float t) => ShotAt(t) == Shot.Silhouette;

        /// <summary>How far Kaito steps out of the picture in Ren's close-up, where only his arm would show behind the card.</summary>
        const float StepAside = 0.5f;

        /// <summary>
        /// Where fighter <paramref name="player"/> (1 or 2) stands and how it is posed at time t. False from the cut
        /// on, when the sim places the fighters again. <paramref name="p2First"/>: as in <see cref="ShotAt"/>.
        /// </summary>
        public static bool Fighter(float t, int player, out Placement p, bool p2First = false)
        {
            p = default;
            if (t >= CutTime) return false;
            float x = player == 1 ? -HalfGap : HalfGap;
            if (ShotAt(t) == Shot.P2Close && player == (p2First ? 2 : 1)) x += player == 1 ? -StepAside : StepAside;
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

        /// <summary>One cut: the shot it belongs to, when it ends in seconds, and the two ends of its move.</summary>
        readonly struct Cut
        {
            public readonly Shot Shot;
            public readonly float End;
            public readonly Eye From, To;
            public readonly bool Backlit;
            /// <summary>How far to the side the camera looks along with a head that sways over once and back, in metres.</summary>
            public readonly float Sway;
            public Cut(Shot shot, float end, Eye from, Eye to, bool backlit = false, float sway = 0f) { Shot = shot; End = end; From = from; To = to; Backlit = backlit; Sway = sway; }
        }

        // Every cut, for Kaito on the left; mirrored when he is on the right. Depth counts from the pair, so that the camera goes along
        // with the walk. The first close-up is long enough for the headband, the second for the hair.
        static readonly Cut[] Cuts =
        {
            new Cut(Shot.Feet,    1.05f,  new Eye(-1.17f, 0.13f, -1.20f, -0.50f, 0.17f, -0.19f, 37f), new Eye(-1.10f, 0.16f, -1.17f, -0.45f, 0.20f, -0.19f, 37f)),
            new Cut(Shot.Walk,    2.10f,  new Eye(0.16f, 0.15f, -2.55f, 0f, 0.86f, 0f, 58f), new Eye(0.10f, 0.15f, -2.20f, 0f, 0.86f, 0f, 63f)),
            new Cut(Shot.P1Close, 3.20f,  new Eye(-0.68f, 1.60f, -1.88f, -0.690f, 1.690f, 0.02f, 6.4f), new Eye(-0.67f, 1.60f, -1.88f, -0.640f, 1.712f, 0.02f, 4.5f), sway: 0.062f),       // Kaito's eyes
            new Cut(Shot.P1Close, 4.65f,  new Eye(-0.12f, 2.02f, 1.52f, -0.79f, 1.55f, 0.04f, 36f), new Eye(0f, 2.05f, 1.40f, -0.79f, 1.55f, 0.04f, 34f), backlit: true),     // he pulls the headband tight
            new Cut(Shot.P2Close, 6.60f,  new Eye(0.98f, 2.30f, -1.26f, 0.67f, 1.54f, 0.09f, 35f), new Eye(1.08f, 2.32f, -1.12f, 0.64f, 1.56f, 0.09f, 34f)),                  // Ren looks up
            new Cut(Shot.CallOut, 7.70f,  new Eye(-1.66f, 1.69f, -1.32f, 0.56f, 1.30f, 0.75f, 27.5f), new Eye(-1.58f, 1.68f, -1.25f, 0.56f, 1.30f, 0.75f, 26.5f)),               // Ren beckons
            new Cut(Shot.Salute,  8.25f,  new Eye(1.40f, 1.69f, -1.65f, -0.70f, 1.35f, 0.56f, 29f), new Eye(1.36f, 1.69f, -1.61f, -0.66f, 1.34f, 0.56f, 28.5f)),               // Kaito salutes
            new Cut(Shot.Behind,  8.74f,  new Eye(0f, 0.28f, 2.95f, 0f, 0.88f, -0.10f, 50f), new Eye(0f, 0.32f, 2.75f, 0f, 0.88f, -0.10f, 51f), backlit: true),
            new Cut(Shot.Silhouette, 9.24f, new Eye(-0.15f, 1.70f, -10.40f, 0f, 2.35f, 0f, 40f), new Eye(0.15f, 1.75f, -9.80f, 0f, 2.32f, 0f, 40f)),                         // the fists meet, too far away to see them
            new Cut(Shot.Crane,   9.95f,  new Eye(-0.80f, 3.75f, -2.40f, 0f, 0.90f, 0.10f, 41f, -8f), new Eye(-0.95f, 4.10f, -2.60f, -0.06f, 0.80f, 0.02f, 41f, -5f)),
            new Cut(Shot.Versus,  Length, new Eye(1.58f, 1.62f, -1.98f, 0.12f, 1.18f, -0.15f, 36f), new Eye(1.47f, 1.59f, -1.87f, 0.12f, 1.18f, -0.15f, 34.5f)),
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
            float share = Share(t, i, i), k = Mathf.Lerp(share, Smooth(share), 0.4f);
            Eye a = Cuts[i].From, b = Cuts[i].To;
            float z = StopZ + WalkDistance - Walked(t);
            position = Vector3.Lerp(a.From, b.From, k);
            Vector3 look = Vector3.Lerp(a.At, b.At, k);
            look.x += Cuts[i].Sway * Mathf.Sin(share * Mathf.PI);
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
