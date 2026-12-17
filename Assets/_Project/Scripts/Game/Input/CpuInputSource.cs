using ConceptHaus.Fighting.AI;
using ConceptHaus.Fighting.Sim;

namespace ConceptHaus.Fighting.Game
{
    /// <summary>A CPU-controlled fighter: the brain reads the match state and answers with an input, like a pad.</summary>
    public sealed class CpuInputSource : IInputSource
    {
        readonly IMatchStateSource _match;

        public CpuBrain Brain { get; }

        /// <param name="player">0 for P1, 1 for P2.</param>
        public CpuInputSource(IMatchStateSource match, SimData data, int player, int level, uint seed = 1)
        {
            _match = match;
            Brain = new CpuBrain(data, player, DifficultyProfile.ForLevel(level), seed);
        }

        public InputFrame Sample() => Brain.Tick(_match.CurrentState);
    }

    /// <summary>Where a CPU reads the state it is about to play against.</summary>
    public interface IMatchStateSource
    {
        ref readonly GameState CurrentState { get; }
    }
}
