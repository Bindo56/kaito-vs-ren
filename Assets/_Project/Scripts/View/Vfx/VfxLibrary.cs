using System;
using System.Collections.Generic;
using UnityEngine;

namespace ConceptHaus.Fighting.View.Vfx
{
    /// <summary>
    /// Every fight effect by id. Ids are the prefab names (e.g. "Hit_Heavy", "Kaito_KiOrb"); the constants in
    /// <see cref="VfxIds"/> list them. Built by menu Concept Haus > VFX > Build VFX Library.
    /// </summary>
    [CreateAssetMenu(menuName = "Concept Haus/VFX Library", fileName = "VfxLibrary")]
    public sealed class VfxLibrary : ScriptableObject
    {
        [Serializable]
        public struct Entry
        {
            public string id;
            public VfxEffect prefab;
        }

        [SerializeField] List<Entry> entries = new List<Entry>();
        [Tooltip("Overlay material for FighterTint (Burnout, burn, super glow).")]
        [SerializeField] Material bodyTint;

        [Tooltip("Overlay material for paint that lands on a fighter (Drive Impact).")]
        [SerializeField] Material bodyPaint;
        [Tooltip("Paint colours of the graffiti effects, per fighter.")]
        [SerializeField] PaintPalette palette;

        [Tooltip("Overlay material for a fighter on fire.")]
        [SerializeField] Material bodyFire;
        [SerializeField] Material bodyKi;

        [Tooltip("The inked look of both fighters while a finisher plays.")]
        [SerializeField] Material finisherBody;

        [Tooltip("Letters, colours and sizes of the on-screen text.")]
        [SerializeField] FightTextStyle textStyle;

        public FightTextStyle TextStyle => textStyle;
        public void SetTextStyle(FightTextStyle style) => textStyle = style;

        public Material BodyTint => bodyTint;
        public Material BodyFire => bodyFire;
        /// <summary>Paint that crackles on a fighter hit by ki (ConceptHaus/VFX/BodyKi).</summary>
        public Material BodyKi => bodyKi;
        public Material BodyPaint => bodyPaint;
        /// <summary>A fighter in flat ink, who can turn into a drawing, ice or coal (ConceptHaus/VFX/FinisherBody).</summary>
        public Material FinisherBody => finisherBody;
        public PaintPalette Palette => palette;

        public void SetPaint(Material body, PaintPalette colors)
        {
            bodyPaint = body;
            palette = colors;
        }

        public void SetBodyFire(Material material) => bodyFire = material;
        public void SetBodyKi(Material material) => bodyKi = material;
        public void SetFinisherBody(Material material) => finisherBody = material;

        public void SetBodyTint(Material material) => bodyTint = material;

        [Tooltip("ScreenFx: round-start ink brush wipe.")]
        [SerializeField] Material screenInkWipe;
        [Tooltip("ScreenFx: super backdrop speed lines.")]
        [SerializeField] Material screenSpeedLines;

        public Material ScreenInkWipe => screenInkWipe;
        public Material ScreenSpeedLines => screenSpeedLines;

        public void SetScreenMaterials(Material inkWipe, Material speedLines)
        {
            screenInkWipe = inkWipe;
            screenSpeedLines = speedLines;
        }

        Dictionary<string, VfxEffect> _byId;

        public IReadOnlyList<Entry> Entries => entries;

        public void SetEntries(List<Entry> list)
        {
            entries = list;
            _byId = null;
        }

        public VfxEffect Get(string id)
        {
            if (_byId == null)
            {
                _byId = new Dictionary<string, VfxEffect>(StringComparer.Ordinal);
                foreach (var e in entries)
                    if (e.prefab != null && !string.IsNullOrEmpty(e.id)) _byId[e.id] = e.prefab;
            }
            return _byId.TryGetValue(id, out var p) ? p : null;
        }
    }

    /// <summary>Effect ids, one per prefab in Art/VFX/Prefabs.</summary>
    public static class VfxIds
    {
        // Shared hit / block / movement
        public const string HitLight = "Hit_Light";
        public const string HitMedium = "Hit_Medium";
        public const string HitHeavy = "Hit_Heavy";
        public const string HitCounter = "Hit_Counter";
        public const string HitPunish = "Hit_Punish";
        public const string Block = "Block";
        public const string ThrowTech = "ThrowTech";
        public const string DustLand = "Dust_Land";
        public const string DustKnockdown = "Dust_Knockdown";
        public const string KoBurst = "KO_Burst";

        // Drive system
        public const string DriveImpactAura = "Drive_ImpactAura";
        public const string DriveImpactSplash = "Drive_ImpactSplash";
        public const string DriveImpactPunish = "Drive_ImpactPunish";
        public const string DriveImpactBlock = "Drive_ImpactBlock";
        public const string DriveParry = "Drive_Parry";
        public const string DriveParryHit = "Drive_ParryHit";
        public const string DriveRush = "Drive_Rush";
        public const string DriveRushKick = "Drive_RushKick";
        public const string DriveRushFist = "Drive_RushFist";
        public const string DriveRushHit = "Drive_RushHit";
        public const string Burnout = "Burnout";

        // Kaito: blue-white ki
        public const string KaitoKiCharge = "Kaito_KiCharge";
        public const string KaitoKiOrb = "Kaito_KiOrb";
        public const string KaitoKiMuzzle = "Kaito_KiMuzzle";
        public const string KaitoKiDissipate = "Kaito_KiDissipate";
        public const string KaitoKiHit = "Kaito_KiHit";
        /// <summary>The last hit of a super.</summary>
        public const string KaitoSuperHit = "Kaito_SuperHit";
        public const string KaitoKiBlock = "Kaito_KiBlock";
        public const string KaitoKiClash = "Kaito_KiClash";
        public const string KaitoRisingFist = "Kaito_RisingFist";
        public const string KaitoCycloneKick = "Kaito_CycloneKick";
        public const string KaitoSpearKick = "Kaito_SpearKick";
        public const string KaitoStormFocus = "Kaito_StormFocus";
        /// <summary>Heavenly Rising Fist, SA3 and Critical Art.</summary>
        public const string KaitoHeavenlyFist = "Kaito_HeavenlyFist";
        public const string KaitoSuperAura = "Kaito_SuperAura";

        // Ren: fire
        public const string RenFlameOrb = "Ren_FlameOrb";
        public const string RenFlameMuzzle = "Ren_FlameMuzzle";
        public const string RenFlameDissipate = "Ren_FlameDissipate";
        public const string RenFlameHit = "Ren_FlameHit";
        public const string RenSuperHit = "Ren_SuperHit";
        public const string RenFlameBlock = "Ren_FlameBlock";
        public const string RenFlameClash = "Ren_FlameClash";
        public const string RenRisingFlame = "Ren_RisingFlame";
        /// <summary>Thunder Step, the lunging kick on 236K.</summary>
        public const string RenDragonHeel = "Ren_DragonHeel";
        public const string RenCycloneKick = "Ren_CycloneKick";
        /// <summary>Inferno Dragon, SA3 and Critical Art.</summary>
        public const string RenInfernoDragon = "Ren_InfernoDragon";
        public const string RenBlazingHeel = "Ren_BlazingHeel";
        public const string RenBurn = "Ren_Burn";
        public const string RenGroundFire = "Ren_GroundFire";
        public const string RenSuperAura = "Ren_SuperAura";

        // cinematic
        public const string IntroHaze = "Cine_IntroHaze";
        public const string IntroRing = "Cine_IntroRing";
        public const string IntroWater = "Cine_IntroWater";
        public const string IntroFireKick = "Cine_IntroFireKick";
        public const string IntroScorch = "Cine_IntroScorch";
        public const string IntroGlow = "Cine_IntroGlow";
        public const string IntroSplit = "Cine_IntroSplit";
        public const string WinKaito = "Cine_WinKaito";
        public const string WinRen = "Cine_WinRen";
    }
}
