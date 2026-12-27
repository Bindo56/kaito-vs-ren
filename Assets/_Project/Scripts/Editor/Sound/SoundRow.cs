using ConceptHaus.Fighting.View.Sound;

namespace ConceptHaus.Fighting.Editor.Sound
{
    /// <summary>How one sound is played; the same settings as in <see cref="SoundBank.Entry"/>. Clips without a row get these defaults.</summary>
    public sealed class SoundRow
    {
        public readonly string Id;
        public float Volume = 0.8f, Pitch = 1f, Spread = 0.03f, Gap = 0.03f, Push, Duck, DuckSeconds;
        public int Voices = 3;
        public bool Loop, Slows = true;
        public SoundRow(string id) => Id = id;
    }
}
