using System.Linq;

namespace ConceptHaus.Fighting.Editor.Sound
{
    /// <summary>
    /// How the sounds in Audio/Moves are played. The clips are already level with each other (hits from -17 dB for a light one to -9.5 dB
    /// for the last, swings some 7 dB under the hits, steps and cloth at -29 dB), so every row starts from the same volume.
    /// </summary>
    static class MovesSheet
    {
        const float Level = 0.8f, Spread = 0.03f;

        /// <summary>What meets something keeps its pitch in slow motion, so that the blow stays hard.</summary>
        static SoundRow Impact(string id, int voices = 2) => new SoundRow(id) { Volume = Level, Spread = Spread, Voices = voices, Slows = false };
        /// <summary>What moves through the air, falls or speaks gets lower with the picture.</summary>
        static SoundRow Motion(string id, int voices = 2) => new SoundRow(id) { Volume = Level, Spread = Spread, Voices = voices };

        static readonly string[] Impacts =
        {
            "HitLight", "HitMediumHead", "HitMediumBody", "HitHeavyHead", "HitHeavyBody", "HitSpecial", "HitFinish",
            "BlockLight", "BlockMedium", "BlockHeavy", "Grab", "Break", "SlamFloor", "Wall",
        };

        static readonly string[] Motions =
        {
            "SwingPunchLight", "SwingPunchMedium", "SwingPunchHeavy", "SwingKickLight", "SwingKickMedium", "SwingKickHeavy", "Spin", "Rise",
            "FallFloor", "Knees", "Knee", "Land", "Jump", "Dash", "Step", "Cloth",
        };

        static readonly string[] Voices = { "EffortLight", "EffortHeavy", "Shout", "HurtLight", "HurtHeavy", "Ko" };

        public static readonly SoundRow[] Rows = Impacts.Select(id => Impact(id))
            .Append(Impact("HitRapid", 4))
            .Concat(Motions.Select(id => Motion(id)))
            .Concat(new[] { "Kaito", "Ren" }.SelectMany(name => Voices.Select(v => Motion(name + v))))
            .ToArray();
    }
}
