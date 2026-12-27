namespace ConceptHaus.Fighting.Editor.Sound
{
    /// <summary>How loud the tunes and stems in Audio/Music are; when each comes in is up to GameMusic.</summary>
    static class MusicSheet
    {
        public static readonly SoundRow[] Rows =
        {
            new SoundRow("Tune_Menu") { Loop = true, Volume = 0.8f },
            new SoundRow("Tune_Select") { Loop = true, Volume = 0.8f },
            new SoundRow("Tune_Options") { Loop = true, Volume = 0.8f },
            new SoundRow("Fight_Calm") { Loop = true, Volume = 0.55f },
            new SoundRow("Fight_Drive") { Loop = true, Volume = 0.62f },
            new SoundRow("Fight_Peak") { Loop = true, Volume = 0.62f },
        };
    }
}
