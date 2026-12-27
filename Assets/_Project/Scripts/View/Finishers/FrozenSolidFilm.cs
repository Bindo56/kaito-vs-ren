using ConceptHaus.Fighting.View.Stage;
using ConceptHaus.Fighting.View.Vfx;
using UnityEngine;

namespace ConceptHaus.Fighting.View
{
    /// <summary>Kaito breathes out cold air and strikes the road: ice runs at the loser, climbs up and closes over them. One kick breaks the statue.</summary>
    public sealed class FrozenSolidFilm : FinisherFilm
    {
        // Frames. The clips are made on these (ArtSource/Blender/anim/clips_finish.py): the fist meets the road on frame 122 of the first.
        const int BreathEnd = 92, BlowEnd = 176, CaughtEnd = 266, ClimbEnd = 352, StatueEnd = 440, KickEnd = 492, FliesEnd = 526, FallsEnd = 562, End = 636;
        const int Blow = 122, Contact = StatueEnd + 12, Shatter = KickEnd;
        const float Statue = 170f / Fps, Struck = 12f / Fps, Pressed = (KickEnd - Contact) * 0.05f / Fps; // the foot goes on into the ice a little
        const string Breath = FighterAnimationSet.Keys.FinishBreath, Freeze = FighterAnimationSet.Keys.FinishFreeze;

        public override float StillAt => (ClimbEnd + 2) / Fps;
        public override float BreakAt => Shatter / Fps;
        public override float NameAt => 590f / Fps;

        static Part Loser(float x, float y, float yaw) => new Part(Freeze, Statue, x, y, yaw).Turned();

        readonly Shot[] _shots =
        {
            new Shot(BreathEnd, new Eye(-0.3f, 0.7f, -3.3f, -0.85f, 1.02f, 0f, 38f, 4f), new Eye(-0.35f, 0.55f, -2.7f, -0.9f, 1.0f, 0f, 38f, 2f),
                new Part(Breath, 0f, -1.1f, 0f, 90f), null) { Mood = InkStreet.Mood.Night },
            new Shot(BlowEnd, new Eye(-2.3f, 1.35f, -4.3f, 0.1f, 0.9f, 0f, 42f, -4f), new Eye(-1.9f, 0.85f, -4.0f, 0.4f, 0.62f, 0f, 42f, -6f),
                new Part(Breath, BreathEnd / Fps, -1.3f, 0f, 90f), new Part(Dazed, 1.5f, 1.6f, 0f, -90f).Turned()) { Negative = true },
            new Shot(CaughtEnd, new Eye(-1.1f, 0.35f, -2.9f, 0.05f, 0.85f, 0f, 40f, 7f), new Eye(-0.8f, 0.45f, -2.6f, 0f, 1.0f, 0f, 40f, 4f),
                null, new Part(Freeze, 0f, 0f, 0f, -125f).Turned().Flows(12)) { Negative = true },
            new Shot(ClimbEnd, new Eye(-0.95f, 1.62f, -1.75f, 0f, 1.32f, 0f, 36f, -5f), new Eye(-0.55f, 1.55f, -1.35f, 0.02f, 1.45f, 0f, 34f, -2f),
                null, new Part(Freeze, 1.5f, 0f, 0f, -140f).Turned().Until(Statue)) { Mood = InkStreet.Mood.Night },
            new Shot(StatueEnd, new Eye(-0.3f, 0.95f, -5.6f, 0f, 1.1f, 0f, 36f), new Eye(0.15f, 0.9f, -4.9f, 0.1f, 1.1f, 0f, 36f),
                new Part(FighterAnimationSet.Keys.WalkForward, 0f, -2.7f, 0f, 90f).Going(-0.55f, 0f), Loser(0.95f, 0f, -90f)),
            new Shot(KickEnd, new Eye(-0.5f, 0.95f, -3.9f, 0.4f, 1.12f, 0f, 40f, -4f), new Eye(-0.1f, 1.0f, -3.0f, 0.5f, 1.15f, 0f, 38f, -7f),
                new Part("5HK", 0f, -0.55f, 0f, 90f).Going(-0.17f, 0f).Within(10).Flows(6).Creeps(Struck, 0.05f), Loser(0.95f, 0f, -90f)) { Negative = true },
            new Shot(FliesEnd, new Eye(-0.75f, 0.62f, -4.1f, 1.05f, 1.25f, 0f, 48f, -7f), new Eye(-0.6f, 0.6f, -3.8f, 1.15f, 1.25f, 0f, 50f, -5f),
                new Part("5HK", Struck + Pressed, -0.17f, 0f, 90f).At(0.2f), null) { Negative = true },
            new Shot(FallsEnd, new Eye(3.5f, 0.42f, -2.9f, 0.8f, 1.0f, 0f, 48f, 6f), new Eye(3.2f, 0.36f, -2.7f, 0.8f, 0.85f, 0f, 48f, 4f),
                new Part("5HK", 0.32f, -0.17f, 0f, 90f).At(0.7f), null),
            new Shot(End, new Eye(0.55f, 0.55f, -4.9f, 0.15f, 1.05f, 0f, 40f, 2f), new Eye(0.45f, 0.6f, -4.5f, 0.1f, 1.08f, 0f, 40f, 0f),
                new Part(Win, 0f, -0.95f, 0f, 120f), null),
        };
        public override Shot[] Shots => _shots;

        readonly IntroPaint[] _paint =
        {
            new IntroPaint(66, BreathEnd, VfxIds.KaitoKiCharge, -0.75f, 1.3f, -0.3f) { Size = 0.8f },
            new IntroPaint(Blow, BlowEnd, VfxIds.KaitoKiHit, -0.95f, 0.12f, -0.2f) { Size = 1.4f },
            new IntroPaint(Blow, BlowEnd, VfxIds.DustKnockdown, -0.95f, 0f, 0f) { Size = 1.3f },
            new IntroPaint(Contact, KickEnd, VfxIds.HitMedium, 0.62f, 1.3f, -0.35f) { Size = 0.8f },
            new IntroPaint(Shatter, FliesEnd, VfxIds.KaitoKiHit, 0.85f, 1.25f, 0.7f) { Size = 2.2f },
        };
        public override IntroPaint[] Paint => _paint;

        readonly Crystals[] _ice =
        {
            new Crystals(28, 60, -1.1f, 0f, 0.42f, 16, 0.75f, BreathEnd),
            new Crystals(Blow, 30, -0.75f, 2.35f, 0.75f, 40, 0.8f, BlowEnd),
            new Crystals(BlowEnd - 6, 34, 0f, 0f, 0.55f, 16, 0.5f, ClimbEnd),
            new Crystals(ClimbEnd - 60, 10, 0.95f, 0f, 0.55f, 16, 0.5f, End + 9999),
        };
        public override Crystals[] Ice => _ice;

        readonly Sound[] _sounds =
        {
            new Sound(0, "ColdBreath", -10f, -0.1f),
            new Sound(28, "IceGrow", -15f, -0.1f),
            new Sound(66, "KiHum", -13f, -0.1f),
            new Sound(Blow - 14, "KickAir3", -9f, -0.3f),
            new Sound(Blow, "GroundBlow", -4f, -0.3f),
            new Sound(Blow, "IceRun", -6f),
            new Sound(BlowEnd, "IceClimb", -5f),
            new Sound(216, "BreathHard2", -13f),
            new Sound(ClimbEnd - 78, "IceClose", -5f), // shuts on ClimbEnd
            new Sound(288, "BreathHard1", -17f),
            new Sound(ClimbEnd, "ColdAir", -14f),
            new Sound(366, "Step1", -14f, -0.4f),
            new Sound(396, "Step2", -13f, -0.3f),
            new Sound(424, "Step3", -12f, -0.2f),
            new Sound(Contact - 12, "KickAir2", -9f, -0.1f),
            new Sound(Contact, "IceKick", -4f),
            new Sound(Shatter - 34, "IceCracks", -6f, 0.1f),
            new Sound(Shatter, "IceShatter", 0f, 0.1f),
            new Sound(Shatter + 16, "IceRain", -7f, 0.3f),
        };
        public override Sound[] Sounds => _sounds;

        public override Burst Break => new Burst
        {
            Kind = Kind.Ice, Pieces = 64, Crumbs = 110, Out = 2.6f, Along = 2.3f, Up = 1.9f, Gravity = 9.8f, Spin = 6f, Shrink = new Vector2(90f, 91f), Height = 1.3f,
        };

        readonly Vector2[] _knocks = { new Vector2(Blow / Fps, 1.2f), new Vector2(Contact / Fps, 0.6f), new Vector2(Shatter / Fps, 1.5f) };
        public override Vector2[] Knocks => _knocks;

        // colder and colder, and then not even breath
        public override float LoserHeave(float t) => Rise(t * Fps, CaughtEnd - 10, ClimbEnd - 28, 1f, 0f);
        // the great breath before the blow is his own
        public override float WinnerHeave(float t) => t * Fps < 122 ? 0.1f : 0.45f;

        public override Look LoserLook(float t)
        {
            float f = t * Fps;
            var look = new Look { Kind = Kind.Ice, Level = -1f };
            if (f >= BlowEnd) look.Level = f < CaughtEnd ? Rise(f, BlowEnd + 8, CaughtEnd, 0.02f, 0.78f) : f < 312 ? Rise(f, CaughtEnd, 312, 0.78f, 1.36f) : Rise(f, 312, ClimbEnd - 8, 1.36f, 2.2f);
            look.Crack = f < Contact ? 0f : Mathf.Clamp01((f - Contact) / (Shatter - Contact - 6f));
            look.Hidden = f >= Shatter;
            return look;
        }
    }
}
