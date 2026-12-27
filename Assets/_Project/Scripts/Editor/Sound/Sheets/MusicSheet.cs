namespace ConceptHaus.Fighting.Editor.Sound
{
    /// <summary>How loud the stems in Audio/Music are; when each comes in is up to GameMusic.</summary>
    static class MusicSheet
    {
        public static readonly SoundRow[] Rows =
        {
            new SoundRow("Menu_Calm") { Loop = true, Volume = 1f },
            new SoundRow("Menu_Beat") { Loop = true, Volume = 0.75f },
            new SoundRow("Fight_Calm") { Loop = true, Volume = 0.55f },
            new SoundRow("Fight_Drive") { Loop = true, Volume = 0.62f },
            new SoundRow("Fight_Peak") { Loop = true, Volume = 0.62f },
        };
    }
}
