using ConceptHaus.Fighting.Sim;
using ConceptHaus.Fighting.View.Sound;
using ConceptHaus.Fighting.View.Stage;
using UnityEngine;

namespace ConceptHaus.Fighting.View
{
    /// <summary>
    /// The film of a finisher, as a table sampled by time: which shot is on, where the camera and both fighters are, what the
    /// loser's body has turned into, and when it breaks. Pure presentation: its clock is the frame count of the sim's phase, so
    /// it pauses, rolls back and runs online with the match. Written for the winner on the left; the other side is its mirror image.
    /// <see cref="FinisherStage"/> puts it on the screen.
    /// </summary>
    public abstract class FinisherFilm
    {
        /// <summary>One end of a camera move: where it stands, what it looks at, its lens (vertical field of view) and tilt, in degrees.</summary>
        public readonly struct Eye
        {
            public readonly Vector3 From, At;
            public readonly float Lens, Roll;
            public Eye(float x, float y, float z, float atX, float atY, float atZ, float lens, float roll = 0f)
            {
                From = new Vector3(x, y, z);
                At = new Vector3(atX, atY, atZ);
                Lens = lens;
                Roll = roll;
            }
        }

        /// <summary>What one fighter does in a shot: a clip from a moment on, and the way from one spot to another.</summary>
        public sealed class Part
        {
            public readonly string Key;
            /// <summary>Second of the clip at the start of the shot, how fast it runs, and the second it stops at.</summary>
            public readonly float Seconds;
            public float Speed = 1f, Hold = 99f;
            public Vector3 From, To;
            /// <summary>90 looks at the opponent on the right, -90 the other way, 180 at the camera of the fight.</summary>
            public float Yaw;
            public bool Mirrored;
            /// <summary>Pressed flat on the road: a share of the body's height.</summary>
            public float Tall = 1f;
            public int Flow, Moves;
            float _creepAt = float.PositiveInfinity, _creep;
            float _stopAt = float.PositiveInfinity, _stopFor;
            int _thenAt = int.MaxValue;
            Part _then;
            public Part(string key, float seconds, float x, float y, float yaw) { Key = key; Seconds = seconds; From = To = new Vector3(x, y, 0f); Yaw = yaw; }
            public Part Going(float x, float y) { To = new Vector3(x, y, 0f); return this; }
            public Part Deep(float z) { From.z = To.z = z; return this; }
            /// <summary>As the fight shows a fighter who looks to the left.</summary>
            public Part Turned() { Mirrored = true; return this; }
            public Part Until(float second) { Hold = second; return this; }
            /// <summary>The body goes over into this from what it did before, in so many frames, instead of being there at once.</summary>
            public Part Flows(int frames) { Flow = frames; return this; }
            /// <summary>It is at the other spot after so many frames, not at the end of the shot.</summary>
            public Part Within(int frames) { Moves = frames; return this; }
            /// <summary>From this second of the clip on it hardly moves any more, but it does.</summary>
            public Part Creeps(float second, float speed) { _creepAt = second; _creep = speed; return this; }
            public Part At(float speed) { Speed = speed; return this; }
            /// <summary>The blow lands on this second of the clip, and everything holds its breath for some frames.</summary>
            public Part Lands(float second, int frames) { _stopAt = second; _stopFor = frames / Fps; return this; }
            /// <summary>From this frame of the shot on it does something else.</summary>
            public Part Then(int frame, Part next) { _thenAt = frame; _then = next; return this; }

            /// <summary>What it does some seconds into the shot, and since when.</summary>
            public Part Now(ref float into)
            {
                if (_then == null || into * Fps < _thenAt - 0.01f) return this;
                into -= _thenAt / Fps;
                return _then.Now(ref into);
            }

            public float ClipAt(float into)
            {
                float at = Seconds + into * Speed;
                if (at > _stopAt) at = Mathf.Max(_stopAt, at - _stopFor * Speed);
                if (at > _creepAt) at = _creepAt + (at - _creepAt) / Speed * _creep;
                return Mathf.Min(Hold, at);
            }
        }

        /// <summary>One cut. A fighter with no part is not in it.</summary>
        public sealed class Shot
        {
            /// <summary>Frame of the film at which it ends.</summary>
            public readonly int End;
            public readonly Eye From, To;
            public readonly Part Winner, Loser;
            public InkStreet.Mood Mood = InkStreet.Mood.Fight;
            /// <summary>The street in white lines on black.</summary>
            public bool Negative;
            public Shot(int end, Eye from, Eye to, Part winner, Part loser) { End = end; From = from; To = to; Winner = winner; Loser = loser; }
        }

        public enum Kind { Colours, Drawing, Ice, Coal }

        /// <summary>What a body looks like: from the feet up to a height it has turned into something else.</summary>
        public struct Look
        {
            public Kind Kind;
            public float Level, Crack, Glow;
            public bool Hidden;
        }

        /// <summary>Crystals that come out of the road one after the other: from a spot along a way, or in a ring round it if they go nowhere.</summary>
        public readonly struct Crystals
        {
            public readonly float From, Seconds, X, Reach, Size, Wide;
            public readonly int Count, Gone;
            public Crystals(int from, int frames, float x, float reach, float size, int count, float wide, int gone)
            {
                From = from / Fps; Seconds = frames / Fps; X = x; Reach = reach; Size = size; Count = count; Wide = wide; Gone = gone;
            }
        }

        /// <summary>One sound of the film: the frame it starts on, how loud (dB), and where between left (-1) and right (1).</summary>
        public readonly struct Sound
        {
            public readonly int Frame, Until;
            public readonly string Id;
            public readonly float Db, Side;
            /// <param name="until">Runs in a loop up to this frame; 0 for a sound that ends by itself.</param>
            public Sound(int frame, string id, float db, float side = 0f, int until = 0) { Frame = frame; Id = id; Db = db; Side = side; Until = until; }
        }

        /// <summary>How the pieces of a body fly.</summary>
        public struct Burst
        {
            public Kind Kind;
            public int Pieces, Crumbs;
            /// <summary>Metres a second away from the blow, along it, and up.</summary>
            public float Out, Along, Up, Gravity, Spin;
            /// <summary>Seconds after the break between which the pieces get smaller and go.</summary>
            public Vector2 Shrink;
            /// <summary>Height of the blow above the feet.</summary>
            public float Height;
        }

        public const float Fps = 60f;
        protected const string Win = FighterAnimationSet.Keys.Win, Dazed = FighterAnimationSet.Keys.Dazed;

        public static FinisherFilm Of(FinisherId id) => id switch
        {
            FinisherId.WashedAway => Washed,
            FinisherId.BurntPage => Burnt,
            FinisherId.FrozenSolid => Frozen,
            _ => null,
        };

        static readonly FinisherFilm Washed = new WashedAwayFilm(), Burnt = new BurntPageFilm(), Frozen = new FrozenSolidFilm();

        public abstract Shot[] Shots { get; }
        /// <summary>The paint, in the order it starts.</summary>
        public abstract IntroPaint[] Paint { get; }
        /// <summary>The sounds, in the order they start. The clips are made for these frames (ArtSource/Audio/finisher_sounds.py).</summary>
        public abstract Sound[] Sounds { get; }
        /// <summary>The sounds as a list by time, for <see cref="SoundCues"/>.</summary>
        public SoundCues.Cue[] Cues() => System.Array.ConvertAll(Sounds, s => new SoundCues.Cue(s.Frame / Fps, s.Id, GameSound.Db(s.Db), s.Side, s.Until / Fps));
        public virtual Crystals[] Ice => System.Array.Empty<Crystals>();
        public abstract Burst Break { get; }
        /// <summary>The loser stands still from this second on, so that the pieces can be made ready, and breaks at the other.</summary>
        public abstract float StillAt { get; }
        public abstract float BreakAt { get; }
        /// <summary>Seconds from which the winner's name stands in the picture, and where its middle is, as a share of the width.</summary>
        public abstract float NameAt { get; }
        public virtual float NameX => 0.72f;
        /// <summary>The loser's colours are left on the road where they burst.</summary>
        public virtual bool LeavesColour => false;
        /// <summary>Blows that the camera feels: second and strength.</summary>
        public virtual Vector2[] Knocks => System.Array.Empty<Vector2>();
        /// <summary>How deep they breathe: the winner calm, the loser with the last air there is. A body that has turned into something has none.</summary>
        public virtual float WinnerHeave(float t) => 0.45f;
        public abstract float LoserHeave(float t);
        public virtual Look WinnerLook(float t) => default;
        public abstract Look LoserLook(float t);
        /// <summary>The clock of the pieces: they start slowly.</summary>
        public virtual float PiecesAt(float t) => Slowed(t - BreakAt, 0.55f, 0.3f);

        public int Index(float t)
        {
            var shots = Shots;
            int i = 0;
            while (i < shots.Length - 1 && t * Fps >= shots[i].End) i++;
            return i;
        }

        float Begin(int shot) => shot == 0 ? 0f : Shots[shot - 1].End / Fps;

        /// <summary>Where a fighter stands and how it is posed; false when it is not in the shot.</summary>
        public bool Fighter(float t, bool winner, bool mirror, out MatchIntro.Placement p, out float tall)
        {
            p = default;
            tall = 1f;
            int i = Index(t);
            var shot = Shots[i];
            var part = winner ? shot.Winner : shot.Loser;
            if (part == null) return false;
            float into = t - Begin(i), share = Mathf.Clamp01(into / (shot.End / Fps - Begin(i)));
            part = part.Now(ref into);
            p.Key = part.Key;
            p.Fallback = winner ? FighterAnimationSet.Keys.Idle : FighterAnimationSet.Keys.HitStand;
            p.Seconds = part.ClipAt(into);
            p.Feet = Vector3.Lerp(part.From, part.To, part.Moves > 0 ? Smooth(into * Fps / part.Moves) : share);
            p.Flow = part.Flow;
            p.Since = into * Fps;
            p.Heave = winner ? WinnerHeave(t) : LoserHeave(t);
            p.Clock = winner ? t * FighterAnimator.WinnerPace : t;
            p.Yaw = part.Yaw;
            p.Mirrored = part.Mirrored != mirror;
            p.Take = 100 + i;
            tall = part.Tall;
            if (!mirror) return true;
            p.Feet.x = -p.Feet.x;
            p.Yaw = -p.Yaw;
            return true;
        }

        public void Camera(float t, bool mirror, out Vector3 position, out Quaternion rotation, out float lens)
        {
            int i = Index(t);
            var shot = Shots[i];
            float share = Mathf.Clamp01((t - Begin(i)) / (shot.End / Fps - Begin(i)));
            float k = Mathf.Lerp(share, Smooth(share), 0.4f);
            Eye a = shot.From, b = shot.To;
            position = Vector3.Lerp(a.From, b.From, k);
            var look = Vector3.Lerp(a.At, b.At, k);
            float roll = Mathf.Lerp(a.Roll, b.Roll, k);
            lens = Mathf.Lerp(a.Lens, b.Lens, k);
            float hand = lens / 40f;
            look += new Vector3(0.010f * Mathf.Sin(t * 1.9f + i), 0.008f * Mathf.Sin(t * 2.6f + 2f * i), 0f) * hand;
            foreach (var blow in Knocks)
            {
                float since = t - blow.x;
                if (since < 0f || since >= 0.45f) continue;
                float fade = (1f - since / 0.45f) * (1f - since / 0.45f) * blow.y;
                var knock = new Vector3(Mathf.Sin(since * 95f) * 0.05f, Mathf.Cos(since * 120f) * 0.07f, 0f) * fade;
                position += knock;
                look += knock * 0.5f;
            }
            if (mirror)
            {
                position.x = -position.x;
                look.x = -look.x;
                roll = -roll;
            }
            rotation = Quaternion.LookRotation(look - position) * Quaternion.Euler(0f, 0f, roll);
        }

        protected static float Smooth(float x)
        {
            x = Mathf.Clamp01(x);
            return x * x * (3f - 2f * x);
        }

        /// <summary>From one value at one second to another at another.</summary>
        protected static float Rise(float t, float from, float to, float a, float b) => Mathf.Lerp(a, b, Smooth(Mathf.InverseLerp(from, to, t)));

        /// <summary>A clock that runs at a share of its speed for its first seconds.</summary>
        protected static float Slowed(float since, float seconds, float speed) => since <= 0f ? since : since < seconds ? since * speed : seconds * speed + since - seconds;
    }
}
