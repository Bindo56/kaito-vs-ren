using System;
using UnityEngine;

namespace ConceptHaus.Fighting.Game
{
    /// <summary>
    /// One reel of the fighter slot machine: how far it has rolled, counted in pictures. It idles slowly until it is
    /// spun, then brakes and stops on the fighter that was drawn for it. No scene objects, so it can be tested alone.
    /// </summary>
    public sealed class SlotReel
    {
        const float IdleSpeed = 1.1f;

        readonly int _count;
        float _from, _to, _seconds, _time;
        bool _idle = true;

        public SlotReel(int count) => _count = Mathf.Max(1, count);

        /// <summary>Pictures rolled past since the start.</summary>
        public float Position { get; private set; }
        public bool Spinning { get; private set; }

        /// <summary>The fighter in the window once the reel stands still.</summary>
        public int Landed => At(Mathf.RoundToInt(Position));

        /// <summary>The fighter on the picture with this number.</summary>
        public int At(int picture) => ((picture % _count) + _count) % _count;

        /// <summary>Rolls at least this many whole turns and stops on the fighter.</summary>
        public void Spin(int fighter, int turns, float seconds)
        {
            _idle = false;
            _from = Position;
            int first = Mathf.CeilToInt(Position) + turns * _count;
            _to = first + At(fighter - first);
            _seconds = Mathf.Max(0.01f, seconds);
            _time = 0f;
            Spinning = true;
        }

        /// <summary>Stands on a fighter at once.</summary>
        public void Put(int fighter)
        {
            _idle = false;
            Spinning = false;
            Position = At(fighter);
        }

        public void Step(float seconds)
        {
            if (_idle) Position += IdleSpeed * seconds;
            if (!Spinning) return;
            _time += seconds;
            float t = Mathf.Clamp01(_time / _seconds);
            // full speed, a long brake, and a small knock past the stop and back
            float left = 1f - t;
            Position = Mathf.Lerp(_from, _to, 1f - left * left * left) + 0.09f * Mathf.Sin(Mathf.InverseLerp(0.8f, 1f, t) * Mathf.PI);
            if (t < 1f) return;
            Position = _to;
            Spinning = false;
        }

        /// <summary>Draws a fighter for each player, never the same one twice while there are enough of them.</summary>
        /// <param name="below">A random whole number from 0 to below its argument.</param>
        public static (int first, int second) Draw(int count, Func<int, int> below)
        {
            if (count < 2) return (0, 0);
            int first = below(count);
            return (first, (first + 1 + below(count - 1)) % count);
        }
    }
}
