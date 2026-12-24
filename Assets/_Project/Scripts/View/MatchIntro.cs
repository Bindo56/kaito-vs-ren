using UnityEngine;

namespace ConceptHaus.Fighting.View
{
    /// <summary>
    /// The match entrance, as a timeline sampled by time: both fighters walk side by side out of the back of the stage
    /// towards the camera, a close-up on each while they do what they are known for, then a low two-shot in which they
    /// call each other out, meet fists and drop into the guard, and a VS flash that cuts to the fight. Pure presentation:
    /// it places the fighters and the camera, never the sim.
    /// The clips are made on this clock (ArtSource/Blender/anim/clips_entrance.py): change the times in both places.
    /// </summary>
    public sealed class MatchIntro
    {
        public enum Shot { Wide, P1Close, P2Close, TwoShot, Versus, Done }

        const float Fps = 60f;
        // Shot boundaries in seconds. The first close-up is long enough for the headband, the second for the hair.
        const float WideEnd = 1.95f, FirstCloseEnd = 4.75f, SecondCloseEnd = 6.8f, TwoShotEnd = 10.1f;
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
        public static readonly Vector3 BumpPoint = new Vector3(0f, 1.32f, StopZ - 0.24f);

        public struct Placement
        {
            public Vector3 Feet;
            public float Yaw;
            /// <summary>Clip key to pose with, and the fallback when the set has no clip for it.</summary>
            public string Key, Fallback;
            public float Seconds;
        }

        /// <summary>
        /// The shot at time t. The second player's close-up comes first when <paramref name="p2First"/>: the gestures belong
        /// to the characters, whichever side they are on.
        /// </summary>
        public static Shot ShotAt(float t, bool p2First = false) =>
            t < WideEnd ? Shot.Wide :
            t < FirstCloseEnd ? (p2First ? Shot.P2Close : Shot.P1Close) :
            t < SecondCloseEnd ? (p2First ? Shot.P1Close : Shot.P2Close) :
            t < TwoShotEnd ? Shot.TwoShot : t < Length ? Shot.Versus : Shot.Done;

        /// <summary>Progress through the current shot, 0 to 1.</summary>
        public static float ShotProgress(float t)
        {
            if (t < WideEnd) return t / WideEnd;
            if (t < FirstCloseEnd) return (t - WideEnd) / (FirstCloseEnd - WideEnd);
            if (t < SecondCloseEnd) return (t - FirstCloseEnd) / (SecondCloseEnd - FirstCloseEnd);
            if (t < TwoShotEnd) return (t - SecondCloseEnd) / (TwoShotEnd - SecondCloseEnd);
            return t < Length ? (t - TwoShotEnd) / (Length - TwoShotEnd) : 1f;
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

        /// <summary>The camera at time t; false from the cut on, when the fight camera frames the fighters again.</summary>
        public static bool Camera(float t, bool p2First, out Vector3 position, out Quaternion rotation)
        {
            position = default;
            rotation = Quaternion.identity;
            if (t >= CutTime) return false;
            float z = StopZ + WalkDistance - Walked(t);
            float k = ShotProgress(t);
            Vector3 look;
            var shot = ShotAt(t, p2First);
            switch (shot)
            {
                case Shot.Wide:
                    // Low and ahead of the pair, backing off as they come.
                    look = new Vector3(0f, 1.05f, z);
                    position = new Vector3(0.3f, 0.5f, z - Mathf.Lerp(4.6f, 4.0f, k));
                    break;
                case Shot.P1Close:
                case Shot.P2Close:
                {
                    float side = shot == Shot.P1Close ? -1f : 1f;
                    bool first = t < FirstCloseEnd;
                    // Room for the elbows, then a slow push in; from a little below for the second one, who plays to the camera.
                    var head = new Vector3(side * HalfGap, 1.62f, z);
                    look = head + new Vector3(-side * 0.16f, first ? -0.08f : -0.02f, 0f);
                    position = head + new Vector3(side * Mathf.Lerp(0.5f, 0.3f, k), first ? Mathf.Lerp(-0.12f, 0f, k) : Mathf.Lerp(-0.34f, -0.26f, k),
                        -Mathf.Lerp(first ? 1.85f : 1.75f, first ? 1.5f : 1.55f, Smooth(k)));
                    break;
                }
                default:
                    // Low two-shot, pushing in until the fists meet; the knock shakes it, then it falls back for the guards.
                    float push = Smooth((t - SecondCloseEnd) / (BumpTime - SecondCloseEnd));
                    float back = Smooth((t - BumpTime - 0.25f) / 0.9f);
                    look = new Vector3(0f, Mathf.Lerp(1.34f, 1.30f, back), StopZ);
                    position = new Vector3(0f, Mathf.Lerp(0.55f, 0.95f, push) - 0.35f * back, StopZ - Mathf.Lerp(3.0f, 2.45f, push) - 0.35f * back);
                    float since = t - BumpTime;
                    if (since >= 0f && since < 0.4f)
                    {
                        float fade = (1f - since / 0.4f) * (1f - since / 0.4f);
                        position += new Vector3(Mathf.Sin(since * 95f) * 0.018f, Mathf.Cos(since * 120f) * 0.026f, 0.10f * fade) * fade;
                    }
                    break;
            }
            rotation = Quaternion.LookRotation(look - position);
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
