using ConceptHaus.Fighting.Sim;

namespace ConceptHaus.Fighting.View
{
    /// <summary>The sim events of every tick run since the last rendered frame, for effects and sound.</summary>
    public interface IMatchEventSource
    {
        int FrameEventCount { get; }
        SimEvent FrameEvent(int index);
    }
}
