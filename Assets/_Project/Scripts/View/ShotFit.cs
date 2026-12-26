using System.Collections.Generic;
using UnityEngine;

namespace ConceptHaus.Fighting.View
{
    /// <summary>
    /// The shot of a wind-up belongs to the attacker. The opponent is either in it with head and shoulders or not in it with
    /// the head at all; from some ranges the edge of the picture would run through the face. Then the camera stands further
    /// back or looks higher until the opponent is in, or looks aside until the head is out, whichever is less.
    /// </summary>
    public readonly struct ShotFit
    {
        /// <summary>How far from the middle of the picture (0) to its edge (1) head and shoulders may reach, the top of the head, and where a head is out.</summary>
        public const float Side = 0.93f, Top = 0.9f, Out = 1.06f;
        /// <summary>Most the camera stands further back, looks higher and looks aside, in metres.</summary>
        public const float MostBack = 1f, MostRise = 0.4f, MostAside = 0.8f;
        /// <summary>A metre aside moves the attacker out of the middle, which counts for more than a metre back.</summary>
        const float AsideCounts = 1.6f;

        /// <summary>Metres further back, higher, and in world X that the camera looks aside.</summary>
        public readonly float Back, Rise, Aside;

        ShotFit(float back, float rise, float aside) { Back = back; Rise = rise; Aside = aside; }

        /// <param name="opponent">Outer points of the head, then both shoulders (<see cref="FighterView.HeadAndShoulders"/>).</param>
        /// <param name="facing">Of the attacker.</param>
        public static ShotFit For(in HitShot shot, Vector3 middle, float side, int facing, List<Vector3> opponent, float aspect)
        {
            See(shot, middle, side, opponent, aspect, default, out bool whole, out bool gone);
            if (whole || gone) return default;
            ShotFit best = default;
            float least = float.MaxValue;
            for (int b = 0; b <= 10; b++)
            for (int r = 0; r <= 8; r++)
            {
                var fit = new ShotFit(MostBack * b / 10f, MostRise * r / 8f, 0f);
                if (fit.Back + fit.Rise >= least) break;
                See(shot, middle, side, opponent, aspect, fit, out whole, out _);
                if (!whole) continue;
                best = fit;
                least = fit.Back + fit.Rise;
            }
            for (int a = 1; a <= 16; a++)
            {
                float aside = MostAside * a / 16f;
                if (aside * AsideCounts >= least) break;
                var fit = new ShotFit(0f, 0f, -facing * aside);
                See(shot, middle, side, opponent, aspect, fit, out _, out gone);
                if (gone) return fit;
            }
            return best;
        }

        /// <summary>Whether head and shoulders are in the picture, or the head out of it, for as long as the shot moves.</summary>
        static void See(in HitShot shot, Vector3 middle, float side, List<Vector3> points, float aspect, in ShotFit fit, out bool whole, out bool gone)
        {
            float left = float.MaxValue, right = float.MinValue, headLeft = left, headRight = right, top = right, bottom = left;
            for (int step = 0; step <= 2; step++)
            {
                HitShotCamera.Place(shot, middle, side, step * 0.5f, out var eye, out var turn, out float lens, fit);
                var back = Quaternion.Inverse(turn);
                float tan = Mathf.Tan(lens * 0.5f * Mathf.Deg2Rad);
                for (int i = 0; i < points.Count; i++)
                {
                    Vector3 seen = back * (points[i] - eye);
                    float x = seen.x / (seen.z * tan * aspect), y = seen.y / (seen.z * tan);
                    left = Mathf.Min(left, x);
                    right = Mathf.Max(right, x);
                    bottom = Mathf.Min(bottom, y);
                    if (i >= points.Count - 2) continue; // the shoulders
                    headLeft = Mathf.Min(headLeft, x);
                    headRight = Mathf.Max(headRight, x);
                    top = Mathf.Max(top, y);
                }
            }
            whole = left >= -Side && right <= Side && top <= Top && bottom >= -Top;
            gone = headLeft >= Out || headRight <= -Out || bottom >= Out;
        }
    }
}
