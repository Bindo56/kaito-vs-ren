using ConceptHaus.Fighting.Sim;

namespace ConceptHaus.Fighting.View
{
    /// <summary>Read-only access to the running match for views and debug overlays.</summary>
    public interface IMatchStateProvider
    {
        ref readonly GameState State { get; }
        RulesTable Rules { get; }
        SimData Data { get; }
        uint StateHash { get; }
        bool SyncTestEnabled { get; }
        int SyncMismatches { get; }
    }
}
