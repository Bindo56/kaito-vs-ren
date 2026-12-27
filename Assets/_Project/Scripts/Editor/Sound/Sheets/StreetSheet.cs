namespace ConceptHaus.Fighting.Editor.Sound
{
    /// <summary>How the sounds in Audio/Street are played. What never stops stays well under the quiet part of the fight music, or nobody hears it rise.</summary>
    static class StreetSheet
    {
        public static readonly SoundRow[] Rows =
        {
            new SoundRow("Air") { Loop = true, Voices = 1, Spread = 0f, Volume = 0.35f },
            new SoundRow("Crowd") { Loop = true, Voices = 1, Spread = 0f, Volume = 0.45f },
            new SoundRow("Shops") { Loop = true, Voices = 1, Spread = 0f, Volume = 0.4f },
            new SoundRow("Tram") { Loop = true, Voices = 1, Spread = 0f, Volume = 0.45f },
            new SoundRow("Tram_Bell") { Voices = 1, Spread = 0f, Volume = 0.45f },
            new SoundRow("Cheer") { Voices = 1, Gap = 2f },
            new SoundRow("Birds") { Voices = 1 },
            new SoundRow("Shop") { Voices = 1, Volume = 0.6f },
        };
    }
}
