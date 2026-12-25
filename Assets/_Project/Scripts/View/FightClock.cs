using ConceptHaus.Fighting.Sim;
using UnityEngine;

namespace ConceptHaus.Fighting.View
{
    /// <summary>
    /// How fast the fight on screen is running. Everything that belongs to it, such as paint, dust, cloth, hair and numbers,
    /// takes its time from here instead of from <see cref="Time"/>, so that it slows down with the fighters. Written once
    /// per picture from the state of the simulation; outside a fight it is simply the time.
    /// </summary>
    public static class FightClock
    {
        static float _lag;

        /// <summary>1 at full speed, less in slow motion. A hit pause does not change it: what stops there is told so by itself.</summary>
        public static float Speed { get; private set; } = 1f;
        /// <summary>How many fight frames the picture is behind the state, 0 to 1: in slow motion it is on its way there.</summary>
        public static float Behind { get; private set; }
        /// <summary>Seconds the fight has gone on since the last picture.</summary>
        public static float Delta => Time.deltaTime * Speed;
        /// <summary>Like Time.time, but slower in slow motion.</summary>
        public static float Now => Time.time - _lag;

        /// <summary>Called once per picture.</summary>
        public static void Follow(in GameState s) => Set(SpeedOf(s), Paused(s) ? 0f : 1f - s.Slow.Between);

        /// <summary>Menus and staged scenes run at full speed.</summary>
        public static void Reset() => Set(1f, 0f);

        static void Set(float speed, float behind)
        {
            Speed = speed;
            Behind = behind;
            if (speed < 1f) _lag += Time.deltaTime * (1f - speed);
        }

        public static bool Paused(in GameState s) => s.P1.Hitstop > 0 || s.P2.Hitstop > 0;
        public static float SpeedOf(in GameState s) => s.Slow.Active && !Paused(s) ? s.Slow.Speed / 100f : 1f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Clear() { _lag = 0f; Speed = 1f; Behind = 0f; }
    }
}
