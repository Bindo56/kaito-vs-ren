using ConceptHaus.Fighting.View.Sound;
using UnityEngine;

namespace ConceptHaus.Fighting.View
{
    /// <summary>
    /// A match entrance, as a timeline sampled by time: which shot is on, where the camera and both fighters are and how they are
    /// posed, whose name card shows. Pure presentation, never the sim. There are two: <see cref="WalkInIntro"/> and
    /// <see cref="KicksIntro"/>. What they share is here, what each of them shows is in its own table of cuts.
    /// Everything is written for Kaito on the left; "p2First" says that he is player 2, and mirrors it.
    /// </summary>
    public abstract class MatchIntro
    {
        public enum Shot
        {
            Feet, Walk, P1Close, P2Close, CallOut, Salute, Behind, Silhouette, Crane, Versus, Done,
            Alone, BehindHim, EyesClosed, HearsHim, NoHurry, FireKick, EyesOpen, WaterRises, FromAbove, FaceToFace, KicksCross, ThrownBack,
        }

        /// <summary>Which entrance to play: a random one for every match, or always the same one, for trying it out.</summary>
        public enum Choice { Random, First, Second }

        public static readonly WalkInIntro First = new WalkInIntro();
        public static readonly KicksIntro Second = new KicksIntro();

        /// <summary>
        /// The entrance of a match, drawn by <paramref name="chance"/> each time. Online both machines read it out of the random
        /// seed they share, so that both show the same one. The second entrance is a story about Kaito and Ren: two of a kind get
        /// the first one.
        /// </summary>
        public static MatchIntro For(Choice choice, bool rivals, uint? onlineSeed, bool chance)
        {
            if (!rivals) return First;
            if (onlineSeed is uint seed) return (seed & 1) == 0 ? (MatchIntro)First : Second;
            if (choice != Choice.Random) return choice == Choice.First ? (MatchIntro)First : Second;
            return chance ? (MatchIntro)First : Second;
        }

        /// <summary>The music under an entrance: a random piece for every match, or always the same one, for trying it out.</summary>
        public enum Music { Random, Samurai, Ninjas, Taiko }

        const int Pieces = 3;

        /// <summary>
        /// The piece for a match. Offline <paramref name="draw"/> decides, and the piece of the match before is left out. Online both
        /// machines read it out of the random seed they share, from other bits than the entrance.
        /// </summary>
        /// <param name="last">What the match before had, or <see cref="Music.Random"/> if there was none.</param>
        /// <param name="draw">Any number from 0 up.</param>
        public static Music MusicFor(Music choice, uint? onlineSeed, Music last, int draw)
        {
            if (onlineSeed is uint seed) return (Music)(1 + (seed >> 1) % Pieces);
            if (choice != Music.Random) return choice;
            if (last == Music.Random) return (Music)(1 + draw % Pieces);
            return (Music)(1 + ((int)last + draw % (Pieces - 1)) % Pieces);
        }

        protected const float Fps = 60f;

        /// <summary>When the camera cuts to the fight view and the fighters take their fight positions.</summary>
        public abstract float CutTime { get; }
        public float Length => CutTime + 0.4f;
        /// <summary>When the two meet, which the camera feels.</summary>
        public abstract float KnockTime { get; }

        public struct Placement
        {
            public Vector3 Feet;
            public float Yaw;
            /// <summary>Clip key to pose with, and the fallback when the set has no clip for it.</summary>
            public string Key, Fallback;
            public float Seconds;
            public bool Mirrored;
            /// <summary>Lids from 0 open to 1 closed, and a grin from 0 to 1.</summary>
            public float Lids, Smile;
            /// <summary>Changes when the fighter is put somewhere else: what hangs loose on them starts from rest there.</summary>
            public int Take;
            /// <summary>Frames in which the last pose gives way to this one (0: a cut), and the frames that this one is on.</summary>
            public int Flow;
            public float Since;
            /// <summary>How deep the fighter breathes on top of it (0 to 1), and the clock of the breath in seconds.</summary>
            public float Heave, Clock;
        }

        /// <summary>One end of a camera move: where it stands, what it looks at, its lens (vertical field of view) and tilt, in degrees.</summary>
        protected readonly struct Eye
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

        /// <summary>One cut: the shot it belongs to, when it ends in seconds, and the two ends of its move.</summary>
        protected readonly struct Cut
        {
            public readonly Shot Shot;
            public readonly float End;
            public readonly Eye From, To;
            public readonly bool Backlit;
            /// <summary>How far to the side the camera looks along with a head that sways over once and back, in metres.</summary>
            public readonly float Sway;
            public Cut(Shot shot, float end, Eye from, Eye to, bool backlit = false, float sway = 0f) { Shot = shot; End = end; From = from; To = to; Backlit = backlit; Sway = sway; }
        }

        protected abstract Cut[] Cuts { get; }

        protected int Index(float t)
        {
            var cuts = Cuts;
            int i = 0;
            while (i < cuts.Length && t >= cuts[i].End) i++;
            return i;
        }

        /// <summary>The shot at time t. <paramref name="p2First"/> matters to shots that belong to a player.</summary>
        public virtual Shot ShotAt(float t, bool p2First = false)
        {
            int i = Index(t);
            return i == Cuts.Length ? Shot.Done : Cuts[i].Shot;
        }

        /// <summary>Progress through the current shot, 0 to 1; cuts within one close-up count as one shot.</summary>
        public float ShotProgress(float t)
        {
            int i = Index(t);
            if (i == Cuts.Length) return 1f;
            int first = i, last = i;
            while (first > 0 && Cuts[first - 1].Shot == Cuts[i].Shot) first--;
            while (last < Cuts.Length - 1 && Cuts[last + 1].Shot == Cuts[i].Shot) last++;
            return Share(t, first, last);
        }

        protected float Share(float t, int first, int last)
        {
            float from = first == 0 ? 0f : Cuts[first - 1].End;
            return Mathf.Clamp01((t - from) / (Cuts[last].End - from));
        }

        /// <summary>The player (1 or 2) whose name card shows, 0 for none, and how far through its time it is, 0 to 1.</summary>
        public abstract int Card(float t, bool p2First, out float progress);

        /// <summary>True in the shots that look out past the stage wall, which need a backdrop and light of their own.</summary>
        public bool Backlit(float t)
        {
            int i = Index(t);
            return t < CutTime && i < Cuts.Length && Cuts[i].Backlit;
        }

        /// <summary>True in the far shot of the fist bump, where the fighters are two dark shapes before a glow.</summary>
        public bool Silhouette(float t) => ShotAt(t) == Shot.Silhouette;

        /// <summary>The room and the light of the shot, where they are not the stage's own; otherwise null.</summary>
        public virtual IntroLook Look(float t) => null;

        /// <summary>The paint of this entrance, in the order it starts.</summary>
        public virtual IntroPaint[] Paint => System.Array.Empty<IntroPaint>();

        /// <summary>One line of the table of sounds: the frame on which it is to be heard, its clip in Audio/Intros, how loud, and from which side.</summary>
        protected readonly struct Heard
        {
            public readonly int Frame;
            public readonly string Id;
            public readonly float Db, Side;
            /// <param name="side">-1 on the left, 1 on the right, for Kaito on the left.</param>
            public Heard(int frame, string id, float db, float side = 0f) { Frame = frame; Id = id; Db = db; Side = side; }
        }

        /// <summary>Where the two are heard, as in ArtSource/Audio/intro_sounds.py.</summary>
        protected const float Left = -0.35f, Right = 0.35f;

        /// <summary>Clips that swell before they strike, and the seconds until they do: they start that much ahead of their frame.</summary>
        static float Swell(string id) => id switch
        {
            "IntroFireKick" => 0.46f, "IntroWipe" => 0.30f, "IntroKickSwing" => 0.24f, "IntroHairSweep" => 0.22f,
            "IntroHeadbandSnap" => 0.16f, "IntroFistSwing" => 0.16f, "IntroSleeveWhip" => 0.12f, "IntroPushOff" => 0.05f,
            _ => 0f,
        };

        /// <summary>
        /// Everything that is heard but the music, in the order it starts, for Kaito on the left. The first line of a table is the bed
        /// under all the others.
        /// </summary>
        public abstract SoundCues.Cue[] Sounds { get; }

        /// <summary>The clips of its music are called this and the name of the piece. Each is cut so that the piece breaks loose when the two meet.</summary>
        protected abstract string Score { get; }

        /// <summary>The sounds together with a piece of music, which stays in step with the picture.</summary>
        public SoundCues.Cue[] SoundsWith(Music music)
        {
            var cues = new SoundCues.Cue[Sounds.Length + 1];
            cues[0] = new SoundCues.Cue(0f, Score + music, bed: true);
            Sounds.CopyTo(cues, 1);
            return cues;
        }

        protected static SoundCues.Cue[] Timed(params Heard[] table)
        {
            var cues = new SoundCues.Cue[table.Length];
            for (int i = 0; i < table.Length; i++)
            {
                var h = table[i];
                cues[i] = new SoundCues.Cue(h.Frame / Fps - Swell(h.Id), h.Id, GameSound.Db(h.Db), h.Side, bed: i == 0);
            }
            System.Array.Sort(cues, (a, b) => a.At.CompareTo(b.At));
            return cues;
        }

        /// <summary>
        /// Where fighter <paramref name="player"/> (1 or 2) stands and how it is posed at time t. False from the cut
        /// on, when the sim places the fighters again. <paramref name="p2First"/>: Kaito is player 2.
        /// </summary>
        public abstract bool Fighter(float t, int player, out Placement p, bool p2First = false);

        /// <summary>Depth of the pair at time t; cameras are measured from it.</summary>
        protected virtual float Depth(float t) => 0f;

        /// <summary>The camera at time t, with its vertical field of view; false from the cut on, when the fight camera frames the fighters again.</summary>
        public bool Camera(float t, bool p2First, out Vector3 position, out Quaternion rotation, out float lens)
        {
            position = default;
            rotation = Quaternion.identity;
            lens = 0f;
            if (t >= CutTime) return false;
            int i = Index(t);
            Aim(Cuts[i], i, Share(t, i, i), t, p2First, out position, out rotation, out lens);
            return true;
        }

        protected void Aim(in Cut cut, int i, float share, float t, bool p2First, out Vector3 position, out Quaternion rotation, out float lens)
        {
            // A slow move through each shot, already going at its first picture.
            float k = Mathf.Lerp(share, Smooth(share), 0.4f);
            Eye a = cut.From, b = cut.To;
            float z = Depth(t);
            position = Vector3.Lerp(a.From, b.From, k);
            Vector3 look = Vector3.Lerp(a.At, b.At, k);
            look.x += cut.Sway * Mathf.Sin(share * Mathf.PI);
            float roll = Mathf.Lerp(a.Roll, b.Roll, k);
            lens = Mathf.Lerp(a.Lens, b.Lens, k);

            // Held by hand, barely: less through a long lens, where a small turn moves the picture more.
            float hand = lens / 40f;
            look += new Vector3(0.010f * Mathf.Sin(t * 1.9f + i), 0.008f * Mathf.Sin(t * 2.6f + 2f * i), 0f) * hand;
            float since = t - KnockTime;
            if (since >= 0f && since < 0.4f)
            {
                // the knock of the two meeting
                float fade = (1f - since / 0.4f) * (1f - since / 0.4f);
                var knock = new Vector3(Mathf.Sin(since * 95f) * 0.012f, Mathf.Cos(since * 120f) * 0.018f, 0f) * fade;
                position += knock;
                look += knock * 0.5f;
            }
            if (p2First)
            {
                position.x = -position.x;
                look.x = -look.x;
                roll = -roll;
            }
            position.z += z;
            look.z += z;
            rotation = Quaternion.LookRotation(look - position) * Quaternion.Euler(0f, 0f, roll);
        }

        protected static float Smooth(float x)
        {
            x = Mathf.Clamp01(x);
            return x * x * (3f - 2f * x);
        }
    }
}
