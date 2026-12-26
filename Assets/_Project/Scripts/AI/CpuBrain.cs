using System;
using ConceptHaus.Fighting.Sim;

namespace ConceptHaus.Fighting.AI
{
    /// <summary>
    /// The CPU opponent (TECH_DESIGN section 10). Each tick it looks at the opponent as they were
    /// <see cref="DifficultyProfile.ReactionFrames"/> ago, works out the <see cref="Situation"/>, draws a
    /// <see cref="Card"/> from that situation's deck in <see cref="Tactics"/>, and plays it out through
    /// <see cref="InputScript"/> as ordinary inputs. It knows its own body at once, as a player does: position,
    /// gauges, being hit, and whether its own attack touched. It never reads the opponent's inputs, and its
    /// randomness is its own, so it plays by the same rules as a person.
    /// </summary>
    public sealed class CpuBrain
    {
        const int HistorySize = 64;
        const int HabitWindow = 180;
        static readonly int ThrowSpare = Units.Cm(5), CloseRange = Units.Cm(105), CornerRange = Units.Cm(130);

        readonly SimData _data;
        readonly RulesConfig _c;
        readonly int _player;
        readonly DifficultyProfile _p;
        readonly ActionLibrary _moves, _foeMoves;
        readonly InputScript _exec = new InputScript();
        readonly HabitMemory _habits = new HabitMemory();
        readonly GameState[] _history = new GameState[HistorySize];
        readonly Step[] _steps = new Step[40];
        readonly int[] _weights = new int[24];
        readonly int _farRange, _throwRange;
        uint _rng;
        int _ticks;

        // What is being done when no script runs: hold something for a while.
        int _padNumpad = 5, _padFrames, _padStopAt;
        InputBits _padButtons;
        Card _lastCard;

        // Guarding is decided once per threat and once per spell of being hit or blocking.
        bool _guard, _guardLow, _inReaction;
        int _threatKey = -1, _guardLeft;

        // Things seen once and answered once, after a little more thought.
        int _jumpKey = -1, _shotKey = -1, _impactKey = -1, _missKey = -1, _floorKey = -1, _splatKey = -1;
        Situation _toAnswer;
        int _answerIn = -1;

        // Whose turn it is, from the last contact.
        MoveInfo _ownMove, _theirMove;
        bool _ownBlocked, _ownRush, _wasBlocking, _wasHit, _cancelJudged, _techJudged, _wakeJudged, _wokeUp;
        int _parried, _shotTick = -1;

        int _punishUntil = -1;      // tick on which the seen opening closes
        MoveInfo _antiAir;          // waiting for the jump to come down into it
        bool _parryShot;            // waiting for the projectile to arrive
        Card _floorPlan;            // what is prepared for the opponent getting up
        int _wakeTick, _floorEarly;
        int _watchWake = -1;

        // Habit windows
        int _windowLeft = HabitWindow;
        bool _sawJump, _sawShot, _sawThrow, _sawImpact;

        public DifficultyProfile Profile => _p;
        public int Player => _player;
        public ActionLibrary Moves => _moves;

        // ---- for the debug readout
        /// <summary>The card, combo or reflex being played out.</summary>
        public string Doing { get; private set; } = "";
        public Situation Situation { get; private set; }
        /// <summary>Frames ahead (+) or behind (-) after the last contact, as far as this level can tell.</summary>
        public int Edge { get; private set; }
        /// <summary>0 to 100: low health, the corner, Burnout and the clock make its hands worse.</summary>
        public int Pressure { get; private set; }
        public HabitMemory Habits => _habits;

        /// <param name="player">0 for P1, 1 for P2.</param>
        public CpuBrain(SimData data, int player, DifficultyProfile profile, uint seed = 1)
        {
            _data = data;
            _c = data.Rules.Config;
            _player = player;
            _p = profile;
            _rng = seed == 0 ? 0x9E3779B9u : seed * 0x9E3779B9u;
            if (_rng == 0) _rng = 1;
            _moves = RouteBook.For(data, player);
            _foeMoves = RouteBook.For(data, 1 - player);
            int longest = 0;
            for (int i = 0; i < _moves.Pokes.Count; i++) longest = Math.Max(longest, _moves.Pokes[i].Reach);
            _farRange = longest + _moves.BodyFront + Units.Cm(50);
            _throwRange = _moves.Throw != null ? _moves.Throw.Reach + _c.StandPushHalfWidth - ThrowSpare : 0;
        }

        /// <summary>Called once per tick with the state about to be stepped; returns this tick's input.</summary>
        public InputFrame Tick(in GameState now)
        {
            if (now.Round.Phase != RoundPhase.Fight)
            {
                Rest(now);
                return now.Round.Phase == RoundPhase.Finish && now.Round.LastWinner == _player + 1 ? EnterFinisher(now) : InputFrame.Neutral;
            }
            _history[_ticks % HistorySize] = now;
            _ticks++;

            ref readonly var seen = ref Perceived();
            ref readonly var self = ref (_player == 0 ? ref now.P1 : ref now.P2);
            ref readonly var foeNow = ref (_player == 0 ? ref now.P2 : ref now.P1);
            ref readonly var foe = ref (_player == 0 ? ref seen.P2 : ref seen.P1);

            // The flash of a super stops both fighters and presses go nowhere, but there is time to look.
            if (now.SuperFreeze > 0) return Pad(_guardLow ? 1 : 4, self);

            int distance = Units.Abs(self.X - foe.X);
            Watch(seen, foe, distance);
            Feel(now, self, foe);

            // Being hit, blocking or thrown interrupts whatever was planned.
            var action = self.ActionId;
            if (_exec.Active && action.IsReaction()) DropPlans();
            if (_exec.Active) return Run(self, foeNow, distance);

            if (action.IsReaction() || action == ActionId.ThrowHold) return React(self, foe, foeNow, distance);
            _techJudged = _wakeJudged = false;
            if (action == ActionId.Parry) return HoldParry(self, foe, foeNow, distance);

            if (self.InMove && !_cancelJudged && (self.Move & MoveFlags.Blocked) != 0 && self.Hitstop > 0)
            {
                _cancelJudged = true;
                if (CancelOnBlock(self, distance)) return Run(self, foeNow, distance);
            }
            if (!action.IsNeutral()) return Pad(_guard || _guardLeft > 0 ? 1 : 5, self);

            _cancelJudged = false;
            _inReaction = false;
            return Act(seen, self, foe, foeNow, distance);
        }

        /// <summary>Frames it looks at the beaten opponent before it enters a finisher.</summary>
        const int FinishPause = 70;

        /// <summary>It won the match: one of its finishers, by the clock of the last round, so that it is not always the same one.</summary>
        InputFrame EnterFinisher(in GameState now)
        {
            string name = _data.Character(_player).Name;
            int count = 0;
            foreach (var f in Finishers.All) if (f.Character == name) count++;
            if (count == 0) return InputFrame.Neutral;
            int pick = now.Round.Timer % count;
            foreach (var f in Finishers.All)
                if (f.Character == name && pick-- == 0)
                    return Finishers.Entry(f, now.Round.PhaseFrame - FinishPause, (_player == 0 ? now.P1 : now.P2).Facing);
            return InputFrame.Neutral;
        }

        /// <summary>Between rounds: forget the moment, keep what was learned until a new match starts.</summary>
        void Rest(in GameState now)
        {
            DropPlans();
            _ticks = 0;
            _guard = _guardLow = _wasBlocking = _wasHit = _inReaction = _wokeUp = false;
            _ownMove = _theirMove = null;
            _guardLeft = 0;
            _threatKey = _jumpKey = _shotKey = _impactKey = _missKey = _floorKey = _splatKey = _watchWake = _shotTick = -1;
            _lastCard = Card.None;
            Edge = 0;
            Pressure = 0;
            Doing = "";
            if (now.Round.Phase == RoundPhase.Ready && now.Round.P1Wins == 0 && now.Round.P2Wins == 0) _habits.Clear();
        }

        void DropPlans()
        {
            _exec.Clear();
            _padFrames = 0;
            _padButtons = InputBits.None;
            _punishUntil = -1;
            _antiAir = null;
            _parryShot = false;
            _floorPlan = Card.None;
            _answerIn = -1;
        }

        // ------------------------------------------------------------------ perception

        ref readonly GameState Perceived()
        {
            int back = Math.Min(Math.Min(_p.ReactionFrames, HistorySize - 1), _ticks - 1);
            return ref _history[(_ticks - 1 - back) % HistorySize];
        }

        /// <summary>Frames from now until a seen airborne opponent touches the floor; 0 when they stand on it.</summary>
        int LandsIn(in FighterState foe)
        {
            if (!foe.Airborne) return 0;
            int y = foe.Y, v = foe.VelY, n = 0;
            int gravity = foe.ActionId == ActionId.AirHit ? _c.JuggleGravity : _data.Rules.Gravity;
            while (y > 0 || n == 0)
            {
                y += v;
                v -= gravity;
                if (++n > 120) break;
            }
            return Math.Max(0, n - _p.ReactionFrames);
        }

        /// <summary>Keeps count of what the opponent likes to do.</summary>
        void Watch(in GameState seen, in FighterState foe, int distance)
        {
            var move = SeenMove(foe);
            if (foe.ActionId == ActionId.Jump && foe.VelX * foe.Facing > 0) _sawJump = true;
            if (move != null)
            {
                if (move.Projectile && move.SuperCost == 0) _sawShot = true;
                if (move.Def.Kind == MoveKind.Throw) _sawThrow = true;
                if (move == _foeMoves.DriveImpact) _sawImpact = true;
            }
            if (foe.ActionId == ActionId.Knockdown) _watchWake = 10;
            else if (_watchWake > 0)
            {
                _watchWake--;
                bool swings = move != null;
                if (swings || _watchWake == 0)
                {
                    _habits.Saw(Habit.WakesUpSwinging, swings);
                    _watchWake = -1;
                }
            }
            if (--_windowLeft > 0) return;
            _windowLeft = HabitWindow;
            _habits.Saw(Habit.JumpsIn, _sawJump);
            _habits.Saw(Habit.Shoots, _sawShot);
            _habits.Saw(Habit.Throws, _sawThrow);
            _habits.Saw(Habit.Impacts, _sawImpact);
            _sawJump = _sawShot = _sawThrow = _sawImpact = false;
        }

        /// <summary>What it notices about itself: contact, and how much trouble it is in.</summary>
        void Feel(in GameState now, in FighterState self, in FighterState foe)
        {
            if (self.InMove && (self.Move & MoveFlags.Contact) != 0)
            {
                var move = _moves.ByRow(self.MoveIndex);
                if (_ownMove != move)
                {
                    _ownMove = move;
                    if (move.Def.Kind != MoveKind.Throw) _habits.Saw(Habit.Guards, (self.Move & MoveFlags.Blocked) != 0);
                }
                _ownBlocked = (self.Move & MoveFlags.Blocked) != 0;
                _ownRush = (self.Flags & FighterFlags.DriveRushBonus) != 0;
            }

            if (self.InMove && _moves.ByRow(self.MoveIndex).Projectile) _shotTick = _ticks;

            int health = self.Health * 100 / _c.MaxHealth;
            int trouble = health < 15 ? 45 : health < 35 ? 25 : 0;
            if (Cornered(self)) trouble += 20;
            if (self.Burnout) trouble += 20;
            if (self.ComboHits >= 3) trouble += 15;
            if (now.Round.TimerSeconds(_c) < 15 && self.Health < foe.Health) trouble += 15;
            if (trouble > 100) trouble = 100;
            // Nerves come quickly and leave slowly.
            Pressure = trouble > Pressure ? trouble : Math.Max(trouble, _ticks % 6 == 0 ? Pressure - 1 : Pressure);
            _exec.FumblePercent = Shaky(_p.FumblePercent);
            _exec.ConfirmPercent = 100 - Shaky(100 - _p.ConfirmPercent);
        }

        int Shaky(int errorPercent) => Math.Min(80, errorPercent * (100 + Pressure) / 100);

        MoveInfo SeenMove(in FighterState foe) => foe.InMove && _foeMoves.Table.IsMove(foe.Action) ? _foeMoves.ByRow(foe.MoveIndex) : null;

        /// <summary>The tick on which the opponent's seen action began: tells one jump or attack from the next.</summary>
        int StartOf(in GameState seen, in FighterState foe) => (seen.Frame - foe.ActionFrame) / 4;

        bool Cornered(in FighterState f) => f.X * f.Facing < 0 && NearWall(f.X);
        bool NearWall(int x) => Units.Abs(x) >= _c.StageHalfWidth - CornerRange;

        /// <summary>Its own shot is still flying, as far as it can see; one it has only just thrown it simply remembers.</summary>
        bool OwnProjectileOut()
        {
            if (_shotTick >= 0 && _ticks - _shotTick <= _p.ReactionFrames) return true;
            var set = Perceived().Projectiles;
            for (int i = 0; i < ProjectileSet.Capacity; i++)
            {
                ref var p = ref ProjectileSet.At(ref set, i);
                if (p.Active && p.Owner == _player) return true;
            }
            return false;
        }

        /// <summary>Frames until the nearest seen projectile arrives, or -1.</summary>
        int ShotIn(in GameState seen, in FighterState self, out int key)
        {
            key = -1;
            int soonest = -1;
            var set = seen.Projectiles;
            for (int i = 0; i < ProjectileSet.Capacity; i++)
            {
                ref var p = ref ProjectileSet.At(ref set, i);
                if (!p.Active || p.Owner == _player) continue;
                var def = Projectiles.Def(p, _data);
                int gap = (self.X - p.X) * p.Facing - def.Box.Right - _moves.BodyFront;
                if (gap < -Units.Cm(60) - def.Speed * _p.ReactionFrames) continue;
                int frames = gap / Math.Max(1, def.Speed) - _p.ReactionFrames;
                if (frames < -6) continue;
                if (frames < 0) frames = 0;
                if (soonest >= 0 && frames >= soonest) continue;
                soonest = frames;
                key = (seen.Frame - (def.Lifetime - p.Life)) * 4 + i;
            }
            return soonest;
        }

        // ------------------------------------------------------------------ being hit, blocking, thrown, down

        InputFrame React(in FighterState self, in FighterState foe, in FighterState foeNow, int distance)
        {
            var action = self.ActionId;
            if (action == ActionId.ThrowHold) return Pad(5, self);
            if (action == ActionId.Thrown)
            {
                // Nobody reacts to a throw in time: a tech is a guess, better when the throw was expected.
                if (!_techJudged)
                {
                    _techJudged = true;
                    if (Rng.Chance(ref _rng, Math.Min(85, Lean(_p.TechPercent, Habit.Throws))))
                        return Start(Step.Hold(5, 2, InputBits.LP | InputBits.LK), "tech", self, foeNow, distance);
                }
                return Pad(5, self);
            }
            if (!_inReaction)
            {
                _inReaction = true;
                _guard = Rng.Chance(ref _rng, _p.BlockPercent);
                _guardLow = true;
            }

            if (action == ActionId.Knockdown)
            {
                _wokeUp = true;
                if (!_wakeJudged && self.Stun <= 3)
                {
                    _wakeJudged = true;
                    _wokeUp = false;
                    _wasHit = _wasBlocking = false;
                    Situation = Situation.WakeUp;
                    return Play(Draw(Situation.WakeUp, self, foe, distance), self, foe, foeNow, distance);
                }
                return _padFrames > 0 ? Pad(_padNumpad, self, _padButtons) : Pad(_guard ? 1 : 5, self);
            }

            var move = SeenMove(foe);
            if (move != null && (foe.Move & MoveFlags.Contact) != 0) _theirMove = move;
            if (action.IsBlockstun())
            {
                _wasBlocking = true;
                _wasHit = false;
                bool stand = foe.Airborne && foe.InMove;
                // A sharp player has the next press ready as the block ends.
                if (_p.Edge == EdgeSense.Exact && self.Stun <= 2 && self.Hitstop == 0 && !foe.Airborne && Opening(self, foe, distance))
                    return Punish(self, foe, foeNow, distance);
                return Pad(stand ? 4 : 1, self);
            }
            _wasHit = true;
            _wasBlocking = false;
            return Pad(_guard ? 1 : 5, self);
        }

        /// <summary>Whether what was just blocked can be punished, judged once.</summary>
        bool Opening(in FighterState self, in FighterState foe, int distance)
        {
            if (!_wasBlocking) return _punishUntil > _ticks;
            _wasBlocking = false;
            var blocked = _theirMove;
            _theirMove = null;
            if (blocked == null || blocked.Projectile || blocked.Airborne)
            {
                Edge = 0;
                return false;
            }
            Edge = Sense(-blocked.OnBlock);
            // Without counting frames only the big ones are obvious.
            int needed = _p.Edge == EdgeSense.Exact ? 4 : 8;
            if (-blocked.OnBlock < needed || !Rng.Chance(ref _rng, _p.PunishPercent)) return false;
            _punishUntil = _ticks - blocked.OnBlock + (self.ActionId.IsBlockstun() ? self.Stun : 0);
            return true;
        }

        int Sense(int frames)
        {
            switch (_p.Edge)
            {
                case EdgeSense.Exact: return frames;
                case EdgeSense.Sign: return frames >= 2 ? 3 : frames <= -2 ? -3 : 0;
                default: return 0;
            }
        }

        InputFrame HoldParry(in FighterState self, in FighterState foe, in FighterState foeNow, int distance)
        {
            if ((self.Flags & FighterFlags.Parried) == 0)
            {
                _parried = 0;
                return --_padFrames > 0 ? Pad(5, self, InputBits.MP | InputBits.MK) : Pad(1, self);
            }
            // Something was caught: a moment to realise it, then use it.
            if (self.Hitstop > 0 || ++_parried < 4) return Pad(5, self, InputBits.MP | InputBits.MK);
            _padFrames = 0;
            if (distance > Units.Cm(150))
            {
                if (_p.Level >= 6 && self.Drive >= _c.ParryDriveRushCost + 2 * _c.DriveBar && Rng.Chance(ref _rng, 60))
                    return RushIn(false, self, foe, foeNow, distance);
                return Pad(5, self);
            }
            if (Rng.Chance(ref _rng, _p.PunishPercent) && Attack(self, foe, distance, 14, true, "parry punish")) return Run(self, foeNow, distance);
            return Pad(1, self);
        }

        // ------------------------------------------------------------------ free to act

        InputFrame Act(in GameState seen, in FighterState self, in FighterState foe, in FighterState foeNow, int distance)
        {
            // Our own Drive Impact left them helpless: follow up.
            if ((foe.ActionId == ActionId.Crumple || foe.ActionId == ActionId.WallSplat) && _splatKey != StartOf(seen, foe))
            {
                _splatKey = StartOf(seen, foe);
                var follow = PickRoute(self, foe, distance, int.MaxValue, true, RouteNeeds.FollowUp);
                if (follow != null)
                {
                    _exec.Begin(follow.Steps, follow.Steps.Length, foeNow.ComboHits);
                    Doing = follow.Name;
                    return Run(self, foeNow, distance);
                }
            }

            // Whose turn is it?
            bool fresh = false;
            if (_wasBlocking)
            {
                fresh = true;
                Opening(self, foe, distance);
            }
            else if (_wasHit)
            {
                fresh = true;
                _wasHit = false;
                Edge = Sense(_theirMove != null ? -Math.Max((int)_theirMove.Def.OnHit, 0) : 0);
                _theirMove = null;
            }
            else if (_ownMove != null)
            {
                fresh = true;
                int bonus = _ownRush ? _c.DriveRushStunBonus : 0;
                Edge = Sense((_ownBlocked ? _ownMove.OnBlock : _ownMove.Def.OnHit) + bonus);
            }
            bool landed = _ownMove != null && !_ownBlocked;
            _ownMove = null;
            if (fresh) _padFrames = 0;
            // Beginners admire the hit instead of following it.
            if (landed && _p.Combos <= ComboTier.Chain) Hold(5, 14 + Around(_p.ThinkInterval), self);

            if (_punishUntil > _ticks) return Punish(self, foe, foeNow, distance);
            _punishUntil = -1;

            if (Notice(seen, self, foe, distance)) return Answer(seen, self, foe, foeNow, distance);
            if (_antiAir != null) return WaitForJump(self, foe, foeNow, distance);
            if (_parryShot) return WaitForShot(seen, self);
            if (Threatened(seen, self, foe, distance)) return Pad(_guardLow ? 1 : 4, self);
            if (Missed(seen, foe)) return Punish(self, foe, foeNow, distance);

            // They are down or falling: get ready for them.
            var down = foe.ActionId;
            if (down == ActionId.Knockdown || _floorPlan != Card.None) return OnFloor(seen, self, foe, foeNow, distance);
            if (down == ActionId.AirHit || down == ActionId.Thrown || down == ActionId.KO)
                return Pad(distance > Units.Cm(110) ? 6 : 5, self);

            if (_padFrames > 0)
            {
                _padFrames--;
                if (_padStopAt == 0 || distance > _padStopAt) return Pad(_padNumpad, self, _padButtons);
                _padFrames = 0;
            }

            bool turn = fresh && distance < Units.Cm(150);
            if (!fresh) Edge = 0;
            Situation = turn && Edge >= 2 ? Situation.Ahead : turn && Edge <= -2 ? Situation.Behind
                : distance > _farRange ? Situation.Far : distance > CloseRange ? Situation.Mid : Situation.Close;
            return Play(Draw(Situation, self, foe, distance), self, foe, foeNow, distance);
        }

        /// <summary>An opening is there: wait for them to come down if need be, then hit them with the best that fits.</summary>
        InputFrame Punish(in FighterState self, in FighterState foe, in FighterState foeNow, int distance)
        {
            int left = _punishUntil - _ticks, lands = LandsIn(foe);
            if (lands > 4 && lands < left) return Pad(distance > Units.Cm(80) ? 6 : 1, self);
            _punishUntil = -1;
            if (Attack(self, foe, distance, left, true, "punish")) return Run(self, foeNow, distance);
            // Too far for anything quick: at least a step closer, if there is time for one.
            return left > _c.DashForwardFrames && distance > Units.Cm(140)
                ? Play(Card.DashIn, self, foe, foeNow, distance)
                : Hold(1, 6, self);
        }

        // ------------------------------------------------------------------ noticing and answering

        /// <summary>Something new is coming. Judges once whether this level sees it, and answers a moment later.</summary>
        bool Notice(in GameState seen, in FighterState self, in FighterState foe, int distance)
        {
            var move = SeenMove(foe);
            int start = StartOf(seen, foe);

            if (move != null && move == _foeMoves.DriveImpact && start != _impactKey && foe.ActionFrame <= move.Startup &&
                _foeMoves.Reaches(move, distance - Units.Cm(30)))
            {
                _impactKey = start;
                Judge(Situation.Impact, Lean(_p.ImpactPercent, Habit.Impacts));
            }
            else if (foe.ActionId == ActionId.Jump && start != _jumpKey && (self.X - foe.X) * foe.VelX > 0)
            {
                int lands = foe.X + foe.VelX * (LandsIn(foe) + _p.ReactionFrames);
                if (Units.Abs(lands - self.X) < Units.Cm(130))
                {
                    _jumpKey = start;
                    Judge(Situation.Jumped, Lean(_p.AntiAirPercent, Habit.JumpsIn));
                }
            }
            else
            {
                int arrives = ShotIn(seen, self, out int key);
                if (arrives >= 0 && arrives <= 22 && key != _shotKey)
                {
                    _shotKey = key;
                    Judge(Situation.Shot, _p.BlockPercent);
                }
            }
            if (_answerIn < 0) return false;
            return _answerIn-- == 0;
        }

        void Judge(Situation situation, int percent)
        {
            if (!Rng.Chance(ref _rng, Math.Min(97, percent))) return;
            _toAnswer = situation;
            _answerIn = Rng.Range(ref _rng, _p.ReactionSpread + 1);
        }

        InputFrame Answer(in GameState seen, in FighterState self, in FighterState foe, in FighterState foeNow, int distance)
        {
            _answerIn = -1;
            _padFrames = 0;
            _floorPlan = Card.None;
            Situation = _toAnswer;
            var card = Draw(_toAnswer, self, foe, distance);
            if (_toAnswer == Situation.Jumped)
            {
                if (card == Card.AntiAir || card == Card.AntiAirNormal)
                {
                    _antiAir = card == Card.AntiAir ? _moves.AntiAir : _moves.AntiAirNormal;
                    Doing = "anti-air: " + _antiAir.Id;
                    return WaitForJump(self, foe, foeNow, distance);
                }
                if (card == Card.None) return Guard(false, 20, self);
            }
            else if (_toAnswer == Situation.Shot)
            {
                int arrives = ShotIn(seen, self, out _);
                if (card == Card.Parry)
                {
                    _parryShot = true;
                    Doing = "parry the shot";
                    return WaitForShot(seen, self);
                }
                if (card == Card.Guard || card == Card.None) return Guard(true, Math.Max(arrives, 0) + 10, self);
            }
            else if (card == Card.None || card == Card.Guard) return Guard(true, 30, self);
            return Play(card, self, foe, foeNow, distance);
        }

        /// <summary>Holds the anti-air until the jump comes down into it; blocks high when it is already too late.</summary>
        InputFrame WaitForJump(in FighterState self, in FighterState foe, in FighterState foeNow, int distance)
        {
            int lands = LandsIn(foe), needs = _antiAir.Startup + InputScript.MotionDigits(_antiAir.Def.Command.Motion).Length;
            if (lands > needs + 9) return Pad(5, self);
            var move = _antiAir;
            _antiAir = null;
            if (!foe.Airborne || lands < needs) return Guard(false, 14, self);
            return Start(Step.Press(move), "anti-air: " + move.Id, self, foeNow, distance);
        }

        InputFrame WaitForShot(in GameState seen, in FighterState self)
        {
            int arrives = ShotIn(seen, self, out _);
            if (arrives > 4) return Pad(5, self);
            _parryShot = false;
            return arrives < 0 ? Pad(1, self) : Hold(5, 14, self, InputBits.MP | InputBits.MK);
        }

        /// <summary>An attack in reach is coming: decides once whether to guard it, and how.</summary>
        bool Threatened(in GameState seen, in FighterState self, in FighterState foe, int distance)
        {
            int key = -1;
            bool high = foe.Airborne;
            var move = SeenMove(foe);
            if (move != null && move.Def.Kind != MoveKind.Throw && !move.Projectile)
            {
                int left = move.Def.Startup + move.Def.Active - foe.ActionFrame - _p.ReactionFrames;
                if (left > -4 && (foe.Airborne || move.Reach + _moves.BodyFront + Units.Cm(30) >= distance)) key = StartOf(seen, foe) * 2 + 1;
            }
            else if (foe.ActionId == ActionId.Jump && (self.X - foe.X) * foe.VelX > 0 && distance < Units.Cm(220)) key = StartOf(seen, foe) * 2;

            if (key >= 0)
            {
                if (key != _threatKey)
                {
                    _threatKey = key;
                    _guard = Rng.Chance(ref _rng, _p.BlockPercent);
                    bool rightHeight = Rng.Chance(ref _rng, _p.BlockPercent + (100 - _p.BlockPercent) / 2);
                    _guardLow = high != rightHeight;
                }
                if (!_guard) return false;
                _guardLeft = 6;
                Doing = "guard";
                return true;
            }
            if (_guardLeft <= 0) return false;
            _guardLeft--;
            return true;
        }

        /// <summary>They swung and missed, and are still recovering.</summary>
        bool Missed(in GameState seen, in FighterState foe)
        {
            var move = SeenMove(foe);
            if (move == null || (foe.Move & MoveFlags.Contact) != 0 || foe.ActionFrame < move.Def.Startup + move.Def.Active) return false;
            int start = StartOf(seen, foe), left = move.Def.Total - foe.ActionFrame - _p.ReactionFrames;
            if (start == _missKey || left < 5) return false;
            _missKey = start;
            if (!Rng.Chance(ref _rng, _p.PunishPercent * 3 / 4)) return false;
            _punishUntil = _ticks + left;
            return true;
        }

        // ------------------------------------------------------------------ the opponent is on the floor

        InputFrame OnFloor(in GameState seen, in FighterState self, in FighterState foe, in FighterState foeNow, int distance)
        {
            if (foe.ActionId == ActionId.Knockdown && _floorKey != StartOf(seen, foe))
            {
                _floorKey = StartOf(seen, foe);
                _wakeTick = _ticks + foe.Stun - _p.ReactionFrames;
                Situation = Situation.Oki;
                _floorPlan = Draw(Situation.Oki, self, foe, distance);
                // Timing it exactly is the hard part.
                int slack = (DifficultyProfile.MaxLevel - _p.Level) + 1;
                _floorEarly = Rng.Range(ref _rng, slack) - slack / 2;
                Doing = "on their wake-up: " + _floorPlan;
            }
            int left = _wakeTick - _ticks;
            switch (_floorPlan)
            {
                case Card.Meaty:
                case Card.MeatyThrow:
                    bool grab = _floorPlan == Card.MeatyThrow;
                    int reach = grab ? _throwRange - Units.Cm(10) : Units.Cm(85);
                    int startup = grab ? _moves.Throw.Startup : 6;
                    if (left <= startup - 1 + _floorEarly)
                    {
                        _floorPlan = Card.None;
                        if (grab && distance <= _throwRange) return Start(Step.Press(_moves.Throw), "meaty throw", self, foeNow, distance);
                        if (!grab && Attack(self, foe, distance, 7, false, "meaty")) return Run(self, foeNow, distance);
                        return Guard(true, 10, self);
                    }
                    if (distance <= reach) return Pad(1, self);
                    return distance > reach + Units.Cm(110) && left > _c.DashForwardFrames + 8
                        ? Dash(self, foeNow, distance) : Pad(6, self);
                case Card.Bait:
                    if (left < -8)
                    {
                        _floorPlan = Card.None;
                        return Pad(1, self);
                    }
                    return Pad(distance > Units.Cm(110) && left > 6 ? 6 : 1, self);
                case Card.None:
                    // The plan was carried out or given up; stay ready until they stand.
                    return Pad(1, self);
                default:
                    var card = _floorPlan;
                    _floorPlan = Card.None;
                    return Play(card, self, foe, foeNow, distance);
            }
        }

        // ------------------------------------------------------------------ cards

        /// <summary>Draws a card from the situation's deck, each weighted by the level and by what the moment allows.</summary>
        Card Draw(Situation situation, in FighterState self, in FighterState foe, int distance)
        {
            var deck = Tactics.For(situation);
            int total = 0;
            for (int i = 0; i < deck.Length; i++)
            {
                int w = deck[i].WeightAt(_p.Level) * 4;
                if (w > 0) w = w * Fit(deck[i].Card, situation, self, foe, distance) / 100;
                if (deck[i].Card == _lastCard && situation <= Situation.Close) w = w * 6 / 10; // the same thing twice is dull
                _weights[i] = w;
                total += w;
            }
            if (total <= 0) return Card.None;
            int pick = Rng.Range(ref _rng, total);
            for (int i = 0; i < deck.Length; i++)
            {
                pick -= _weights[i];
                if (pick < 0) return _lastCard = deck[i].Card;
            }
            return Card.None;
        }

        /// <summary>How well a card fits right now: 0 when it cannot be done, 100 for no opinion.</summary>
        int Fit(Card card, Situation situation, in FighterState self, in FighterState foe, int distance)
        {
            bool cornered = Cornered(self), foeCornered = Cornered(foe), foeUp = !foe.Airborne;
            int fit = 100;
            switch (card)
            {
                case Card.WalkBack:
                case Card.DashBack:
                    if (cornered) return 0;
                    fit = card == Card.DashBack ? Lean(100, Habit.Throws) : 100;
                    break;
                case Card.JumpBack:
                    fit = cornered ? 60 : 100;
                    break;
                case Card.Shimmy:
                    if (cornered) return 0;
                    fit = Lean(100, Habit.Throws);
                    break;
                case Card.WalkIn:
                    if (distance <= Units.Cm(65)) return 0;
                    break;
                case Card.DashIn:
                    if (distance < Units.Cm(190)) return 0;
                    break;
                case Card.Poke:
                case Card.Pressure:
                    if (!foeUp || Poke(distance, foe, int.MaxValue) == null) return 0;
                    break;
                case Card.Sweep:
                    if (!foeUp || !_moves.Reaches(_moves.Sweep, distance)) return 0;
                    break;
                case Card.JumpIn:
                    if (_moves.JumpAttack == null || distance < Units.Cm(130) || distance > Units.Cm(290)) return 0;
                    if (situation != Situation.Shot) fit = Lean(100, Habit.Shoots);
                    break;
                case Card.Fireball:
                    if (_moves.Fireball == null || OwnProjectileOut()) return 0;
                    if (situation == Situation.Mid && distance < Units.Cm(170)) return 0;
                    if (situation == Situation.Shot && distance < Units.Cm(230)) return 0;
                    fit = 100 * 100 / Lean(100, Habit.JumpsIn) * (foe.Burnout ? 160 : 100) / 100;
                    break;
                case Card.OverdriveFireball:
                    if (_moves.OverdriveFireball == null || !CanAfford(self, _moves.OverdriveFireball) || OwnProjectileOut()) return 0;
                    fit = Thrift(self, 60);
                    break;
                case Card.Lunge:
                    if (!foeUp || distance > Units.Cm(230) || distance < Units.Cm(120)) return 0;
                    break;
                case Card.Throw:
                    if (_moves.Throw == null || !foeUp || distance > _throwRange) return 0;
                    fit = Lean(foeCornered ? 130 : 100, Habit.Guards);
                    break;
                case Card.DashThrow:
                    if (_moves.Throw == null || !foeUp || distance > _throwRange + Units.Cm(105)) return 0;
                    fit = Lean(100, Habit.Guards);
                    break;
                case Card.DriveImpact:
                    if (_moves.DriveImpact == null || !_p.Overdrive && situation != Situation.Impact || !foeUp ||
                        !CanAfford(self, _moves.DriveImpact) || !_moves.Reaches(_moves.DriveImpact, distance)) return 0;
                    if (situation == Situation.Impact) break;
                    fit = Thrift(self, 60) * (foeCornered ? 200 : 100) / 100 * (foe.Burnout ? 300 : 100) / 100;
                    break;
                case Card.Parry:
                    if (self.Burnout || self.Drive < 2 * _c.DriveBar) return 0;
                    fit = 100 * 100 / Lean(100, situation == Situation.Shot ? Habit.JumpsIn : Habit.Throws);
                    break;
                case Card.DriveRush:
                    if (self.Burnout || self.Drive < _c.ParryCost + _c.ParryDriveRushCost + 2 * _c.DriveBar || !foeUp || distance < Units.Cm(130)) return 0;
                    break;
                case Card.Super:
                    if (!_p.Super || _moves.LightSuper == null || !_moves.LightSuper.Projectile || !CanAfford(self, _moves.LightSuper) || !foeUp) return 0;
                    if (Saving(self)) return 0;
                    break;
                case Card.AntiAir:
                    if (_moves.AntiAir == null) return 0;
                    break;
                case Card.AntiAirNormal:
                    if (_moves.AntiAirNormal == null) return 0;
                    break;
                case Card.Reversal:
                    if (_moves.OverdriveReversal == null || !CanAfford(self, _moves.OverdriveReversal) || distance > Units.Cm(110)) return 0;
                    fit = Thrift(self, 70);
                    break;
                case Card.SuperReversal:
                    if (Big(self) == null || distance > Units.Cm(120)) return 0;
                    fit = Big(self).Damage >= foe.Health ? 400 : self.Health <= _c.CriticalArtHealth ? 260 : self.Health < _c.MaxHealth * 4 / 10 ? 160 : 50;
                    break;
                case Card.Meaty:
                    fit = 100 * 100 / Lean(100, Habit.WakesUpSwinging);
                    break;
                case Card.MeatyThrow:
                    if (_moves.Throw == null) return 0;
                    fit = Lean(foeCornered ? 130 : 100, Habit.Guards);
                    break;
                case Card.Bait:
                    fit = Lean(100, Habit.WakesUpSwinging);
                    break;
            }
            return fit * Mood(card, self, foe) / 100;
        }

        /// <summary>Ahead near the end of the clock it sits back; behind, or against Burnout, it comes forward.</summary>
        int Mood(Card card, in FighterState self, in FighterState foe)
        {
            if (_p.Level < 4) return 100;
            bool patient = card == Card.Guard || card == Card.WalkBack || card == Card.Wait || card == Card.Bait || card == Card.JumpBack || card == Card.DashBack;
            bool late = _history[(_ticks - 1) % HistorySize].Round.TimerSeconds(_c) < 20;
            int lead = self.Health - foe.Health;
            if (self.Burnout) return patient ? 150 : 80;
            if (late && lead > 0) return patient ? 170 : 70;
            if (foe.Burnout || (late && lead < 0)) return patient ? 55 : 130;
            return 100;
        }

        /// <summary>Good players do not spend themselves into Burnout.</summary>
        int Thrift(in FighterState self, int whenLow) => _p.Level >= 6 && self.Drive < 3 * _c.DriveBar ? 100 - whenLow : 100;

        int Lean(int value, Habit habit) => _p.ReadsHabits ? value * _habits.Lean(habit) / 100 : value;

        /// <summary>The super the CPU would use when it has three bars. At low health the same input gives the Critical Art.</summary>
        MoveInfo Big(in FighterState self) => _p.BigSuper && _moves.BigSuper != null && CanAfford(self, _moves.BigSuper) ? _moves.BigSuper : null;

        InputFrame Play(Card card, in FighterState self, in FighterState foe, in FighterState foeNow, int distance)
        {
            Doing = Name(card);
            switch (card)
            {
                case Card.WalkIn:
                    _padStopAt = distance > CloseRange && _p.Level >= 3 && Rng.Chance(ref _rng, 60) ? Units.Cm(145) : Units.Cm(65);
                    return Hold(6, Around(_p.ThinkInterval), self, InputBits.None, _padStopAt < distance ? _padStopAt : Units.Cm(65));
                case Card.WalkBack: return Hold(4, Around(_p.ThinkInterval * 3 / 4), self);
                case Card.Shimmy: return Hold(4, 10 + Rng.Range(ref _rng, 8), self);
                case Card.Wait: return Hold(Rng.Chance(ref _rng, 30) ? 2 : 5, Around(_p.ThinkInterval), self);
                case Card.DashIn: return Dash(self, foeNow, distance);
                case Card.DashBack:
                    _steps[0] = Step.Hold(4, 1);
                    _steps[1] = Step.Hold(5, 1);
                    _steps[2] = Step.Hold(4, 1);
                    return Begin(3, self, foeNow, distance);
                case Card.JumpUp:
                    return Start(_moves.JumpAttack != null ? Step.JumpIn(_moves.JumpAttack, 8) : Step.Hold(8, 5), Doing, self, foeNow, distance);
                case Card.JumpBack: return Start(Step.Hold(7, 5), Doing, self, foeNow, distance);
                case Card.JumpIn:
                    var jump = _p.Combos >= ComboTier.Short ? PickRoute(self, foe, distance, int.MaxValue, false, RouteNeeds.JumpIn) : null;
                    if (jump == null) return Start(Step.JumpIn(_moves.JumpAttack), Doing, self, foeNow, distance);
                    _exec.Begin(jump.Steps, jump.Steps.Length, foeNow.ComboHits);
                    Doing = jump.Name;
                    return Run(self, foeNow, distance);
                case Card.Fireball:
                    int strength = Rng.Range(ref _rng, 3);
                    var shot = _moves.Find(strength == 0 ? "236LP" : strength == 1 ? "236MP" : "236HP") ?? _moves.Fireball;
                    return Start(Step.Press(shot), Doing, self, foeNow, distance);
                case Card.OverdriveFireball: return Start(Step.Press(_moves.OverdriveFireball), Doing, self, foeNow, distance);
                case Card.Poke:
                    if (Rng.Chance(ref _rng, 35 + _p.Level * 5) && Attack(self, foe, distance, int.MaxValue, false, "poke")) return Run(self, foeNow, distance);
                    var poke = Poke(distance, foe, int.MaxValue);
                    if (poke != null) return Start(Step.Press(poke), "poke: " + poke.Id, self, foeNow, distance);
                    break;
                case Card.Pressure:
                    int quick = Edge > 0 ? Edge + 5 : 6;
                    if (Attack(self, foe, distance, quick, false, "pressure") || Attack(self, foe, distance, int.MaxValue, false, "pressure"))
                        return Run(self, foeNow, distance);
                    break;
                case Card.Sweep: return Start(Step.Press(_moves.Sweep), Doing, self, foeNow, distance);
                case Card.Lunge:
                    var lunge = Lunge(distance);
                    if (lunge != null) return Start(Step.Press(lunge), "lunge: " + lunge.Id, self, foeNow, distance);
                    break;
                case Card.Throw:
                case Card.MeatyThrow:
                    var back = _moves.Find("BackThrow");
                    bool behind = back != null && Cornered(self) && _p.Level >= 4;
                    return Start(Step.Press(behind ? back : _moves.Throw), Doing, self, foeNow, distance);
                case Card.DashThrow:
                    _steps[0] = Step.Hold(6, 1);
                    _steps[1] = Step.Hold(5, 1);
                    _steps[2] = Step.Hold(6, 1);
                    _steps[3] = Step.WaitFree();
                    _steps[4] = Step.Press(_moves.Throw);
                    return Begin(5, self, foeNow, distance);
                case Card.DriveImpact: return Start(Step.Press(_moves.DriveImpact), Doing, self, foeNow, distance);
                case Card.Parry: return Hold(5, 14 + Rng.Range(ref _rng, 10), self, InputBits.MP | InputBits.MK);
                case Card.DriveRush: return RushIn(true, self, foe, foeNow, distance);
                case Card.AntiAir: return Start(Step.Press(_moves.AntiAir), Doing, self, foeNow, distance);
                case Card.AntiAirNormal: return Start(Step.Press(_moves.AntiAirNormal), Doing, self, foeNow, distance);
                case Card.Super: return Start(Step.Press(_moves.LightSuper), "super through the shot", self, foeNow, distance);
                case Card.Reversal: return Start(Step.Press(_moves.OverdriveReversal), Doing, self, foeNow, distance);
                case Card.SuperReversal: return Start(Step.Press(_moves.BigSuper), Doing, self, foeNow, distance);
            }
            return Guard(true, Around(_p.ThinkInterval), self);
        }

        static readonly string[] Names = Enum.GetNames(typeof(Card));
        static string Name(Card card) => Names[(int)card];

        int Around(int frames) => frames / 2 + Rng.Range(ref _rng, frames + 1);

        /// <summary>Holds a direction (and buttons) for a while; anything noticed interrupts it.</summary>
        InputFrame Hold(int numpad, int frames, in FighterState self, InputBits buttons = InputBits.None, int stopAt = 0)
        {
            _padNumpad = numpad;
            _padFrames = frames;
            _padButtons = buttons;
            _padStopAt = stopAt;
            return Pad(numpad, self, buttons);
        }

        InputFrame Guard(bool low, int frames, in FighterState self)
        {
            Doing = "guard";
            _guardLow = low;
            return Hold(low ? 1 : 4, frames, self);
        }

        InputFrame Dash(in FighterState self, in FighterState foeNow, int distance)
        {
            _steps[0] = Step.Hold(6, 1);
            _steps[1] = Step.Hold(5, 1);
            _steps[2] = Step.Hold(6, 1);
            return Begin(3, self, foeNow, distance);
        }

        /// <summary>A Drive Rush into a quick normal and, if that lands, the best combo from it.</summary>
        InputFrame RushIn(bool startParry, in FighterState self, in FighterState foe, in FighterState foeNow, int distance)
        {
            int n = 0;
            if (startParry) _steps[n++] = Step.Hold(5, 1, InputBits.MP | InputBits.MK);
            var route = PickRoute(self, foe, Units.Cm(80), 10, false, RouteNeeds.None, spend: false);
            if (route != null)
            {
                _steps[n++] = Step.DriveRushTo(Math.Min(route.MaxRange, Units.Cm(100)));
                for (int i = 0; i < route.Steps.Length; i++) _steps[n++] = route.Steps[i];
                Doing = "Drive Rush: " + route.Name;
            }
            else
            {
                _steps[n++] = Step.DriveRushTo(Units.Cm(95));
                _steps[n++] = Step.Press(_moves.Find("2MP") ?? _moves.Pokes[0]);
                Doing = "Drive Rush";
            }
            return Begin(n, self, foeNow, distance);
        }

        /// <summary>Our normal was blocked: cover the recovery with a projectile, or rush in for another turn.</summary>
        bool CancelOnBlock(in FighterState self, int distance)
        {
            var move = _moves.ByRow(self.MoveIndex);
            if (!move.Cancelable || _p.Level < 3) return false;
            if (_p.Level >= 7 && self.Drive >= _c.CancelDriveRushCost + 2 * _c.DriveBar && Rng.Chance(ref _rng, 10))
            {
                _steps[0] = Step.DriveRush();
                _steps[1] = Step.Press(_moves.Find("5MP") ?? _moves.Pokes[0]);
                _exec.Begin(_steps, 2, 0);
                Doing = "Drive Rush on block";
                return true;
            }
            if (_moves.Fireball == null || move.Def.IsLight || !Rng.Chance(ref _rng, 38)) return false;
            _exec.Begin(Step.Press(_moves.Fireball));
            Doing = "covered by a projectile";
            return true;
        }

        // ------------------------------------------------------------------ picking attacks

        /// <summary>
        /// The best combo, or failing that the best single hit, that reaches and starts within <paramref name="window"/>.
        /// </summary>
        bool Attack(in FighterState self, in FighterState foe, int distance, int window, bool sure, string why)
        {
            var route = _p.Combos >= ComboTier.Chain ? PickRoute(self, foe, distance, window, sure, RouteNeeds.None) : null;
            if (route != null)
            {
                _exec.Begin(route.Steps, route.Steps.Length, 0);
                Doing = why + ": " + route.Name;
                return true;
            }
            var move = Poke(distance, foe, window);
            if (sure && _p.Level >= 4)
            {
                // A long opening is worth a slower, stronger answer.
                var big = Big(self);
                if (big != null && big.Startup + 5 <= window && _moves.Reaches(big, distance) && Worth(big, self, foe)) move = big;
                else if (move == null) move = Lunge(distance, window - 2);
            }
            if (move == null) return false;
            _exec.Begin(Step.Press(move));
            Doing = why + ": " + move.Id;
            return true;
        }

        /// <summary>At the top level the Super bars are kept for the Critical Art once health gets low.</summary>
        bool Saving(in FighterState self) =>
            _p.SavesForCriticalArt && self.Health > _c.CriticalArtHealth && self.Health < _c.MaxHealth * 45 / 100;

        bool Worth(MoveInfo super, in FighterState self, in FighterState foe) =>
            super.Damage >= foe.Health || self.Super >= _c.SuperBars * _c.SuperBar && foe.Health > super.Damage / 2;

        ComboRoute PickRoute(in FighterState self, in FighterState foe, int distance, int window, bool sure, RouteNeeds kind, bool spend = true)
        {
            bool wall = NearWall(foe.X), low = foe.ActionId.IsCrouching();
            bool saving = Saving(self);
            ComboRoute best = null;
            int bestScore = int.MinValue;
            var routes = _moves.Routes;
            for (int i = 0; i < routes.Count; i++)
            {
                var r = routes[i];
                if (r.Tier > _p.Combos || r.Starter == null || r.MaxRange < 0) continue;
                if ((r.Needs & ~RouteNeeds.Corner) != kind || ((r.Needs & RouteNeeds.Corner) != 0 && !wall)) continue;
                if (kind != RouteNeeds.JumpIn && r.Starter.Startup > window) continue;
                if (distance > (low ? r.CrouchMaxRange : r.MaxRange) || distance < r.MinRange && distance > Units.Cm(65)) continue;
                bool kills = r.Damage >= foe.Health;
                if (r.DriveCost > 0 && (!spend || !_p.Overdrive || self.Burnout || self.Drive < r.DriveCost + (kills ? 1 : _c.DriveBar))) continue;
                if (r.SuperBars > 0)
                {
                    if (!spend || !_p.Super || (r.SuperBars >= 3 && !_p.BigSuper) || self.Super < r.SuperBars * _c.SuperBar) continue;
                    if (saving && !kills) continue;
                }

                // Damage first, less what it costs; when it may be blocked, a quick and safe start counts too.
                int score = r.Damage - r.DriveCost / 50 - (self.Super >= _c.SuperBars * _c.SuperBar ? 0 : r.SuperBars * 250) + (kills ? 5000 : 0);
                if (!sure) score += r.Starter.OnBlock * 40 - r.Starter.Startup * 60;
                score += Rng.Range(ref _rng, 500 + (DifficultyProfile.MaxLevel - _p.Level) * 220);
                if (score <= bestScore) continue;
                best = r;
                bestScore = score;
            }
            return best;
        }

        /// <summary>A normal that reaches from here, preferring strong and safe ones, with some variety.</summary>
        MoveInfo Poke(int distance, in FighterState foe, int window)
        {
            bool low = foe.ActionId.IsCrouching();
            MoveInfo best = null;
            int bestScore = int.MinValue;
            var pokes = _moves.Pokes;
            for (int i = 0; i < pokes.Count; i++)
            {
                var m = pokes[i];
                if (m.Startup > window || m.Reach + _moves.BodyFront - Units.Cm(4) < distance || m == _moves.AntiAirNormal) continue;
                if (low && !m.HitsCrouchers && _p.Level >= 3) continue;
                int score = m.Damage / 4 + m.OnBlock * 15 - m.Startup * 10 + (m.Cancelable ? 60 : 0) + Rng.Range(ref _rng, 320);
                if (score <= bestScore) continue;
                best = m;
                bestScore = score;
            }
            return best;
        }

        static readonly string[] LungeIds = { "236LK", "236MK", "236HK", "214LK", "214MK", "214HK" };

        MoveInfo Lunge(int distance, int window = int.MaxValue)
        {
            MoveInfo best = null;
            int bestScore = int.MinValue;
            for (int i = 0; i < LungeIds.Length; i++)
            {
                var m = _moves.Find(LungeIds[i]);
                if (m == null || m.Startup > window || !_moves.Reaches(m, distance)) continue;
                int score = m.Damage / 4 + (_p.Level >= 6 ? m.OnBlock * 25 : 0) + Rng.Range(ref _rng, 300);
                if (score <= bestScore) continue;
                best = m;
                bestScore = score;
            }
            return best;
        }

        bool CanAfford(in FighterState self, MoveInfo m)
        {
            if (m.DriveCost > 0 && (self.Burnout || self.Drive < m.DriveCost)) return false;
            return m.SuperCost == 0 || self.Super >= m.SuperCost * _c.SuperBar;
        }

        // ------------------------------------------------------------------ hands

        InputFrame Begin(int count, in FighterState self, in FighterState foeNow, int distance)
        {
            _exec.Begin(_steps, count, foeNow.ComboHits);
            return Run(self, foeNow, distance);
        }

        InputFrame Start(Step step, string what, in FighterState self, in FighterState foeNow, int distance)
        {
            _exec.Begin(step);
            Doing = what;
            return Run(self, foeNow, distance);
        }

        InputFrame Run(in FighterState self, in FighterState foeNow, int distance)
        {
            _padFrames = 0;
            _exec.Distance = distance;
            return _exec.Next(self, foeNow, _moves.Table, _c, ref _rng, Shaky(_p.DropPercent));
        }

        static InputFrame Pad(int numpad, in FighterState self, InputBits buttons = InputBits.None) =>
            InputFrame.FromNumpad(numpad, self.Facing, buttons);
    }
}
