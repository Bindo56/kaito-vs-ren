namespace ConceptHaus.Fighting.Editor.Sound
{
    /// <summary>How the sounds in Audio/Menu are played.</summary>
    static class MenuSheet
    {
        public static readonly SoundRow[] Rows =
        {
            new SoundRow("Move") { Volume = 0.7f, Voices = 2 },
            new SoundRow("Level") { Spread = 0f, Voices = 2 },
            new SoundRow("Reel_Tick") { Volume = 0.6f, Voices = 6, Gap = 0.025f, Spread = 0.02f },
            new SoundRow("Reel_Roll") { Voices = 1, Spread = 0f, Duck = 0.45f, DuckSeconds = 2f },
            new SoundRow("Name_Kaito") { Spread = 0f },
            new SoundRow("Name_Ren") { Spread = 0f },
            new SoundRow("Drawn") { Spread = 0f },
            new SoundRow("Versus") { Volume = 0.95f, Voices = 1, Spread = 0f },
            new SoundRow("Call_Round") { Voices = 1, Spread = 0f },
            new SoundRow("Call_Fight") { Volume = 0.9f, Voices = 1, Spread = 0f, Push = 0.25f },
            new SoundRow("Call_KO") { Volume = 0.95f, Voices = 1, Spread = 0f, Duck = 0.7f, DuckSeconds = 1.6f },
            new SoundRow("Call_Time") { Voices = 1, Spread = 0f, Duck = 0.6f, DuckSeconds = 1.2f },
            new SoundRow("Call_EndIt") { Voices = 1, Spread = 0f },
            new SoundRow("Win") { Volume = 0.9f, Voices = 1, Spread = 0f },
        };
    }
}
