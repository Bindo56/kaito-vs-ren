namespace ConceptHaus.Fighting.Net
{
    /// <summary>A real connection, which moves packets only when pumped (once per rendered frame).</summary>
    public interface IOnlineLink : IPeerLink
    {
        void Pump();
    }
}
