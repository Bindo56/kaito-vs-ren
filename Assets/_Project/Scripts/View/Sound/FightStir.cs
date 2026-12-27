using ConceptHaus.Fighting.Sim;

namespace ConceptHaus.Fighting.View.Sound
{
    /// <summary>What stirs the fight music up: every blow and special on the screen by how big it is, and the state of the match.</summary>
    public static class FightStir
    {
        /// <summary>How much an event pushes the music.</summary>
        /// <param name="move">The move that starts or has landed.</param>
        public static float Push(SimEventType type, string move, int strength)
        {
            switch (type)
            {
                case SimEventType.Hit:
                    return IsSuper(move) ? 0.3f : move == "DI" ? 0.45f : IsSpecial(move) ? 0.2f : strength == 2 ? 0.16f : strength == 1 ? 0.1f : 0.06f;
                case SimEventType.Block: return move == "DI" ? 0.25f : 0.04f;
                case SimEventType.MoveStart: return IsSuper(move) ? 0.6f : move == "DI" ? 0.2f : IsSpecial(move) ? 0.12f : 0f;
                case SimEventType.SuperStart: return 0.5f;
                case SimEventType.ProjectileSpawn: return 0.08f;
                case SimEventType.DriveRush: return 0.18f;
                case SimEventType.Parry: return 0.12f;
                case SimEventType.Armor: return 0.15f;
                case SimEventType.Throw: return 0.18f;
                case SimEventType.WallSplat: case SimEventType.Crumple: return 0.3f;
                case SimEventType.Burnout: return 0.2f;
                default: return 0f;
            }
        }

        /// <summary>Under this the music does not sink: the closer to the end of the match, the higher.</summary>
        /// <param name="lowest">Health of the one who has less, 0 to 1.</param>
        /// <param name="lastRound">Whoever wins this round wins the match, whichever of the two it is.</param>
        public static float Floor(float lowest, bool lastRound, bool hurry)
        {
            float floor = 0.12f + 0.3f * (1f - Clamp(lowest)) * (1f - Clamp(lowest));
            if (lowest < 0.25f) floor += 0.12f;
            if (lastRound) floor += 0.12f;
            if (hurry) floor += 0.12f;
            return Clamp(floor);
        }

        static float Clamp(float x) => x < 0f ? 0f : x > 1f ? 1f : x;
        static bool IsSuper(string id) => id != null && (id.StartsWith("SA") || id == "CA");
        static bool IsSpecial(string id) => id != null && (id.StartsWith("236") || id.StartsWith("623") || id.StartsWith("214"));
    }
}
