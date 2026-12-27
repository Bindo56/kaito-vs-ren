using ConceptHaus.Fighting.View.Sound;
using UnityEngine;

namespace ConceptHaus.Fighting.View
{
    /// <summary>
    /// The first match entrance: both fighters walk side by side out of the back of the stage
    /// towards the camera, a close-up on each while they do what they are known for, then they call each other out, meet
    /// fists and drop into the guard, cut from all sides, and a VS flash that cuts to the fight.
    /// The clips are made on this clock (ArtSource/Blender/anim/clips_entrance.py): change the times in both places.
    /// </summary>
    public sealed class WalkInIntro : MatchIntro
    {
        const float CutAt = 654f / Fps;
        public override float CutTime => CutAt;
        public override float KnockTime => BumpTime;
        /// <summary>When the two fists meet.</summary>
        public const float BumpTime = 536f / Fps;
        /// <summary>When the walk-in clip hands over to the entrance clip, both standing.</summary>
        public const float SplitTime = 200f / Fps;

        // Walk-in path: from the back of the stage towards the camera, ending in front of the fight line. The distance is that
        // of the clip's footsteps on the fighters' own legs, so a planted foot stays where it is.
        const float StopZ = -0.6f, WalkEnd = 192f / Fps, WalkDistance = 2.55f * LegScale;
        /// <summary>The fighters' legs against those of the rig the clips are made on.</summary>
        const float LegScale = 1.05f;
        /// <summary>Half the distance between the two, set so that the fists touch.</summary>
        public const float HalfGap = 0.68f;
        /// <summary>Where the fists meet.</summary>
        public static readonly Vector3 BumpPoint = new Vector3(0f, 1.26f, StopZ - 0.23f);

        /// <summary>The second player's close-up comes first when they are Kaito: the gestures belong to the characters, whichever side they are on.</summary>
        public override Shot ShotAt(float t, bool p2First = false)
        {
            var shot = base.ShotAt(t, p2First);
            if (p2First && (shot == Shot.P1Close || shot == Shot.P2Close)) return shot == Shot.P1Close ? Shot.P2Close : Shot.P1Close;
            return shot;
        }

        public override int Card(float t, bool p2First, out float progress)
        {
            progress = ShotProgress(t);
            var shot = ShotAt(t, p2First);
            return shot == Shot.P1Close ? 1 : shot == Shot.P2Close ? 2 : 0;
        }

        protected override float Depth(float t) => StopZ + WalkDistance - Walked(t);

        /// <summary>How far Kaito steps out of the picture in Ren's close-up, where only his arm would show behind the card.</summary>
        const float StepAside = 0.5f;

        /// <summary>
        /// Where fighter <paramref name="player"/> (1 or 2) stands and how it is posed at time t. False from the cut
        /// on, when the sim places the fighters again. <paramref name="p2First"/>: as in <see cref="ShotAt"/>.
        /// </summary>
        public override bool Fighter(float t, int player, out Placement p, bool p2First = false)
        {
            p = default;
            if (t >= CutTime) return false;
            float x = player == 1 ? -HalfGap : HalfGap;
            if (ShotAt(t) == Shot.P2Close && player == (p2First ? 2 : 1)) x += player == 1 ? -StepAside : StepAside;
            p.Feet = new Vector3(x, 0f, Depth(t));
            p.Mirrored = player == 1;
            // Facing the camera; the two turn in slightly while they step into the guard.
            p.Yaw = 180f + (player == 1 ? -12f : 12f) * Smooth((t - 9.4f) / 0.5f);
            if (t < SplitTime)
            {
                p.Key = FighterAnimationSet.Keys.WalkIn;
                p.Fallback = FighterAnimationSet.Keys.WalkForward;
                p.Seconds = t;
            }
            else
            {
                p.Key = FighterAnimationSet.Keys.Intro;
                p.Fallback = FighterAnimationSet.Keys.Idle;
                p.Seconds = t - SplitTime;
            }
            return true;
        }

        protected override Cut[] Cuts => Table;

        public override SoundCues.Cue[] Sounds => SoundTable;
        protected override string Score => "IntroScoreWalkIn";

        static readonly SoundCues.Cue[] SoundTable = Timed(
            new Heard(0, "IntroBedWalkIn", 0),
            // The feet, close to the ground, then the two of them coming on; the last steps are under the close-ups.
            new Heard(0, "IntroStep", -8, Left), new Heard(1, "IntroStep", -13, 0.55f), new Heard(4, "IntroCloth3", -17, Left),
            new Heard(38, "IntroStep", -7, Left), new Heard(40, "IntroStep", -12, 0.55f),
            new Heard(52, "IntroFistInPalm", -8, Right), new Heard(76, "IntroStep", -13, Left), new Heard(78, "IntroStep", -13, Right),
            new Heard(80, "IntroFistInPalm", -5, Right),
            new Heard(92, "IntroCloth2", -19, Left), new Heard(114, "IntroStep", -13, Left), new Heard(116, "IntroStep", -14, Right),
            new Heard(128, "IntroBreathOut", -19), new Heard(152, "IntroStep", -19, Left), new Heard(154, "IntroStep", -20, Right),
            new Heard(190, "IntroStep", -18, Left),
            new Heard(130, "IntroCardKaito", -9),
            new Heard(226, "IntroHeadbandPull", -9, 0.05f), new Heard(248, "IntroHeadbandSnap", -10, -0.1f), new Heard(258, "IntroHeadbandSnap", -5, 0.1f),
            new Heard(272, "IntroCloth3", -13),
            new Heard(281, "IntroCardRen", -8), new Heard(316, "IntroHairSweep", -9, 0.05f), new Heard(350, "IntroCloth2", -17, 0.1f),
            new Heard(366, "IntroBreathOut", -23),
            new Heard(400, "IntroCloth1", -17, Left), new Heard(452, "IntroPalmMeet", -9, Left), new Heard(458, "IntroSleeveWhip", -11, Right),
            new Heard(477, "IntroSleeveWhip", -12, Right),
            new Heard(496, "IntroCloth1", -17), new Heard(510, "IntroBreathSharp", -20),
            new Heard(534, "IntroFistSwing", -8), new Heard(536, "IntroFistsMeet", -1),
            new Heard(562, "IntroCloth2", -18, Left), new Heard(580, "IntroStepStance", -8, -0.15f), new Heard(581, "IntroStepStance", -10, 0.15f),
            new Heard(596, "IntroStepStance", -7, -0.2f), new Heard(598, "IntroStep", -10, 0.2f),
            new Heard(597, "IntroVersus", -2), new Heard(609, "IntroStormWater", -8, -0.6f), new Heard(609, "IntroStormFire", -9, 0.6f),
            new Heard(654, "IntroWipe", -5));

        // Every cut, for Kaito on the left; mirrored when he is on the right. Depth counts from the pair, so that the camera goes along
        // with the walk. The first close-up is long enough for the headband, the second for the hair.
        static readonly Cut[] Table =
        {
            new Cut(Shot.Feet,    1.05f,  new Eye(-1.17f, 0.13f, -1.20f, -0.50f, 0.17f, -0.19f, 37f), new Eye(-1.10f, 0.16f, -1.17f, -0.45f, 0.20f, -0.19f, 37f)),
            new Cut(Shot.Walk,    2.10f,  new Eye(0.16f, 0.15f, -2.55f, 0f, 0.86f, 0f, 58f), new Eye(0.10f, 0.15f, -2.20f, 0f, 0.86f, 0f, 63f)),
            new Cut(Shot.P1Close, 3.20f,  new Eye(-0.68f, 1.60f, -1.88f, -0.690f, 1.690f, 0.02f, 6.4f), new Eye(-0.67f, 1.60f, -1.88f, -0.640f, 1.712f, 0.02f, 4.5f), sway: 0.062f),       // Kaito's eyes
            new Cut(Shot.P1Close, 4.65f,  new Eye(-0.12f, 2.02f, 1.52f, -0.79f, 1.55f, 0.04f, 36f), new Eye(0f, 2.05f, 1.40f, -0.79f, 1.55f, 0.04f, 34f), backlit: true),     // he pulls the headband tight
            new Cut(Shot.P2Close, 6.60f,  new Eye(0.98f, 2.30f, -1.26f, 0.67f, 1.54f, 0.09f, 35f), new Eye(1.08f, 2.32f, -1.12f, 0.64f, 1.56f, 0.09f, 34f)),                  // Ren looks up
            new Cut(Shot.CallOut, 7.70f,  new Eye(-1.66f, 1.69f, -1.32f, 0.56f, 1.30f, 0.75f, 27.5f), new Eye(-1.58f, 1.68f, -1.25f, 0.56f, 1.30f, 0.75f, 26.5f)),               // Ren beckons
            new Cut(Shot.Salute,  8.25f,  new Eye(1.40f, 1.69f, -1.65f, -0.70f, 1.35f, 0.56f, 29f), new Eye(1.36f, 1.69f, -1.61f, -0.66f, 1.34f, 0.56f, 28.5f)),               // Kaito salutes
            new Cut(Shot.Behind,  8.74f,  new Eye(0f, 0.28f, 2.95f, 0f, 0.88f, -0.10f, 50f), new Eye(0f, 0.32f, 2.75f, 0f, 0.88f, -0.10f, 51f), backlit: true),
            new Cut(Shot.Silhouette, 9.24f, new Eye(-0.15f, 1.70f, -10.40f, 0f, 2.35f, 0f, 40f), new Eye(0.15f, 1.75f, -9.80f, 0f, 2.32f, 0f, 40f)),                         // the fists meet, too far away to see them
            new Cut(Shot.Crane,   9.95f,  new Eye(-0.80f, 3.75f, -2.40f, 0f, 0.90f, 0.10f, 41f, -8f), new Eye(-0.95f, 4.10f, -2.60f, -0.06f, 0.80f, 0.02f, 41f, -5f)),
            new Cut(Shot.Versus,  CutAt + 0.4f, new Eye(1.58f, 1.62f, -1.98f, 0.12f, 1.18f, -0.15f, 36f), new Eye(1.47f, 1.59f, -1.87f, 0.12f, 1.18f, -0.15f, 34.5f)),
        };

        /// <summary>Distance walked by time t, slowing to a stop at the end of the walk; the clip's steps follow the same curve.</summary>
        public static float Walked(float t)
        {
            float u = Mathf.Clamp01(t / WalkEnd);
            // Constant pace for most of the walk, easing out over the last part.
            const float easeFrom = 0.75f;
            const float pace = WalkDistance / (easeFrom + (1f - easeFrom) * 0.5f); // distance per unit u at full pace
            if (u <= easeFrom) return pace * u;
            float e = (u - easeFrom) / (1f - easeFrom);
            return pace * (easeFrom + (1f - easeFrom) * (e - 0.5f * e * e));
        }
    }
}
