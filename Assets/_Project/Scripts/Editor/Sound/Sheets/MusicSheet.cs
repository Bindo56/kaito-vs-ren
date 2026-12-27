namespace ConceptHaus.Fighting.Editor.Sound
{
    /// <summary>How loud the stems in Audio/Music are; when each comes in is up to GameMusic.</summary>
    static class MusicSheet
    {
        public static readonly SoundRow[] Rows =
        {
            new SoundRow("Menu_Calm") { Loop = true, Volume = 0.6f },
            new SoundRow("Menu_Beat") { Loop = true, Volume = 0.5f },
            new SoundRow("Fight_Calm") { Loop = true, Volume = 0.5f },
            new SoundRow("Fight_Drive") { Loop = true, Volume = 0.42f },
            new SoundRow("Fight_Peak") { Loop = true, Volume = 0.42f },
        };
    }
}
