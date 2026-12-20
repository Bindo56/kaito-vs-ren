using UnityEngine;

namespace ConceptHaus.Fighting.View
{
    /// <summary>
    /// The pre-fight walk-in, as a timeline sampled by time: both fighters walk side by side out of the back of
    /// the stage towards the camera, a close-up on each with their profile, a low two-shot once they stop, then a
    /// VS flash that cuts to the fight. Pure presentation: it places the fighters and the camera, never the sim.
    /// </summary>
    public sealed class MatchIntro
    {
        public enum Shot { Wide, P1Close, P2Close, TwoShot, Versus, Done }

        // Shot boundaries in seconds.
        const float WideEnd = 2.0f, P1End = 3.4f, P2End = 4.8f, TwoShotEnd = 6.6f;
        /// <summary>When the camera cuts to the fight view and the fighters take their fight positions.</summary>
        public const float CutTime = 7.0f;
        public const float Length = 7.4f;

        // Walk-in path: from the back of the stage towards the camera, ending in front of the fight line.
        const float StartZ = 2.6f, StopZ = -0.6f, WalkEnd = 3.6f, HalfGap = 0.6f;
        /// <summary>Ground speed the walk-in clip was authored for (0.6 m a step, a step every 32 frames), so the feet stay planted.</summary>
        const float WalkInSpeed = 0.6f / (32f / 60f);

        public struct Placement
        {
            public Vector3 Feet;
            public float Yaw;
            /// <summary>Clip key to pose with, and the fallback when the set has no clip for it.</summary>
            public string Key, Fallback;
            public float Seconds;
        }

        public static Shot ShotAt(float t) =>
            t < WideEnd ? Shot.Wide : t < P1End ? Shot.P1Close : t < P2End ? Shot.P2Close :
            t < TwoShotEnd ? Shot.TwoShot : t < Length ? Shot.Versus : Shot.Done;

        /// <summary>Progress through the current shot, 0 to 1.</summary>
        public static float ShotProgress(float t)
        {
            switch (ShotAt(t))
            {
                case Shot.Wide: return t / WideEnd;
                case Shot.P1Close: return (t - WideEnd) / (P1End - WideEnd);
                case Shot.P2Close: return (t - P1End) / (P2End - P1End);
                case Shot.TwoShot: return (t - P2End) / (TwoShotEnd - P2End);
                case Shot.Versus: return (t - TwoShotEnd) / (Length - TwoShotEnd);
                default: return 1f;
            }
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
            float walked = Walked(t);
            p.Feet = new Vector3(x, 0f, StartZ - walked);
            p.Yaw = 180f; // facing the camera
            if (t < WalkEnd)
            {
                p.Key = FighterAnimationSet.Keys.WalkIn;
                p.Fallback = FighterAnimationSet.Keys.WalkForward;
                p.Seconds = walked / WalkInSpeed;
            }
            else
            {
                // Stopped: the entrance clip plays from here, the idle until there is one. The two turn in slightly.
                p.Key = FighterAnimationSet.Keys.Intro;
                p.Fallback = FighterAnimationSet.Keys.Idle;
                p.Seconds = t - WalkEnd;
                p.Yaw += Mathf.Lerp(0f, player == 1 ? -12f : 12f, Smooth((t - WalkEnd) / 0.8f));
            }
            return true;
        }

        /// <summary>The camera at time t; false from the cut on, when the fight camera frames the fighters again.</summary>
        public static bool Camera(float t, out Vector3 position, out Quaternion rotation)
        {
            position = default;
            rotation = Quaternion.identity;
            if (t >= CutTime) return false;
            float z = StartZ - Walked(t);
            float k = ShotProgress(t);
            Vector3 look;
            switch (ShotAt(t))
            {
                case Shot.Wide:
                    // Low and ahead of the pair, backing off as they come.
                    look = new Vector3(0f, 1.05f, z);
                    position = new Vector3(0.3f, 0.5f, z - Mathf.Lerp(4.6f, 4.0f, k));
                    break;
                case Shot.P1Close:
                case Shot.P2Close:
                {
                    float side = ShotAt(t) == Shot.P1Close ? -1f : 1f;
                    var head = new Vector3(side * HalfGap, 1.52f, z);
                    look = head + new Vector3(-side * 0.12f, -0.06f, 0f);
                    position = head + new Vector3(side * Mathf.Lerp(0.55f, 0.4f, k), Mathf.Lerp(-0.12f, -0.02f, k), -Mathf.Lerp(1.35f, 1.15f, k));
                    break;
                }
                default:
                    // Low two-shot, pushing in slowly; held through the VS flash.
                    float push = Smooth(ShotAt(t) == Shot.TwoShot ? k : 1f);
                    look = new Vector3(0f, 1.3f, StopZ);
                    position = new Vector3(0f, Mathf.Lerp(0.42f, 0.55f, push), StopZ - Mathf.Lerp(3.0f, 2.5f, push));
                    break;
            }
            rotation = Quaternion.LookRotation(look - position);
            return true;
        }

        /// <summary>Distance walked by time t, slowing to a stop at the end of the walk.</summary>
        static float Walked(float t)
        {
            float u = Mathf.Clamp01(t / WalkEnd);
            // Constant pace for most of the walk, easing out over the last part.
            const float easeFrom = 0.75f;
            float total = StartZ - StopZ;
            float pace = total / (easeFrom + (1f - easeFrom) * 0.5f); // distance per unit u at full pace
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
