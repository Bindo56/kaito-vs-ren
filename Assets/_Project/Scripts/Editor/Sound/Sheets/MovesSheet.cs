using System.Linq;

namespace ConceptHaus.Fighting.Editor.Sound
{
    /// <summary>
    /// How the sounds in Audio/Moves are played. The clips are already level with each other (hits from -17 dB for a light one to -9.5 dB
    /// for the last, swings some 7 dB under the hits, steps and cloth at -29 dB), so every row starts from the same volume.
    /// Only the swings go 2 dB lower: each play is up to 1 dB louder or quieter, and a hit has to stay 6 dB over the swing that brought it.
    /// </summary>
    static class MovesSheet
    {
        const float Level = 0.8f, SwingLevel = 0.63f, Spread = 0.03f;

        /// <summary>What meets something keeps its pitch in slow motion, so that the blow stays hard.</summary>
        static SoundRow Impact(string id, int voices = 2) => new SoundRow(id) { Volume = Level, Spread = Spread, Voices = voices, Slows = false };
        /// <summary>What moves through the air, falls or speaks gets lower with the picture.</summary>
        static SoundRow Motion(string id, float volume = Level) => new SoundRow(id) { Volume = volume, Spread = Spread, Voices = 2 };

        static readonly string[] Impacts =
        {
            "HitLight", "HitMediumHead", "HitMediumBody", "HitHeavyHead", "HitHeavyBody", "HitSpecial", "HitFinish",
            "BlockLight", "BlockMedium", "BlockHeavy", "Grab", "Break", "SlamFloor", "Wall",
        };

        static readonly string[] Swings =
        {
            "SwingPunchLight", "SwingPunchMedium", "SwingPunchHeavy", "SwingKickLight", "SwingKickMedium", "SwingKickHeavy", "Spin", "Rise",
        };

        static readonly string[] Motions =
        {
            "FallFloor", "Knees", "Knee", "Land", "Jump", "Dash", "Step", "Cloth",
        };

        static readonly string[] Voices = { "EffortLight", "EffortHeavy", "Shout", "HurtLight", "HurtHeavy", "Ko" };

        public static readonly SoundRow[] Rows = Impacts.Select(id => Impact(id))
            .Append(new SoundRow("HitRapid") { Volume = 1f, Spread = Spread, Voices = 4, Slows = false }) // 2 dB up: they come while the music is at its loudest
            .Concat(Swings.Select(id => Motion(id, SwingLevel)))
            .Concat(Motions.Select(id => Motion(id)))
            .Concat(new[] { "Kaito", "Ren" }.SelectMany(name => Voices.Select(v => Motion(name + v))))
            .ToArray();
    }
}
