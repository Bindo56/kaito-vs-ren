using UnityEngine;

namespace ConceptHaus.Fighting.View.Vfx
{
    /// <summary>
    /// How fast paint is redrawn in slow motion. What it does (opens, flies, breaks up) slows down with the fighters
    /// (<see cref="FightClock"/>), but a drawing that is held for two or three frames would then stand still for ten: the
    /// drawings change faster than the fight goes, so that the paint stays alive.
    /// </summary>
    public static class PaintPace
    {
        const float Alive = 0.35f;
        /// <summary>Pictures after which a drawing that stands still looks stuck.</summary>
        const float Longest = 9f;

        /// <summary>Drawings per second against full speed, when the fight runs at <paramref name="speed"/>.</summary>
        public static float Of(float speed) => Mathf.Lerp(Mathf.Clamp01(speed), 1f, Alive);

        /// <summary>Seconds that burning, boiling and flickering paint has gone on since the last picture.</summary>
        public static float Delta => Time.deltaTime * Of(FightClock.Speed);

        /// <summary>How much finer the steps in a frame of the fight are, 1 at full speed.</summary>
        public static float Finer(float speed) => Of(speed) / Mathf.Max(0.05f, speed);

        /// <summary>Frames of the fight for which a drawing is held that is held for <paramref name="frames"/> at full speed.</summary>
        public static int Hold(int frames, float speed) => Mathf.Clamp(Mathf.RoundToInt(frames / Finer(speed)), 1, Mathf.Max(1, Mathf.FloorToInt(Longest * speed)));
    }
}
