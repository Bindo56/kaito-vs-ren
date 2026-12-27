namespace ConceptHaus.Fighting.Editor.Sound
{
    /// <summary>
    /// How the sounds in Audio/Intros are played. How loud they are against each other is written in the tables of WalkInIntro and
    /// KicksIntro, so here they all get their own pitch, the right to begin a frame apart, and one volume.
    /// Unity plays a mono clip in the middle 3 dB lower than a stereo one, so the stereo clips are taken down by as much.
    /// To make every entrance louder or quieter, change <see cref="Level"/> only: it brings both to about -21 LUFS, near the fight after them.
    /// </summary>
    static class IntrosSheet
    {
        /// <summary>The volume of all mono clips; those in stereo get <see cref="Stereo"/> of it.</summary>
        const float Level = 0.68f, Stereo = 0.708f;

        public static readonly SoundRow[] Rows =
        {
            Wide("IntroBedKicks"), Wide("IntroBedWalkIn"), Clip("IntroBreathIn"), Clip("IntroBreathOut"), Clip("IntroBreathSharp"),
            Wide("IntroCardKaito"), Wide("IntroCardRen"), Clip("IntroCloth1"), Clip("IntroCloth2"), Clip("IntroCloth3"), Clip("IntroEmbers"),
            Wide("IntroEyesOpen"), Wide("IntroFireKick"), Clip("IntroFistInPalm"), Clip("IntroFistSwing"), Wide("IntroFistsMeet"),
            Clip("IntroFootLands"), Clip("IntroHairSweep"), Clip("IntroHeadbandPull"), Clip("IntroHeadbandSnap"), Clip("IntroKickSwing"),
            Wide("IntroKicksMeet"), Clip("IntroNeckRoll"), Clip("IntroPalmMeet"), Clip("IntroPushOff"),
            Wide("IntroScoreKicksNinjas"), Wide("IntroScoreKicksSamurai"), Wide("IntroScoreKicksTaiko"),
            Wide("IntroScoreWalkInNinjas"), Wide("IntroScoreWalkInSamurai"), Wide("IntroScoreWalkInTaiko"),
            Clip("IntroSleeveWhip"), Clip("IntroSlide"),
            Clip("IntroStep"), Clip("IntroStepStance"), Clip("IntroStormFire"), Clip("IntroStormWater"), Wide("IntroVersus"), Wide("IntroWaterDrop"),
            Wide("IntroWaterDropLow"), Clip("IntroWaterRing"), Wide("IntroWaterRises"), Wide("IntroWipe"),
        };

        static SoundRow Clip(string id) => new SoundRow(id) { Volume = Level, Spread = 0f, Gap = 0f, Voices = 4, Slows = false };
        static SoundRow Wide(string id) => new SoundRow(id) { Volume = Level * Stereo, Spread = 0f, Gap = 0f, Voices = 4, Slows = false };
    }
}
