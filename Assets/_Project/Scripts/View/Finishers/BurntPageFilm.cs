using ConceptHaus.Fighting.View.Stage;
using ConceptHaus.Fighting.View.Vfx;
using UnityEngine;

namespace ConceptHaus.Fighting.View
{
    /// <summary>Ren lights the fire and lands three burning kicks. What is left standing is coal; he has turned to the crowd by then, and kicks it to ash without looking.</summary>
    public sealed class BurntPageFilm : FinisherFilm
    {
        const int LightEnd = 96, OneEnd = 142, TwoEnd = 188, ThreeEnd = 246, CoalEnd = 312, CrowdEnd = 398, KickEnd = 432, AshEnd = 492, End = 564;
        const int Snap = 34, Flames = 61, Kick = 12, Back = CrowdEnd + Kick, Falls = KickEnd; // the kicks land this many frames into their shots
        const float Struck = Kick / Fps, Pressed = (KickEnd - Back) * 0.05f / Fps; // the foot goes on into the coal a little
        const string Coal = FighterAnimationSet.Keys.FinishCoal, Reel = FighterAnimationSet.Keys.FinishReel;

        public override float StillAt => (ThreeEnd + 2) / Fps;
        public override float BreakAt => Falls / Fps;
        public override float NameAt => 516f / Fps;

        /// <summary>The loser in a kick: swaying as the last one left them, from the contact on what this one does, and then what becomes of them.</summary>
        static Part Hurt(string before, float from, string now, float x = 0.6f, Part after = null, int then = 0)
        {
            var hit = new Part(now, 0f, x, 0f, -90f).Turned().Lands(0.02f, 9);
            if (after != null) hit.Then(then, after);
            return new Part(before, from, x, 0f, -90f).Turned().Then(Kick, hit);
        }

        static Part Reels(float from) => new Part(Reel, from, 0.6f, 0f, -90f).Turned().Flows(16);

        readonly Shot[] _shots =
        {
            new Shot(LightEnd, new Eye(-0.55f, 0.95f, -2.8f, -0.9f, 1.2f, 0f, 38f, -3f), new Eye(-0.4f, 0.55f, -3.5f, -0.9f, 1.1f, 0f, 42f, -6f),
                new Part(FighterAnimationSet.Keys.FinishFire, 0f, -1.0f, 0f, 130f), null) { Mood = InkStreet.Mood.Night },
            new Shot(OneEnd, new Eye(-0.9f, 0.7f, -3.5f, 0.35f, 1.15f, 0f, 42f, -6f), new Eye(-0.6f, 0.75f, -3.2f, 0.45f, 1.2f, 0f, 42f, -4f),
                new Part("5MK", 0f, -0.3f, 0f, 90f).At(0.71f).Lands(8.5f / Fps, 9), Hurt(Dazed, 0.35f, FighterAnimationSet.Keys.FinishLift, 1.04f)) { Negative = true },
            new Shot(TwoEnd, new Eye(2.5f, 1.3f, -2.6f, 0.1f, 1.1f, 0f, 42f, 6f), new Eye(2.3f, 1.25f, -2.4f, 0.1f, 1.15f, 0f, 42f, 4f),
                new Part("5HK", 0f, -0.4f, 0f, 90f).Lands(Struck, 10), Hurt(Reel, 0.2f, FighterAnimationSet.Keys.HitHeadHeavy, after: Reels(0f), then: 18)) { Negative = true },
            new Shot(ThreeEnd, new Eye(-1.9f, 0.35f, -2.5f, 0.35f, 1.25f, 0f, 46f, -9f), new Eye(-1.7f, 0.35f, -2.4f, 0.4f, 1.3f, 0f, 44f, -6f),
                new Part("5HK", 0f, -0.4f, 0f, 90f).Lands(Struck, 16), Hurt(Reel, 0.9f, FighterAnimationSet.Keys.HitHeadHeavy, after: new Part(Coal, 0f, 0.6f, 0f, -90f).Turned().Until(0f).Flows(26), then: 18)) { Negative = true },
            new Shot(CoalEnd, new Eye(-0.9f, 0.6f, -3.1f, 0.05f, 1.05f, 0f, 38f, 4f), new Eye(-0.55f, 0.95f, -2.3f, 0.02f, 1.2f, 0f, 36f, 2f),
                null, new Part(Coal, 0f, 0f, 0f, -125f).Turned().Until(0f)) { Mood = InkStreet.Mood.Night },
            new Shot(CrowdEnd, new Eye(-1.4f, 0.85f, -4.0f, -0.35f, 1.15f, 0f, 38f, -2f), new Eye(-1.3f, 0.8f, -3.6f, -0.35f, 1.18f, 0f, 38f, 0f),
                new Part(Win, 1.0f, -0.9f, 0f, -140f), new Part(Coal, 0f, 0.75f, 0f, -90f).Turned().Until(0f)),
            new Shot(KickEnd, new Eye(-0.6f, 0.75f, -3.7f, 0.3f, 1.1f, 0f, 42f, 6f), new Eye(-0.4f, 0.75f, -3.4f, 0.4f, 1.15f, 0f, 42f, 4f),
                new Part("5HK", 0f, -0.35f, 0f, 90f).Creeps(Struck, 0.05f), new Part(Coal, 0f, 0.75f, 0f, -90f).Turned().Until(0f)) { Negative = true },
            new Shot(AshEnd, new Eye(2.9f, 0.5f, -3.3f, 0.7f, 1.2f, 0f, 46f, 5f), new Eye(2.7f, 0.5f, -3.1f, 0.6f, 1.25f, 0f, 46f, 3f),
                new Part("5HK", Struck + Pressed, -0.35f, 0f, 90f).At(0.35f), null),
            new Shot(End, new Eye(0.5f, 0.6f, -4.7f, 0.15f, 1.05f, 0f, 40f, -2f), new Eye(0.4f, 0.62f, -4.3f, 0.1f, 1.08f, 0f, 40f, 0f),
                new Part(Win, 0.6f, -0.95f, 0f, 130f), null),
        };
        public override Shot[] Shots => _shots;

        readonly IntroPaint[] _paint =
        {
            new IntroPaint(Snap, LightEnd, VfxIds.RenFlameHit, -0.72f, 1.42f, -0.25f) { Size = 0.45f },
            new IntroPaint(Flames, LightEnd, VfxIds.RenGroundFire, -1.0f, 0f, 0.35f) { Size = 1.2f },
            new IntroPaint(LightEnd + Kick, OneEnd, VfxIds.RenFlameHit, 0.68f, 1.0f, -0.3f) { Size = 1.1f },
            new IntroPaint(OneEnd + Kick, TwoEnd, VfxIds.RenFlameHit, 0.35f, 1.45f, -0.3f) { Size = 1.3f },
            new IntroPaint(TwoEnd + Kick, ThreeEnd, VfxIds.RenSuperHit, 0.4f, 1.4f, -0.2f) { Size = 1.2f },
            new IntroPaint(Falls, AshEnd, VfxIds.RenSuperHit, 0.75f, 1.2f, 0.7f) { Size = 1.3f },
        };
        public override IntroPaint[] Paint => _paint;

        readonly Sound[] _sounds =
        {
            new Sound(14, "TurnAway", -18f, -0.1f),
            new Sound(Snap, "FingerSnap", -5f, -0.1f),
            new Sound(Flames, "FireUp", -3f),
            new Sound(LightEnd + 1, "KickAir1", -10f, -0.1f),
            new Sound(LightEnd + Kick, "FireKick1", -5f, 0.1f),
            new Sound(OneEnd, "KickAir2", -9f, 0.1f),
            new Sound(OneEnd + Kick, "FireKick2", -3.5f),
            new Sound(TwoEnd - 2, "KickAir3", -8f, -0.1f),
            new Sound(TwoEnd + Kick, "FireKick3", -2.5f),
            new Sound(TwoEnd + 18, "Charring", -8f),
            new Sound(ThreeEnd, "Embers", -9f, 0.1f, Falls),
            new Sound(CoalEnd + 4, "TurnAway", -16f, -0.3f),
            new Sound(CrowdEnd, "KickAir2", -10f, -0.1f),
            new Sound(Back, "CoalKick", -5f, 0.1f),
            new Sound(Falls, "AshFall", 0f, 0.1f),
        };
        public override Sound[] Sounds => _sounds;

        public override Burst Break => new Burst
        {
            Kind = Kind.Coal, Pieces = 90, Crumbs = 160, Out = 1.7f, Along = 1.5f, Up = 1.5f, Gravity = 1.1f, Spin = 5f, Shrink = new Vector2(0.35f, 1.5f), Height = 1.25f,
        };

        readonly Vector2[] _knocks =
        {
            new Vector2(Flames / Fps, 0.6f), new Vector2((LightEnd + Kick) / Fps, 0.9f), new Vector2((OneEnd + Kick) / Fps, 1.1f), new Vector2((TwoEnd + Kick) / Fps, 1.4f),
            new Vector2(Back / Fps, 0.9f),
        };
        public override Vector2[] Knocks => _knocks;

        public override float LoserHeave(float t) => t >= CoalEnd / Fps ? 0f : Rise(t * Fps, TwoEnd + Kick, ThreeEnd - 8, 1f, 0f);

        public override Look LoserLook(float t)
        {
            float f = t * Fps;
            var look = new Look { Kind = Kind.Coal, Level = -1f, Glow = 1f };
            if (f >= LightEnd + Kick) look.Level = 0.35f;
            if (f >= OneEnd + Kick) look.Level = 0.85f;
            if (f >= TwoEnd + Kick) look.Level = Rise(f, TwoEnd + Kick, ThreeEnd - 8, 1.1f, 2.4f);
            if (f >= CoalEnd) look.Glow = 0.55f + 0.25f * Mathf.Sin(t * 5f);
            if (f >= Back) look.Glow = 1.4f;
            look.Hidden = f >= Falls;
            return look;
        }
    }
}
