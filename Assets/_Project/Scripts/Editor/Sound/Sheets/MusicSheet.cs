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
            new SoundRow("Round1_Calm") { Loop = true, Volume = 0.47f },
            new SoundRow("Round1_Drive") { Loop = true, Volume = 0.47f },
            new SoundRow("Round1_Peak") { Loop = true, Volume = 0.47f },
            new SoundRow("Round2_Calm") { Loop = true, Volume = 0.55f },
            new SoundRow("Round2_Drive") { Loop = true, Volume = 0.55f },
            new SoundRow("Round2_Peak") { Loop = true, Volume = 0.55f },
            new SoundRow("Round3_Calm") { Loop = true, Volume = 0.53f },
            new SoundRow("Round3_Drive") { Loop = true, Volume = 0.53f },
            new SoundRow("Round3_Peak") { Loop = true, Volume = 0.53f },
        };
    }
}
