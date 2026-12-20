using System;
using System.Collections.Generic;
using ConceptHaus.Fighting.View.Vfx;
using UnityEditor;
using UnityEngine;
using static ConceptHaus.Fighting.Editor.Vfx.VfxKit;

namespace ConceptHaus.Fighting.Editor.Vfx
{
    /// <summary>
    /// Builds the whole fight-VFX set from code: textures, materials, meshes, one prefab per effect and the
    /// VfxLibrary asset. Effects are authored at a fighter's feet facing +X (1 unit = 1 m, fighter ~1.75 m).
    /// Colour identity: Kaito blue-white ki, Ren orange-red fire, Drive system green.
    /// Menu: Concept Haus > VFX > Build VFX Library. Re-run after editing; prefabs are overwritten.
    /// </summary>
    public static class VfxLibraryBuilder
    {
        public const string LibraryPath = Root + "/VfxLibrary.asset";

        // palette
        static readonly Color HitCore = new Color(1f, 0.95f, 0.82f);
        static readonly Color HitSpark = new Color(1f, 0.62f, 0.16f);
        static readonly Color CounterGold = new Color(1f, 0.86f, 0.2f);
        static readonly Color PunishRed = new Color(1f, 0.32f, 0.1f);
        static readonly Color BlockBlue = new Color(0.4f, 0.75f, 1f);
        static readonly Color KiCore = new Color(0.82f, 0.95f, 1f);
        static readonly Color KiBlue = new Color(0.28f, 0.58f, 1f);
        static readonly Color KiPurple = new Color(0.55f, 0.3f, 1f);
        static readonly Color FireCore = new Color(1f, 0.88f, 0.6f);
        static readonly Color FireOrange = new Color(1f, 0.5f, 0.1f);
        static readonly Color FireRed = new Color(0.85f, 0.15f, 0.03f);
        static readonly Color DriveGreen = new Color(0.3f, 1f, 0.42f);
        static readonly Color DriveLime = new Color(0.8f, 1f, 0.2f);
        static readonly Color DriveCyan = new Color(0.2f, 1f, 0.9f);
        static readonly Color Dust = new Color(0.62f, 0.55f, 0.46f, 0.7f);

        static Mesh _arcRise, _arcHeel, _ringBand;

        [MenuItem("Concept Haus/VFX/Build VFX Library")]
        public static void BuildAll()
        {
            VfxKit.Reset();
            EnsureFolders();
            VfxTextureGen.GenerateAll();

            _arcRise = Arc("M_ArcRise", -70f, 110f, 0.55f, 1.05f, false);
            _arcHeel = Arc("M_ArcHeel", 125f, -35f, 0.45f, 1.0f, false);
            _ringBand = Arc("M_RingBand", 0f, 320f, 0.35f, 1.1f, true, 64);

            var builders = new List<Func<GameObject>>
            {
                HitLight, HitMedium, HitHeavy, HitCounter, HitPunish, Block, ThrowTech, DustLand, DustKnockdown, KoBurst, ProjectileClash,
                DriveImpactAura, DriveImpactSplash, DriveParry, DriveRush, Burnout,
                KaitoKiCharge, KaitoKiOrb, KaitoKiMuzzle, KaitoKiDissipate, KaitoRisingFist, KaitoCycloneKick, KaitoStormFocus, KaitoThunderPalm, KaitoSuperAura,
                CineVsFireworks, CineIntroHaze, CineWinKaito, CineWinRen,
                RenFlameOrb, RenFlameMuzzle, RenFlameDissipate, RenRisingFlame, RenDragonHeel, RenCycloneKick, RenBurn, RenGroundFire, RenSuperAura,
            };

            var entries = new List<VfxLibrary.Entry>();
            foreach (var build in builders)
            {
                var go = build();
                string path = $"{PrefabFolder}/VFX_{go.name}.prefab";
                var prefab = PrefabUtility.SaveAsPrefabAsset(go, path);
                UnityEngine.Object.DestroyImmediate(go);
                entries.Add(new VfxLibrary.Entry { id = prefab.name.Substring(4), prefab = prefab.GetComponent<VfxEffect>() });
            }

            var lib = AssetDatabase.LoadAssetAtPath<VfxLibrary>(LibraryPath);
            if (lib == null)
            {
                lib = ScriptableObject.CreateInstance<VfxLibrary>();
                AssetDatabase.CreateAsset(lib, LibraryPath);
            }
            lib.SetEntries(entries);
            lib.SetBodyTint(BodyTintMaterial("M_BodyTint"));
            lib.SetScreenMaterials(ScreenMaterial("M_ScreenInkWipe", "ConceptHaus/Screen/InkWipe", "T_InkWipe"),
                ScreenMaterial("M_ScreenSpeedLines", "ConceptHaus/Screen/SpeedLines", "T_SpeedLines"));
            EditorUtility.SetDirty(lib);
            AssetDatabase.SaveAssets();
            Debug.Log($"VFX library built: {entries.Count} effects.");
        }

        // ================================================================== shared building blocks

        static Material MGlow => Add("M_Glow", "T_Glow", Hdr(UnityEngine.Color.white, 1f));
        static Material MSpark => Add("M_Spark", "T_Spark", Hdr(UnityEngine.Color.white, 1.5f));
        static Material MStar4 => Add("M_Star4", "T_Star4", Hdr(UnityEngine.Color.white, 1.2f));
        static Material MStar8 => Add("M_Star8", "T_Star8", Hdr(UnityEngine.Color.white, 1.2f));
        static Material MRing => Add("M_Ring", "T_Ring", Hdr(UnityEngine.Color.white, 1f));
        static Material MSmokeAdd => Add("M_SmokeAdd", "T_Smoke", Hdr(UnityEngine.Color.white, 0.7f), erode: 1f, noise: 0.5f);
        static Material MSmoke => Blend("M_Smoke", "T_Smoke", UnityEngine.Color.white, erode: 1f, noise: 0.4f);
        static Material MFlame => Add("M_Flame", "T_Flame", Hdr(UnityEngine.Color.white, 0.9f), erode: 0.35f, noise: 0.25f);
        static Material MPaint => Blend("M_Paint", "T_Splat", UnityEngine.Color.white, erode: 1f, noise: 0.25f);
        static Material MPaintGlow => Add("M_PaintGlow", "T_Splat", Hdr(UnityEngine.Color.white, 0.8f), erode: 1f, noise: 0.25f);
        static Material MShard => Add("M_Shard", "T_Shard", Hdr(UnityEngine.Color.white, 1f));
        static Material MInk => Add("M_Ink", "T_Ink", Hdr(UnityEngine.Color.white, 1f), erode: 1f, noise: 0.5f);
        static Material MBeam => Add("M_Beam", "T_Beam", Hdr(UnityEngine.Color.white, 1.6f));
        static Material MDirt => Blend("M_Dirt", "T_Glow", new Color(0.25f, 0.2f, 0.15f, 1f));

        static void Flash(GameObject root, Vector3 at, Color c, float size, float life = 0.08f, float delay = 0f)
        {
            var ps = Sys(root, "Flash", MGlow, at);
            ps.Life(life, life);
            ps.Size(size, size);
            ps.Tint(c);
            ps.AddBurst(1, delay);
            ps.SizeOverLife((0f, 1f), (1f, 0.3f));
            ps.OverLife(Fade((1f, 0f), (0f, 1f)));
            ps.Order(-10);
        }

        static void Star(GameObject root, Vector3 at, Color c, float size, bool eight, float life = 0.12f)
        {
            var ps = Sys(root, "Star", eight ? MStar8 : MStar4, at);
            ps.Life(life, life);
            ps.Size(size, size);
            ps.Rotation(0f, 90f);
            ps.Tint(c);
            ps.AddBurst(1);
            ps.SizeOverLife((0f, 0.5f), (0.3f, 1.1f), (1f, 1.25f));
            ps.OverLife(Fade((1f, 0f), (1f, 0.4f), (0f, 1f)));
            ps.Order(-12);
        }

        static void Streaks(GameObject root, Vector3 at, Color c, int count, float speedMin, float speedMax, float size,
            float lifeMin = 0.08f, float lifeMax = 0.18f, float coneAngle = -1f, bool backwards = false, float length = 1.2f, float delay = 0f)
        {
            var ps = Sys(root, "Streaks", MSpark, at);
            ps.Life(lifeMin, lifeMax);
            ps.Speed(speedMin, speedMax);
            ps.Size(size * 0.6f, size);
            ps.ColorBetween(c, UnityEngine.Color.Lerp(c, UnityEngine.Color.white, 0.5f));
            ps.AddBurst(count, delay);
            if (coneAngle < 0f) ps.ShapeSphere(0.05f);
            else ps.ShapeConeX(coneAngle, 0.05f, backwards);
            ps.Stretch(length * 1.6f, 0.05f);
            ps.Drag(0.15f);
            ps.SizeOverLife((0f, 1f), (1f, 0f));
        }

        static void Ring(GameObject root, Vector3 at, Color c, float size, float life = 0.16f, float delay = 0f, bool ground = false)
        {
            var ps = Sys(root, "Ring", MRing, at);
            ps.Life(life, life);
            ps.Size(size, size);
            ps.Tint(c);
            ps.AddBurst(1, delay);
            ps.SizeOverLife((0f, 0.15f), (0.4f, 0.8f), (1f, 1f));
            ps.OverLife(Fade((1f, 0f), (0.8f, 0.4f), (0f, 1f)));
            if (ground) ps.Horizontal();
        }

        static void SmokePuffs(GameObject root, Vector3 at, Color c, int count, float size, float speed, float life = 0.5f, bool additive = false, float delay = 0f)
        {
            var ps = Sys(root, "Smoke", additive ? MSmokeAdd : MSmoke, at);
            ps.Life(life * 0.7f, life * 1.2f);
            ps.Speed(speed * 0.4f, speed);
            ps.Size(size * 0.6f, size);
            ps.Rotation();
            ps.Spin(-60f, 60f);
            ps.Tint(c);
            ps.AddBurst(count, delay);
            ps.ShapeSphere(0.1f);
            ps.SheetRandom(2);
            ps.Drag(0.25f);
            ps.SizeOverLife((0f, 0.6f), (1f, 1.6f));
            ps.OverLife(Fade((1f, 0f), (0f, 1f)));
            ps.Order(10);
        }

        static void Embers(GameObject root, Vector3 at, Color c, int count, float speedMin, float speedMax, float gravity = 1.2f, float life = 0.5f, float delay = 0f)
        {
            var ps = Sys(root, "Embers", MSpark, at);
            ps.Life(life * 0.6f, life * 1.2f);
            ps.Speed(speedMin, speedMax);
            ps.Size(0.03f, 0.07f);
            ps.ColorBetween(c, UnityEngine.Color.Lerp(c, UnityEngine.Color.white, 0.4f));
            ps.AddBurst(count, delay);
            ps.ShapeSphere(0.1f);
            ps.Gravity(gravity);
            ps.Drag(0.1f);
            ps.OverLife(Fade((1f, 0f), (1f, 0.6f), (0f, 1f)));
        }

        static void GroundGlow(GameObject root, Color c, float size, float life, bool loop = false)
        {
            var ps = Sys(root, "GroundGlow", MGlow, new Vector3(0f, 0.02f, 0f));
            ps.Life(life, life);
            ps.Size(size, size);
            ps.Tint(c);
            if (loop)
            {
                var main = ps.main;
                main.loop = true;
                main.duration = life * 0.5f;
                ps.AddBurst(1);
            }
            else ps.AddBurst(1);
            ps.Horizontal();
            ps.SizeOverLife((0f, 0.8f), (0.3f, 1f), (1f, 1.1f));
            ps.OverLife(Fade((0f, 0f), (0.8f, 0.2f), (0.8f, 0.7f), (0f, 1f)));
        }

        /// <summary>Hit spark family: flash + star + streaks (+ ring, smoke, embers, light by size).</summary>
        static GameObject HitSparkSet(string id, Color core, Color spark, float scale, int streaks, bool heavy, float duration)
        {
            var root = Begin(id, duration, preview: new Vector3(0.35f, 1.2f, -0.3f));
            Flash(root, Vector3.zero, Hdr(core, 2f), 1.1f * scale, 0.07f + 0.02f * scale);
            Star(root, Vector3.zero, Hdr(spark, 1.6f), 1.0f * scale, heavy);
            Streaks(root, Vector3.zero, Hdr(spark, 2f), streaks, 4f * scale, 11f * scale, 0.12f * scale, coneAngle: heavy ? 55f : -1f);
            if (scale >= 0.9f) Ring(root, Vector3.zero, Hdr(spark, 1.5f), 1.4f * scale);
            if (heavy)
            {
                Ring(root, Vector3.zero, Hdr(core, 1.2f), 2.0f * scale, 0.22f, 0.03f);
                Embers(root, Vector3.zero, Hdr(spark, 2f), 14, 2f, 5f * scale);
                SmokePuffs(root, Vector3.zero, new Color(0.7f, 0.66f, 0.6f, 0.45f), 4, 0.6f * scale, 1.2f);
            }
            LightFlash(root, new Vector3(0f, 0f, -0.4f), spark, 3f * scale, 4f * scale, 0.1f);
            return root;
        }

        // ================================================================== 1. shared combat

        static GameObject HitLight() => HitSparkSet(VfxIds.HitLight, HitCore, HitSpark, 0.55f, 8, false, 0.4f);
        static GameObject HitMedium() => HitSparkSet(VfxIds.HitMedium, HitCore, HitSpark, 0.9f, 12, false, 0.5f);
        static GameObject HitHeavy() => HitSparkSet(VfxIds.HitHeavy, HitCore, HitSpark, 1.3f, 20, true, 0.8f);

        static GameObject HitCounter()
        {
            var root = HitSparkSet(VfxIds.HitCounter, new Color(1f, 1f, 0.75f), CounterGold, 1.2f, 18, true, 0.8f);
            Flash(root, Vector3.zero, Hdr(CounterGold, 1.5f), 2.2f, 0.05f, 0.04f);
            return root;
        }

        static GameObject HitPunish()
        {
            var root = HitSparkSet(VfxIds.HitPunish, new Color(1f, 0.9f, 0.7f), PunishRed, 1.45f, 24, true, 0.9f);
            Ring(root, Vector3.zero, Hdr(PunishRed, 2f), 2.8f, 0.25f, 0.05f);
            return root;
        }

        static GameObject Block()
        {
            var root = Begin(VfxIds.Block, 0.45f, preview: new Vector3(0f, 1.2f, 0f));
            Flash(root, Vector3.zero, Hdr(BlockBlue, 2f), 1.0f, 0.08f);
            Ring(root, Vector3.zero, Hdr(BlockBlue, 2f), 1.1f, 0.14f);
            var hex = Sys(root, "Shield", Add("M_ShieldHex", "T_Hex", Hdr(UnityEngine.Color.white, 0.8f)), Vector3.zero);
            hex.Life(0.12f, 0.12f);
            hex.Size(0.9f, 0.9f);
            hex.AddBurst(1);
            hex.OverLife(Fade((0.8f, 0f), (0f, 1f)));
            hex.SizeOverLife((0f, 0.8f), (1f, 1.1f));
            var mask = Sys(root, "ShieldMask", MGlow, Vector3.zero);   // soft round glow behind the hex flash
            mask.Life(0.12f, 0.12f);
            mask.Size(1.0f, 1.0f);
            mask.Tint(Hdr(BlockBlue, 0.6f));
            mask.AddBurst(1);
            mask.OverLife(Fade((1f, 0f), (0f, 1f)));
            Streaks(root, Vector3.zero, Hdr(BlockBlue, 2.2f), 10, 3f, 7f, 0.1f, coneAngle: 50f, backwards: true);
            LightFlash(root, new Vector3(0f, 0f, -0.4f), BlockBlue, 2.5f, 3f, 0.08f);
            return root;
        }

        static GameObject ThrowTech()
        {
            var root = Begin(VfxIds.ThrowTech, 0.5f, preview: new Vector3(0f, 1.1f, 0f));
            Flash(root, Vector3.zero, Hdr(UnityEngine.Color.white, 2.5f), 1.6f, 0.09f);
            Star(root, Vector3.zero, Hdr(UnityEngine.Color.white, 1.5f), 1.4f, true, 0.1f);
            Ring(root, Vector3.zero, Hdr(new Color(0.8f, 0.9f, 1f), 2f), 1.8f, 0.2f);
            Streaks(root, Vector3.zero, Hdr(UnityEngine.Color.white, 2f), 14, 5f, 10f, 0.1f);
            LightFlash(root, new Vector3(0f, 0f, -0.4f), UnityEngine.Color.white, 3f, 4f, 0.1f);
            return root;
        }

        static GameObject DustLand()
        {
            var root = Begin(VfxIds.DustLand, 0.9f);
            var ps = Sys(root, "Dust", MSmoke, new Vector3(0f, 0.05f, 0f));
            ps.Life(0.45f, 0.75f);
            ps.Speed(0.6f, 1.6f);
            ps.Size(0.25f, 0.5f);
            ps.Rotation();
            ps.Spin(-40f, 40f);
            ps.Tint(Dust);
            ps.AddBurst(9);
            ps.ShapeGroundCircle(0.2f);
            ps.SheetRandom(2);
            ps.Velocity(new Vector3(0f, 0.25f, 0f));
            ps.Drag(0.3f);
            ps.SizeOverLife((0f, 0.6f), (1f, 1.8f));
            ps.OverLife(Fade((0.9f, 0f), (0f, 1f)));
            return root;
        }

        static GameObject DustKnockdown()
        {
            var root = Begin(VfxIds.DustKnockdown, 1.3f);
            var ps = Sys(root, "Dust", MSmoke, new Vector3(0f, 0.08f, 0f));
            ps.Life(0.6f, 1.1f);
            ps.Speed(1f, 2.6f);
            ps.Size(0.4f, 0.85f);
            ps.Rotation();
            ps.Spin(-40f, 40f);
            ps.Tint(Dust);
            ps.AddBurst(16);
            ps.ShapeGroundCircle(0.5f);
            ps.SheetRandom(2);
            ps.Velocity(new Vector3(0f, 0.4f, 0f));
            ps.Drag(0.3f);
            ps.SizeOverLife((0f, 0.5f), (1f, 1.8f));
            ps.OverLife(Fade((0.9f, 0f), (0f, 1f)));

            var chunks = Sys(root, "Chunks", MDirt, new Vector3(0f, 0.05f, 0f));
            chunks.Life(0.4f, 0.7f);
            chunks.Speed(2f, 4.5f);
            chunks.Size(0.04f, 0.09f);
            chunks.AddBurst(14);
            chunks.ShapeConeUp(45f, 0.4f);
            chunks.Gravity(2.2f);
            return root;
        }

        static GameObject KoBurst()
        {
            var root = Begin(VfxIds.KoBurst, 1.4f, preview: new Vector3(0f, 1.2f, 0f));
            Flash(root, Vector3.zero, Hdr(HitCore, 2.5f), 3.6f, 0.14f);
            Star(root, Vector3.zero, Hdr(HitSpark, 2f), 3.2f, true, 0.22f);
            Ring(root, Vector3.zero, Hdr(HitSpark, 2f), 3.0f, 0.25f);
            Ring(root, Vector3.zero, Hdr(HitCore, 1.5f), 4.2f, 0.35f, 0.06f);
            Ring(root, Vector3.zero, Hdr(PunishRed, 1.5f), 5.2f, 0.45f, 0.12f);
            Streaks(root, Vector3.zero, Hdr(HitSpark, 2.5f), 50, 10f, 22f, 0.18f, 0.12f, 0.3f, length: 2f);
            Embers(root, Vector3.zero, Hdr(HitSpark, 2f), 40, 3f, 9f, 1.4f, 0.9f);
            SmokePuffs(root, Vector3.zero, new Color(0.75f, 0.7f, 0.62f, 0.5f), 8, 1.2f, 2.5f, 0.9f);
            LightFlash(root, new Vector3(0f, 0f, -0.6f), HitSpark, 7f, 14f, 0.35f);
            return root;
        }

        static GameObject ProjectileClash()
        {
            var root = Begin(VfxIds.ProjectileClash, 0.8f, preview: new Vector3(0f, 1.1f, 0f));
            Flash(root, Vector3.zero, Hdr(UnityEngine.Color.white, 3f), 2.4f, 0.12f);
            Ring(root, Vector3.zero, Hdr(new Color(0.9f, 0.85f, 1f), 2f), 2.6f, 0.25f);
            foreach (bool back in new[] { false, true })
            {
                var sh = Sys(root, back ? "ShardsBack" : "ShardsFront", MShard, Vector3.zero);
                sh.Life(0.25f, 0.45f);
                sh.Speed(4f, 9f);
                sh.Size(0.08f, 0.2f);
                sh.Rotation();
                sh.Spin(-720f, 720f);
                sh.Tint(Hdr(back ? FireOrange : KiBlue, 2f));
                sh.AddBurst(14);
                sh.ShapeConeX(55f, 0.1f, back);
                sh.SheetRandom(2);
                sh.Drag(0.2f);
                sh.OverLife(Fade((1f, 0f), (0f, 1f)));
            }
            Streaks(root, Vector3.zero, Hdr(UnityEngine.Color.white, 2f), 24, 6f, 14f, 0.12f);
            LightFlash(root, new Vector3(0f, 0f, -0.5f), new Color(0.9f, 0.9f, 1f), 4f, 8f, 0.15f);
            return root;
        }

        // ================================================================== 2. Drive system (green)

        static GameObject DriveImpactAura()
        {
            var root = Begin(VfxIds.DriveImpactAura, 1f, loop: true, linger: 0.5f);
            var ink = Sys(root, "InkStrokes", MInk);
            ink.Looping(45f);
            ink.Life(0.22f, 0.4f);
            ink.Size(0.45f, 0.9f);
            ink.Rotation();
            ink.ColorRandom(Grad((Hdr(DriveGreen, 1.4f), 0f), (Hdr(DriveLime, 1.4f), 0.5f), (Hdr(DriveCyan, 1.2f), 1f)));
            ink.ShapeBox(new Vector3(0.7f, 1.7f, 0.3f), new Vector3(0f, 0.9f, 0f));
            ink.SheetRandom(2);
            ink.Velocity(new Vector3(0f, 1.4f, 0f), orbitalY: 4f, radial: -0.4f);
            ink.Spin(-120f, 120f);
            ink.OverLife(Fade((0f, 0f), (1f, 0.25f), (0f, 1f)));
            ink.SizeOverLife((0f, 0.7f), (1f, 1.2f));

            Lightning(root, "Arcs", Vector3.zero, MBeam,
                Grad((Hdr(DriveLime, 1.5f), 0f), (Hdr(DriveGreen, 1.5f), 1f)), VfxLightning.Shape.Around, 3, 0.55f, 0.2f, 1.7f, 0.04f);

            var sparks = Sys(root, "Sparks", MSpark);
            sparks.Looping(30f);
            sparks.Life(0.3f, 0.6f);
            sparks.Speed(0.8f, 2f);
            sparks.Size(0.03f, 0.06f);
            sparks.Tint(Hdr(DriveLime, 2f));
            sparks.ShapeBox(new Vector3(0.8f, 1.6f, 0.3f), new Vector3(0f, 0.9f, 0f));
            sparks.Velocity(new Vector3(0f, 1.5f, 0f));

            GroundGlow(root, Hdr(DriveGreen, 1.2f), 2.2f, 0.6f, loop: true);
            LightFlash(root, new Vector3(0f, 1f, -0.6f), DriveGreen, 3.5f, 3f, 0.1f, sustain: 0.7f, flicker: 0.35f);
            return root;
        }

        static GameObject DriveImpactSplash()
        {
            var root = Begin(VfxIds.DriveImpactSplash, 1.1f, preview: new Vector3(0f, 1.1f, 0f));
            Flash(root, Vector3.zero, Hdr(new Color(0.85f, 1f, 0.75f), 2.5f), 2.2f, 0.1f);
            var paintColors = Grad((DriveGreen, 0f), (DriveLime, 0.4f), (new Color(1f, 0.95f, 0.2f), 0.7f), (DriveCyan, 1f));

            var paint = Sys(root, "Paint", MPaint);
            paint.Life(0.35f, 0.65f);
            paint.Speed(4f, 11f);
            paint.Size(0.35f, 1.0f);
            paint.Rotation();
            paint.ColorRandom(paintColors);
            paint.AddBurst(22);
            paint.ShapeConeX(38f, 0.15f);
            paint.SheetRandom(2);
            paint.Gravity(0.5f);
            paint.Drag(0.35f);
            paint.SizeOverLife((0f, 0.5f), (0.3f, 1f), (1f, 1.15f));
            paint.OverLife(Fade((1f, 0f), (0.9f, 0.5f), (0f, 1f)));

            var glow = Sys(root, "PaintGlow", MPaintGlow);
            glow.Life(0.25f, 0.45f);
            glow.Speed(3f, 8f);
            glow.Size(0.4f, 0.9f);
            glow.Rotation();
            glow.ColorRandom(paintColors);
            glow.AddBurst(10);
            glow.ShapeConeX(30f, 0.1f);
            glow.SheetRandom(2);
            glow.Drag(0.35f);
            glow.OverLife(Fade((1f, 0f), (0f, 1f)));

            Ring(root, Vector3.zero, Hdr(DriveGreen, 2f), 2.2f, 0.22f);
            Streaks(root, Vector3.zero, Hdr(DriveLime, 2f), 20, 6f, 14f, 0.12f, coneAngle: 45f);
            LightFlash(root, new Vector3(0f, 0f, -0.5f), DriveGreen, 4f, 8f, 0.18f);
            return root;
        }

        static GameObject DriveParry()
        {
            var root = Begin(VfxIds.DriveParry, 1f, loop: true, linger: 0.3f);
            var shell = Child(root, "Shell", new Vector3(0f, 0.95f, 0f));
            shell.AddComponent<MeshFilter>().sharedMesh = Sphere();
            var mr = shell.AddComponent<MeshRenderer>();
            mr.sharedMaterial = Shell("M_ParryShell", Hdr(DriveGreen, 1.3f));
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var pulse = shell.AddComponent<VfxShellPulse>();
            pulse.baseScale = 1.9f;

            var sparkle = Sys(root, "Sparkles", MSpark, new Vector3(0f, 0.95f, 0f));
            sparkle.Looping(24f);
            sparkle.Life(0.3f, 0.5f);
            sparkle.Size(0.03f, 0.07f);
            sparkle.Tint(Hdr(DriveCyan, 2f));
            sparkle.ShapeSphere(0.92f, 0f);
            sparkle.Velocity(Vector3.zero, orbitalY: 2f);
            sparkle.OverLife(Fade((0f, 0f), (1f, 0.3f), (0f, 1f)));

            GroundGlow(root, Hdr(DriveGreen, 1f), 2.4f, 0.5f, loop: true);
            LightFlash(root, new Vector3(0f, 1f, -0.8f), DriveGreen, 3.5f, 4f, 0.08f, sustain: 0.55f, flicker: 0.15f);
            return root;
        }

        static GameObject DriveRush()
        {
            var root = Begin(VfxIds.DriveRush, 1f, loop: true, linger: 0.35f);
            var lines = Sys(root, "SpeedLines", MSpark);
            lines.Looping(70f);
            lines.Life(0.1f, 0.2f);
            lines.Size(0.04f, 0.08f);
            lines.ColorBetween(Hdr(DriveGreen, 2f), Hdr(DriveLime, 2f));
            lines.ShapeBox(new Vector3(0.5f, 1.6f, 0.4f), new Vector3(-0.1f, 0.9f, 0f));
            lines.Velocity(new Vector3(-9f, 0f, 0f));
            lines.Stretch(0.5f, 0.06f);

            var wisps = Sys(root, "InkWisps", MInk);
            wisps.Looping(18f);
            wisps.Life(0.2f, 0.35f);
            wisps.Size(0.5f, 0.9f);
            wisps.Rotation(-20f, 20f);
            wisps.ColorBetween(Hdr(DriveGreen, 1.2f), Hdr(DriveCyan, 1.2f));
            wisps.ShapeBox(new Vector3(0.4f, 1.4f, 0.3f), new Vector3(-0.3f, 0.9f, 0f));
            wisps.SheetRandom(2);
            wisps.Velocity(new Vector3(-3.5f, 0f, 0f));
            wisps.OverLife(Fade((0f, 0f), (0.9f, 0.2f), (0f, 1f)));

            var skid = Sys(root, "Skid", MSmoke, new Vector3(-0.1f, 0.05f, 0f));
            skid.Looping(28f);
            skid.Life(0.3f, 0.5f);
            skid.Size(0.2f, 0.4f);
            skid.Rotation();
            skid.Tint(Dust);
            skid.ShapeBox(new Vector3(0.3f, 0.02f, 0.3f));
            skid.SheetRandom(2);
            skid.Velocity(new Vector3(-1.6f, 0.4f, 0f));
            skid.SizeOverLife((0f, 0.6f), (1f, 1.6f));
            skid.OverLife(Fade((0.8f, 0f), (0f, 1f)));

            LightFlash(root, new Vector3(0f, 1f, -0.6f), DriveGreen, 3f, 2.5f, 0.1f, sustain: 0.8f, flicker: 0.25f);
            return root;
        }

        static GameObject Burnout()
        {
            var root = Begin(VfxIds.Burnout, 1f, loop: true, linger: 0.8f);
            var shards = Sys(root, "Shards", MShard);
            shards.Looping(40f);
            shards.Life(0.5f, 0.9f);
            shards.Speed(0.2f, 0.7f);
            shards.Size(0.1f, 0.22f);
            shards.Rotation();
            shards.Spin(-360f, 360f);
            shards.ColorBetween(Hdr(new Color(0.45f, 0.55f, 0.85f), 1.3f), Hdr(new Color(0.7f, 0.75f, 0.85f), 1.1f));
            shards.ShapeBox(new Vector3(0.6f, 1.6f, 0.3f), new Vector3(0f, 0.95f, 0f));
            shards.SheetRandom(2);
            shards.Gravity(0.8f);
            shards.OverLife(Fade((1f, 0f), (1f, 0.6f), (0f, 1f)));

            var smoke = Sys(root, "GreySmoke", MSmoke);
            smoke.Looping(14f);
            smoke.Life(0.8f, 1.2f);
            smoke.Size(0.4f, 0.7f);
            smoke.Rotation();
            smoke.Tint(new Color(0.55f, 0.55f, 0.6f, 0.55f));
            smoke.ShapeBox(new Vector3(0.5f, 1.4f, 0.3f), new Vector3(0f, 0.9f, 0f));
            smoke.SheetRandom(2);
            smoke.Velocity(new Vector3(0f, 0.5f, 0f));
            smoke.SizeOverLife((0f, 0.6f), (1f, 1.5f));
            smoke.OverLife(Fade((0f, 0f), (0.8f, 0.3f), (0f, 1f)));
            return root;
        }

        // ================================================================== 3. Kaito: blue-white ki

        static readonly Vector3 Hands = new Vector3(0.45f, 1.15f, 0f);

        static GameObject KaitoKiCharge()
        {
            var root = Begin(VfxIds.KaitoKiCharge, 0.55f);
            var conv = Sys(root, "Converge", MSpark, Hands);
            conv.Stream(140f, 0.35f);
            conv.Life(0.25f, 0.3f);
            conv.Speed(-2.6f, -2.2f);
            conv.Size(0.04f, 0.08f);
            conv.ColorBetween(Hdr(KiBlue, 2f), Hdr(KiPurple, 2f));
            conv.ShapeSphere(0.7f, 0f);
            conv.Stretch(0.6f, 0.05f);

            var core = Sys(root, "Core", MGlow, Hands);
            core.Life(0.5f, 0.5f);
            core.Size(0.8f, 0.8f);
            core.Tint(Hdr(KiCore, 2f));
            core.AddBurst(1);
            core.SizeOverLife((0f, 0.1f), (0.8f, 0.9f), (1f, 0.6f));
            core.OverLife(Fade((0.2f, 0f), (1f, 0.7f), (0f, 1f)));

            var wisps = Sys(root, "Wisps", MSmokeAdd, Hands);
            wisps.Stream(40f, 0.4f);
            wisps.Life(0.2f, 0.3f);
            wisps.Size(0.25f, 0.45f);
            wisps.Rotation();
            wisps.Spin(-300f, 300f);
            wisps.Tint(Hdr(KiPurple, 1.5f));
            wisps.ShapeSphere(0.25f);
            wisps.SheetRandom(2);
            wisps.OverLife(Fade((0f, 0f), (1f, 0.3f), (0f, 1f)));

            Lightning(root, "Arcs", Hands, MBeam, Grad((Hdr(KiCore, 1.5f), 0f), (Hdr(KiBlue, 1.5f), 1f)),
                VfxLightning.Shape.Around, 2, 0.28f, -0.2f, 0.2f, 0.025f, lifetime: 0.45f, jitter: 0.06f);
            LightFlash(root, Hands + new Vector3(0f, 0f, -0.4f), KiBlue, 2.5f, 3f, 0.15f, sustain: 0.6f);
            return root;
        }

        static GameObject KaitoKiOrb()
        {
            var root = Begin(VfxIds.KaitoKiOrb, 1f, loop: true, linger: 0.35f, preview: new Vector3(0.6f, 1.15f, 0f));
            var core = Sys(root, "Core", MGlow);
            core.Looping(40f);
            core.Life(0.1f, 0.14f);
            core.Size(0.5f, 0.6f);
            core.Tint(Hdr(KiCore, 2.5f));

            var swirl = Sys(root, "Swirl", MSmokeAdd);
            swirl.Looping(70f);
            swirl.Life(0.15f, 0.22f);
            swirl.Size(0.5f, 0.85f);
            swirl.Rotation();
            swirl.Spin(-720f, 720f);
            swirl.Tint(Hdr(KiBlue, 2f));
            swirl.ShapeSphere(0.08f);
            swirl.SheetRandom(2);
            swirl.OverLife(Fade((0f, 0f), (1f, 0.3f), (0f, 1f)));

            var outer = Sys(root, "Outer", MSmokeAdd);
            outer.Looping(35f);
            outer.Life(0.12f, 0.18f);
            outer.Size(0.75f, 0.95f);
            outer.Rotation();
            outer.Spin(-400f, 400f);
            outer.Tint(Hdr(KiPurple, 1.2f));
            outer.SheetRandom(2);
            outer.OverLife(Fade((0f, 0f), (0.6f, 0.4f), (0f, 1f)));

            var tail = Sys(root, "Tail", MGlow);
            tail.Looping(90f);
            tail.Life(0.18f, 0.24f);
            tail.Speed(3f, 5f);
            tail.Size(0.35f, 0.5f);
            tail.ShapeConeX(8f, 0.12f, backwards: true);
            tail.OverLife(Grad(new[] { (Hdr(KiCore, 1.5f), 0f), (Hdr(KiBlue, 1.5f), 0.4f), (Hdr(KiPurple, 1.5f), 1f) }, new[] { (1f, 0f), (0f, 1f) }));
            tail.SizeOverLife((0f, 1f), (1f, 0.1f));

            var wisps = Sys(root, "TailWisps", MSmokeAdd);
            wisps.Looping(40f);
            wisps.Life(0.25f, 0.35f);
            wisps.Speed(2f, 3f);
            wisps.Size(0.35f, 0.55f);
            wisps.Rotation();
            wisps.Spin(-200f, 200f);
            wisps.Tint(Hdr(KiBlue, 1.4f));
            wisps.ShapeConeX(14f, 0.15f, backwards: true);
            wisps.SheetRandom(2);
            wisps.OverLife(Fade((0.8f, 0f), (0f, 1f)));

            Lightning(root, "Flecks", Vector3.zero, MBeam, Grad((Hdr(KiCore, 1.5f), 0f), (Hdr(KiBlue, 1.5f), 1f)),
                VfxLightning.Shape.Around, 2, 0.32f, -0.25f, 0.25f, 0.022f, showChance: 0.5f, jitter: 0.07f);
            LightFlash(root, new Vector3(0f, 0f, -0.4f), KiBlue, 3f, 3f, 0.1f, sustain: 1f, flicker: 0.2f);
            return root;
        }

        static GameObject KaitoKiMuzzle()
        {
            var root = Begin(VfxIds.KaitoKiMuzzle, 0.5f);
            Flash(root, Hands, Hdr(KiCore, 2.5f), 1.3f, 0.09f);
            Ring(root, Hands, Hdr(KiBlue, 2f), 1.3f, 0.15f);
            Streaks(root, Hands, Hdr(KiBlue, 2f), 14, 5f, 9f, 0.1f, coneAngle: 35f);
            SmokePuffs(root, Hands, Hdr(KiPurple, 1.3f), 6, 0.45f, 1.2f, 0.3f, additive: true);
            LightFlash(root, Hands + new Vector3(0f, 0f, -0.4f), KiBlue, 3f, 5f, 0.12f);
            return root;
        }

        static GameObject KaitoKiDissipate()
        {
            var root = Begin(VfxIds.KaitoKiDissipate, 0.7f, preview: new Vector3(0.6f, 1.15f, 0f));
            Flash(root, Vector3.zero, Hdr(KiCore, 2f), 1.1f, 0.08f);
            Ring(root, Vector3.zero, Hdr(KiBlue, 1.8f), 1.0f, 0.14f);
            SmokePuffs(root, Vector3.zero, Hdr(KiBlue, 1.5f), 14, 0.45f, 2f, 0.5f, additive: true);
            Streaks(root, Vector3.zero, Hdr(KiCore, 2f), 12, 3f, 7f, 0.08f);
            LightFlash(root, new Vector3(0f, 0f, -0.4f), KiBlue, 2.5f, 3f, 0.12f);
            return root;
        }

        static GameObject KaitoRisingFist()
        {
            var root = Begin(VfxIds.KaitoRisingFist, 0.6f);
            ArcMesh(root, "Arc", _arcRise, Slash("M_SlashKi", Hdr(KiBlue, 1.38f), Hdr(KiCore, 1.80f)),
                new Vector3(0.1f, 0.95f, -0.05f), Vector3.zero, 0f, 0.12f, 0.75f, 0.18f);
            ArcMesh(root, "ArcOuter", _arcRise, Slash("M_SlashKiPurple", Hdr(KiPurple, 1.10f), Hdr(KiBlue, 1.50f)),
                new Vector3(0.1f, 0.95f, -0.04f), new Vector3(0f, 0f, 8f), 0.02f, 0.13f, 0.6f, 0.15f, scale: 1.15f);
            Streaks(root, new Vector3(0.1f, 1.9f, 0f), Hdr(KiCore, 2f), 12, 3f, 7f, 0.08f, delay: 0.1f);
            LightFlash(root, new Vector3(0.2f, 1.4f, -0.6f), KiBlue, 3f, 4f, 0.15f);
            return root;
        }

        static GameObject CycloneKickSet(string id, Material ringMat, Material ringMat2, Color wind, Color light, bool fire)
        {
            var root = Begin(id, 0.8f);
            ArcMesh(root, "Ring", _ringBand, ringMat, new Vector3(0f, 1.05f, 0f), new Vector3(-28f, 0f, 0f), 0f, 0.1f, 0.8f, 0.1f, spin: 1440f, repeat: true);
            ArcMesh(root, "RingLow", _ringBand, ringMat2, new Vector3(0f, 0.8f, 0f), new Vector3(-18f, 0f, 12f), 0.05f, 0.1f, 0.6f, 0.1f, spin: 1300f, repeat: true, scale: 0.85f);

            var gust = Sys(root, "Wind", fire ? MFlame : MSpark, new Vector3(0f, 0.95f, 0f));
            gust.Stream(fire ? 50f : 70f, 0.55f);
            gust.Life(0.12f, 0.2f);
            gust.Size(fire ? 0.25f : 0.03f, fire ? 0.45f : 0.06f);
            gust.Tint(wind);
            gust.ShapeGroundCircle(0.95f, 0f);
            gust.Velocity(Vector3.zero, orbitalY: 14f);
            if (fire) gust.SheetAnimate(4);
            else gust.Stretch(0.4f, 0.05f);
            LightFlash(root, new Vector3(0f, 1f, -0.6f), light, 3f, 3f, 0.1f, sustain: 0.8f);
            return root;
        }

        static GameObject KaitoCycloneKick() => CycloneKickSet(VfxIds.KaitoCycloneKick,
            Slash("M_SlashKiWide", Hdr(KiBlue, 1.10f), Hdr(KiCore, 1.50f), new Vector4(-3f, 0f, 4f, 1f)),
            Slash("M_SlashKiPurple", Hdr(KiPurple, 1.10f), Hdr(KiBlue, 1.50f)),
            Hdr(KiCore, 2f), KiBlue, false);

        static GameObject KaitoStormFocus()
        {
            var root = Begin(VfxIds.KaitoStormFocus, 1f, loop: true, linger: 0.5f);
            Lightning(root, "Lightning", Vector3.zero, MBeam, Grad((Hdr(KiCore, 2f), 0f), (Hdr(KiPurple, 2f), 1f)),
                VfxLightning.Shape.Around, 4, 0.5f, 0.1f, 1.8f, 0.045f, jitter: 0.14f);

            var ring = Sys(root, "GroundRing", MRing, new Vector3(0f, 0.03f, 0f));
            var main = ring.main;
            main.loop = true;
            main.duration = 0.35f;
            ring.Life(0.4f, 0.4f);
            ring.Size(1.8f, 1.8f);
            ring.Tint(Hdr(KiPurple, 1.8f));
            ring.AddBurst(1);
            ring.Horizontal();
            ring.SizeOverLife((0f, 0.7f), (1f, 1.05f));
            ring.OverLife(Fade((0f, 0f), (1f, 0.3f), (0f, 1f)));

            var wisps = Sys(root, "Aura", MSmokeAdd);
            wisps.Looping(26f);
            wisps.Life(0.35f, 0.5f);
            wisps.Size(0.35f, 0.6f);
            wisps.Rotation();
            wisps.Spin(-90f, 90f);
            wisps.ColorBetween(Hdr(KiPurple, 1.2f), Hdr(KiBlue, 1.2f));
            wisps.ShapeBox(new Vector3(0.6f, 1.6f, 0.3f), new Vector3(0f, 0.9f, 0f));
            wisps.SheetRandom(2);
            wisps.Velocity(new Vector3(0f, 1.2f, 0f));
            wisps.OverLife(Fade((0f, 0f), (0.7f, 0.3f), (0f, 1f)));

            var sparks = Sys(root, "Sparks", MSpark);
            sparks.Looping(30f);
            sparks.Life(0.3f, 0.6f);
            sparks.Size(0.03f, 0.06f);
            sparks.ColorBetween(Hdr(KiCore, 2f), Hdr(KiPurple, 2f));
            sparks.ShapeGroundCircle(0.6f, 0.3f);
            sparks.Velocity(new Vector3(0f, 2.2f, 0f), orbitalY: 2f);

            LightFlash(root, new Vector3(0f, 1f, -0.6f), KiPurple, 3.5f, 3.5f, 0.1f, sustain: 0.7f, flicker: 0.5f);
            return root;
        }

        static GameObject KaitoThunderPalm()
        {
            var root = Begin(VfxIds.KaitoThunderPalm, 1f);
            var at = new Vector3(0.55f, 1.1f, 0f);
            Flash(root, at, Hdr(KiCore, 3f), 2.8f, 0.12f);
            var blast = Sys(root, "Blast", MGlow, at + new Vector3(1.1f, 0f, 0f));
            blast.Life(0.22f, 0.22f);
            blast.Size3D(new Vector3(3.2f, 1.3f, 1f));
            blast.Tint(Hdr(KiBlue, 2f));
            blast.AddBurst(1);
            blast.SizeOverLife((0f, 0.4f), (0.3f, 1f), (1f, 1.1f));
            blast.OverLife(Fade((1f, 0f), (0f, 1f)));
            Streaks(root, at, Hdr(KiCore, 2.5f), 50, 10f, 20f, 0.14f, 0.12f, 0.25f, coneAngle: 22f, length: 2f);
            Ring(root, at + new Vector3(0.3f, 0f, 0f), Hdr(KiBlue, 2f), 2f, 0.2f);
            Ring(root, at + new Vector3(0.9f, 0f, 0f), Hdr(KiPurple, 2f), 2.6f, 0.25f, 0.06f);
            Lightning(root, "Bolts", at, MBeam, Grad((Hdr(KiCore, 2f), 0f), (Hdr(KiBlue, 2f), 1f)),
                VfxLightning.Shape.Beam, 5, 0.9f, 0f, 0f, 0.06f, length: 2.8f, lifetime: 0.35f, showChance: 0.9f, jitter: 0.18f);
            var smoke = Sys(root, "Smoke", MSmokeAdd, at);
            smoke.Life(0.35f, 0.6f);
            smoke.Speed(2f, 5f);
            smoke.Size(0.5f, 0.9f);
            smoke.Rotation();
            smoke.Tint(Hdr(KiBlue, 1.2f));
            smoke.AddBurst(10, 0.03f);
            smoke.ShapeConeX(25f, 0.2f);
            smoke.SheetRandom(2);
            smoke.Drag(0.3f);
            smoke.OverLife(Fade((0.9f, 0f), (0f, 1f)));
            LightFlash(root, at + new Vector3(0.8f, 0f, -0.6f), KiBlue, 6f, 12f, 0.25f);
            return root;
        }

        // ================================================================== 4. Ren: fire

        static void Flames(GameObject root, string name, Vector3 at, int burst, float speedMin, float speedMax, float sizeMin, float sizeMax,
            float lifeMin, float lifeMax, float coneAngle = -1f, bool backwards = false, float delay = 0f, float intensity = 1.6f)
        {
            var ps = Sys(root, name, MFlame, at);
            ps.Life(lifeMin, lifeMax);
            ps.Speed(speedMin, speedMax);
            ps.Size(sizeMin, sizeMax);
            ps.Rotation(-25f, 25f);
            ps.ColorBetween(Hdr(FireOrange, intensity), Hdr(FireCore, intensity));
            ps.AddBurst(burst, delay);
            if (coneAngle < 0f) ps.ShapeSphere(0.15f);
            else ps.ShapeConeX(coneAngle, 0.1f, backwards);
            ps.SheetAnimate(4);
            ps.Velocity(new Vector3(0f, 1.2f, 0f));
            ps.Drag(0.25f);
            ps.OverLife(Fade((1f, 0f), (1f, 0.5f), (0f, 1f)));
        }

        static GameObject RenFlameOrb()
        {
            var root = Begin(VfxIds.RenFlameOrb, 1f, loop: true, linger: 0.4f, preview: new Vector3(0.6f, 1.15f, 0f));
            var core = Sys(root, "Core", MGlow);
            core.Looping(40f);
            core.Life(0.1f, 0.14f);
            core.Size(0.5f, 0.6f);
            core.Tint(Hdr(FireCore, 2.5f));

            var body = Sys(root, "Body", MFlame);
            body.Looping(80f);
            body.Life(0.16f, 0.22f);
            body.Size(0.5f, 0.8f);
            body.Rotation(-30f, 30f);
            body.ColorBetween(Hdr(FireOrange, 1.8f), Hdr(FireCore, 1.8f));
            body.ShapeSphere(0.1f);
            body.SheetAnimate(4);

            var tail = Sys(root, "Tail", MFlame);
            tail.Looping(90f);
            tail.Life(0.2f, 0.28f);
            tail.Speed(3f, 5f);
            tail.Size(0.35f, 0.6f);
            tail.Rotation(60f, 120f);
            tail.ColorBetween(Hdr(FireRed, 1.8f), Hdr(FireOrange, 1.8f));
            tail.ShapeConeX(10f, 0.14f, backwards: true);
            tail.SheetAnimate(4);
            tail.Velocity(new Vector3(0f, 0.8f, 0f));
            tail.SizeOverLife((0f, 1f), (1f, 0.3f));
            tail.OverLife(Fade((1f, 0f), (0f, 1f)));

            var embers = Sys(root, "Embers", MSpark);
            embers.Looping(30f);
            embers.Life(0.3f, 0.5f);
            embers.Speed(2f, 4f);
            embers.Size(0.03f, 0.06f);
            embers.Tint(Hdr(FireOrange, 2.5f));
            embers.ShapeConeX(25f, 0.15f, backwards: true);
            embers.Velocity(new Vector3(0f, 0.8f, 0f));
            embers.Noise(0.6f);

            LightFlash(root, new Vector3(0f, 0f, -0.4f), FireOrange, 3f, 3.5f, 0.1f, sustain: 1f, flicker: 0.35f);
            return root;
        }

        static GameObject RenFlameMuzzle()
        {
            var root = Begin(VfxIds.RenFlameMuzzle, 0.55f);
            Flash(root, Hands, Hdr(FireCore, 2.5f), 1.3f, 0.09f);
            Ring(root, Hands, Hdr(FireOrange, 2f), 1.3f, 0.15f);
            Flames(root, "Burst", Hands, 16, 2f, 5f, 0.35f, 0.65f, 0.2f, 0.32f, coneAngle: 35f);
            Embers(root, Hands, Hdr(FireOrange, 2.5f), 14, 2f, 5f, 0.6f, 0.5f);
            LightFlash(root, Hands + new Vector3(0f, 0f, -0.4f), FireOrange, 3f, 5f, 0.12f);
            return root;
        }

        static GameObject RenFlameDissipate()
        {
            var root = Begin(VfxIds.RenFlameDissipate, 0.8f, preview: new Vector3(0.6f, 1.15f, 0f));
            Flash(root, Vector3.zero, Hdr(FireCore, 2f), 1.1f, 0.08f);
            Flames(root, "Puffs", Vector3.zero, 12, 0.8f, 2.2f, 0.35f, 0.6f, 0.25f, 0.4f);
            Embers(root, Vector3.zero, Hdr(FireOrange, 2.5f), 16, 1.5f, 4f, -0.2f, 0.6f);
            SmokePuffs(root, Vector3.zero, new Color(0.2f, 0.17f, 0.15f, 0.45f), 5, 0.5f, 0.8f, 0.7f, delay: 0.05f);
            LightFlash(root, new Vector3(0f, 0f, -0.4f), FireOrange, 2.5f, 3f, 0.12f);
            return root;
        }

        static GameObject RenRisingFlame()
        {
            var root = Begin(VfxIds.RenRisingFlame, 1.1f);
            var column = Sys(root, "Column", MFlame);
            column.Stream(240f, 0.5f);
            column.Life(0.22f, 0.38f);
            column.Speed(0f, 0.3f);
            column.Size(0.5f, 1.0f);
            column.Rotation(-25f, 25f);
            column.ColorBetween(Hdr(FireOrange, 1.8f), Hdr(FireCore, 1.8f));
            column.ShapeBox(new Vector3(0.5f, 2.4f, 0.4f), new Vector3(0.15f, 1.3f, 0f));
            column.SheetAnimate(4);
            column.Velocity(new Vector3(0f, 3f, 0f), orbitalY: 6f);
            column.OverLife(Fade((1f, 0f), (1f, 0.5f), (0f, 1f)));

            var fire = Slash("M_SlashFire", Hdr(FireOrange, 1.38f), Hdr(FireCore, 1.80f), new Vector4(-2.5f, -0.5f, 3f, 1f));
            ArcMesh(root, "Arc", _arcRise, fire, new Vector3(0.1f, 1.0f, -0.05f), Vector3.zero, 0f, 0.14f, 0.9f, 0.22f);
            ArcMesh(root, "ArcBack", _arcRise, Slash("M_SlashFireRed", Hdr(FireRed, 1.38f), Hdr(FireOrange, 1.80f)),
                new Vector3(0.1f, 1.15f, 0.05f), new Vector3(0f, 40f, 12f), 0.08f, 0.14f, 0.8f, 0.2f, scale: 1.25f);

            var embers = Sys(root, "Embers", MSpark, new Vector3(0.15f, 0.6f, 0f));
            embers.Stream(130f, 0.5f);
            embers.Life(0.4f, 0.8f);
            embers.Speed(2f, 5f);
            embers.Size(0.03f, 0.07f);
            embers.ColorBetween(Hdr(FireOrange, 2.5f), Hdr(FireCore, 2.5f));
            embers.ShapeConeUp(25f, 0.3f);
            embers.Noise(0.8f);
            embers.OverLife(Fade((1f, 0f), (0f, 1f)));

            var ground = Sys(root, "GroundFire", MFlame, new Vector3(0.1f, 0.05f, 0f));
            ground.Life(0.3f, 0.45f);
            ground.Speed(0.5f, 1.5f);
            ground.Size(0.4f, 0.7f);
            ground.ColorBetween(Hdr(FireOrange, 1.6f), Hdr(FireCore, 1.6f));
            ground.AddBurst(10);
            ground.ShapeGroundCircle(0.45f, 0f);
            ground.SheetAnimate(4);
            ground.Velocity(new Vector3(0f, 1f, 0f));

            SmokePuffs(root, new Vector3(0.1f, 1.8f, 0f), new Color(0.2f, 0.16f, 0.14f, 0.4f), 6, 0.8f, 0.8f, 0.9f, delay: 0.25f);
            LightFlash(root, new Vector3(0.2f, 1.3f, -0.7f), FireOrange, 5f, 8f, 0.25f, sustain: 0.5f, flicker: 0.3f);
            return root;
        }

        static GameObject RenDragonHeel()
        {
            var root = Begin(VfxIds.RenDragonHeel, 0.7f);
            ArcMesh(root, "Arc", _arcHeel, Slash("M_SlashFire", Hdr(FireOrange, 1.38f), Hdr(FireCore, 1.80f)),
                new Vector3(0.3f, 1.15f, -0.05f), Vector3.zero, 0f, 0.12f, 0.8f, 0.18f);
            var impact = new Vector3(1.05f, 0.65f, 0f);
            Flash(root, impact, Hdr(FireCore, 2.5f), 1.4f, 0.1f, 0.1f);
            Flames(root, "Burst", impact, 16, 1.5f, 4.5f, 0.4f, 0.75f, 0.25f, 0.4f, delay: 0.1f);
            var e = Sys(root, "Embers", MSpark, impact);
            e.Life(0.35f, 0.7f);
            e.Speed(2f, 5f);
            e.Size(0.03f, 0.07f);
            e.Tint(Hdr(FireOrange, 2.5f));
            e.AddBurst(18, 0.1f);
            e.ShapeSphere(0.1f);
            e.Gravity(0.6f);
            LightFlash(root, impact + new Vector3(0f, 0f, -0.5f), FireOrange, 3.5f, 6f, 0.15f, 0.08f);
            return root;
        }

        static GameObject RenCycloneKick() => CycloneKickSet(VfxIds.RenCycloneKick,
            Slash("M_SlashFireWide", Hdr(FireOrange, 1.10f), Hdr(FireCore, 1.50f), new Vector4(-3f, 0f, 4f, 1f)),
            Slash("M_SlashFireRed", Hdr(FireRed, 1.38f), Hdr(FireOrange, 1.80f)),
            Hdr(FireOrange, 1.8f), FireOrange, true);

        static GameObject RenBurn()
        {
            var root = Begin(VfxIds.RenBurn, 1f, loop: true, linger: 0.8f);
            var embers = Sys(root, "Embers", MSpark);
            embers.Looping(40f);
            embers.Life(0.4f, 0.8f);
            embers.Size(0.025f, 0.06f);
            embers.ColorBetween(Hdr(FireOrange, 2.5f), Hdr(FireCore, 2.5f));
            embers.ShapeBox(new Vector3(0.6f, 1.6f, 0.3f), new Vector3(0f, 0.9f, 0f));
            embers.Velocity(new Vector3(0f, 1.6f, 0f));
            embers.Noise(0.7f);
            embers.OverLife(Fade((1f, 0f), (0f, 1f)));

            var licks = Sys(root, "Licks", MFlame);
            licks.Looping(20f);
            licks.Life(0.22f, 0.32f);
            licks.Size(0.25f, 0.45f);
            licks.Rotation(-20f, 20f);
            licks.ColorBetween(Hdr(FireRed, 1.6f), Hdr(FireOrange, 1.6f));
            licks.ShapeBox(new Vector3(0.5f, 1.5f, 0.3f), new Vector3(0f, 0.9f, 0f));
            licks.SheetAnimate(4);
            licks.Velocity(new Vector3(0f, 1f, 0f));

            LightFlash(root, new Vector3(0f, 1f, -0.6f), FireOrange, 2.5f, 1.8f, 0.1f, sustain: 1f, flicker: 0.5f);
            return root;
        }

        static GameObject RenGroundFire()
        {
            var root = Begin(VfxIds.RenGroundFire, 1.6f);
            var fire = Sys(root, "Patches", MFlame);
            fire.Stream(70f, 1.0f);
            fire.Life(0.3f, 0.5f);
            fire.Speed(0f, 0.2f);
            fire.Size(0.35f, 0.7f);
            fire.Rotation(-15f, 15f);
            fire.ColorBetween(Hdr(FireOrange, 1.6f), Hdr(FireCore, 1.6f));
            fire.ShapeBox(new Vector3(2f, 0.02f, 0.6f), new Vector3(0.6f, 0.1f, 0f));
            fire.SheetAnimate(4);
            fire.Velocity(new Vector3(0f, 0.7f, 0f));
            fire.SizeOverLife((0f, 0.6f), (0.4f, 1f), (1f, 0.7f));

            var embers = Sys(root, "Embers", MSpark);
            embers.Stream(25f, 1.1f);
            embers.Life(0.5f, 0.9f);
            embers.Size(0.025f, 0.05f);
            embers.Tint(Hdr(FireOrange, 2.5f));
            embers.ShapeBox(new Vector3(2f, 0.02f, 0.6f), new Vector3(0.6f, 0.15f, 0f));
            embers.Velocity(new Vector3(0f, 1.4f, 0f));
            embers.Noise(0.6f);

            var glow = Sys(root, "Glow", MGlow, new Vector3(0.6f, 0.03f, 0f));
            glow.Life(1.4f, 1.4f);
            glow.Size3D(new Vector3(3f, 1.4f, 1f));
            glow.Tint(Hdr(FireOrange, 1.2f));
            glow.AddBurst(1);
            glow.Horizontal();
            glow.OverLife(Fade((0f, 0f), (0.9f, 0.1f), (0.7f, 0.7f), (0f, 1f)));

            LightFlash(root, new Vector3(0.6f, 0.4f, -0.6f), FireOrange, 3.5f, 3f, 0.3f, sustain: 0.7f, flicker: 0.4f);
            return root;
        }

        // ================================================================== 5. super body auras

        static GameObject KaitoSuperAura()
        {
            var root = Begin(VfxIds.KaitoSuperAura, 1f, loop: true, linger: 0.5f);
            var ki = Grad((Hdr(KiCore, 1.8f), 0f), (Hdr(KiBlue, 1.8f), 1f));
            Lightning(root, "BodyArcs", Vector3.zero, MBeam, ki, VfxLightning.Shape.Around, 4, 0.42f, 0.85f, 1.65f, 0.035f, jitter: 0.1f);
            Lightning(root, "ArmTendrils", new Vector3(0.22f, 1.2f, 0f), MBeam, Grad((Hdr(KiCore, 2f), 0f), (Hdr(KiPurple, 1.8f), 1f)),
                VfxLightning.Shape.Beam, 2, 0.25f, 0f, 0f, 0.03f, length: 0.7f, showChance: 0.6f, jitter: 0.12f);
            Lightning(root, "ArmTendrilsBack", new Vector3(-0.22f, 1.2f, 0f), MBeam, ki,
                VfxLightning.Shape.Around, 2, 0.32f, -0.1f, 0.25f, 0.025f, showChance: 0.5f, jitter: 0.1f);

            var ink = Sys(root, "PurpleInk", MInk);
            ink.Looping(26f);
            ink.Life(0.35f, 0.6f);
            ink.Size(0.45f, 0.85f);
            ink.Rotation();
            ink.Spin(-90f, 90f);
            ink.ColorBetween(Hdr(KiPurple, 1.1f), Hdr(new Color(0.35f, 0.2f, 0.8f), 1f));
            ink.ShapeBox(new Vector3(0.6f, 1.5f, 0.3f), new Vector3(0f, 0.95f, 0f));
            ink.SheetRandom(2);
            ink.Velocity(new Vector3(0f, 1.1f, 0f), orbitalY: 1.5f);
            ink.OverLife(Fade((0f, 0f), (0.8f, 0.25f), (0f, 1f)));
            ink.SizeOverLife((0f, 0.6f), (1f, 1.3f));

            var wisps = Sys(root, "BlueWisps", MSmokeAdd);
            wisps.Looping(30f);
            wisps.Life(0.3f, 0.5f);
            wisps.Size(0.3f, 0.55f);
            wisps.Rotation();
            wisps.Tint(Hdr(KiBlue, 1.2f));
            wisps.ShapeBox(new Vector3(0.5f, 1.6f, 0.3f), new Vector3(0f, 0.9f, 0f));
            wisps.SheetRandom(2);
            wisps.Velocity(new Vector3(0f, 1.6f, 0f));
            wisps.OverLife(Fade((0f, 0f), (0.7f, 0.3f), (0f, 1f)));

            var sparks = Sys(root, "Sparks", MSpark);
            sparks.Looping(45f);
            sparks.Life(0.3f, 0.6f);
            sparks.Size(0.025f, 0.055f);
            sparks.ColorBetween(Hdr(KiCore, 2f), Hdr(KiBlue, 2f));
            sparks.ShapeBox(new Vector3(0.7f, 1.6f, 0.3f), new Vector3(0f, 0.9f, 0f));
            sparks.Velocity(new Vector3(0f, 2.2f, 0f));
            sparks.Stretch(0.4f, 0.04f);

            GroundGlow(root, Hdr(KiBlue, 1.2f), 2.2f, 0.6f, loop: true);
            LightFlash(root, new Vector3(0f, 1.1f, -0.7f), KiBlue, 4f, 4f, 0.08f, sustain: 0.8f, flicker: 0.4f);
            return root;
        }

        static GameObject RenSuperAura()
        {
            var root = Begin(VfxIds.RenSuperAura, 1f, loop: true, linger: 0.7f);
            var shoulders = Sys(root, "ShoulderFlames", MFlame);
            shoulders.Looping(70f);
            shoulders.Life(0.25f, 0.4f);
            shoulders.Size(0.3f, 0.55f);
            shoulders.Rotation(-20f, 20f);
            shoulders.ColorBetween(Hdr(FireOrange, 1.6f), Hdr(FireCore, 1.6f));
            shoulders.ShapeBox(new Vector3(0.55f, 0.12f, 0.3f), new Vector3(0f, 1.42f, 0f));
            shoulders.SheetAnimate(4);
            shoulders.Velocity(new Vector3(0f, 1.8f, 0f));
            shoulders.OverLife(Fade((0f, 0f), (1f, 0.15f), (0f, 1f)));

            var licks = Sys(root, "BodyLicks", MFlame);
            licks.Looping(28f);
            licks.Life(0.2f, 0.32f);
            licks.Size(0.25f, 0.45f);
            licks.Rotation(-20f, 20f);
            licks.ColorBetween(Hdr(FireRed, 1.5f), Hdr(FireOrange, 1.5f));
            licks.ShapeBox(new Vector3(0.5f, 1.3f, 0.3f), new Vector3(0f, 0.75f, 0f));
            licks.SheetAnimate(4);
            licks.Velocity(new Vector3(0f, 1.2f, 0f));

            var storm = Sys(root, "EmberStorm", MSpark);
            storm.Looping(90f);
            storm.Life(0.6f, 1.1f);
            storm.Size(0.025f, 0.06f);
            storm.ColorBetween(Hdr(FireOrange, 2.5f), Hdr(FireCore, 2.5f));
            storm.ShapeGroundCircle(0.75f, 0.6f);
            storm.Velocity(new Vector3(0f, 1.8f, 0f), orbitalY: 3f);
            storm.Noise(0.8f);
            storm.OverLife(Fade((1f, 0f), (1f, 0.6f), (0f, 1f)));

            var smoke = Sys(root, "HeatSmoke", MSmoke);
            smoke.Looping(8f);
            smoke.Life(0.8f, 1.2f);
            smoke.Size(0.5f, 0.9f);
            smoke.Rotation();
            smoke.Tint(new Color(0.18f, 0.13f, 0.12f, 0.4f));
            smoke.ShapeBox(new Vector3(0.4f, 0.2f, 0.3f), new Vector3(0f, 1.6f, 0f));
            smoke.SheetRandom(2);
            smoke.Velocity(new Vector3(0f, 0.9f, 0f));
            smoke.SizeOverLife((0f, 0.6f), (1f, 1.6f));
            smoke.OverLife(Fade((0f, 0f), (0.8f, 0.3f), (0f, 1f)));

            GroundGlow(root, Hdr(FireOrange, 1.2f), 2.4f, 0.6f, loop: true);
            LightFlash(root, new Vector3(0f, 1.1f, -0.7f), FireOrange, 4f, 4f, 0.08f, sustain: 0.8f, flicker: 0.5f);
            return root;
        }

        // ================================================================== 6. cinematic

        static void Firework(GameObject root, Vector3 at, Color c, float delay, int count = 60)
        {
            Flash(root, at, Hdr(UnityEngine.Color.Lerp(c, UnityEngine.Color.white, 0.5f), 1.5f), 1.6f, 0.12f, delay);
            var ps = Sys(root, "Firework", MSpark, at);
            ps.Life(0.8f, 1.2f);
            ps.Speed(4.5f, 6f);
            ps.Size(0.07f, 0.11f);
            ps.ColorBetween(Hdr(c, 2.5f), Hdr(UnityEngine.Color.Lerp(c, UnityEngine.Color.white, 0.4f), 2.5f));
            ps.AddBurst(count, delay);
            ps.ShapeSphere(0.05f);
            ps.Gravity(0.35f);
            ps.Drag(0.25f);
            ps.Stretch(1.2f, 0.06f);
            ps.OverLife(Fade((1f, 0f), (1f, 0.5f), (0f, 1f)));
            var glitter = Sys(root, "Glitter", MSpark, at);
            glitter.Life(0.4f, 0.8f);
            glitter.Speed(1.5f, 3f);
            glitter.Size(0.02f, 0.04f);
            glitter.Tint(Hdr(UnityEngine.Color.white, 2f));
            glitter.AddBurst(count / 2, delay + 0.35f);
            glitter.ShapeSphere(0.6f);
            glitter.Gravity(0.5f);
            glitter.Noise(0.6f, 4f);
            glitter.OverLife(Fade((0f, 0f), (1f, 0.2f), (0f, 1f)));
        }

        /// <summary>C03: firework bursts behind the VS splash.</summary>
        static GameObject CineVsFireworks()
        {
            var root = Begin(VfxIds.VsFireworks, 2f);
            Firework(root, new Vector3(-0.8f, 2.4f, 1.5f), new Color(1f, 0.75f, 0.2f), 0f);
            Firework(root, new Vector3(1.9f, 2.6f, 1.5f), new Color(0.3f, 0.6f, 1f), 0.2f);
            Firework(root, new Vector3(0.6f, 2.1f, 2f), new Color(1f, 0.35f, 0.6f), 0.45f, 80);
            Firework(root, new Vector3(-1.4f, 1.8f, 2f), new Color(1f, 0.5f, 0.15f), 0.7f, 40);
            Firework(root, new Vector3(2.6f, 1.9f, 2f), new Color(0.6f, 0.9f, 1f), 0.85f, 40);
            return root;
        }

        /// <summary>C02: venue haze for the intro: low smoke, a spotlight shaft and dust motes in the light.</summary>
        static GameObject CineIntroHaze()
        {
            var root = Begin(VfxIds.IntroHaze, 1f, loop: true, linger: 1.5f);
            var haze = Sys(root, "FloorHaze", MSmoke, new Vector3(0.6f, 0.25f, 0.8f));
            haze.Looping(6f);
            haze.Life(3f, 4f);
            haze.Size(1.6f, 2.6f);
            haze.Rotation();
            haze.Spin(-8f, 8f);
            haze.Tint(new Color(0.6f, 0.62f, 0.75f, 0.22f));
            haze.ShapeBox(new Vector3(6f, 0.3f, 2f));
            haze.SheetRandom(2);
            haze.Velocity(new Vector3(0.15f, 0.03f, 0f));
            haze.OverLife(Fade((0f, 0f), (1f, 0.3f), (1f, 0.7f), (0f, 1f)));
            var shaft = Sys(root, "SpotShaft", MGlow, new Vector3(0f, 2.2f, 0.4f));
            var main = shaft.main;
            main.loop = true;
            main.duration = 1f;
            shaft.Life(1.2f, 1.2f);
            shaft.Size3D(new Vector3(1.4f, 5f, 1f));
            shaft.Tint(new Color(0.75f, 0.8f, 1f, 0.18f));
            shaft.AddBurst(1);
            shaft.OverLife(Fade((0f, 0f), (1f, 0.3f), (1f, 0.7f), (0f, 1f)));
            var motes = Sys(root, "DustMotes", MSpark, new Vector3(0f, 1.4f, 0.2f));
            motes.Looping(14f);
            motes.Life(2f, 3f);
            motes.Size(0.015f, 0.03f);
            motes.Tint(new Color(1f, 0.95f, 0.85f, 0.7f));
            motes.ShapeBox(new Vector3(1.2f, 2.6f, 0.8f));
            motes.Noise(0.12f, 0.6f);
            motes.OverLife(Fade((0f, 0f), (1f, 0.3f), (1f, 0.7f), (0f, 1f)));
            return root;
        }

        /// <summary>C11: Kaito's win burst, ki erupting off the body.</summary>
        static GameObject CineWinKaito()
        {
            var root = Begin(VfxIds.WinKaito, 1.8f);
            Ring(root, new Vector3(0f, 0.03f, 0f), Hdr(KiBlue, 1.8f), 3.2f, 0.45f, 0f, ground: true);
            var wisps = Sys(root, "KiErupt", MSmokeAdd, new Vector3(0f, 0.4f, 0f));
            wisps.Stream(70f, 0.6f);
            wisps.Life(0.5f, 0.8f);
            wisps.Speed(1f, 2f);
            wisps.Size(0.5f, 0.9f);
            wisps.Rotation();
            wisps.ColorBetween(Hdr(KiBlue, 1.3f), Hdr(KiPurple, 1.2f));
            wisps.ShapeConeUp(20f, 0.35f);
            wisps.SheetRandom(2);
            wisps.Velocity(new Vector3(0f, 1.5f, 0f), orbitalY: 2f);
            wisps.OverLife(Fade((0f, 0f), (0.9f, 0.2f), (0f, 1f)));
            Embers(root, new Vector3(0f, 0.8f, 0f), Hdr(KiCore, 2.5f), 50, 2f, 5f, -0.4f, 1f);
            Lightning(root, "Arcs", Vector3.zero, MBeam, Grad((Hdr(KiCore, 1.8f), 0f), (Hdr(KiBlue, 1.8f), 1f)),
                VfxLightning.Shape.Around, 3, 0.5f, 0.2f, 1.9f, 0.035f, lifetime: 0.7f);
            LightFlash(root, new Vector3(0f, 1.2f, -0.7f), KiBlue, 5f, 6f, 0.6f, sustain: 0.4f);
            return root;
        }

        /// <summary>C11: Ren's win burst, a ring of fire and an ember storm.</summary>
        static GameObject CineWinRen()
        {
            var root = Begin(VfxIds.WinRen, 2f);
            Ring(root, new Vector3(0f, 0.03f, 0f), Hdr(FireOrange, 1.8f), 3.2f, 0.45f, 0f, ground: true);
            var ring = Sys(root, "FireRing", MFlame, new Vector3(0f, 0.05f, 0f));
            ring.Stream(90f, 0.7f);
            ring.Life(0.3f, 0.5f);
            ring.Size(0.4f, 0.7f);
            ring.ColorBetween(Hdr(FireOrange, 1.6f), Hdr(FireCore, 1.6f));
            ring.ShapeGroundCircle(0.8f, 0f);
            ring.SheetAnimate(4);
            ring.Velocity(new Vector3(0f, 1.4f, 0f));
            var storm = Sys(root, "EmberStorm", MSpark, new Vector3(0f, 0.1f, 0f));
            storm.Stream(160f, 0.9f);
            storm.Life(0.8f, 1.4f);
            storm.Size(0.025f, 0.06f);
            storm.ColorBetween(Hdr(FireOrange, 2.5f), Hdr(FireCore, 2.5f));
            storm.ShapeGroundCircle(1f, 1f);
            storm.Velocity(new Vector3(0f, 2.4f, 0f), orbitalY: 2.5f);
            storm.Noise(0.8f);
            storm.OverLife(Fade((1f, 0f), (1f, 0.6f), (0f, 1f)));
            SmokePuffs(root, new Vector3(0f, 1.6f, 0f), new Color(0.2f, 0.15f, 0.13f, 0.35f), 6, 1f, 0.6f, 1.4f, delay: 0.3f);
            LightFlash(root, new Vector3(0f, 1.1f, -0.7f), FireOrange, 5f, 6f, 0.6f, sustain: 0.6f, flicker: 0.4f);
            return root;
        }
    }
}
