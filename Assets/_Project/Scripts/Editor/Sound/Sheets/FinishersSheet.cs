namespace ConceptHaus.Fighting.Editor.Sound
{
    /// <summary>How the sounds in Audio/Finishers are played.</summary>
    static class FinishersSheet
    {
        /// <summary>
        /// The clips are made for the frames of the films, so they keep their pitch and length. How loud each one is stands with its cue
        /// (FinisherFilm.Sounds); this one volume moves all of them.
        /// </summary>
        const float All = 0.72f;

        static SoundRow Row(string id, float spread = 0f, bool loop = false) => new SoundRow(id) { Volume = All, Spread = spread, Slows = false, Loop = loop };

        public static readonly SoundRow[] Rows =
        {
            Row("AshFall"),
            Row("BodyFall"),
            Row("BreathCalm", 0.02f),
            Row("BreathHard", 0.02f),
            Row("Charring"),
            Row("CoalKick"),
            Row("ColdAir"),
            Row("ColdBreath"),
            Row("ColourWash"),
            Row("Drip", 0.04f),
            Row("Embers", loop: true),
            Row("FingerSnap"),
            Row("FireKick1"),
            Row("FireKick2"),
            Row("FireKick3"),
            Row("FireUp"),
            Row("GroundBlow"),
            Row("IceClimb"),
            Row("IceClose"),
            Row("IceCracks"),
            Row("IceGrow"),
            Row("IceKick"),
            Row("IceRain"),
            Row("IceRun"),
            Row("IceShatter"),
            Row("KickAir1"),
            Row("KickAir2"),
            Row("KickAir3"),
            Row("KiHum"),
            Row("KneeDrop"),
            Row("KneeGive"),
            Row("PaintBurst"),
            Row("SoftTouch"),
            Row("Step", 0.04f),
            Row("TideHit"),
            Row("TideRise"),
            Row("TideWhirl"),
            Row("TurnAway"),
        };
    }
}
