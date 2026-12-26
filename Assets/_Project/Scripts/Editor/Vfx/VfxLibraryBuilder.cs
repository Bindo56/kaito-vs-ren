using System;
using System.Collections.Generic;
using ConceptHaus.Fighting.View.Vfx;
using UnityEditor;
using UnityEngine;
using static ConceptHaus.Fighting.Editor.Vfx.VfxKit;

namespace ConceptHaus.Fighting.Editor.Vfx
{
    /// <summary>
    /// Builds the whole fight-VFX set from code: materials, one prefab per effect and the
    /// VfxLibrary asset. Effects are authored at a fighter's feet facing +X (1 unit = 1 m, fighter ~1.75 m).
    /// Everything is 3D paint: meshes and textures come from ArtSource/Blender/vfx, in the fighters' own colours.
    /// Menu: Concept Haus > VFX > Build VFX Library. Re-run after editing; prefabs are overwritten.
    /// </summary>
    public static class VfxLibraryBuilder
    {
        public const string LibraryPath = Root + "/VfxLibrary.asset";

        /// <summary>Rebuilds only the Drive Impact effects and puts them in the existing library.</summary>
        [MenuItem("Concept Haus/VFX/Build Drive Impact")]
        public static void BuildDriveImpact() =>
            Rebuild(VfxIds.DriveImpactSplash, DriveImpactEffects.Aura, DriveImpactEffects.Hit, DriveImpactEffects.Punish, DriveImpactEffects.Blocked);

        /// <summary>Rebuilds only the Drive Rush effects and puts them in the existing library.</summary>
        [MenuItem("Concept Haus/VFX/Build Drive Rush")]
        public static void BuildDriveRush() => Rebuild(VfxIds.DriveRush, DriveRushEffects.Trail, DriveRushEffects.Kick);

        /// <summary>Rebuilds only the hit sparks and puts them in the existing library.</summary>
        [MenuItem("Concept Haus/VFX/Build Hit Sparks")]
        public static void BuildHitSparks() => Rebuild(VfxIds.DriveRushKick, HitSparkEffects.Light, HitSparkEffects.Medium, HitSparkEffects.Heavy, HitSparkEffects.Counter,
            HitSparkEffects.Punish, HitSparkEffects.Block, HitSparkEffects.ThrowBreak, HitSparkEffects.RushFist, HitSparkEffects.RushHit);

        /// <summary>Rebuilds only the painted fire and puts it in the existing library.</summary>
        [MenuItem("Concept Haus/VFX/Build Fire")]
        public static void BuildFire() => Rebuild(VfxIds.RenFlameDissipate, FireEffects.Orb, FireEffects.Throw, FireEffects.BurnOut, FireEffects.Hit, FireEffects.Blocked, FireEffects.Burning);

        /// <summary>Rebuilds only the parts of the on-screen text and puts its style in the existing library.</summary>
        [MenuItem("Concept Haus/VFX/Build Kaito's Ki")]
        public static void BuildKi() =>
            Rebuild(VfxIds.RenFlameBlock, KiEffects.Charge, KiEffects.Orb, KiEffects.Launch, KiEffects.Unwind, KiEffects.Hit, KiEffects.Blocked, KiEffects.Clash, FireEffects.Clash);

        /// <summary>Rebuilds only the fire and ki of the rising punches and special kicks and the paint of a strike out of a Drive Rush, and puts them in the existing library.</summary>
        [MenuItem("Concept Haus/VFX/Build Strike Trails")]
        public static void BuildStrikeTrails() => Rebuild(VfxIds.KaitoCycloneKick, StrikeTrailEffects.KaitoRisingFist, StrikeTrailEffects.KaitoCycloneKick, StrikeTrailEffects.KaitoSpearKick,
            StrikeTrailEffects.RenRisingFlame, StrikeTrailEffects.RenCycloneKick, StrikeTrailEffects.RenThunderStep, HitSparkEffects.RushFist);

        /// <summary>Rebuilds only what the supers show and puts it in the existing library.</summary>
        [MenuItem("Concept Haus/VFX/Build Supers")]
        public static void BuildSupers() => Rebuild(VfxIds.KaitoSpearKick, StrikeTrailEffects.KaitoHeavenlyFist, StrikeTrailEffects.RenInfernoDragon, StrikeTrailEffects.RenBlazingHeel,
            KiEffects.SuperHit, FireEffects.SuperHit, SuperEffects.KaitoStorm, SuperEffects.KaitoAura, SuperEffects.RenStorm, SuperEffects.RenAura);

        /// <summary>Rebuilds only the parry, Burnout, dust, the K.O. and the match scenes and puts them in the existing library.</summary>
        [MenuItem("Concept Haus/VFX/Build Shared Moves and Scenes")]
        public static void BuildMoves() => Rebuild(VfxIds.DriveImpactBlock, MoveEffects.Parry, MoveEffects.Parried, MoveEffects.Burnout, MoveEffects.Land, MoveEffects.Knockdown, MoveEffects.Ko,
            MoveEffects.Haze, MoveEffects.WinKaito, MoveEffects.WinRen);

        /// <summary>Rebuilds only the paint of the second entrance and puts it in the existing library. Needed after a change to Ren's fire kick.</summary>
        [MenuItem("Concept Haus/VFX/Build Second Entrance")]
        public static void BuildIntro() => Rebuild(VfxIds.IntroHaze, IntroEffects.Ring, IntroEffects.Water, IntroEffects.FireKick, IntroEffects.Scorch, IntroEffects.Glow, IntroEffects.Split);

        [MenuItem("Concept Haus/VFX/Build Fight Text")]
        public static void BuildFightText()
        {
            VfxKit.Reset();
            var lib = AssetDatabase.LoadAssetAtPath<VfxLibrary>(LibraryPath);
            lib.SetTextStyle(FightTextBuilder.Build());
            EditorUtility.SetDirty(lib);
            AssetDatabase.SaveAssets();
        }

        /// <summary>Builds some effects and puts them in the existing library, new ones right after <paramref name="after"/>.</summary>
        static void Rebuild(string after, params Func<GameObject>[] builders)
        {
            VfxKit.Reset();
            EnsureFolders();
            var lib = AssetDatabase.LoadAssetAtPath<VfxLibrary>(LibraryPath);
            var entries = new List<VfxLibrary.Entry>(lib.Entries);
            entries.RemoveAll(e => e.prefab == null);
            foreach (var build in builders)
            {
                var entry = SavePrefab(build());
                int at = entries.FindIndex(e => e.id == entry.id);
                if (at >= 0) entries[at] = entry;
                else entries.Insert(entries.FindIndex(e => e.id == after) + 1, entry);
            }
            lib.SetEntries(entries);
            lib.SetPaint(DriveImpactEffects.BodyPaint, DriveImpactEffects.Palette());
            lib.SetBodyFire(FireEffects.BodyFire);
            lib.SetBodyKi(KiEffects.BodyKi);
            lib.SetFinisherBody(KiEffects.FinisherBody);
            SetOverlays(lib);
            EditorUtility.SetDirty(lib);
            AssetDatabase.SaveAssets();
        }

        /// <summary>The paint on the body and round the picture.</summary>
        static void SetOverlays(VfxLibrary lib)
        {
            lib.SetBodyTint(BodyTintMaterial("M_BodyTint"));
            var wipe = ScreenMaterial("M_ScreenInkWipe", "ConceptHaus/Screen/InkWipe", FireEffects.Paint_);
            wipe.SetColor("_Color", new Color(0.035f, 0.03f, 0.06f));
            wipe.SetColor("_Second", new Color(0.17f, 0.16f, 0.24f));
            wipe.SetColor("_EdgeColor", new Color(1f, 0.78f, 0.05f));
            EditorUtility.SetDirty(wipe);
            lib.SetScreenMaterials(wipe,
                ScreenMaterial("M_ScreenSpeedLines", "ConceptHaus/Screen/SpeedLines", FireEffects.Paint_));
        }

        static VfxLibrary.Entry SavePrefab(GameObject go)
        {
            var prefab = PrefabUtility.SaveAsPrefabAsset(go, $"{PrefabFolder}/VFX_{go.name}.prefab");
            UnityEngine.Object.DestroyImmediate(go);
            return new VfxLibrary.Entry { id = prefab.name.Substring(4), prefab = prefab.GetComponent<VfxEffect>() };
        }

        [MenuItem("Concept Haus/VFX/Build VFX Library")]
        public static void BuildAll()
        {
            VfxKit.Reset();
            EnsureFolders();

            var builders = new List<Func<GameObject>>
            {
                HitSparkEffects.Light, HitSparkEffects.Medium, HitSparkEffects.Heavy, HitSparkEffects.Counter, HitSparkEffects.Punish, HitSparkEffects.Block,
                HitSparkEffects.ThrowBreak, MoveEffects.Land, MoveEffects.Knockdown, MoveEffects.Ko,
                DriveImpactEffects.Aura, DriveImpactEffects.Hit, DriveImpactEffects.Punish, DriveImpactEffects.Blocked, MoveEffects.Parry, MoveEffects.Parried, DriveRushEffects.Trail, DriveRushEffects.Kick, HitSparkEffects.RushFist, HitSparkEffects.RushHit, MoveEffects.Burnout,
                KiEffects.Charge, KiEffects.Orb, KiEffects.Launch, KiEffects.Unwind, KiEffects.Hit, KiEffects.Blocked, KiEffects.Clash, StrikeTrailEffects.KaitoRisingFist, StrikeTrailEffects.KaitoCycloneKick, StrikeTrailEffects.KaitoSpearKick, StrikeTrailEffects.KaitoHeavenlyFist, SuperEffects.KaitoStorm, SuperEffects.KaitoAura,
                MoveEffects.Haze, IntroEffects.Ring, IntroEffects.Water, IntroEffects.FireKick, IntroEffects.Scorch, IntroEffects.Glow, IntroEffects.Split, MoveEffects.WinKaito, MoveEffects.WinRen,
                FireEffects.Orb, FireEffects.Throw, FireEffects.BurnOut, FireEffects.Hit, FireEffects.Blocked, FireEffects.Clash, StrikeTrailEffects.RenRisingFlame, StrikeTrailEffects.RenThunderStep, StrikeTrailEffects.RenCycloneKick, StrikeTrailEffects.RenInfernoDragon, StrikeTrailEffects.RenBlazingHeel, FireEffects.Burning, SuperEffects.RenStorm, SuperEffects.RenAura,
            };

            var entries = new List<VfxLibrary.Entry>();
            foreach (var build in builders) entries.Add(SavePrefab(build()));

            var lib = AssetDatabase.LoadAssetAtPath<VfxLibrary>(LibraryPath);
            if (lib == null)
            {
                lib = ScriptableObject.CreateInstance<VfxLibrary>();
                AssetDatabase.CreateAsset(lib, LibraryPath);
            }
            lib.SetEntries(entries);
            lib.SetTextStyle(FightTextBuilder.Build());
            lib.SetPaint(DriveImpactEffects.BodyPaint, DriveImpactEffects.Palette());
            lib.SetBodyFire(FireEffects.BodyFire);
            lib.SetBodyKi(KiEffects.BodyKi);
            lib.SetFinisherBody(KiEffects.FinisherBody);
            SetOverlays(lib);
            EditorUtility.SetDirty(lib);
            AssetDatabase.SaveAssets();
            Debug.Log($"VFX library built: {entries.Count} effects.");
        }

    }
}
