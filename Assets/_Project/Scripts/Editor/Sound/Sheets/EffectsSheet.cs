using System.Linq;
using ConceptHaus.Fighting.View.Sound;
using ConceptHaus.Fighting.View.Vfx;
using UnityEditor;
using UnityEngine;

namespace ConceptHaus.Fighting.Editor.Sound
{
    /// <summary>
    /// How the sounds in Audio/Effects are played. The clips are already level with each other (ArtSource/Audio/Effects/levels.csv), the
    /// loudest being the K.O., the last hit of a super and the Drive Impact, so one volume moves nearly all of them.
    /// </summary>
    public static class EffectsSheet
    {
        /// <summary>
        /// The master stays under full scale with the sounds of the moves on top. What always comes together with other loud ones is
        /// quieter: the hits of the super ball, five within 12 frames, and the K.O., which peaks on the same frame as its blow and its call.
        /// </summary>
        const float Level = 0.62f, Together = 0.48f, Ko = 0.4f, Often = 0.03f;
        const int AtOnce = 3;

        static float LevelOf(string id) => id == VfxIds.KoBurst ? Ko : id is VfxIds.KaitoKiHit or VfxIds.RenFlameHit ? Together : Level;

        /// <summary>Plays as long as its effect does.</summary>
        static SoundRow Loop(string id) => new SoundRow(id) { Volume = Level, Spread = 0f, Voices = AtOnce, Loop = true };
        /// <summary>Heard many times in a match, so each time a little different.</summary>
        static SoundRow Blow(string id) => new SoundRow(id) { Volume = LevelOf(id), Spread = Often, Voices = AtOnce };
        /// <summary>A big moment, always the same.</summary>
        static SoundRow Moment(string id) => new SoundRow(id) { Volume = LevelOf(id), Spread = 0f, Voices = AtOnce };
        /// <summary>The painted words belong to the screen and not to the fight: slow motion leaves them alone.</summary>
        static SoundRow Word(string id, float spread) => new SoundRow(id) { Volume = Level, Spread = spread, Voices = AtOnce, Slows = false };

        static readonly string[] Loops = { VfxIds.KaitoKiOrb, VfxIds.RenFlameOrb, VfxIds.KaitoStormFocus, VfxIds.RenGroundFire, VfxIds.RenBurn };

        static readonly string[] Blows =
        {
            VfxIds.HitLight, VfxIds.HitMedium, VfxIds.HitHeavy, VfxIds.HitCounter, VfxIds.HitPunish, VfxIds.Block, VfxIds.ThrowTech,
            VfxIds.DriveImpactAura, VfxIds.DriveImpactSplash, VfxIds.DriveImpactPunish, VfxIds.DriveImpactBlock, VfxIds.DriveParry, VfxIds.DriveParryHit,
            VfxIds.DriveRush, VfxIds.DriveRushHit,
            VfxIds.KaitoKiCharge, EffectSounds.KaitoKiThrow, VfxIds.KaitoKiHit, VfxIds.KaitoKiBlock, VfxIds.KaitoKiClash, VfxIds.KaitoKiDissipate,
            VfxIds.KaitoRisingFist, VfxIds.KaitoCycloneKick, VfxIds.KaitoSpearKick,
            VfxIds.RenFlameMuzzle, EffectSounds.RenFlameThrow, VfxIds.RenFlameHit, VfxIds.RenFlameBlock, VfxIds.RenFlameClash, VfxIds.RenFlameDissipate,
            VfxIds.RenRisingFlame, VfxIds.RenCycloneKick, VfxIds.RenDragonHeel,
        };

        static readonly string[] Moments =
        {
            VfxIds.KoBurst, VfxIds.Burnout, VfxIds.KaitoSuperAura, VfxIds.KaitoSuperHit, VfxIds.RenSuperAura, VfxIds.RenSuperHit, VfxIds.WinKaito, VfxIds.WinRen,
        };

        public static readonly SoundRow[] Rows = Loops.Select(Loop).Concat(Blows.Select(Blow)).Concat(Moments.Select(Moment))
            .Concat(new[] { EffectSounds.Move, EffectSounds.Number, EffectSounds.Hits, EffectSounds.Counter, EffectSounds.Punish }.Select(id => Word(id, Often)))
            .Concat(new[] { EffectSounds.Super, EffectSounds.Wipe }.Select(id => Word(id, 0f)))
            .ToArray();

        /// <summary>Effects that are left without a sound on purpose.</summary>
        public static readonly string[] Silent =
        {
            VfxIds.DustLand, VfxIds.DustKnockdown, // feet and bodies on the floor: the sounds of the moves
            VfxIds.DriveRushKick, VfxIds.DriveRushFist, // Drive_Rush and the hit
            VfxIds.KaitoKiMuzzle, // Kaito_KiCharge before the ball leaves the hands, Kaito_KiThrow then
            VfxIds.KaitoHeavenlyFist, VfxIds.RenBlazingHeel, VfxIds.RenInfernoDragon, // their hits and the aura of the super
            VfxIds.IntroHaze, VfxIds.IntroRing, VfxIds.IntroWater, VfxIds.IntroFireKick, VfxIds.IntroScorch, VfxIds.IntroGlow, VfxIds.IntroSplit, // the sounds of the entrances
        };
    }

    /// <summary>
    /// Import settings of the effects, after those for all sounds: blows are kept as they are and ready to be played at once, so that
    /// nothing softens their attack. Loops and what lasts longer stay packed in memory.
    /// </summary>
    sealed class EffectsSoundPostprocessor : AssetPostprocessor
    {
        /// <summary>Seconds; longer than the last hit of a super.</summary>
        internal const float Long = 2.55f;
        const int BytesPerSecond = 48000 * 2 * 2;

        public override int GetPostprocessOrder() => 10;

        void OnPreprocessAudio()
        {
            if (!assetPath.StartsWith(SoundBankBuilder.Clips + "/" + SoundArea.Effects + "/")) return;
            string id = SoundBankBuilder.IdOf(assetPath);
            bool packed = EffectsSheet.Rows.Any(r => r.Id == id && r.Loop) || new System.IO.FileInfo(assetPath).Length > Long * BytesPerSecond;
            var a = (AudioImporter)assetImporter;
            var s = a.defaultSampleSettings;
            s.loadType = packed ? AudioClipLoadType.CompressedInMemory : AudioClipLoadType.DecompressOnLoad;
            s.compressionFormat = packed ? AudioCompressionFormat.Vorbis : AudioCompressionFormat.PCM;
            s.quality = 1f;
            a.defaultSampleSettings = s;
        }
    }
}
