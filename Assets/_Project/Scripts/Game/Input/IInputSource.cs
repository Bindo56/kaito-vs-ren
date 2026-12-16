using ConceptHaus.Fighting.Sim;

namespace ConceptHaus.Fighting.Game
{
    /// <summary>
    /// Anything that can control a fighter: a keyboard or pad, the CPU, a remote player or a replay.
    /// Sampled exactly once per sim tick; the sim cannot tell sources apart.
    /// </summary>
    public interface IInputSource
    {
        InputFrame Sample();
    }

    /// <summary>A fighter nobody controls (training dummy standing still).</summary>
    public sealed class IdleInputSource : IInputSource
    {
        public InputFrame Sample() => InputFrame.Neutral;
    }
}
