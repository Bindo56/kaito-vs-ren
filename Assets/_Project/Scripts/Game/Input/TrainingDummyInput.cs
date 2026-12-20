using ConceptHaus.Fighting.AI;
using ConceptHaus.Fighting.Sim;

namespace ConceptHaus.Fighting.Game
{
    /// <summary>The training dummy as an input source, reading the match it stands in.</summary>
    public sealed class TrainingDummyInput : IInputSource
    {
        readonly IMatchStateSource _match;
        readonly TrainingDummy _dummy;

        public TrainingDummyInput(IMatchStateSource match, SimData data, int player, DummySettings settings)
        {
            _match = match;
            _dummy = new TrainingDummy(data, player, settings);
        }

        public InputFrame Sample() => _dummy.Tick(_match.CurrentState);
    }
}
