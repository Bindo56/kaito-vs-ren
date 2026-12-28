using ConceptHaus.Fighting.Sim;
using ConceptHaus.Fighting.View.Sound;
using ConceptHaus.Fighting.View.Stage;
using ConceptHaus.Fighting.View.Vfx;
using UnityEngine;

namespace ConceptHaus.Fighting.View
{
    /// <summary>
    /// Hit feel from sim events: painted effects from the library, camera shake on heavy hits, Drive Impact and
    /// K.O., and the screen effects of a super, a round start and a K.O. Each event is played
    /// once: under rollback the same event can come back after a re-simulation, on the same frame with another value or
    /// a frame or two off, and is not shown again then (NETWORKING.md section 5.6).
    /// </summary>
    public sealed class EventPlayer : MonoBehaviour
    {
        const int Remembered = 128;
        [SerializeField] MonoBehaviour eventSource;
        [SerializeField] FightCamera fightCamera;
        [Tooltip("Fighter roots, for the camera push-in on a super.")]
        [SerializeField] Transform p1, p2;
        [Tooltip("Effect library spawner.")]
        [SerializeField] VfxSpawner vfx;

        [Header("Feel")]
        [Tooltip("Matches the sim's super freeze (30 frames).")]
        [SerializeField] float superFlashSeconds = 0.5f;

        IMatchEventSource _source;
        IMatchStateProvider _state;
        readonly VfxEffect[] _orbs = new VfxEffect[ProjectileSet.Capacity];

        /// <summary>A looping effect on a fighter, kept while its condition holds (or until a time).</summary>
        struct Aura
        {
            public VfxEffect Fx;
            public int Player;
            public System.Func<FighterState, bool> Keep;
            public bool Feet;
            /// <summary>Set for paint tied to a move: it stands at the fighter's feet and follows the move's own frame.</summary>
            public bool OnMoveClock;
            /// <summary>Set for the fire between the hands; the frame of the move at which it is thrown.</summary>
            public int InHands;
            /// <summary>Set for the paint that a fist or foot draws; the move's startup, and the frame of the effect at which it lands.</summary>
            public int OnPath, ContactAt;
            public VfxTrail Trail;
            /// <summary>Set for paint that stands on the floor under the fighter and runs on its own clock.</summary>
            public bool OnFloor;
            /// <summary>Set for flames that hang on the limbs.</summary>
            public VfxBoneFire Bones;
            public float Until;
        }
        readonly System.Collections.Generic.List<Aura> _auras = new System.Collections.Generic.List<Aura>();
        readonly SoundMemory _played = new SoundMemory(Remembered);
        readonly RollbackEcho _echo = new RollbackEcho();
        /// <summary>What stands for one kind of event of one fighter in <see cref="_echo"/>.</summary>
        readonly System.Collections.Generic.Dictionary<int, object> _kinds = new System.Collections.Generic.Dictionary<int, object>();
        readonly FighterTint[] _tints = new FighterTint[2];
        readonly float[] _burnUntil = new float[2];
        readonly float[] _superUntil = new float[2];
        readonly short[] _superAction = new short[2];

        public void SetVfx(VfxSpawner spawner) => vfx = spawner;

        /// <summary>Screen-space cinematic effects (round wipe, super backdrop, K.O. flash), when the library has them.</summary>
        ScreenFx Cine => vfx != null && vfx.Library != null ? ScreenFx.Ensure(vfx.Library) : null;

        public void Bind(IMatchEventSource source, FightCamera cam, Transform fighter1 = null, Transform fighter2 = null)
        {
            p1 = fighter1;
            p2 = fighter2;
            _state = source as IMatchStateProvider;
            eventSource = source as MonoBehaviour;
            _source = source;
            fightCamera = cam;
        }

        void Awake()
        {
            _source ??= eventSource as IMatchEventSource;
            _state ??= eventSource as IMatchStateProvider;
        }

        void LateUpdate()
        {
            if (_source == null) return;
            bool fresh = Restarted();
            if (fresh)
            {
                _played.Forget(); // the frame count starts over
                _echo.Forget();
                _heard.Forget();
                if (vfx != null) CutPaint();
                if (InkStreet.Current != null) InkStreet.Current.Clean(true); // a new round begins under paint, so nobody sees it go
                if (Cine != null && _state.State.Round.Phase == RoundPhase.Ready) Cine.Reveal(0.45f); // the fighters step back to their places under paint
                _before[0] = _before[1] = default;
            }
            else if (RoundLeaves() && Cine != null)
            {
                Cine.PaintCut(2f * CoverFrames / 60f);
                GameSound.Play(SoundArea.Effects, EffectSounds.Wipe);
            }
            if (Filmed()) return;
            if (vfx != null) { LookFrom(); WarmUp(); }
            if (_source.RanAgainFrom != int.MaxValue) _echo.RolledBack(_source.RanAgainFrom);
            for (int i = 0; i < _source.FrameEventCount; i++)
            {
                var e = _source.FrameEvent(i);
                if (!_played.First(SoundMemory.Key(e))) continue;
                GameSound.FightFrame = e.Frame;
                if (!Echo(e))
                {
                    Play(e);
                    if (vfx != null) PlayVfx(e);
                }
                Sounds(e);
            }
            if (_state != null) GameSound.FightFrame = _state.State.Frame;
            if (vfx != null) { UpdateOrbs(); UpdateStances(); UpdateAuras(); UpdateBurning(); UpdateTints(fresh); UpdateLanded(); }
            UpdateStreet();
            if (_state != null) _moveSounds.Picture(_state.State, _before, p1, p2);
            if (_state != null) { _before[0] = _state.State.P1; _before[1] = _state.State.P2; }
        }

        static readonly int PaintTurns = Shader.PropertyToID("_PaintTurns");
        Vector3 _look = Vector3.forward;

        /// <summary>In a fight the paint faces the camera, which a shot of a hit turns. The walk-in is staged for its own angles.</summary>
        void LookFrom()
        {
            bool turns = _state != null && _state.State.Round.Phase != RoundPhase.Ready && fightCamera != null;
            Shader.SetGlobalFloat(PaintTurns, turns ? 1f : 0f);
            _look = turns ? fightCamera.transform.forward : Vector3.forward;
        }

        void OnDisable() => Shader.SetGlobalFloat(PaintTurns, 0f);

        /// <summary>The picture has just been cut to a shot of a hit: what belonged to the shot before may go in that moment.</summary>
        bool CutToHit() => _state?.Data != null && HitShots.For(_state.State, _state.Data) is HitShots.Request r && HitShots.Table[r.Shot].In <= 0 && HitShots.Table[r.Shot].Moment != ShotMoment.WindUp;

        /// <summary>The impacts on the screen, each with the fighter whose pause it waits for.</summary>
        readonly System.Collections.Generic.List<(VfxEffect fx, int victim)> _landed = new System.Collections.Generic.List<(VfxEffect, int)>();

        VfxEffect Landed(VfxEffect fx, int victim)
        {
            if (fx == null) return null;
            _landed.RemoveAll(l => l.fx == fx); // back from the pool
            _landed.Add((fx, victim));
            return fx;
        }

        /// <summary>The paint of a hit stays open for as long as the simulation stops the one who was hit.</summary>
        void UpdateLanded()
        {
            for (int i = _landed.Count - 1; i >= 0; i--)
            {
                var (fx, victim) = _landed[i];
                if (fx == null || !fx.IsPlaying) { _landed.RemoveAt(i); continue; }
                fx.Wait(_state == null ? 0 : victim == 0 ? _state.State.P1.Hitstop : _state.State.P2.Hitstop);
            }
        }

        /// <summary>Both fighters as they were in the last picture: what someone was doing when a hit caught them.</summary>
        readonly FighterState[] _before = new FighterState[2];

        /// <summary>Frames in which the wipe covers the picture before the fighters step back to their places.</summary>
        const int CoverFrames = 18;
        bool _leaving;

        /// <summary>True once, shortly before a finished round makes way for the next. After the last round nothing is wiped.</summary>
        bool RoundLeaves()
        {
            if (_state == null) return false;
            var r = _state.State.Round;
            var c = _state.Rules.Config;
            bool over = r.Phase == RoundPhase.KO || r.Phase == RoundPhase.TimeOver, before = _leaving;
            bool last = r.LastWinner != 2 && r.P1Wins + 1 >= c.RoundsToWin || r.LastWinner != 1 && r.P2Wins + 1 >= c.RoundsToWin;
            _leaving = over && !last && r.PhaseFrame >= c.RoundEndFrames - CoverFrames;
            return _leaving && !before;
        }

        bool _filmed;

        /// <summary>A finisher plays, or its last picture stands: the fighters, the street and the paint belong to it (FinisherStage).</summary>
        bool Filmed()
        {
            bool film = _state != null && _state.State.Round.Finisher != FinisherId.None;
            if (film && !_filmed && vfx != null) CutPaint();
            return _filmed = film;
        }

        /// <summary>A new round or match has begun since the last picture. A rollback only goes back a few frames.</summary>
        bool Restarted()
        {
            if (_state == null) return false;
            var s = _state.State;
            bool fresh = s.Frame + RestartFrames < _lastFrame || (s.Round.Phase == RoundPhase.Ready && _lastPhase != RoundPhase.Ready);
            _lastFrame = s.Frame;
            _lastPhase = s.Round.Phase;
            return fresh;
        }

        /// <summary>The event has been shown already, before a rollback moved it by a frame or two. A move that starts has to be the same move.</summary>
        bool Echo(in SimEvent e)
        {
            int kind = (int)e.Type << 1 | e.Player | (e.Type == SimEventType.MoveStart ? e.Value + 1 << 8 : 0);
            if (!_kinds.TryGetValue(kind, out var what)) _kinds[kind] = what = new object();
            if (_echo.Is(what, 0f, e.Frame, out _)) return true;
            _echo.Heard(what, 0f, 0, e.Frame);
            return false;
        }

        readonly MoveSounds _moveSounds = new MoveSounds();
        readonly SoundMemory _heard = new SoundMemory(Remembered);

        /// <summary>What an event sounds like, and how much it stirs the music. Effects bring their own sound, see <see cref="VfxSpawner"/>.</summary>
        void Sounds(in SimEvent e)
        {
            if (_state == null || !_heard.First(SoundMemory.Key(e))) return;
            string move = e.Type == SimEventType.MoveStart ? MoveId(e.Player, e.Value)
                : e.Type == SimEventType.Hit || e.Type == SimEventType.Block ? LandedMove(e.Player)
                : e.Type == SimEventType.SuperStart || e.Type == SimEventType.ProjectileSpawn ? CurrentMove(e.Player) : null;
            int strength = Strength(move, e.Value);
            // only hits and blocks carry a point of contact
            bool contact = e.Type == SimEventType.Hit || e.Type == SimEventType.Block || e.Type == SimEventType.Armor || e.Type == SimEventType.Parry;
            Transform who = e.Player == 0 ? p1 : p2;
            GameSound.Energy.Push(FightStir.Push(e.Type, move, strength));
            _moveSounds.Heard(e, Character(e.Player), move, strength, contact || who == null ? SimSpace.ToWorld(e.X, e.Y) : who.position, _state.State);
        }

        void Play(in SimEvent e)
        {
            switch (e.Type)
            {
                case SimEventType.Hit:
                case SimEventType.Block:
                    var knock = HitShake.For(LandedMove(e.Player), Strength(LandedMove(e.Player), e.Value), Ahead(e.Player), e.Type == SimEventType.Block, LastOfSuper());
                    Shake(knock);
                    StreetFeels(e, knock);
                    break;
                case SimEventType.Armor:
                    Shake(HitShake.For("", 1, Ahead(e.Player), false, false));
                    break;
                case SimEventType.WallSplat:
                    Shake(HitShake.For("DI", 2, -Ahead(e.Player), false, false));
                    break;
                case SimEventType.KO:
                    Shake(HitShake.KnockOut(LandedMove(1 - e.Player), Ahead(1 - e.Player)));
                    if (Cine != null) Cine.KoFlash(1.6f);
                    if (InkStreet.Current != null) InkStreet.Current.KnockOut();
                    break;
                case SimEventType.SuperStart:
                    if (Cine != null)
                        Cine.SuperBackdrop(Character(e.Player) == "Ren" ? ScreenFx.Backdrop.Ren : ScreenFx.Backdrop.Kaito,
                            CurrentMove(e.Player) == "CA" ? superFlashSeconds * 1.5f : superFlashSeconds);
                    // those with a shot of their own are not pushed in on
                    if (fightCamera != null && HitShots.Find(Character(e.Player), CurrentMove(e.Player) ?? "", ShotMoment.WindUp) < 0 && (e.Player == 0 ? p1 : p2) is Transform who)
                        fightCamera.Focus(who, superFlashSeconds);
                    break;
                case SimEventType.Burnout:
                    Shake(HitShake.For("", 1, 1f, false, false));
                    break;
            }
        }

        /// <summary>How far a Drive Impact shakes the picture, in metres: the street takes the strength of every hit against it.</summary>
        const float FullKnock = 0.19f;

        /// <summary>A hit is felt by the street as hard as it shakes the picture, and leaves the attacker's paint on the floor.</summary>
        void StreetFeels(in SimEvent e, in HitShake knock)
        {
            if (InkStreet.Current == null) return;
            var paint = vfx != null && vfx.Library != null ? Colors(e.Player) : default;
            InkStreet.Current.Strike(SimSpace.ToWorld(e.X, e.Y), knock.Metres / FullKnock, Ahead(e.Player), paint.main, paint.second, e.Type == SimEventType.Block, e.Frame);
        }

        /// <summary>The street is white on black for as long as somebody's super goes on.</summary>
        void UpdateStreet()
        {
            if (InkStreet.Current == null || _state == null) return;
            for (int p = 0; p < 2; p++)
            {
                var f = p == 0 ? _state.State.P1 : _state.State.P2;
                if (_state.State.Round.Phase == RoundPhase.Ready || !IsSuper(CurrentMove(p))) continue;
                InkStreet.Current.Negative(true, SimSpace.ToWorld(f.X, f.Y) + Vector3.up);
                return;
            }
            InkStreet.Current.Negative(false);
        }

        void Shake(in HitShake knock)
        {
            if (fightCamera != null) fightCamera.Shake(knock);
        }

        float Ahead(int player) => _state == null ? 1f : player == 0 ? _state.State.P1.Facing : _state.State.P2.Facing;

        /// <summary>The move that has just landed: the one that slows the fight, else what the fighter is doing. A ball lands after its throw is over.</summary>
        string LandedMove(int player)
        {
            if (_state == null) return null;
            string now = CurrentMove(player);
            var slow = _state.State.Slow;
            if (string.IsNullOrEmpty(now) && slow.Active && slow.Player == player && slow.Move >= 0) return MoveId(player, slow.Move);
            return string.IsNullOrEmpty(now) && BallLands(player) ? "236MP" : now;
        }

        bool LastOfSuper() => _state != null && _state.State.Slow is { Active: true, Kind: SlowKind.SuperLast or SlowKind.CriticalLast };

        // ------------------------------------------------------------------ effect library

        void PlayVfx(in SimEvent e)
        {
            Vector3 at = SimSpace.ToWorld(e.X, e.Y) + new Vector3(0f, 0f, -0.3f);
            Transform who = e.Player == 0 ? p1 : p2;
            Transform other = e.Player == 0 ? p2 : p1;
            switch (e.Type)
            {
                case SimEventType.Hit when CurrentMove(e.Player) == "DI": DriveImpactLands(e, other, false); break;
                case SimEventType.Block when CurrentMove(e.Player) == "DI": DriveImpactLands(e, other, true); break;
                case SimEventType.Hit:
                    bool ball = BallLands(e.Player);
                    Vector3 on = ball ? Surface(other, at, BodyFront) : HitPoint(who, other, at, BodyFront);
                    bool painted = ball || TrailOf(Character(e.Player) == "Kaito", CurrentMove(e.Player)) != null; // specials land with their own fire or ki
                    if (CutToHit() && _storm[e.Player] != null) { _storm[e.Player].Cut(); _storm[e.Player] = null; } // it would fill the picture behind the blows
                    HitSpark(e, on, painted, ball, ball ? BallAngle : StrikeAngle(e.Player));
                    TrailLands(e.Player);
                    if (Character(e.Player) == "Ren" && (painted || IsFireMove(CurrentMove(e.Player)))) SetAlight(1 - e.Player, Colors(e.Player));
                    else if (painted) SetCrackling(1 - e.Player, Colors(e.Player));
                    break;
                case SimEventType.Block when BallLands(e.Player): Spark(BallOf(e.Player).Block, Surface(other, at, GuardFront), e.Player, 0f); break;
                case SimEventType.Block when TrailOf(Character(e.Player) == "Kaito", CurrentMove(e.Player)) != null:
                    Spark(BallOf(e.Player).Block, HitPoint(who, other, at, GuardFront), e.Player, 0f);
                    TrailLands(e.Player);
                    break;
                case SimEventType.Block: Spark(VfxIds.Block, HitPoint(who, other, at, GuardFront), e.Player, 0f); break;
                case SimEventType.Parry: Landed(Spark(VfxIds.DriveParryHit, HitPoint(other, who, at, GuardFront), e.Player, 0f), e.Player); break;
                case SimEventType.Armor: _armorPaint[e.Player] = Landed(Paint(VfxIds.DriveImpactBlock, SimSpace.ToWorld(e.X, e.Y), e.Player, e.Player), e.Player); break;
                case SimEventType.ThrowTech: Halves(VfxIds.ThrowTech, VfxIds.ThrowTech, Mid() + Vector3.up * 0.15f); break;
                case SimEventType.Land: if (!Falling((e.Player == 0 ? _state.State.P1 : _state.State.P2).ActionId)) Fx(VfxIds.DustLand, UnderHips(who), e.Player); break; // one who falls has the dust of the fall
                case SimEventType.KO: Landed(Paint(VfxIds.KoBurst, UnderHips(who) + Vector3.up * KoHeight, 1 - e.Player, 1 - e.Player), e.Player); break;
                case SimEventType.DriveRush: DriveRushStarts(e.Player, who); break;
                case SimEventType.ProjectileSpawn: GameSound.PlayAt(SoundArea.Effects, BallOf(e.Player).Throw, at); break; // the ball leaves the hands
                case SimEventType.MoveStart: MoveStartVfx(e.Player, MoveId(e.Player, e.Value), who); break;
            }
        }

        void MoveStartVfx(int player, string id, Transform who)
        {
            if (string.IsNullOrEmpty(id) || who == null) return;
            bool kaito = Character(player) == "Kaito";
            var f = player == 0 ? _state.State.P1 : _state.State.P2;
            short action = f.Action;
            if (Rushing(f) && id != "DI") RushFistStarts(player, f, who);
            if (id == "DI") { DriveImpactStarts(player, action, who); return; }
            if (IsSuper(id)) SuperStarts(kaito, player, id, action);
            if (id.StartsWith("236") && id.EndsWith("P")) BallStarts(player, f, who);
            else if (TrailOf(kaito, id) is string trail) TrailStarts(trail, StrikeSize(id), TrailContactFrame, player, f, who);
            else if (IsSuper(id)) BallStarts(player, f, who);
        }

        static bool IsSuper(string id) => id != null && (id.StartsWith("SA") || id == "CA");

        const int RestartFrames = 30;
        int _lastFrame;
        RoundPhase _lastPhase;
        /// <summary>The first frames of a Drive Impact's contact belong to the fist: only then does the paint fly.</summary>
        public const float ContactSeconds = 4f / 60f;
        readonly bool[] _armLit = new bool[2];
        readonly VfxEffect[] _armorPaint = new VfxEffect[2]; // from a hit the wind-up absorbed
        const float PunishFocusSeconds = 0.95f, PunishFocusDistance = 4.6f, PunishFocusHeight = 1.35f;
        /// <summary>The floor ends 2 m past the walls; the push-in stays short of that.</summary>
        const float PunishFocusPastWall = 1.2f;

        PaintColors Colors(int player) => vfx.Library.Palette != null ? vfx.Library.Palette.For(Character(player)) : default;

        /// <summary>Spawns a paint effect in one fighter's colours, thrown the way that another one faces.</summary>
        VfxEffect Paint(string id, Vector3 at, int colorsOf, int facingOf, float angle = 0f)
        {
            var fx = vfx.Spawn(id, at, Forward(facingOf).x < 0f);
            if (fx == null) return null;
            if (vfx.Library.Palette != null) fx.SetColors(Colors(colorsOf));
            fx.Aim(angle);
            fx.Fit(fightCamera);
            return fx;
        }

        void DriveImpactStarts(int player, short action, Transform who)
        {
            var fx = Paint(VfxIds.DriveImpactAura, UnderHips(who), player, player);
            if (fx == null) return;
            _auras.Add(new Aura { Fx = fx, Player = player, Keep = f => f.Action == action, OnMoveClock = true, Until = float.MaxValue });
        }

        /// <summary>The trail runs with the fighter for as long as the rush lasts; the kick-off stays where it began.</summary>
        void DriveRushStarts(int player, Transform who)
        {
            if (who == null) return;
            Paint(VfxIds.DriveRushKick, UnderHips(who), player, player);
            var fx = Paint(VfxIds.DriveRush, UnderHips(who), player, player);
            if (fx == null) return;
            _auras.Add(new Aura { Fx = fx, Player = player, Keep = f => f.ActionId == ActionId.DriveRush, OnMoveClock = true, Until = float.MaxValue });
        }

        // ------------------------------------------------------------------ hit sparks

        /// <summary>The frame of the Drive Rush fist smear at which the fist lands.</summary>
        public const int SmearContactFrame = 8;
        /// <summary>Body paint of a strong hit: a small patch, for a moment.</summary>
        const float PatchSeconds = 0.35f, PatchReach = 0.22f, PatchDelay = 3f / 60f;
        static readonly string[] SparkIds = { VfxIds.HitLight, VfxIds.HitMedium, VfxIds.HitHeavy, VfxIds.HitCounter, VfxIds.HitPunish,
            VfxIds.Block, VfxIds.ThrowTech, VfxIds.DriveRushHit, VfxIds.DriveRushFist };
        readonly System.Collections.Generic.List<(VfxEffect fx, int picture)> _sparks = new System.Collections.Generic.List<(VfxEffect, int)>();

        static readonly string[] KiIds = { VfxIds.KaitoKiCharge, VfxIds.KaitoKiMuzzle, VfxIds.KaitoKiOrb, VfxIds.KaitoKiDissipate, VfxIds.KaitoKiHit, VfxIds.KaitoKiBlock, VfxIds.KaitoKiClash };
        static readonly string[] FireIds = { VfxIds.RenFlameClash, VfxIds.RenFlameMuzzle, VfxIds.RenFlameOrb, VfxIds.RenFlameDissipate, VfxIds.RenFlameHit, VfxIds.RenFlameBlock, VfxIds.RenBurn };

        static readonly string[] TrailIds = { VfxIds.KaitoRisingFist, VfxIds.KaitoCycloneKick, VfxIds.KaitoSpearKick, VfxIds.RenRisingFlame, VfxIds.RenCycloneKick, VfxIds.RenDragonHeel };

        static readonly string[] DustIds = { VfxIds.DustLand, VfxIds.DustKnockdown, VfxIds.DriveParry, VfxIds.DriveParryHit, VfxIds.Burnout, VfxIds.KoBurst },
            SuperIds = { VfxIds.KaitoSuperHit, VfxIds.RenSuperHit, VfxIds.KaitoHeavenlyFist, VfxIds.KaitoStormFocus, VfxIds.KaitoSuperAura, VfxIds.RenInfernoDragon, VfxIds.RenBlazingHeel, VfxIds.RenGroundFire, VfxIds.RenSuperAura },
            WinIds = { VfxIds.WinKaito, VfxIds.WinRen };

        const int WarmPictures = 12;
        /// <summary>Seconds the warmed effects go on per picture: together enough for the latest thing in them to come out.</summary>
        const float WarmStep = 3f / Simulation.TicksPerSecond;
        /// <summary>Out of sight behind the backdrop, or under the floor where an entrance has taken the backdrop away, but still in the camera's view.</summary>
        const float WarmDepth = 30f, WarmHeight = -5f;
        /// <summary>Milliseconds of one picture that go into making effects ahead of time.</summary>
        const double WarmBudget = 2.5;
        int _warmPictures;
        GameObject _inked;
        System.Collections.Generic.Queue<(string id, bool draw)> _toWarm;
        readonly System.Collections.Generic.List<(VfxEffect fx, int drawn)> _warming = new System.Collections.Generic.List<(VfxEffect, int)>();
        readonly System.Diagnostics.Stopwatch _warmClock = new System.Diagnostics.Stopwatch();

        /// <summary>
        /// Makes what a match needs and draws all of it behind the backdrop once. The graphics card sets up a shader when it
        /// first draws with it, which would otherwise show as a hitch on the first hit. The work is spread over about the first
        /// second, a little in every picture and what is needed first at the front; whatever is called for earlier is made on the spot.
        /// </summary>
        void WarmUp()
        {
            if (_warmPictures <= WarmPictures) _warmPictures++;
            if (_warmPictures == 1) _inked = FinisherStage.Swatch(vfx.Library.FinisherBody, new Vector3(fightCamera != null ? fightCamera.transform.position.x : 0f, WarmHeight, WarmDepth));
            else if (_warmPictures > WarmPictures && _inked != null) { FinisherStage.Discard(_inked); _inked = null; }
            if (_toWarm == null)
            {
                _toWarm = new System.Collections.Generic.Queue<(string, bool)>();
                foreach (var (ids, count) in new[] { (SparkIds, 3), (DustIds, 1), (KiIds, 2), (FireIds, 2), (TrailIds, 1), (SuperIds, 1), (WinIds, 1) })
                    foreach (string id in ids)
                        for (int i = 1; i <= count; i++) _toWarm.Enqueue((id, i == count));
            }
            for (int i = _warming.Count - 1; i >= 0; i--)
            {
                var (fx, drawn) = _warming[i];
                if (drawn >= WarmPictures) { fx.Cut(); continue; }
                _warming[i] = (fx, drawn + 1);
                fx.WarmDrawing(drawn);
                fx.Advance(WarmStep); // may be its end, which takes it off the list
            }
            _warmClock.Restart();
            while (_toWarm.Count > 0 && _warmClock.Elapsed.TotalMilliseconds < WarmBudget)
            {
                var (id, draw) = _toWarm.Dequeue();
                vfx.PrewarmOne(id);
                if (!draw) continue;
                float x = fightCamera != null ? fightCamera.transform.position.x : 0f;
                var fx = vfx.Spawn(id, new Vector3(x, WarmHeight, WarmDepth), silent: true);
                if (fx == null) continue;
                if (fx.TryGetComponent<VfxTrail>(out var trail)) trail.Warm(fx.transform.position);
                fx.Finished += Warmed;
                _warming.Add((fx, 0));
                break; // one new look a picture
            }
        }

        /// <summary>One that has ended is back in the pool and may be called for.</summary>
        void Warmed(VfxEffect fx)
        {
            fx.Finished -= Warmed;
            _warming.RemoveAll(w => w.fx == fx);
        }

        /// <summary>Picks the spark: caught in a move first, then the hit out of a Drive Rush, then the button's strength.</summary>
        void HitSpark(in SimEvent e, Vector3 at, bool painted, bool ball, float angle)
        {
            var victimTable = _state.Data.Character(1 - e.Player);
            var caught = HitResolver.CounterOf(_before[1 - e.Player], victimTable);
            var attacker = e.Player == 0 ? _state.State.P1 : _state.State.P2;
            int strength = Strength(CurrentMove(e.Player), e.Value);
            string id = caught == HitResolver.CounterKind.PunishCounter ? VfxIds.HitPunish
                : caught == HitResolver.CounterKind.Counter ? VfxIds.HitCounter
                : Rushing(attacker) ? VfxIds.DriveRushHit
                : strength == 2 ? VfxIds.HitHeavy : strength == 1 ? VfxIds.HitMedium : VfxIds.HitLight;
            if (painted)
            {
                bool last = LastOfSuper();
                var splash = Spark(last ? BallOf(e.Player).Finish : BallOf(e.Player).Hit, at, e.Player, angle);
                if (splash != null && last) splash.transform.localScale *= CurrentMove(e.Player) == "CA" ? CriticalSplash : 1f;
                else if (splash != null && !ball) splash.transform.localScale *= !IsSuper(CurrentMove(e.Player)) ? StrikeSplash : CutToHit() ? 1f : SuperSplash;
                // its paint takes the place of the plain sparks; a counter or a punish still shows as one
                if (caught != HitResolver.CounterKind.None) Spark(id, at, e.Player, angle);
                return;
            }
            Spark(id, at, e.Player, angle);
            if (id == VfxIds.HitLight || id == VfxIds.HitMedium) return;
            var tint = _tints[1 - e.Player];
            if (tint != null) tint.Splash(vfx.Library.BodyPaint, Colors(e.Player), -Forward(e.Player).x, new Vector3(at.x, at.y, 0f), PatchDelay, PatchSeconds, PatchReach);
        }

        /// <summary>
        /// 0 light, 1 medium, 2 heavy, by the button pressed, so a heavy looks like one late in a combo as well, when its
        /// damage is scaled down. Specials are never light, supers always heavy.
        /// </summary>
        public static int Strength(string id, int damage)
        {
            if (string.IsNullOrEmpty(id)) return 1; // a projectile that lands after its throw is over
            if (id.StartsWith("SA") || id == "CA") return 2;
            char button = id.Length >= 2 ? id[id.Length - 2] : ' ', kind = id[id.Length - 1];
            if (kind != 'P' && kind != 'K') return damage >= 800 ? 2 : 1;
            bool special = id.StartsWith("236") || id.StartsWith("623") || id.StartsWith("214");
            return button == 'L' ? (special ? 1 : 0) : button == 'M' ? 1 : 2;
        }

        /// <summary>How far the paint of a strike rises, in degrees: most of the way the limb points from the shoulder or hip.</summary>
        float StrikeAngle(int player)
        {
            const float Level = 4f, Lowest = -30f, Highest = 66f, Share = 0.75f;
            Transform who = player == 0 ? p1 : p2;
            if (who == null || !who.TryGetComponent<FighterView>(out var view) || !view.StrikingLimb(out var joint, out var tip)) return Level;
            float ahead = Mathf.Max(0.12f, (tip.x - joint.x) * Forward(player).x);
            return Mathf.Clamp(Mathf.Atan2(tip.y - joint.y, ahead) * Mathf.Rad2Deg * Share + Level, Lowest, Highest);
        }

        /// <summary>Starts a spark and hurries the ones before it off the screen, so a quick combo never piles paint up.</summary>
        VfxEffect Spark(string id, Vector3 at, int player, float angle)
        {
            for (int i = _sparks.Count - 1; i >= 0; i--)
            {
                if (_sparks[i].picture == Time.frameCount) continue; // both fighters hit each other
                if (_sparks[i].fx != null) _sparks[i].fx.Stop();
                _sparks.RemoveAt(i);
            }
            var fx = Landed(Paint(id, new Vector3(at.x, at.y, 0f), player, player, angle), 1 - player);
            if (fx != null) _sparks.Add((fx, Time.frameCount));
            return fx;
        }

        /// <summary>Two forces that meet: each fighter's paint is thrown back to their own side.</summary>
        void Halves(string first, string second, Vector3 at)
        {
            const float Lean = 17f; // the seam between the two is slanted, not a mirror line
            float lean = Forward(0).x * Lean;
            Spark(first, at, 0, lean);
            var other = Spark(second, at, 1, lean);
            // turned half round rather than mirrored, so that the two sides do not make a flower
            if (other != null) other.transform.localScale = Vector3.Scale(other.transform.localScale, new Vector3(1f, -1f, 1f));
        }

        // ------------------------------------------------------------------ fire and ki

        /// <summary>The effects of one fighter's projectile, and the sound of its throw. Charge is null where the muzzle shows the wind-up as well.</summary>
        sealed class Ball { public string Charge, Muzzle, Orb, End, Hit, Finish, Block, Clash, Throw; }
        static readonly Ball Ki = new Ball { Charge = VfxIds.KaitoKiCharge, Muzzle = VfxIds.KaitoKiMuzzle, Orb = VfxIds.KaitoKiOrb, End = VfxIds.KaitoKiDissipate,
            Hit = VfxIds.KaitoKiHit, Finish = VfxIds.KaitoSuperHit, Block = VfxIds.KaitoKiBlock, Clash = VfxIds.KaitoKiClash, Throw = EffectSounds.KaitoKiThrow };
        static readonly Ball Flame = new Ball { Muzzle = VfxIds.RenFlameMuzzle, Orb = VfxIds.RenFlameOrb, End = VfxIds.RenFlameDissipate,
            Hit = VfxIds.RenFlameHit, Finish = VfxIds.RenSuperHit, Block = VfxIds.RenFlameBlock, Clash = VfxIds.RenFlameClash, Throw = EffectSounds.RenFlameThrow };
        Ball BallOf(int player) => Character(player) == "Ren" ? Flame : Ki;

        const float BallAngle = 6f;
        /// <summary>Size of the splash where a special lands, against that of a ball: the trail is the main thing to see there.</summary>
        const float StrikeSplash = 0.72f, SuperSplash = 0.78f, CriticalSplash = 1.15f;
        /// <summary>The frame of a super's last hit at which its paint breaks out: the pause of the hit lies before it.</summary>
        public const int SuperReleaseFrame = 9;

        // ------------------------------------------------------------------ rising punches and special kicks

        /// <summary>The frame of a trail effect at which the fist or foot lands.</summary>
        public const int TrailContactFrame = 20;

        /// <summary>The fire or ki that the limb of a special draws; null for moves without one.</summary>
        public static string TrailOf(bool kaito, string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            if (id == "SA3" || id == "CA") return kaito ? VfxIds.KaitoHeavenlyFist : VfxIds.RenInfernoDragon;
            if (id == "SA1" && !kaito) return VfxIds.RenBlazingHeel;
            if (id.StartsWith("623")) return kaito ? VfxIds.KaitoRisingFist : VfxIds.RenRisingFlame;
            if (id.StartsWith("214")) return kaito ? VfxIds.KaitoCycloneKick : VfxIds.RenCycloneKick;
            if (id.StartsWith("236") && id.EndsWith("K")) return kaito ? VfxIds.KaitoSpearKick : VfxIds.RenDragonHeel;
            return null;
        }

        /// <summary>How broad the trail is: the stronger the button the broader, and the Overdrive one stands out.</summary>
        public static float StrikeSize(string id) => id == "CA" ? 1.15f : id.StartsWith("SA") ? 1f : id.EndsWith("PP") ? 1.15f : id.EndsWith("KK") ? 1.25f : id[3] == 'L' ? 0.85f : id[3] == 'H' ? 1.12f : 1f;

        void TrailStarts(string id, float size, int contactAt, int player, in FighterState f, Transform who)
        {
            var move = _state.Data.Character(player).MoveFor(f.Action);
            short action = f.Action;
            var fx = Paint(id, UnderHips(who), player, player);
            if (fx == null || !fx.TryGetComponent<VfxTrail>(out var trail)) return;
            trail.Begin(Forward(player).x, size, move.Id.EndsWith("K"));
            var aura = new Aura { Fx = fx, Player = player, Keep = s => s.Action == action, OnMoveClock = true, OnPath = move.Startup, ContactAt = contactAt, Trail = trail, Until = float.MaxValue };
            FollowPath(aura, who, f);
            _auras.Add(aura);
        }

        /// <summary>The frame of its action at which the fighter is drawn: in slow motion on the way to the next one.</summary>
        static float Shown(in FighterState f) => Mathf.Max(0f, f.ActionFrame - FightClock.Behind);

        void FollowPath(in Aura a, Transform who, in FighterState f)
        {
            float frame = Mathf.Max(0f, Shown(f) - a.OnPath + a.ContactAt);
            if (frame <= a.ContactAt) a.Fx.transform.position = UnderHips(who); // the take-off stays where it was
            Transform other = a.Player == 0 ? p2 : p1;
            if (who.TryGetComponent<FighterView>(out var view) && view.StrikingLimb(out var joint, out var middle, out var tip))
                a.Trail.Follow(joint, middle, tip, frame, other != null ? other.position.x : float.MaxValue, f.Hitstop > 0 ? 0f : FightClock.Delta, FightClock.Delta);
            a.Fx.SetTime(frame / (float)Simulation.TicksPerSecond);
        }

        /// <summary>The strike has landed: its trail makes room, so that the contact shows.</summary>
        void TrailLands(int player)
        {
            foreach (var a in _auras) if (a.Player == player && a.Trail != null) a.Trail.Contact();
        }

        /// <summary>The frame of the throw effect at which the ball leaves the hands.</summary>
        public const int ThrowReleaseFrame = 16;
        /// <summary>Seconds a fighter burns after a fire hit.</summary>
        const float BurnSeconds = 1f;
        /// <summary>Frames the ball takes from the hands as drawn to its path in the simulation.</summary>
        const float LeaveHandsFrames = 9f;

        /// <summary>Every ball leaves the hands at this size, however big it gets on its way.</summary>
        const float ReleaseSize = 0.62f;
        /// <summary>How far behind the thrower's arms the ball is drawn at first, and the metres from the thrower at which it comes forward.</summary>
        const float ReleaseDepth = 0.36f, ComesForwardFrom = 1.5f, ComesForwardBy = 2.2f;
        /// <summary>Frames in which a ball that has left the hands grows to its size.</summary>
        const float GrowFrames = 13f;

        /// <summary>Metres that a ball this far from its thrower is drawn behind the lane, so that its flames pass behind the arms and the face.</summary>
        public static float LeavingDepth(float fromThrower) => ReleaseDepth * Mathf.SmoothStep(1f, 0f, Mathf.InverseLerp(ComesForwardFrom, ComesForwardBy, fromThrower));

        /// <summary>Size of a ball some frames after it was thrown.</summary>
        public static float BallSize(float full, int frames) =>
            Mathf.Lerp(Mathf.Min(full, ReleaseSize), full, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(2f, GrowFrames, frames)));

        /// <summary>Fire or ki gathers between the hands through the startup and bursts as the ball leaves them.</summary>
        void BallStarts(int player, in FighterState f, Transform who)
        {
            var move = _state.Data.Character(player).MoveFor(f.Action);
            if (move.Projectile == null) return;
            short action = f.Action;
            InHands(BallOf(player).Charge, player, action, move.Projectile.SpawnFrame, who);
            InHands(BallOf(player).Muzzle, player, action, move.Projectile.SpawnFrame, who);
        }

        void InHands(string id, int player, short action, int release, Transform who)
        {
            if (id == null) return;
            var fx = Paint(id, Hands(who, Body(who) + Forward(player) * 0.5f), player, player);
            if (fx == null) return;
            fx.transform.position += Vector3.forward * BehindDepth(fx.transform.position.x, player);
            _auras.Add(new Aura { Fx = fx, Player = player, Keep = s => s.Action == action, OnMoveClock = true, InHands = release, Until = float.MaxValue });
        }

        void FollowHands(in Aura a, Transform who, in FighterState f)
        {
            float frame = Mathf.Max(0f, Shown(f) - a.InHands + ThrowReleaseFrame);
            if (frame <= ThrowReleaseFrame)
            {
                Vector3 at = Hands(who, a.Fx.transform.position);
                at.z = BehindDepth(at.x, a.Player);
                a.Fx.transform.position = at;
            }
            a.Fx.SetTime(frame / (float)Simulation.TicksPerSecond);
        }

        /// <summary>Where the opponent's body begins to be covered, where it would be covered whole, and how far back is clear of it.</summary>
        const float CoverFrom = 1.05f, CoverAll = 0.55f, ClearDepth = 0.5f;

        /// <summary>
        /// Metres that fire at this place on the lane is drawn behind the fighters. Away from the opponent it is 0; up close
        /// the fire goes behind and round them, so that both bodies and all hands stay readable.
        /// </summary>
        float BehindDepth(float x, int thrower)
        {
            Transform other = thrower == 0 ? p2 : p1;
            return other == null ? 0f : BehindDepth(Mathf.Abs(other.position.x - x));
        }

        /// <summary>The same, by the metres left to the opponent.</summary>
        public static float BehindDepth(float left) => ClearDepth * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(CoverFrom, CoverAll, left));

        /// <summary>The middle between a fighter's hands as drawn, in the fighters' plane.</summary>
        static Vector3 Hands(Transform who, Vector3 fallback)
        {
            var model = who != null && who.TryGetComponent<FighterView>(out var view) ? view.Model : null;
            if (model == null || !model.isHuman) return fallback;
            Vector3 at = Vector3.zero;
            foreach (var bone in new[] { HumanBodyBones.LeftHand, HumanBodyBones.RightHand, HumanBodyBones.LeftMiddleProximal, HumanBodyBones.RightMiddleProximal })
            {
                var t = model.GetBoneTransform(bone);
                if (t == null) return fallback;
                at += t.position * 0.25f;
            }
            return new Vector3(at.x, at.y, 0f);
        }

        /// <summary>
        /// The hit or block being played is by a projectile rather than by a limb: one that was in the air in the last
        /// picture has just spent a hit, or it was thrown right onto the opponent and never seen in the air.
        /// </summary>
        bool BallLands(int player)
        {
            if (_state == null) return false;
            var set = _state.State.Projectiles;
            bool landed = false;
            for (int i = 0; i < ProjectileSet.Capacity; i++)
            {
                var p = ProjectileSet.At(ref set, i);
                if (_orbs[i] == null || _orbOwner[i] != player || (p.Active && p.HitsLeft >= _orbHits[i])) continue;
                _orbLanded[i] = landed = true;
            }
            var table = _state.Data.Character(player);
            short action = (player == 0 ? _state.State.P1 : _state.State.P2).Action;
            return landed || (table.IsMove(action) && table.MoveFor(action).Projectile != null);
        }

        readonly int[] _orbOwner = new int[ProjectileSet.Capacity], _orbHits = new int[ProjectileSet.Capacity], _orbFrames = new int[ProjectileSet.Capacity];
        readonly bool[] _orbLanded = new bool[ProjectileSet.Capacity];
        readonly Vector3[] _orbFrom = new Vector3[ProjectileSet.Capacity], _orbUnit = new Vector3[ProjectileSet.Capacity];
        readonly float[] _orbSize = new float[ProjectileSet.Capacity];
        readonly Aura[] _burning = new Aura[2];

        /// <summary>The stronger the punch, the bigger the ball; the Overdrive one stands out, and a super's is huge.</summary>
        public static float FireballSize(string id) => id == "SA1" ? 1.7f : id == "236LP" ? 0.92f : id == "236HP" ? 1.08f : id == "236PP" ? 1.25f : 1f;

        readonly float[] _crackleUntil = new float[2];
        const float CrackleSeconds = 0.9f;

        void SetCrackling(int player, in PaintColors colors)
        {
            _crackleUntil[player] = FightClock.Now + CrackleSeconds;
            if (_tints[player] != null) _tints[player].Ignite(vfx.Library.BodyKi, colors, CrackleSeconds);
        }

        void SetAlight(int player, in PaintColors colors)
        {
            _burnUntil[player] = FightClock.Now + BurnSeconds;
            if (_tints[player] != null) _tints[player].Ignite(vfx.Library.BodyFire, colors, BurnSeconds);
            if (_burning[player].Fx != null) { _burning[player].Until = FightClock.Now + BurnSeconds; return; } // still alight
            Transform who = player == 0 ? p1 : p2;
            var model = who != null && who.TryGetComponent<FighterView>(out var view) ? view.Model : null;
            if (model == null) return;
            var fx = vfx.Spawn(VfxIds.RenBurn, who.position);
            if (fx == null) return;
            fx.SetColors(colors);
            if (fx.TryGetComponent<VfxBoneFire>(out var fire)) fire.Attach(model, Forward(player).x);
            _burning[player] = new Aura { Fx = fx, Player = player, Until = FightClock.Now + BurnSeconds };
        }

        void UpdateBurning()
        {
            for (int p = 0; p < 2; p++)
            {
                var fx = _burning[p].Fx;
                if (fx == null) continue;
                if (!fx.IsPlaying) { _burning[p] = default; continue; } // burnt out
                Transform who = p == 0 ? p1 : p2;
                if (who != null) fx.transform.position = who.position;
                if (fx.TryGetComponent<VfxBoneFire>(out var fire)) fire.Follow(FightClock.Delta, _look);
                if (FightClock.Now >= _burning[p].Until) fx.Stop();
            }
        }

        /// <summary>The attack that comes out of a Drive Rush drags yellow paint behind its fist or foot.</summary>
        void RushFistStarts(int player, in FighterState f, Transform who)
        {
            if (_state.Data.Character(player).IsMove(f.Action)) TrailStarts(VfxIds.DriveRushFist, 1f, SmearContactFrame, player, f, who);
        }

        /// <summary>A new round starts clean: no paint of the last one stays in the air.</summary>
        void CutPaint()
        {
            _sparks.Clear();
            _landed.Clear();
            CutMoveAuras(0);
            CutMoveAuras(1);
            for (int i = 0; i < _orbs.Length; i++)
            {
                if (_orbs[i] != null) _orbs[i].Cut();
                _orbs[i] = null;
            }
            _burning[0] = _burning[1] = default;
            _burnUntil[0] = _burnUntil[1] = _crackleUntil[0] = _crackleUntil[1] = 0f;
            vfx.CutPaint();
        }

        /// <summary>
        /// A Drive Impact connects. The wind-up paint goes at once, so the first frames show the fist on the body; the
        /// new paint is timed to follow. It stands on the floor under the fist as it is drawn. A hit that crumples (a
        /// punish, or after taking hits on armor) or stuns through Block gets the full-screen version and a push-in.
        /// </summary>
        void DriveImpactLands(in SimEvent e, Transform victim, bool blocked)
        {
            var hit = e.Player == 0 ? _state.State.P2 : _state.State.P1;
            bool punish = hit.ActionId == ActionId.Crumple;
            Vector3 fist = Fist(e.Player == 0 ? p1 : p2, Forward(e.Player).x, SimSpace.ToWorld(e.X, e.Y), out _);
            Vector3 at = new Vector3(fist.x, Mathf.Max(0f, fist.y - 1.25f), 0f);
            if (punish && fightCamera != null && victim != null) // first, so the paint is sized for the shot it will be seen in
                fightCamera.Focus(victim, PunishFocusSeconds, PunishFocusDistance, PunishFocusHeight, PunishFocusPastWall);
            Landed(Paint(punish ? VfxIds.DriveImpactPunish : blocked ? VfxIds.DriveImpactBlock : VfxIds.DriveImpactSplash,
                blocked && !punish ? at + Vector3.up * 1.25f : at, e.Player, e.Player), 1 - e.Player);
            CutMoveAuras(e.Player);
            if (_armorPaint[e.Player] != null) _armorPaint[e.Player].Cut();
            _armorPaint[e.Player] = null;
            _armLit[e.Player] = true;
            if (blocked && !punish) return;
            var tint = _tints[1 - e.Player];
            if (tint != null && !blocked) tint.Splash(vfx.Library.BodyPaint, Colors(e.Player), -Forward(e.Player).x, fist, ContactSeconds);
        }

        /// <summary>The knuckles of a fighter's leading hand as drawn, and that arm's shoulder; the sim's point without a model.</summary>
        static Vector3 Fist(Transform who, float facing, Vector3 fallback, out Vector3 shoulder)
        {
            shoulder = fallback;
            var model = who != null && who.TryGetComponent<FighterView>(out var view) ? view.Model : null;
            if (model == null || !model.isHuman) return fallback;
            var right = model.GetBoneTransform(HumanBodyBones.RightHand);
            var left = model.GetBoneTransform(HumanBodyBones.LeftHand);
            bool useRight = right.position.x * facing > left.position.x * facing;
            shoulder = model.GetBoneTransform(useRight ? HumanBodyBones.RightUpperArm : HumanBodyBones.LeftUpperArm).position;
            var knuckle = model.GetBoneTransform(useRight ? HumanBodyBones.RightMiddleProximal : HumanBodyBones.LeftMiddleProximal);
            return knuckle != null ? knuckle.position : useRight ? right.position : left.position;
        }

        void CutMoveAuras(int player)
        {
            for (int i = _auras.Count - 1; i >= 0; i--)
            {
                if (_auras[i].Player != player || !_auras[i].OnMoveClock) continue;
                if (_auras[i].Fx != null) _auras[i].Fx.Cut();
                _auras.RemoveAt(i);
            }
        }

        /// <summary>The floor under a fighter's hips, which run ahead of the root while the model lunges.</summary>
        static Vector3 UnderHips(Transform who)
        {
            Vector3 at = who.position;
            var model = who.TryGetComponent<FighterView>(out var view) ? view.Model : null;
            var hips = model != null && model.isHuman ? model.GetBoneTransform(HumanBodyBones.Hips) : null;
            if (hips != null) at.x = hips.position.x;
            return at;
        }

        /// <summary>How long the whirl of ki or the wall of fire stands: the breath the match takes, and the first frames of the move.</summary>
        static float StormSeconds(string id) => ((id == "CA" ? 45 : 30) + 5) / 60f;

        readonly VfxEffect[] _storm = new VfxEffect[2];

        void SuperStarts(bool kaito, int player, string id, short action)
        {
            // body aura and glow for as long as the super's action runs (capped, in case the action id is reused)
            _superAction[player] = action;
            _superUntil[player] = FightClock.Now + 4f;
            Stand(kaito ? VfxIds.KaitoSuperAura : VfxIds.RenSuperAura, player, f => f.Action == action, true, 4f);
            _storm[player] = Stand(kaito ? VfxIds.KaitoStormFocus : VfxIds.RenGroundFire, player, f => f.Action == action, true, StormSeconds(id));
        }

        /// <summary>An effect that stands under a fighter, or hangs on the limbs, for as long as a condition holds or some seconds.</summary>
        VfxEffect Stand(string id, int player, System.Func<FighterState, bool> keep, bool inColors, float seconds = 0f)
        {
            Transform who = player == 0 ? p1 : p2;
            if (who == null) return null;
            var fx = vfx.Spawn(id, UnderHips(who), Forward(player).x < 0f);
            if (fx == null) return null;
            if (inColors) fx.SetColors(Colors(player));
            var model = who.TryGetComponent<FighterView>(out var view) ? view.Model : null;
            if (fx.TryGetComponent<VfxBoneFire>(out var bones) && model != null) bones.Attach(model, Forward(player).x);
            _auras.Add(new Aura { Fx = fx, Player = player, Keep = keep, OnFloor = true, Bones = bones, Until = seconds > 0f ? FightClock.Now + seconds : float.MaxValue });
            return fx;
        }

        /// <summary>What has no event of its own: a parry is held up, and a dash sets off.</summary>
        void UpdateStances()
        {
            if (_state == null) return;
            for (int p = 0; p < 2; p++)
            {
                var f = p == 0 ? _state.State.P1 : _state.State.P2;
                var before = _before[p].ActionId;
                Falls(p, f.ActionId, p == 0 ? p1 : p2);
                if (f.Burnout && !_before[p].Burnout) Stand(VfxIds.Burnout, p, s => s.Burnout, false);
                if (f.ActionId == before) continue;
                if (f.ActionId == ActionId.Parry) Stand(VfxIds.DriveParry, p, s => s.ActionId == ActionId.Parry, true);
                bool dash = f.ActionId == ActionId.DashForward || f.ActionId == ActionId.DashBack;
                Transform who = p == 0 ? p1 : p2;
                if (!dash || who == null) continue;
                var dust = vfx.Spawn(VfxIds.DustLand, UnderHips(who), Forward(p).x < 0f);
                if (dust != null) dust.transform.localScale *= DashDust;
            }
        }
        const float DashDust = 0.75f, KoHeight = 1.15f;

        /// <summary>Height of the hips, in metres, under which a fighter who goes down has reached the floor, and over which they are up again.</summary>
        const float OnTheFloor = 0.2f, NearTheFloor = 0.3f, OffTheFloor = 0.6f, LiesAfter = 0.1f;
        readonly bool[] _down = new bool[2];
        readonly float[] _near = new float[2]; // seconds the hips are near the floor, for a body that comes to rest on its side

        /// <summary>The dust belongs to the body that hits the floor, which is a good while after the blow that sent it there.</summary>
        void Falls(int player, ActionId action, Transform who)
        {
            var model = who != null && who.TryGetComponent<FighterView>(out var view) ? view.Model : null;
            if (model == null || !model.isHuman) return;
            float hips = model.GetBoneTransform(HumanBodyBones.Hips).position.y;
            if (Slams(player))
            {
                _down[player] = true;
                Shake(HitShake.Floor(thrown: true));
                Landed(Fx(VfxIds.DustKnockdown, UnderHips(who), player), player);
                return;
            }
            if (Thrown(player)) return; // the back is not down yet, however low the hips are
            bool falling = Falling(action);
            if (!falling || hips > OffTheFloor) _down[player] = false;
            _near[player] = falling && hips <= NearTheFloor ? _near[player] + FightClock.Delta : 0f;
            if (!falling || _down[player] || (hips > OnTheFloor && _near[player] < LiesAfter)) return;
            _down[player] = true;
            Shake(HitShake.Floor(thrown: false));
            Landed(Fx(VfxIds.DustKnockdown, UnderHips(who), player), player);
        }

        static bool Falling(ActionId action) =>
            action == ActionId.Knockdown || action == ActionId.KO || action == ActionId.Crumple || action == ActionId.WallSplat || action == ActionId.AirHit;

        /// <summary>On the way down from a throw whose back has not hit the floor.</summary>
        bool Thrown(int player)
        {
            var f = player == 0 ? _state.State.P1 : _state.State.P2;
            var by = player == 0 ? _state.State.P2 : _state.State.P1;
            return by.ActionId == ActionId.ThrowHold && (f.ActionId == ActionId.Knockdown || f.ActionId == ActionId.KO) && f.ActionFrame < Throws.SlamFrame;
        }

        /// <summary>True in the picture in which the back of a thrown fighter hits the floor and stops both.</summary>
        bool Slams(int player)
        {
            if (_down[player]) return false;
            var f = player == 0 ? _state.State.P1 : _state.State.P2;
            var by = player == 0 ? _state.State.P2 : _state.State.P1;
            return by.ActionId == ActionId.ThrowHold && (f.ActionId == ActionId.Knockdown || f.ActionId == ActionId.KO) && f.ActionFrame >= Throws.SlamFrame;
        }

        void UpdateAuras()
        {
            for (int i = _auras.Count - 1; i >= 0; i--)
            {
                var a = _auras[i];
                Transform who = a.Player == 0 ? p1 : p2;
                var f = _state != null ? (a.Player == 0 ? _state.State.P1 : _state.State.P2) : default;
                bool alive = a.Fx != null && a.Fx.gameObject.activeSelf && who != null && FightClock.Now < a.Until && (_state == null || a.Keep(f));
                if (!alive)
                {
                    if (a.Fx != null) a.Fx.Stop();
                    _auras.RemoveAt(i);
                    continue;
                }
                if (a.OnPath > 0 || a.OnMoveClock) a.Fx.Hold(f.Hitstop > 0); // the paint of a strike waits with it
                if (a.OnPath > 0) { FollowPath(a, who, f); continue; }
                if (a.InHands > 0) { FollowHands(a, who, f); continue; }
                a.Fx.transform.position = a.OnMoveClock || a.OnFloor ? UnderHips(who) : a.Feet ? Feet(who) : Body(who);
                if (a.Bones != null) a.Bones.Follow(FightClock.Delta, _look);
                if (a.OnMoveClock) a.Fx.SetTime(Shown(f) / Simulation.TicksPerSecond);
            }
        }

        /// <summary>In a Drive Rush, or in the attack that came out of one.</summary>
        static bool Rushing(in FighterState f) => f.ActionId == ActionId.DriveRush || (f.InMove && (f.Flags & FighterFlags.DriveRushBonus) != 0);

        /// <summary>Body tint per fighter: super glow over burn over Burnout grey-out.</summary>
        void UpdateTints(bool fresh)
        {
            var template = vfx.Library != null ? vfx.Library.BodyTint : null;
            if (template == null || _state == null) return;
            for (int p = 0; p < 2; p++)
            {
                Transform who = p == 0 ? p1 : p2;
                if (who == null) continue;
                if (_tints[p] == null)
                {
                    _tints[p] = who.GetComponent<FighterTint>();
                    if (_tints[p] == null) _tints[p] = who.gameObject.AddComponent<FighterTint>();
                }
                _tints[p].Init(template);
                bool held = (p == 0 ? _state.State.P1 : _state.State.P2).Hitstop > 0;
                _tints[p].Held = held;
                if (held)
                {
                    float longer = FightClock.Delta * (1f - FighterTint.HeldShare);
                    _burnUntil[p] += longer;
                    _crackleUntil[p] += longer;
                    if (_burning[p].Fx != null) _burning[p].Until += longer;
                }
                if (fresh) _tints[p].Clear();
                _tints[p].Warm(vfx.Library.BodyPaint, vfx.Library.BodyFire, _warmPictures <= WarmPictures, vfx.Library.BodyKi);
                var f = p == 0 ? _state.State.P1 : _state.State.P2;
                var look = FighterTint.Look.None;
                if (FightClock.Now < _superUntil[p] && f.Action == _superAction[p])
                    look = Character(p) == "Kaito" ? FighterTint.Look.SuperKaito : FighterTint.Look.SuperRen;
                else if (FightClock.Now < _burnUntil[p]) look = FighterTint.Look.Burn;
                else if (FightClock.Now < _crackleUntil[p]) look = FighterTint.Look.Ki;
                else if (CurrentMove(p) == "DI" || Rushing(f))
                {
                    _tints[p].SetDriveColors(Colors(p));
                    look = FighterTint.Look.Drive;
                }
                else if (f.Burnout) look = FighterTint.Look.Burnout;
                _tints[p].Show(look);
                // the striking arm keeps a bright rim for as long as the hit freeze holds it on the body
                _armLit[p] &= f.Hitstop > 0 && look == FighterTint.Look.Drive;
                if (_armLit[p])
                {
                    Vector3 fist = Fist(who, Forward(p).x, who.position, out var shoulder);
                    _tints[p].ShowArm(shoulder, fist, Colors(p).second * 1.5f);
                }
                else _tints[p].ShowArm(Vector3.zero, Vector3.zero, Color.black);
            }
        }

        /// <summary>Projectile slots get a ki or flame orb that follows them, and burst when they end.</summary>
        void UpdateOrbs()
        {
            if (_state == null) return;
            var set = _state.State.Projectiles;
            bool clash = Clashed(ref set);
            for (int i = 0; i < ProjectileSet.Capacity; i++)
            {
                var p = ProjectileSet.At(ref set, i);
                if (p.Active)
                {
                    var pos = SimSpace.ToWorld(p.X, p.Y) + new Vector3(0f, 0f, -0.1f);
                    if (p.Cooldown == 0) pos.x -= p.Facing * SimSpace.ToMeters(Projectiles.Def(p, _state.Data).Speed) * FightClock.Behind;
                    if (_orbs[i] == null)
                    {
                        _orbs[i] = vfx.Spawn(BallOf(p.Owner).Orb, pos, p.Facing < 0);
                        _orbOwner[i] = p.Owner;
                        _orbLanded[i] = false;
                        _orbFrames[i] = _state.State.Frame;
                        _orbFrom[i] = Vector3.zero;
                        if (_orbs[i] != null)
                        {
                            _orbs[i].SetColors(Colors(p.Owner));
                            _orbUnit[i] = _orbs[i].transform.localScale;
                            _orbSize[i] = FireballSize(MoveId(p.Owner, p.Move));
                            _orbFrom[i] = new Vector3(0f, Hands(p.Owner == 0 ? p1 : p2, pos).y - pos.y, 0f);
                        }
                    }
                    _orbHits[i] = p.HitsLeft;
                    int flown = _state.State.Frame - _orbFrames[i];
                    float left = 1f - Mathf.Clamp01(flown / LeaveHandsFrames);
                    if (_orbs[i] == null) continue;
                    Transform thrower = p.Owner == 0 ? p1 : p2;
                    float leaving = thrower != null ? LeavingDepth(Mathf.Abs(pos.x - thrower.position.x)) : 0f;
                    pos.z += Mathf.Max(BehindDepth(pos.x, p.Owner), leaving);
                    _orbs[i].transform.localScale = _orbUnit[i] * BallSize(_orbSize[i], flown);
                    _orbs[i].transform.position = pos + _orbFrom[i] * (left * left);
                    _orbs[i].Sound.MoveTo(pos);
                }
                else if (_orbs[i] != null)
                {
                    var last = _orbs[i].transform.position;
                    _orbs[i].Stop();
                    _orbs[i] = null;
                    if (clash || _orbLanded[i]) continue;
                    var end = vfx.Spawn(BallOf(p.Owner).End, Burst(p.Owner, last), p.Facing < 0);
                    if (end != null) end.SetColors(Colors(p.Owner));
                }
            }
        }

        /// <summary>
        /// Two projectiles have just met: one ended next to one of the other fighter's while nobody was hit. Plays the
        /// clash between them.
        /// </summary>
        bool Clashed(ref ProjectileSet set)
        {
            if (_state.State.P1.Hitstop > 0 || _state.State.P2.Hitstop > 0) return false;
            for (int i = 0; i < ProjectileSet.Capacity; i++)
            {
                var a = ProjectileSet.At(ref set, i);
                if (a.Active || _orbs[i] == null) continue;
                for (int j = 0; j < ProjectileSet.Capacity; j++)
                {
                    if (j == i || _orbs[j] == null || ProjectileSet.At(ref set, j).Owner == a.Owner) continue;
                    Vector3 from = _orbs[i].transform.position, to = _orbs[j].transform.position;
                    if (Mathf.Abs(from.x - to.x) > ClashRange || Mathf.Abs(from.y - to.y) > ClashRange) continue;
                    Halves(BallOf(0).Clash, BallOf(1).Clash, (from + to) * 0.5f);
                    return true;
                }
            }
            return false;
        }

        const float ClashRange = 1.1f;

        /// <summary>Where a finished projectile bursts: on the opponent it just hit, else where it was.</summary>
        Vector3 Burst(int owner, Vector3 last)
        {
            var f = owner == 0 ? _state.State.P2 : _state.State.P1;
            Transform victim = owner == 0 ? p2 : p1;
            if (f.Hitstop <= 0 || victim == null || Mathf.Abs(last.x - victim.position.x) > 1f) return last;
            return Surface(victim, last, f.ActionId.IsBlockstun() ? GuardFront : BodyFront);
        }

        // follow: reserved for effects that should track the fighter; spawned in place for now.
        VfxEffect Fx(string id, Vector3 at, int player, Transform follow = null, float headStart = 0f)
        {
            var fx = vfx.Spawn(id, at, Forward(player).x < 0f);
            if (fx != null && headStart > 0f) fx.Advance(headStart);
            return fx;
        }

        /// <summary>The spot where the drawn fist or foot meets the victim when the view knows it, else the sim's.</summary>
        static Vector3 HitPoint(Transform attacker, Transform victim, Vector3 fallback, float front)
        {
            var view = attacker != null ? attacker.GetComponent<FighterView>() : null;
            return view != null && view.ContactPoint is Vector3 p ? new Vector3(p.x, p.y, fallback.z) : Surface(victim, fallback, front);
        }

        /// <summary>How far in front of a fighter's middle the body and the raised forearms are drawn, in metres.</summary>
        const float BodyFront = 0.18f, GuardFront = 0.38f;

        /// <summary>A point moved along the lane onto the front of a fighter: a projectile hits the box before the body.</summary>
        static Vector3 Surface(Transform victim, Vector3 at, float front)
        {
            if (victim != null) at.x = victim.position.x + (at.x < victim.position.x ? -front : front);
            return at;
        }

        Vector3 Body(Transform t) => t != null ? t.position + Vector3.up * 1.0f + new Vector3(0f, 0f, -0.3f) : Vector3.zero;
        Vector3 Feet(Transform t) => t != null ? t.position + new Vector3(0f, 0.05f, -0.2f) : Vector3.zero;
        Vector3 Mid() => p1 != null && p2 != null ? (Body(p1) + Body(p2)) * 0.5f : Vector3.zero;

        Vector3 Forward(int player)
        {
            if (_state == null) return Vector3.right;
            var s = _state.State;
            return (player == 0 ? s.P1.Facing : s.P2.Facing) < 0 ? Vector3.left : Vector3.right;
        }

        string Character(int player) => _state?.Data?.Character(player).Name;

        string MoveId(int player, int row)
        {
            var table = _state?.Data?.Character(player);
            return table != null && row >= 0 && row < table.Moves.Length ? table.Moves[row].Id : null;
        }

        string CurrentMove(int player)
        {
            if (_state == null) return null;
            var f = player == 0 ? _state.State.P1 : _state.State.P2;
            return f.InMove ? MoveId(player, f.MoveIndex) : null;
        }

        static bool IsFireMove(string id) => id != null && (id.StartsWith("236") || id.StartsWith("623") || id.StartsWith("SA") || id == "CA");
    }
}
