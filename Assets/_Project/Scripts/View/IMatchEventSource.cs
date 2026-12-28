using ConceptHaus.Fighting.Sim;

namespace ConceptHaus.Fighting.View
{
    /// <summary>The sim events of every tick run since the last rendered frame, for effects and sound.</summary>
    public interface IMatchEventSource
    {
        int FrameEventCount { get; }
        SimEvent FrameEvent(int index);
        /// <summary>
        /// Online: the first frame that has run again since the last picture, because an input came late; int.MaxValue if none has.
        /// Events from there on may come a second time, a frame or two off or with another value.
        /// </summary>
        int RanAgainFrom { get; }
    }
}
