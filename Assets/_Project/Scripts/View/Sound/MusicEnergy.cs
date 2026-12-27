using System;

namespace ConceptHaus.Fighting.View.Sound
{
    /// <summary>
    /// How excited the music is. Blows, specials and effects push it up, quiet seconds let it sink to a floor that the state of the
    /// match sets, and a super makes the music step back for a moment before it comes in at full. No Unity objects, so it can be
    /// tested alone.
    /// </summary>
    public sealed class MusicEnergy
    {
        const float RiseSeconds = 0.3f, FallSeconds = 2.2f, CoolPerSecond = 0.09f, Holds = 1.2f;

        float _heat, _held, _duck, _duckLeft;

        /// <summary>0 when nothing happens, 1 at the height of the fight. Moves smoothly.</summary>
        public float Level { get; private set; }
        /// <summary>1 as a rule, less while the music makes room for something.</summary>
        public float Room { get; private set; } = 1f;
        /// <summary>Under this the level does not sink.</summary>
        public float Floor { get; set; }

        /// <summary>Something happens: 0.05 is a jab, 0.35 a Drive Impact, 0.7 a super.</summary>
        public void Push(float amount)
        {
            if (amount <= 0f) return;
            // the higher it is already, the less one more blow adds
            _heat = Math.Min(1f, Math.Max(_heat, Level * 0.9f) + amount * (1f - 0.5f * _heat));
            _held = Holds;
        }

        /// <summary>The music steps back this far, 0 to 1, for some seconds.</summary>
        public void Duck(float depth, float seconds)
        {
            if (depth <= 0f || seconds <= 0f) return;
            _duck = _duckLeft > 0f ? Math.Max(_duck, depth) : depth;
            _duckLeft = Math.Max(_duckLeft, seconds);
        }

        public void Step(float seconds)
        {
            if (seconds <= 0f) return;
            if (_held > 0f) _held -= seconds;
            else _heat = Math.Max(0f, _heat - CoolPerSecond * seconds);
            float to = Math.Max(Floor, _heat);
            Level += (to - Level) * (1f - (float)Math.Exp(-seconds / (to > Level ? RiseSeconds : FallSeconds)));
            _duckLeft -= seconds;
            float room = _duckLeft > 0f ? 1f - _duck : 1f;
            Room += (room - Room) * (1f - (float)Math.Exp(-seconds / (room < Room ? 0.04f : 0.35f)));
        }

        public void Reset()
        {
            _heat = _held = _duck = _duckLeft = 0f;
            Level = Floor;
            Room = 1f;
        }
    }
}
