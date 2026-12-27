using ConceptHaus.Fighting.View.Sound;
using UnityEngine;
using ConceptHaus.Fighting.View.Vfx;

namespace ConceptHaus.Fighting.View
{
    /// <summary>
    /// The second match entrance: Kaito waits on his knees in the dark, Ren comes strolling in behind him, the water rises, their
    /// kicks cross, and both are thrown back into the guard. Every shot has a room and a light of its own (<see cref="IntroLook"/>).
    /// The clips are made on this clock (ArtSource/Blender/anim/clips_entrance2.py): change the times in both places, and build the
    /// paint again after a change to Ren's fire kick (IntroEffects takes the way of the foot from the clip).
    /// </summary>
    public sealed class KicksIntro : MatchIntro
    {
        // Frames at which the shots end.
        const int AloneEnd = 84, BehindEnd = 144, ClosedEnd = 186, HearsEnd = 258, NoHurryEnd = 324, FireKickEnd = 384, OpenEnd = 432, WaterEnd = 510,
            AboveEnd = 558, FaceEnd = 618, CrossEnd = 660, ThrownEnd = 696, CutFrame = 768;
        /// <summary>When the two shins meet.</summary>
        public const float ContactTime = 634f / Fps;
        /// <summary>When the picture splits in two, one half for each.</summary>
        public const float SplitScreenTime = ThrownEnd / Fps;
        /// <summary>When Ren's kick starts, for the fire that follows his foot.</summary>
        public const float FireKickTime = NoHurryEnd / Fps;
        public override float CutTime => CutFrame / Fps;
        public override float KnockTime => ContactTime;

        /// <summary>Where the shins meet, and the paint of both with them.</summary>
        public static readonly Vector3 CrossPoint = new Vector3(0f, 1.50f, 0f);

        // ---------------------------------------------------------------- the fighters

        /// <summary>One section of a clip: the first and last frame it is seen, on the clock of the entrance.</summary>
        readonly struct Run
        {
            public readonly int From, To;
            public Run(int from, int to) { From = from; To = to; }
        }

        /// <summary>Frames between two sections of a clip.</summary>
        const int Gap = 40;
        static readonly Run[] KaitoRuns = { new Run(0, HearsEnd), new Run(FireKickEnd, WaterEnd), new Run(WaterEnd, AboveEnd), new Run(AboveEnd, FaceEnd), new Run(FaceEnd, ThrownEnd), new Run(ThrownEnd, CutFrame) };
        static readonly Run[] RenRuns = { new Run(AloneEnd, HearsEnd), new Run(HearsEnd, NoHurryEnd), new Run(NoHurryEnd, FireKickEnd), new Run(WaterEnd, AboveEnd), new Run(AboveEnd, FaceEnd), new Run(FaceEnd, ThrownEnd), new Run(ThrownEnd, CutFrame) };

        /// <summary>Metres Ren walks in a second, by the steps of the clip on his own legs.</summary>
        const float Stroll = 0.0125f * Fps * 1.05f;
        /// <summary>How far apart they stand when the shins cross, and how far back each is thrown.</summary>
        const float KaitoAt = -0.62f, RenAt = 0.624f, ThrownTo = 1.35f;
        /// <summary>Ren's depth in the kick, so that his shin lies on Kaito's and not in it.</summary>
        const float RenDeep = 0.10f;
        /// <summary>Under the floor, for a fighter who is not in the shot.</summary>
        static readonly Vector3 Away = new Vector3(0f, -30f, 0f);
        /// <summary>Where Ren stands for his half of the split picture: out of Kaito's light.</summary>
        static readonly Vector3 Apart = new Vector3(20f, 0f, 0f);

        public override bool Fighter(float t, int player, out Placement p, bool p2First = false)
        {
            p = default;
            if (t >= CutTime) return false;
            bool kaito = player == (p2First ? 2 : 1);
            var runs = kaito ? KaitoRuns : RenRuns;
            float frame = t * Fps;
            int run = 0;
            while (run + 1 < runs.Length && frame >= runs[run + 1].From) run++;
            p.Key = FighterAnimationSet.Keys.Intro2;
            p.Fallback = FighterAnimationSet.Keys.Idle;
            bool seen = frame >= runs[run].From && frame < runs[run].To;
            p.Seconds = (Mathf.Clamp(frame, runs[run].From, runs[run].To) - runs[0].From + Gap * run) / Fps;
            p.Take = seen ? Index(t) + 1 : 0;
            p.Feet = Away;
            p.Yaw = 180f;
            if (seen) { if (kaito) Kaito(t, ref p); else Ren(t, ref p); }
            else if (t < Covered) p.Feet = new Vector3(2.6f, 0f, 1f); // drawn once under the paint, so that his first shot does not wait for it
            if (p2First)
            {
                p.Mirrored = true;
                p.Feet.x = -p.Feet.x;
                p.Yaw = -p.Yaw;
            }
            return true;
        }

        void Kaito(float t, ref Placement p)
        {
            var shot = ShotAt(t);
            p.Feet = Vector3.zero;
            p.Lids = shot <= Shot.Done ? 0f : Lids(t);
            switch (shot)
            {
                case Shot.WaterRises: p.Yaw = 200f; break;
                case Shot.FromAbove: p.Feet.x = -0.95f; p.Yaw = 90f; break;
                case Shot.FaceToFace: p.Feet.x = -0.31f; p.Yaw = 90f; break;
                case Shot.KicksCross: case Shot.ThrownBack: p.Feet.x = -Thrown(t, -KaitoAt); p.Yaw = 90f; break;
                case Shot.Versus: p.Yaw = 160f; break;
            }
        }

        void Ren(float t, ref Placement p)
        {
            p.Feet = Vector3.zero;
            switch (ShotAt(t))
            {
                case Shot.EyesClosed: p.Feet = Away; break;
                case Shot.BehindHim: Walk(ref p, new Vector3(0.95f, 0f, 2.5f), 185f, t - 114f / Fps); break;
                case Shot.HearsHim: Walk(ref p, new Vector3(1.75f, 0f, 4.6f), 195f, t - 222f / Fps); break;
                case Shot.NoHurry: p.Yaw = 168f; p.Smile = 0.6f * Smooth((t - 4.75f) / 0.45f); p.Lids = Blink(t, 4.62f); break;
                case Shot.FireKick: p.Yaw = 245f; p.Smile = 0.5f; break;
                case Shot.FromAbove: p.Feet.x = 0.95f; p.Yaw = 270f; break;
                case Shot.FaceToFace: p.Feet.x = 0.31f; p.Yaw = 270f; p.Smile = 0.5f * Smooth((t - 9.6f) / 0.5f); break;
                case Shot.KicksCross: case Shot.ThrownBack: p.Feet = new Vector3(Thrown(t, RenAt), 0f, RenDeep); p.Yaw = 270f; break;
                case Shot.Versus: p.Feet = Apart; p.Yaw = 212f; p.Smile = 0.8f * Smooth((t - SplitScreenTime - 0.1f) / 0.4f); break;
            }
        }

        /// <summary>Along his own steps, through <paramref name="at"/> at 0 seconds.</summary>
        static void Walk(ref Placement p, Vector3 at, float yaw, float seconds)
        {
            p.Yaw = yaw;
            p.Feet = at + Quaternion.Euler(0f, yaw, 0f) * Vector3.forward * (Stroll * seconds);
        }

        /// <summary>Metres from the middle: held while they push, then off the floor and back, sliding to a stop.</summary>
        static float Thrown(float t, float from)
        {
            float u = Mathf.Clamp01((t * Fps - 646f) / 52f);
            return from + (ThrownTo - from) * (1f - (1f - u) * (1f - u) * (1f - u));
        }

        /// <summary>Closed until the water stirs: a small blink first, then they really open.</summary>
        static float Lids(float t)
        {
            float f = t * Fps;
            if (f < FireKickEnd) return 1f;
            float first = 0.42f * Smooth((f - 391f) / 6f) * (1f - Smooth((f - 398f) / 5f));
            return Mathf.Clamp01(1f - first - Smooth((f - 407f) / 13f)) + Blink(t, 8.05f);
        }

        /// <summary>One quick blink around a moment.</summary>
        static float Blink(float t, float at) => Smooth(1f - Mathf.Abs(t - at) / 0.075f);

        // ---------------------------------------------------------------- the cards

        public override int Card(float t, bool p2First, out float progress)
        {
            float f = t * Fps;
            progress = 0f;
            if (f >= HearsEnd && f < NoHurryEnd) { progress = Mathf.InverseLerp(HearsEnd, NoHurryEnd, f); return p2First ? 1 : 2; }
            if (f >= FireKickEnd && f < WaterEnd) { progress = Mathf.InverseLerp(FireKickEnd, WaterEnd, f); return p2First ? 2 : 1; }
            return 0;
        }

        // ---------------------------------------------------------------- the camera

        protected override Cut[] Cuts => Table;

        public override SoundCues.Cue[] Sounds => SoundTable;
        protected override string Score => "IntroScoreKicks";

        static readonly SoundCues.Cue[] SoundTable = Timed(
            new Heard(0, "IntroBedKicks", 0), new Heard(20, "IntroWaterDrop", -11, Left), new Heard(62, "IntroWaterDropLow", -14, Left),
            new Heard(80, "IntroStep", -19, 0.5f), new Heard(92, "IntroBreathOut", -22, Left), new Heard(120, "IntroStep", -13, Right),
            // Eyes closed: he hears the feet come nearer before the picture shows them again.
            new Heard(150, "IntroBreathIn", -14, -0.05f), new Heard(160, "IntroStep", -10, 0.6f), new Heard(200, "IntroStep", -10, Right),
            new Heard(222, "IntroCloth3", -20, Right), new Heard(240, "IntroStep", -9, Right),
            new Heard(258, "IntroCardRen", -7), new Heard(274, "IntroNeckRoll", -9), new Heard(306, "IntroBreathOut", -20),
            new Heard(334, "IntroCloth1", -14), new Heard(350, "IntroFireKick", -3), new Heard(376, "IntroFootLands", -8, 0.05f),
            new Heard(384, "IntroCardKaito", -10), new Heard(396, "IntroWaterDropLow", -15), new Heard(410, "IntroEyesOpen", -5),
            new Heard(434, "IntroBreathSharp", -15, Left), new Heard(432, "IntroWaterRises", -5), new Heard(452, "IntroCloth1", -14, Left),
            new Heard(470, "IntroStepStance", -10, Left), new Heard(498, "IntroBreathOut", -18, Left),
            new Heard(508, "IntroWaterRing", -15, -0.6f), new Heard(508, "IntroEmbers", -14, 0.6f),
            new Heard(566, "IntroBreathOut", -19, Left), new Heard(588, "IntroBreathIn", -21, Right),
            new Heard(620, "IntroCloth2", -15), new Heard(632, "IntroKickSwing", -6, -0.4f), new Heard(634, "IntroKickSwing", -7, 0.4f),
            new Heard(634, "IntroKicksMeet", 0),
            new Heard(647, "IntroPushOff", -8), new Heard(661, "IntroSlide", -7, -0.5f), new Heard(662, "IntroSlide", -8, 0.5f),
            new Heard(690, "IntroCloth1", -17),
            new Heard(696, "IntroVersus", -2), new Heard(704, "IntroStormWater", -13, -0.7f), new Heard(704, "IntroStormFire", -13, 0.7f),
            new Heard(742, "IntroCloth2", -16),
            new Heard(768, "IntroWipe", -5));

        static readonly Cut[] Table =
        {
            new Cut(Shot.Alone,      AloneEnd / Fps,   new Eye(1.15f, 2.25f, -9.20f, 1.35f, 1.45f, 0f, 36f), new Eye(0.95f, 2.02f, -8.35f, 1.35f, 1.45f, 0f, 36f)),
            new Cut(Shot.BehindHim,  BehindEnd / Fps,  new Eye(0.66f, 0.10f, -3.00f, 0.46f, 0.66f, 0f, 33f), new Eye(0.46f, 0.10f, -2.90f, 0.40f, 0.66f, 0f, 33f)),
            new Cut(Shot.EyesClosed, ClosedEnd / Fps,  new Eye(0.11f, 1.11f, -1.34f, 0.02f, 1.158f, 0.01f, 10.9f), new Eye(0.09f, 1.11f, -1.34f, 0.02f, 1.160f, 0.01f, 10.2f)),
            new Cut(Shot.HearsHim,   HearsEnd / Fps,   new Eye(0.44f, 1.02f, -1.06f, 0.56f, 1.12f, 3f, 31f), new Eye(0.38f, 1.02f, -1.04f, 0.54f, 1.12f, 3f, 31f)),
            new Cut(Shot.NoHurry,    NoHurryEnd / Fps, new Eye(-0.56f, 0.84f, -1.94f, -0.40f, 1.43f, 0f, 32f), new Eye(-0.49f, 0.87f, -1.78f, -0.39f, 1.45f, 0f, 32f)),
            new Cut(Shot.FireKick,   FireKickEnd / Fps, new Eye(-0.45f, 0.22f, -4.00f, -0.15f, 1.06f, 0f, 42f, 3f), new Eye(-0.28f, 0.20f, -3.82f, -0.15f, 1.12f, 0f, 42f, 6f)),
            new Cut(Shot.EyesOpen,   OpenEnd / Fps,    new Eye(0.10f, 1.11f, -1.34f, 0.02f, 1.160f, 0.01f, 10.5f), new Eye(0.07f, 1.11f, -1.34f, 0.01f, 1.162f, 0.01f, 9.6f)),
            new Cut(Shot.WaterRises, WaterEnd / Fps,   new Eye(0.70f, 0.20f, -3.20f, 0.20f, 0.66f, 0f, 42f, 4f), new Eye(0.58f, 0.26f, -3.25f, 0.18f, 1.03f, 0f, 43f, 2f)),
            new Cut(Shot.FromAbove,  AboveEnd / Fps,   new Eye(0.12f, 5.00f, -2.40f, 0f, 0.35f, 0.05f, 37f, -7f), new Eye(0.06f, 4.75f, -2.28f, 0f, 0.35f, 0.05f, 37f, -4f)),
            new Cut(Shot.FaceToFace, FaceEnd / Fps,    new Eye(0f, 1.56f, -7.50f, 0f, 1.60f, 0f, 7.9f), new Eye(0f, 1.56f, -7.50f, 0f, 1.61f, 0f, 7.2f)),
            new Cut(Shot.KicksCross, CrossEnd / Fps,   new Eye(0.22f, 0.70f, -9.00f, 0f, 1.08f, 0f, 18.8f), new Eye(0.08f, 0.70f, -8.90f, 0f, 1.08f, 0f, 18.2f)),
            new Cut(Shot.ThrownBack, ThrownEnd / Fps,  new Eye(0.30f, 0.14f, -4.05f, 0f, 0.80f, 0f, 33f), new Eye(0.18f, 0.14f, -4.30f, 0f, 0.80f, 0f, 33f)),
            new Cut(Shot.Versus,     CutFrame / Fps + 0.4f, KaitoHalf, new Eye(0.30f, 1.59f, -1.98f, 0.145f, 1.71f, -0.05f, 15f)),
        };
        static Eye KaitoHalf => new Eye(0.33f, 1.59f, -2.08f, 0.155f, 1.71f, -0.05f, 15f);

        static readonly Cut RenHalf = new Cut(Shot.Versus, CutFrame / Fps + 0.4f, new Eye(20f - 0.37f, 1.59f, -2.08f, 20f - 0.195f, 1.71f, -0.05f, 15f), new Eye(20f - 0.34f, 1.59f, -1.98f, 20f - 0.185f, 1.71f, -0.05f, 15f));

        /// <summary>The camera of the right half of the split picture, Ren's; false while the picture is whole.</summary>
        public bool SplitCamera(float t, bool p2First, out Vector3 position, out Quaternion rotation, out float lens)
        {
            position = default;
            rotation = Quaternion.identity;
            lens = 0f;
            if (t < SplitScreenTime || t >= CutTime) return false;
            Aim(RenHalf, Table.Length, Share(t, Table.Length - 1, Table.Length - 1), t, p2First, out position, out rotation, out lens);
            return true;
        }

        /// <summary>What is behind Ren in his half.</summary>
        public static readonly Color RenBack = new Color(0.16f, 0.035f, 0.01f);

        // ---------------------------------------------------------------- room, light and paint

        static readonly Color Moon = new Color(0.85f, 0.92f, 1f), Water = new Color(0.15f, 0.45f, 1f), Fire = new Color(1f, 0.45f, 0.15f), Warm = new Color(1f, 0.92f, 0.82f), Night = new Color(0.012f, 0.014f, 0.022f);

        static IntroLamp Spot(float x, float y, float z, float atX, float atY, float atZ, Color c, float strength, float range, float angle, bool shadow = false) =>
            new IntroLamp { Spot = true, From = new Vector3(x, y, z), At = new Vector3(atX, atY, atZ), Color = c, Strength = strength, Range = range, Angle = angle, Shadow = shadow };
        static IntroLamp Lamp(float x, float y, float z, Color c, float strength, float range) => new IntroLamp { From = new Vector3(x, y, z), Color = c, Strength = strength, Range = range };

        static readonly IntroLook[] Looks =
        {
            new IntroLook { Dim = 0.07f, Back = Night, Lamps = new[] { Spot(0.4f, 6.5f, -0.6f, 0f, 0f, 0f, Moon, 95f, 12f, 30f, true), Lamp(0f, 0.35f, -0.9f, Water, 0.8f, 2.2f) } },
            new IntroLook { Dim = 0.10f, Back = Night, Sharp = 2.9f, Focal = 50f, Aperture = 2.4f, Lamps = new[] { Spot(-1.4f, 3.2f, -2.4f, 0f, 0.6f, 0f, Moon, 30f, 9f, 45f, true),
                Spot(2.3f, 0.9f, 1.0f, 0.95f, 0.10f, 2.45f, new Color(1f, 0.55f, 0.3f), 14f, 5f, 42f), Lamp(0.1f, 0.12f, -0.95f, Water, 0.6f, 1.8f) } },
            new IntroLook { Dim = 0.22f, Back = Night, Lamps = new[] { Spot(-1.3f, 2.2f, -1.6f, 0f, 1.11f, 0.01f, new Color(0.9f, 0.95f, 1f), 11f, 6f, 40f), Lamp(0.35f, 0.75f, -0.75f, Water, 0.9f, 2f) } },
            new IntroLook { Dim = 0.10f, Back = Night, Lamps = new[] { Spot(-1.0f, 2.6f, -1.8f, 0f, 1.01f, 0.01f, Moon, 16f, 7f, 45f), Spot(0.4f, 2.8f, 2.2f, 1.75f, 1.2f, 4.6f, new Color(1f, 0.75f, 0.55f), 26f, 8f, 45f, true),
                Spot(2.6f, 3.4f, 6.4f, 1.75f, 1.2f, 4.6f, Fire, 50f, 8f, 60f) } },
            new IntroLook { Dim = 0.24f, Back = new Color(0.022f, 0.014f, 0.016f), Lamps = new[] { Spot(-0.8f, 2.2f, -2.6f, 0f, 1.5f, 0f, Warm, 26f, 8f, 45f, true), Spot(1.8f, 2.6f, 1.8f, 0f, 1.5f, 0f, Fire, 40f, 7f, 50f) } },
            new IntroLook { Dim = 0.24f, Back = new Color(0.022f, 0.014f, 0.016f), Lamps = new[] { Spot(-1.2f, 3.2f, -3.4f, 0f, 1.1f, 0f, Warm, 60f, 10f, 50f, true), Spot(1.5f, 3f, 2.2f, 0f, 1.2f, 0f, Fire, 40f, 8f, 60f) } },
            new IntroLook { Dim = 0.22f, Back = Night, Lamps = new[] { Spot(-1.3f, 2.2f, -1.6f, 0f, 1.11f, 0.01f, new Color(0.9f, 0.95f, 1f), 11f, 6f, 40f), Lamp(0.35f, 0.75f, -0.75f, Water, 0.9f, 2f) } },
            new IntroLook { Dim = 0.14f, Back = Night, Lamps = new[] { Spot(-1.2f, 3.6f, -3.0f, 0f, 0.8f, 0f, Moon, 50f, 9f, 45f, true), Spot(1.6f, 2.6f, 2.2f, 0f, 0.9f, 0f, new Color(0.3f, 0.55f, 1f), 30f, 7f, 60f), Lamp(0f, 0.30f, -1.3f, Water, 0.7f, 2.6f) } },
            new IntroLook { Dim = 0.35f, Back = Night, Sun = 0.35f, SunTurn = new Vector2(62f, -25f), Lamps = new[] { Spot(0f, 7f, -0.4f, 0f, 0f, 0f, new Color(1f, 0.97f, 0.94f), 80f, 12f, 42f, true) } },
            new IntroLook { Dim = 0.20f, Back = new Color(0.014f, 0.014f, 0.020f), Lamps = new[] { Spot(-0.7f, 2.3f, -3.0f, 0.3f, 1.6f, 0f, new Color(1f, 0.92f, 0.85f), 11f, 8f, 40f), Spot(0.7f, 2.3f, -3.0f, -0.3f, 1.6f, 0f, new Color(0.85f, 0.93f, 1f), 8f, 8f, 40f),
                Spot(-2.2f, 3.0f, 2.0f, -0.3f, 1.6f, 0f, new Color(0.2f, 0.5f, 1f), 40f, 7f, 50f), Spot(2.2f, 3.0f, 2.0f, 0.3f, 1.6f, 0f, new Color(1f, 0.4f, 0.1f), 40f, 7f, 50f) } },
            new IntroLook { Dim = 0f, Back = new Color(0.010f, 0.012f, 0.020f), Lamps = new IntroLamp[0] },
            new IntroLook { Dim = 0.24f, Back = new Color(0.014f, 0.014f, 0.020f), Lamps = new[] { Spot(-1.0f, 2.6f, -3.6f, -1.35f, 0.9f, 0f, new Color(0.8f, 0.9f, 1f), 45f, 9f, 45f, true), Spot(1.0f, 2.6f, -3.6f, 1.35f, 0.9f, 0f, new Color(1f, 0.88f, 0.75f), 45f, 9f, 45f, true),
                Spot(0f, 4f, 3f, 0f, 0.4f, 0f, Color.white, 30f, 9f, 80f) } },
            new IntroLook { Dim = 0.24f, Back = new Color(0.02f, 0.06f, 0.16f), NoFloor = true, Lamps = new[] { Spot(-0.8f, 2.4f, -2.2f, 0.02f, 1.69f, -0.05f, new Color(0.9f, 0.95f, 1f), 20f, 7f, 45f), Spot(1.6f, 2.6f, 1.6f, 0.02f, 1.69f, -0.05f, new Color(0.2f, 0.5f, 1f), 40f, 7f, 50f),
                Spot(20.8f, 2.4f, -2.2f, 19.94f, 1.69f, -0.05f, Warm, 20f, 7f, 45f), Spot(18.4f, 2.6f, 1.6f, 19.94f, 1.69f, -0.05f, new Color(1f, 0.4f, 0.1f), 40f, 7f, 50f) } },
        };

        /// <summary>The first pictures lie under the paint the menus leave behind: what the blur of the second shot needs is made there, not at its cut.</summary>
        const float Covered = 3f / Fps;
        static readonly IntroLook UnderPaint = new IntroLook { Dim = Looks[0].Dim, Back = Night, Sharp = Looks[1].Sharp, Focal = Looks[1].Focal, Aperture = Looks[1].Aperture, Lamps = Looks[1].Lamps };

        public override IntroLook Look(float t) => t < Covered ? UnderPaint : t < CutTime ? Looks[Mathf.Min(Index(t), Looks.Length - 1)] : null;

        public override IntroPaint[] Paint => Paints;

        static readonly IntroPaint[] Paints =
        {
            new IntroPaint(0, BehindEnd, VfxIds.IntroRing, 0f, 0f, 0f),
            new IntroPaint(NoHurryEnd, FireKickEnd, VfxIds.IntroFireKick, 0f, 0f, 0f),
            new IntroPaint(OpenEnd, WaterEnd, VfxIds.IntroRing, 0f, 0f, 0f),
            new IntroPaint(OpenEnd, WaterEnd, VfxIds.IntroWater, 0f, 0f, 0f),
            new IntroPaint(WaterEnd, AboveEnd, VfxIds.IntroRing, -0.95f, 0f, 0f) { Size = 0.84f },
            new IntroPaint(WaterEnd, AboveEnd, VfxIds.IntroScorch, 0.95f, 0f, 0f),
            new IntroPaint(FaceEnd, CrossEnd, VfxIds.IntroGlow, 0f, 1.3f, 3.5f),
            new IntroPaint(634, CrossEnd, VfxIds.KaitoKiClash, CrossPoint.x, CrossPoint.y, 0.6f) { Size = 1.3f },
            new IntroPaint(634, CrossEnd, VfxIds.RenFlameClash, CrossPoint.x, CrossPoint.y, 0.6f) { Size = 1.3f, Left = true, Turned = true },
            new IntroPaint(CrossEnd + 1, ThrownEnd, VfxIds.DustLand, -1.02f, 0.02f, -0.1f) { Size = 1.5f },
                  new IntroPaint(CrossEnd + 1, ThrownEnd, VfxIds.DustLand, 1.02f, 0.02f, -0.1f) { Size = 1.5f, Left = true },
            new IntroPaint(ThrownEnd, CutFrame, VfxIds.IntroSplit, 0f, 0f, 0f),
        };
    }
}
