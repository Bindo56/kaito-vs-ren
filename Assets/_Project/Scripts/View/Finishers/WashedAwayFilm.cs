using ConceptHaus.Fighting.View.Stage;
using ConceptHaus.Fighting.View.Vfx;
using UnityEngine;

namespace ConceptHaus.Fighting.View
{
    /// <summary>Kaito lifts the water. It carries the loser up and washes the colour out until only the drawing hangs there; one soft touch, and it bursts.</summary>
    public sealed class WashedAwayFilm : FinisherFilm
    {
        const int LiftEnd = 100, TakenEnd = 176, ColourEnd = 262, HangsEnd = 324, WalkEnd = 392, TouchEnd = 462, BurstEnd = 510, End = 588;
        const int Rises = 44, Hit = 112, Touches = 440, Bursts = 452;
        const string Drown = FighterAnimationSet.Keys.FinishDrown, Tide = FighterAnimationSet.Keys.FinishTide;
        const float Limp = 196f / Fps, Sunk = 238f / Fps, Up = 0.95f, Low = 0.2f;

        public override float StillAt => (WalkEnd + 2) / Fps;
        public override float BreakAt => Bursts / Fps;
        public override float NameAt => 540f / Fps;

        readonly Shot[] _shots =
        {
            new Shot(LiftEnd, new Eye(0f, 0.45f, -4.2f, 0f, 1.05f, 0f, 42f, 4f), new Eye(0.1f, 0.4f, -4.4f, 0.1f, 1.15f, 0f, 44f, 6f),
                new Part(Tide, 0f, -1.2f, 0f, 90f), new Part(Dazed, 0f, 1.45f, 0f, -90f).Turned()) { Mood = InkStreet.Mood.Night },
            new Shot(TakenEnd, new Eye(-1.8f, 0.5f, -4.3f, 0.3f, 1.2f, 0f, 44f, -6f), new Eye(-1.6f, 0.45f, -4.5f, 0.4f, 1.6f, 0f, 44f, -8f),
                new Part(Tide, 1.45f, -1.5f, 0f, 90f), new Part(Drown, 0f, 0.8f, 0f, -90f).Turned().Going(0.9f, Up).Flows(8)) { Negative = true },
            new Shot(ColourEnd, new Eye(-0.9f, 0.7f, -2.9f, 0f, 1.45f, 0f, 40f, 5f), new Eye(-0.55f, 1.9f, -2.4f, 0f, 2.2f, 0f, 40f, 1f),
                null, new Part(Drown, 76f / Fps, 0f, Up, -130f).Turned().Going(0f, Up + 0.06f)) { Mood = InkStreet.Mood.Night },
            new Shot(HangsEnd, new Eye(0.2f, 0.9f, -6.2f, 0f, 1.45f, 0f, 38f), new Eye(0.2f, 0.9f, -5.7f, 0f, 1.4f, 0f, 38f),
                new Part(FighterAnimationSet.Keys.Idle, 0f, -1.9f, 0f, 90f), new Part(Drown, 162f / Fps, 0.9f, Up, -90f).Turned().Until(Limp).Going(0.9f, 0.7f)),
            new Shot(WalkEnd, new Eye(-0.4f, 0.7f, -4.0f, 0.1f, 1.15f, 0f, 38f, -2f), new Eye(-0.1f, 0.85f, -3.5f, 0.15f, 1.2f, 0f, 38f),
                new Part(FighterAnimationSet.Keys.WalkForward, 0f, -1.7f, 0f, 90f).Going(-0.02f, 0f), new Part(Drown, Limp, 0.7f, 0.6f, -90f).Turned().Until(Sunk).Going(0.7f, Low)),
            new Shot(TouchEnd, new Eye(-0.2f, 1.3f, -2.5f, 0.3f, 1.3f, 0f, 36f, 3f), new Eye(0.05f, 1.32f, -2.1f, 0.33f, 1.32f, 0f, 36f, 1f),
                new Part(FighterAnimationSet.Keys.FinishTouch, 0f, -0.02f, 0f, 90f).Flows(16), new Part(Drown, Sunk, 0.7f, Low, -90f).Turned().Until(Sunk)),
            new Shot(BurstEnd, new Eye(-0.7f, 0.65f, -4.2f, 0.7f, 1.3f, 0f, 48f, -6f), new Eye(-0.6f, 0.65f, -4.5f, 0.8f, 1.35f, 0f, 48f, -4f),
                new Part(FighterAnimationSet.Keys.FinishTouch, 66f / Fps, -0.02f, 0f, 90f).At(0.5f), null) { Negative = true },
            new Shot(End, new Eye(0.5f, 1.05f, -4.8f, 0.15f, 0.95f, 0f, 40f, -2f), new Eye(0.42f, 1.0f, -4.4f, 0.1f, 1.0f, 0f, 40f, 0f),
                new Part(Win, 0f, -0.95f, 0f, 120f), new Part(FighterAnimationSet.Keys.KOLand, 1.5f, 1.0f, 0.02f, -90f) { Tall = 0.02f }.Turned()),
        };
        public override Shot[] Shots => _shots;

        readonly IntroPaint[] _paint =
        {
            new IntroPaint(Rises, LiftEnd, VfxIds.IntroWater, -1.2f, 0f, 0.5f),
            new IntroPaint(LiftEnd, TakenEnd, VfxIds.WinKaito, 0.85f, 0f, 0.35f) { Size = 1.2f },
            new IntroPaint(Hit, TakenEnd, VfxIds.KaitoKiHit, 0.6f, 1.0f, -0.25f) { Size = 1.3f },
            new IntroPaint(TakenEnd, ColourEnd, VfxIds.IntroWater, 0f, 0f, 0.6f) { Size = 1.3f, Into = 1f },
            new IntroPaint(ColourEnd, HangsEnd, VfxIds.IntroWater, 0.9f, 0f, 0.4f) { Size = 1.3f, Into = 1.2f },
            new IntroPaint(HangsEnd, WalkEnd, VfxIds.IntroWater, 0.7f, 0f, 0.4f) { Into = 1.6f },
            new IntroPaint(Bursts, BurstEnd, VfxIds.HitHeavy, 0.75f, 1.3f, 0.6f) { Size = 2.4f },
        };
        public override IntroPaint[] Paint => _paint;

        readonly Sound[] _sounds =
        {
            new Sound(0, "BreathHard1", -13f, 0.5f),
            new Sound(12, "TurnAway", -19f, -0.4f),
            new Sound(Rises, "TideRise", -6f, -0.4f),
            new Sound(72, "BreathHard2", -15f, 0.5f),
            new Sound(LiftEnd, "TideHit", -3f, 0.15f), // breaks 12 frames in, on Hit
            new Sound(114, "TideWhirl", -9f),
            new Sound(TakenEnd, "ColourWash", -10f),
            new Sound(270, "Drip1", -17f, 0.3f),
            new Sound(301, "Drip2", -19f, 0.4f),
            new Sound(334, "Step1", -14f, -0.4f),
            new Sound(349, "Drip3", -18f, 0.3f),
            new Sound(364, "Step2", -13f, -0.2f),
            new Sound(408, "Drip2", -18f, 0.2f),
            new Sound(Touches, "SoftTouch", -7f, 0.1f),
            new Sound(Bursts, "PaintBurst", 0f, 0.1f),
            new Sound(504, "Drip1", -14f, 0.3f),
            new Sound(531, "Drip3", -17f, 0.2f),
        };
        public override Sound[] Sounds => _sounds;

        public override Burst Break => new Burst
        {
            Kind = Kind.Colours, Pieces = 150, Crumbs = 0, Out = 3.4f, Along = 1.4f, Up = 1.6f, Gravity = 6f, Spin = 8f, Shrink = new Vector2(0.2f, 0.95f), Height = 1.2f,
        };

        readonly Vector2[] _knocks = { new Vector2(Hit / Fps, 1.0f), new Vector2(Bursts / Fps, 1.2f) };
        public override Vector2[] Knocks => _knocks;
        public override bool LeavesColour => true;

        public override float LoserHeave(float t) => t * Fps < ColourEnd ? Rise(t * Fps, Hit, ColourEnd - 10, 1f, 0.15f) : Rise(t * Fps, HangsEnd, WalkEnd - 6, 0.15f, 0f);

        public override Look LoserLook(float t)
        {
            float f = t * Fps;
            var look = new Look { Kind = Kind.Drawing, Level = -1f };
            if (f >= TakenEnd) look.Level = Rise(f, TakenEnd + 6, ColourEnd - 6, -0.1f, 2.4f);
            look.Hidden = f >= Bursts && f < BurstEnd;
            if (f >= BurstEnd) { look.Kind = Kind.Coal; look.Glow = 0f; } // the stain
            return look;
        }
    }
}
