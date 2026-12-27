using ConceptHaus.Fighting.Sim;
using UnityEngine;

namespace ConceptHaus.Fighting.View.Sound
{
    /// <summary>
    /// The sounds of what the fighters do: swings, blows, blocks, throws, steps, falls. <see cref="EventPlayer"/> hands every event
    /// over exactly once, also under rollback, and calls <see cref="Picture"/> once per picture for what has no event.
    /// Clips and their loudness: Audio/Moves and MovesSheet.
    /// </summary>
    public sealed class MoveSounds
    {
        /// <summary>An event, with the move that belongs to it: the one that starts, or the one that has landed; null for others.</summary>
        /// <param name="strength">0 light, 1 medium, 2 heavy.</param>
        /// <param name="at">Where it happens, in the world.</param>
        public void Heard(in SimEvent e, string character, string move, int strength, Vector3 at, in GameState state)
        {
        }

        /// <summary>
        /// Once per picture. A rollback can show the same change twice, so ask <see cref="GameSound.Once"/> before playing anything here.
        /// </summary>
        /// <param name="before">Both fighters as they were in the last picture.</param>
        public void Picture(in GameState state, FighterState[] before, Transform p1, Transform p2)
        {
        }
    }
}
