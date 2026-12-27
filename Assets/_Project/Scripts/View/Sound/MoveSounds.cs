using System.Linq;
using ConceptHaus.Fighting.Sim;
using UnityEngine;

namespace ConceptHaus.Fighting.View.Sound
{
    /// <summary>
    /// The sounds of what the fighters do: swings, blows, blocks, throws, steps, falls and voices. <see cref="EventPlayer"/> hands every
    /// event over exactly once, also under rollback, and calls <see cref="Picture"/> once per picture for what has no event.
    /// Clips and their loudness: Audio/Moves and MovesSheet. Reads the simulation and never writes to it; every chance comes from the
    /// frame, so a replay and both sides of an online match sound alike.
    /// </summary>
    public sealed class MoveSounds
    {
        /// <summary>Where the sounds go: <see cref="GameSound"/>, or a list in a test.</summary>
        internal interface IOut
        {
            /// <param name="skip">Seconds of the clip that are left out at its beginning.</param>
            SoundHandle Play(string id, float volume, Vector3 at, float skip, float pitch);
        }

        sealed class Speakers : IOut
        {
            public SoundHandle Play(string id, float volume, Vector3 at, float skip, float pitch)
            {
                var h = GameSound.PlayAt(SoundArea.Moves, id, at, volume);
                if (skip > 0f) h.Seconds = skip;
                if (pitch != 1f) h.SetPitch(pitch);
                return h;
            }
        }

        /// <summary>What a fighter calls out. The bigger one cuts the smaller one off.</summary>
        internal enum Voice : byte { None, Effort, Shout, Hurt, Ko }

        // what is told apart by Fresh
        enum What { Crouch, Floor, Knees, Slam, GetUp, Stance, StepL, StepR, Count }

        /// <summary>Frames in which the clips of a swing reach their loudest point.</summary>
        internal const int PeakLight = 3, PeakMedium = 5, PeakSpin = 6, PeakHeavy = 8;
        /// <summary>A move that starts again within so many frames of itself is the same one, moved by a rollback.</summary>
        const int Rollback = 7;
        /// <summary>A voice waits so many frames for the blow to be heard.</summary>
        const int AfterTheBlow = 5;
        const int BetweenHurts = 25;
        /// <summary>Frames before the strike at which a shout of effort begins when the move has no swing of its own.</summary>
        const int EffortAhead = 8;
        const float CutSwing = 0.05f, CutVoice = 0.06f;
        /// <summary>Player 2 speaks lower when both play the same fighter.</summary>
        const float MirrorPitch = 0.94f;
        const float BallDb = -4f, CounterDb = 1.5f;

        /// <summary>One fighter, as far as it is heard.</summary>
        struct Ear
        {
            public string MoveId;
            public int MoveFrame, Row;
            public bool Swung, Risen, Effort;
            public SoundHandle Swing;

            public Voice Speaks, Waiting;
            public string WaitingId;
            public int WaitingUntil, HurtAt;
            public SoundHandle Mouth;

            public int LandedAt; // a knocked out body has touched down
            public StepFinder Left, Right;
        }

        readonly IOut _out;
        readonly System.Func<SimData> _data;
        readonly Ear[] _ears = new Ear[2];
        readonly int[] _heardAt = new int[2 * (int)What.Count];
        readonly FighterState[] _was = new FighterState[2];
        ProjectileSet _balls;
        int _frame = int.MinValue;
        IMatchStateProvider _match;

        public MoveSounds() : this(new Speakers(), null) { }

        internal MoveSounds(IOut speakers, System.Func<SimData> data)
        {
            _out = speakers;
            _data = data ?? FindData;
            Forget();
        }

        SimData FindData()
        {
            if (_match as Object == null)
                _match = Object.FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None).OfType<IMatchStateProvider>().FirstOrDefault();
            return _match?.Data;
        }

        void Forget()
        {
            for (int i = 0; i < _heardAt.Length; i++) _heardAt[i] = -1000;
            for (int p = 0; p < 2; p++) _ears[p] = new Ear { HurtAt = -1000, LandedAt = -1000, MoveFrame = -1000 };
            _was[0] = _was[1] = default;
            _balls = default;
        }

        /// <summary>A new match counts from 0 again; a rollback only goes back a few frames.</summary>
        void Begin(int frame)
        {
            if (frame + 30 < _frame) Forget();
            _frame = frame;
        }

        // ------------------------------------------------------------------ events

        /// <summary>An event, with the move that belongs to it: the one that starts, or the one that has landed; null for others.</summary>
        /// <param name="strength">0 light, 1 medium, 2 heavy.</param>
        /// <param name="at">Where it happens, in the world.</param>
        public void Heard(in SimEvent e, string character, string move, int strength, Vector3 at, in GameState state)
        {
            var data = _data();
            if (data == null) return;
            Begin(state.Frame);
            int p = e.Player;
            ref readonly var who = ref p == 0 ? ref state.P1 : ref state.P2;
            switch (e.Type)
            {
                case SimEventType.MoveStart: Starts(p, e, data); break;
                case SimEventType.SuperStart: Say(p, Voice.Shout, "Shout", e.Frame, 0, data); break;
                case SimEventType.ProjectileSpawn: Say(p, Voice.Shout, "Shout", e.Frame, 0, data); break;
                case SimEventType.Hit: Lands(e, at, state, data); break;
                case SimEventType.Block:
                    var guarded = HitOf(p, state, data, out bool ball);
                    Play(BlockId(guarded.Strength), at, e.Frame, p, ball ? BallDb : 0f);
                    break;
                case SimEventType.Armor: Play("BlockHeavy", at, e.Frame, p); break;
                case SimEventType.Throw: Play("Grab", at, e.Frame, p); break;
                case SimEventType.ThrowTech: Play("Break", at, e.Frame, p); break;
                case SimEventType.WallSplat: Play("Wall", at, e.Frame, p); break;
                case SimEventType.Jump: Play("Jump", at, e.Frame, p); break;
                case SimEventType.DashForward: case SimEventType.DashBack: case SimEventType.DriveRush: Play("Dash", at, e.Frame, p); break;
                case SimEventType.KO: Say(p, Voice.Ko, "Ko", e.Frame, AfterTheBlow, data); break;
                case SimEventType.Land:
                    if (IsLeftToTheFinishers(who)) break;
                    if (who.ActionId == ActionId.KO) _ears[p].LandedAt = e.Frame;
                    else if (who.ActionId != ActionId.Knockdown) Play(OnTheKnee(who, data.Character(p)) ? "Knee" : "Land", at, e.Frame, p);
                    break;
            }
        }

        void Starts(int p, in SimEvent e, SimData data)
        {
            ref var ear = ref _ears[p];
            string id = data.Character(p).Moves[e.Value].Id;
            bool moved = id == ear.MoveId && System.Math.Abs(e.Frame - ear.MoveFrame) <= Rollback;
            ear.MoveFrame = e.Frame;
            if (moved) return;
            ear.MoveId = id;
            ear.Row = e.Value;
            ear.Swung = ear.Risen = ear.Effort = false;
            ear.Swing = default; // the one before may ring out: the strike was carried through
        }

        void Lands(in SimEvent e, Vector3 at, in GameState state, SimData data)
        {
            int p = e.Player, other = 1 - p;
            ref readonly var victim = ref p == 0 ? ref state.P2 : ref state.P1;
            var hit = HitOf(p, state, data, out bool ball);
            bool ends = victim.Health <= 0, counter = victim.ComboHits <= 1 && _was[other].InMove;
            bool super = hit.Strength == HitStrength.SuperHit || hit.Strength == HitStrength.SuperLast;
            string id = ends ? "HitFinish" : ball && !super ? "HitMediumBody" : HitId(hit.Strength, victim.HitZone == HitZone.Head);
            Play(id, at, e.Frame, p, (ball && !super && !ends ? BallDb : 0f) + (counter ? CounterDb : 0f));
            if (ends) return; // the K.O. has a voice of its own
            bool light = hit.Strength == HitStrength.Light, medium = hit.Strength == HitStrength.Medium;
            float chance = light ? 0.2f : medium ? 0.5f : 1f;
            if (Chance(e.Frame, other, 3) < chance) Hurts(other, light || medium ? "HurtLight" : "HurtHeavy", e.Frame, data);
        }

        void Hurts(int p, string id, int frame, SimData data)
        {
            ref var ear = ref _ears[p];
            if (frame - ear.HurtAt < BetweenHurts) return;
            if (Say(p, Voice.Hurt, id, frame, AfterTheBlow, data)) ear.HurtAt = frame;
        }

        /// <summary>The hit that has just landed: of the ball that has lost one, else of the move the fighter is in.</summary>
        HitDef HitOf(int p, in GameState state, SimData data, out bool ball)
        {
            var table = data.Character(p);
            var now = state.Projectiles;
            ball = false;
            for (int i = 0; i < ProjectileSet.Capacity; i++)
            {
                var a = ProjectileSet.At(ref _balls, i);
                var b = ProjectileSet.At(ref now, i);
                if (!a.Active || a.Owner != p || b.Active && b.HitsLeft >= a.HitsLeft) continue;
                ball = true;
                return table.Moves[a.Move].Projectile.HitWith(a.HitsLeft);
            }
            ref readonly var f = ref p == 0 ? ref state.P1 : ref state.P2;
            if (!f.InMove || !table.IsMove(f.Action)) { ball = true; return new HitDef { Strength = HitStrength.SpecialMedium }; } // a ball that came out in this very picture
            var m = table.MoveFor(f.Action);
            if (m.Hits.Length == 0) { ball = true; return m.Projectile != null ? m.Projectile.HitWith(1) : default; }
            int last = 0;
            for (int i = 0; i < m.Hits.Length; i++) if ((f.HitsLanded & (1 << i)) != 0) last = i;
            return m.Hits[last];
        }

        internal static string HitId(HitStrength s, bool head)
        {
            switch (s)
            {
                case HitStrength.None: case HitStrength.Light: return "HitLight";
                case HitStrength.Medium: return head ? "HitMediumHead" : "HitMediumBody";
                case HitStrength.Heavy: case HitStrength.SpecialLight: return head ? "HitHeavyHead" : "HitHeavyBody";
                case HitStrength.SuperHit: return "HitRapid";
                case HitStrength.SuperLast: return "HitFinish";
                default: return "HitSpecial";
            }
        }

        internal static string BlockId(HitStrength s)
        {
            switch (s)
            {
                case HitStrength.None: case HitStrength.Light: return "BlockLight";
                case HitStrength.Medium: case HitStrength.SpecialLight: case HitStrength.SuperHit: return "BlockMedium";
                default: return "BlockHeavy";
            }
        }

        /// <summary>The same landings that are drawn on one knee: out of a jumping punch, or on the feet after a hit in the air.</summary>
        static bool OnTheKnee(in FighterState f, CharacterTable t) =>
            f.AirMove == FighterState.Recovered || f.AirMove > 0 && f.AirMove <= t.Moves.Length && t.Moves[f.AirMove - 1].IsPunch;

        // ------------------------------------------------------------------ pictures

        /// <summary>Once per picture, for what has no event. A rollback can show the same change twice, so everything here is remembered.</summary>
        /// <param name="before">Both fighters as they were in the last picture.</param>
        public void Picture(in GameState state, FighterState[] before, Transform p1, Transform p2)
        {
            var data = _data();
            if (data == null) return;
            Begin(state.Frame);
            for (int p = 0; p < 2; p++)
            {
                ref readonly var f = ref p == 0 ? ref state.P1 : ref state.P2;
                ref readonly var other = ref p == 0 ? ref state.P2 : ref state.P1;
                var who = p == 0 ? p1 : p2;
                Vector3 at = who != null ? who.position : SimSpace.ToWorld(f.X, f.Y);
                Swings(p, f, at, state.Frame, state.SuperFreeze > 0, data);
                Falls(p, f, other, at, state.Frame, data);
                Moves(p, f, at, state.Frame, who);
                Speaks(p, at, state.Frame, data);
                _was[p] = f;
            }
            _balls = state.Projectiles;
        }

        /// <summary>The first frame on which a move can touch somebody, or lets go of its ball.</summary>
        internal static int StrikesAt(MoveDef m) => m.Projectile != null ? m.Projectile.SpawnFrame : m.Hits.Length > 0 ? m.Hits[0].From : m.Startup;

        /// <summary>It goes up with the opponent instead of swinging at them.</summary>
        internal static bool Rises(string id) => id.StartsWith("623") || id == "SA3" || id == "CA";

        /// <summary>The swing of a move and the frame of its loudest point; null for one that rises.</summary>
        internal static string SwingOf(MoveDef m, out int peak)
        {
            peak = PeakMedium;
            if (Rises(m.Id)) return null;
            if (m.Id.StartsWith("214")) { peak = PeakSpin; return "Spin"; } // one turn of the body in all of them
            if (m.Projectile != null) return "SwingPunchMedium";
            if (m.Throw != null) { peak = PeakLight; return "SwingPunchLight"; }
            var s = m.Hits.Length > 0 ? m.Hits[0].Strength : HitStrength.Light;
            string size = s <= HitStrength.Light ? "Light" : s == HitStrength.Medium || s == HitStrength.SpecialLight ? "Medium" : "Heavy";
            peak = size == "Light" ? PeakLight : size == "Medium" ? PeakMedium : PeakHeavy;
            return (m.IsPunch || m.Id == "DI" ? "SwingPunch" : "SwingKick") + size;
        }

        void Swings(int p, in FighterState f, Vector3 at, int frame, bool frozen, SimData data)
        {
            ref var ear = ref _ears[p];
            var table = data.Character(p);
            if (ear.MoveId == null) return;
            if (!f.InMove || !table.IsMove(f.Action) || f.MoveIndex != ear.Row)
            {
                // The move is kept in mind: a rollback may go back to before it, and its start is told only once.
                if (f.ActionId.IsReaction()) ear.Swing.Stop(CutSwing); // struck in the middle of it
                return;
            }
            if (frozen || frame < ear.MoveFrame) return; // the flash of a super, or taken back to before the move: nothing swings yet
            var m = table.MoveFor(f.Action);
            int strikes = StrikesAt(m);
            string swing = SwingOf(m, out int peak);
            int from = swing != null ? strikes - peak : strikes - EffortAhead;
            if (!ear.Effort && f.ActionFrame >= from)
            {
                ear.Effort = true;
                Effort(p, m, ear.MoveFrame, frame, data);
            }
            if (swing != null && !ear.Swung && f.ActionFrame >= from)
            {
                ear.Swung = true;
                // a picture that comes late, or a strike quicker than the clip: the beginning is left out, so that the peak stays on the strike
                int late = f.ActionFrame - from;
                if (late <= peak + 2) ear.Swing = Play(swing, at, frame, p, 0f, Mathf.Min(late, peak) / (float)Simulation.TicksPerSecond);
            }
            if (swing == null && !ear.Risen && f.ActionFrame >= strikes)
            {
                ear.Risen = true;
                ear.Swing = Play("Rise", at, frame, p);
            }
        }

        void Effort(int p, MoveDef m, int started, int frame, SimData data)
        {
            if (m.Kind == MoveKind.Super || m.Projectile != null || m.Throw != null) return; // these are shouted, or silent
            var s = m.Hits.Length > 0 ? m.Hits[0].Strength : HitStrength.Light;
            bool heavy = s >= HitStrength.Heavy;
            float chance = m.Kind == MoveKind.Special ? 1f : heavy ? 0.75f : s == HitStrength.Medium ? 1f / 3f : 1f / 8f;
            if (Chance(started, p, 1) < chance) Say(p, Voice.Effort, heavy ? "EffortHeavy" : "EffortLight", frame, 0, data);
        }

        /// <summary>
        /// The frame of a knockdown on which the body meets the floor, as the clips have it; see clips_feel_reactions.py.
        /// Out of the air and out of a throw it is <see cref="Throws.SlamFrame"/>.
        /// </summary>
        internal static int FloorFrame(HitZone zone)
        {
            switch (zone)
            {
                case HitZone.Head: return 11;
                case HitZone.Body: case HitZone.None: return 13;
                case HitZone.Leg: return 10;
                case HitZone.Walled: return 13;
                case HitZone.Slumped: return 11;
                default: return Throws.SlamFrame;
            }
        }

        /// <summary>A crouch is heard from this frame on: the motion of a special only passes through it.</summary>
        const int CrouchHeld = 5;
        const int CrumpleKnees = 33, GetsUp = 27, StandsAgain = 64;

        /// <summary>
        /// Beaten for good: down on one knee before the finisher, and off the knee on the face. The sounds of the finishers tell all of
        /// that, with the breath, so nothing is heard from here.
        /// </summary>
        internal static bool IsLeftToTheFinishers(in FighterState f) =>
            f.ActionId == ActionId.Dazed || f.ActionId == ActionId.KO && f.HitZone == HitZone.Slumped;

        void Falls(int p, in FighterState f, in FighterState by, Vector3 at, int frame, SimData data)
        {
            if (IsLeftToTheFinishers(f)) return;
            bool thrown = by.ActionId == ActionId.ThrowHold && (f.ActionId == ActionId.Knockdown || f.ActionId == ActionId.KO);
            if (thrown)
            {
                if (f.ActionFrame < Throws.SlamFrame || f.ActionFrame > Throws.SlamFrame + 4 || !Fresh(p, What.Slam, frame, 40)) return;
                Play("SlamFloor", at, frame, p);
                if (f.Health > 0) Hurts(p, "HurtHeavy", frame, data);
                else Say(p, Voice.Ko, "Ko", frame, AfterTheBlow, data);
                return;
            }
            switch (f.ActionId)
            {
                case ActionId.Knockdown:
                    int floor = FloorFrame(f.HitZone);
                    if (Reaches(f, floor) && Fresh(p, What.Floor, frame, 25))
                    {
                        if (f.HitZone == HitZone.Slumped) Play("Knees", at, frame, p, -5f);
                        Play("FallFloor", at, frame, p, f.HitZone == HitZone.Slumped || f.HitZone == HitZone.Walled ? -4f : 0f);
                    }
                    if (Reaches(f, GetsUp) && Fresh(p, What.GetUp, frame, 40)) Play("Cloth", at, frame, p);
                    if (Reaches(f, StandsAgain) && Fresh(p, What.Stance, frame, 40)) Play("Step", at, frame, p, -3f);
                    break;
                case ActionId.Crumple:
                    if (Reaches(f, CrumpleKnees) && Fresh(p, What.Knees, frame, 40)) Play("Knees", at, frame, p);
                    break;
                case ActionId.KO:
                    if (frame - _ears[p].LandedAt is >= 0 and < 20 && Fresh(p, What.Floor, frame, 25)) Play("FallFloor", at, frame, p);
                    break;
            }
        }

        /// <summary>It is on that frame, or a late picture has passed it by a few.</summary>
        static bool Reaches(in FighterState f, int frame) => f.ActionFrame >= frame && f.ActionFrame <= frame + 4;

        void Moves(int p, in FighterState f, Vector3 at, int frame, Transform who)
        {
            if (f.ActionId == ActionId.Crouch && Reaches(f, CrouchHeld) && Fresh(p, What.Crouch, frame, 20)) Play("Cloth", at, frame, p);
            ref var ear = ref _ears[p];
            bool walks = f.ActionId == ActionId.WalkForward || f.ActionId == ActionId.WalkBack;
            var model = walks && who != null && who.TryGetComponent<FighterView>(out var view) ? view.Model : null;
            if (model == null || !model.isHuman) { ear.Left.Lose(); ear.Right.Lose(); return; }
            Foot(ref ear.Left, HumanBodyBones.LeftFoot, What.StepL);
            Foot(ref ear.Right, HumanBodyBones.RightFoot, What.StepR);

            void Foot(ref StepFinder foot, HumanBodyBones bone, What what)
            {
                var t = model.GetBoneTransform(bone);
                if (t != null && foot.Plants(t.position.y) && Fresh(p, what, frame, 12)) Play("Step", t.position, frame, p);
            }
        }

        /// <summary>Finds the picture in which a foot comes down: it was up, and does not sink any further.</summary>
        internal struct StepFinder
        {
            /// <summary>Metres over its lowest at which a foot counts as lifted, and as down.</summary>
            public const float Lifted = 0.03f, Down = 0.012f;
            float _low, _last;
            bool _seen, _up;

            public void Lose() => this = default;

            public bool Plants(float height)
            {
                if (!_seen) { _seen = true; _low = _last = height; return false; }
                bool sinks = height < _last - 0.002f;
                _last = height;
                _low = Mathf.Min(_low, height);
                if (height > _low + Lifted) { _up = true; return false; }
                if (!_up || sinks || height > _low + Down) return false;
                _up = false;
                return true;
            }
        }

        // ------------------------------------------------------------------ voices

        /// <summary>One voice at a time: a more important one cuts the one before off, any other waits its turn in silence.</summary>
        bool Say(int p, Voice what, string id, int frame, int wait, SimData data)
        {
            ref var ear = ref _ears[p];
            if (ear.Waiting >= what || ear.Speaks >= what && ear.Mouth.IsPlaying) return false;
            ear.Waiting = what;
            ear.WaitingId = data.Character(p).Name + id;
            ear.WaitingUntil = frame + wait;
            return true;
        }

        void Speaks(int p, Vector3 at, int frame, SimData data)
        {
            ref var ear = ref _ears[p];
            if (ear.Waiting == Voice.None || frame < ear.WaitingUntil) return;
            ear.Mouth.Stop(CutVoice);
            bool mirror = p == 1 && data.Character(0).Name == data.Character(1).Name;
            ear.Mouth = Play(ear.WaitingId, at + Vector3.up * 1.5f, frame, p, 0f, 0f, mirror ? MirrorPitch : 1f);
            ear.Speaks = ear.Waiting;
            ear.Waiting = Voice.None;
        }

        // ------------------------------------------------------------------ helpers

        /// <summary>
        /// True unless it was so just before, which is what a rollback looks like. Counted from the last picture on which it was so, not
        /// from the sound: the pause and the slow motion of a K.O. can hold one frame of a fall for longer than any gap.
        /// </summary>
        bool Fresh(int p, What what, int frame, int gap)
        {
            ref int last = ref _heardAt[p * (int)What.Count + (int)what];
            bool fresh = frame - last >= gap;
            last = Mathf.Max(last, frame);
            return fresh;
        }

        /// <summary>0 to 1, the same on every machine for the same frame.</summary>
        internal static float Chance(int frame, int player, int what)
        {
            unchecked
            {
                uint h = (uint)frame * 2654435761u ^ (uint)(player * 7919 + what * 104729 + 1) * 2246822519u;
                h ^= h >> 15; h *= 3266489917u; h ^= h >> 13; h *= 668265263u; h ^= h >> 16;
                return (h & 0xFFFFFF) / (float)0x1000000;
            }
        }

        /// <summary>Up to 1 dB louder or quieter each time.</summary>
        SoundHandle Play(string id, Vector3 at, int frame, int p, float db = 0f, float skip = 0f, float pitch = 1f) =>
            _out.Play(id, GameSound.Db(db + 2f * Chance(frame, p, id.Length + id[0]) - 1f), at, skip, pitch);
    }
}
