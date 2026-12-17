using ConceptHaus.Fighting.Sim;

namespace ConceptHaus.Fighting.AI
{
    /// <summary>
    /// The CPU opponent (TECH_DESIGN section 10). It sees the opponent as they were
    /// <see cref="DifficultyProfile.ReactionFrames"/> ago, reacts with level-based reflexes (block, anti-air,
    /// throw tech, wakeup reversal, punish), otherwise scores its neutral options every few frames, and plays
    /// the choice out through <see cref="InputScript"/> as ordinary inputs. It never reads the opponent's
    /// inputs, and its randomness is its own, so it plays by the same rules as a person.
    /// </summary>
    public sealed class CpuBrain
    {
        const int HistorySize = 64;

        readonly SimData _data;
        readonly int _player;
        readonly DifficultyProfile _p;
        readonly ActionLibrary _moves;
        readonly ActionLibrary _foeMoves;
        readonly InputScript _exec = new InputScript();
        readonly GameState[] _history = new GameState[HistorySize];
        readonly Step[] _steps = new Step[32];
        uint _rng;
        int _ticks;

        int _thinkIn;
        int _idleNumpad = 5;
        int _idleFrames;

        // Reflex memory: each threat, jump, throw or knockdown is judged once.
        int _threatKey = -1;
        bool _guarding;
        bool _guardLow;
        int _guardHold;
        int _jumpKey = -1;
        bool _techJudged;
        bool _wakeJudged;
        bool _wasBlocking;
        MoveInfo _lastBlocked;
        int _whiffKey = -1;
        int _followKey = -1;

        public DifficultyProfile Profile => _p;
        public int Player => _player;
        /// <summary>The route or action being played out, for the debug readout.</summary>
        public string Doing { get; private set; } = "";

        /// <param name="player">0 for P1, 1 for P2.</param>
        public CpuBrain(SimData data, int player, DifficultyProfile profile, uint seed = 1)
        {
            _data = data;
            _player = player;
            _p = profile;
            _rng = seed == 0 ? 0x9E3779B9u : seed * 0x9E3779B9u;
            if (_rng == 0) _rng = 1;
            var c = data.Rules.Config;
            _moves = new ActionLibrary(data.Character(player), c);
            _foeMoves = new ActionLibrary(data.Character(1 - player), c);
        }

        public ActionLibrary Moves => _moves;

        /// <summary>Called once per tick with the state about to be stepped; returns this tick's input.</summary>
        public InputFrame Tick(in GameState now)
        {
            _history[_ticks % HistorySize] = now;
            _ticks++;

            var self = _player == 0 ? now.P1 : now.P2;
            var foeNow = _player == 0 ? now.P2 : now.P1;
            ref readonly var seen = ref Perceived();
            var foe = _player == 0 ? seen.P2 : seen.P1;
            var c = _data.Rules.Config;

            if (now.Round.Phase != RoundPhase.Fight)
            {
                _exec.Clear();
                _guarding = false;
                _wasBlocking = false;
                _thinkIn = 0;
                Doing = "";
                return InputFrame.Neutral;
            }

            // Remember what was blocked, for the punish once blockstun ends.
            if (self.ActionId.IsBlockstun())
            {
                _wasBlocking = true;
                if (foe.InMove && _foeMoves.Table.IsMove(foe.Action)) _lastBlocked = _foeMoves.Find(_foeMoves.Table.MoveFor(foe.Action).Id);
            }

            // Getting hit, blocking or thrown interrupts whatever was planned.
            if (_exec.Active && self.ActionId.IsReaction()) _exec.Clear();
            if (_exec.Active) return Run(self, foeNow);

            // ---- reflexes while not free to act
            if (self.ActionId == ActionId.Thrown)
            {
                if (!_techJudged)
                {
                    _techJudged = true;
                    if (Rng.Chance(ref _rng, _p.TechPercent))
                        return Start(Step.Hold(5, 2, InputBits.LP | InputBits.LK), "tech", self, foeNow);
                }
                return Pad(5, self);
            }
            _techJudged = false;

            if (self.ActionId == ActionId.Knockdown)
            {
                if (!_wakeJudged && self.Stun <= 4)
                {
                    _wakeJudged = true;
                    if (_moves.AntiAir != null && Rng.Chance(ref _rng, _p.WakeupReversalPercent) && CanAfford(self, _moves.AntiAir))
                        return Start(Step.Press(_moves.AntiAir), "wakeup reversal", self, foeNow);
                }
                return Pad(_guardLow ? 1 : 4, self);
            }
            _wakeJudged = false;

            // Own Drive Impact landed a crumple or wall splat: follow up.
            if ((foeNow.ActionId == ActionId.Crumple || foeNow.ActionId == ActionId.WallSplat) && _followKey != foeNow.ActionFrame - _ticks)
            {
                _followKey = foeNow.ActionFrame - _ticks;
                var follow = PickRoute(self, foeNow, int.MaxValue, Distance(self, foeNow), RouteNeeds.FollowUp);
                if (follow != null)
                {
                    int n = 0;
                    _steps[n++] = Step.WaitRecovery(1);
                    for (int i = 0; i < follow.Steps.Length; i++) _steps[n++] = follow.Steps[i];
                    _exec.Begin(_steps, n, foeNow.ComboHits);
                    Doing = follow.Name;
                    return Run(self, foeNow);
                }
            }

            bool free = self.ActionId.IsNeutral();
            if (!free)
            {
                if (self.ActionId.IsBlockstun()) return Pad(self.ActionId == ActionId.CrouchBlockstun ? 1 : 4, self);
                return Pad(_guarding ? (_guardLow ? 1 : 4) : 5, self);
            }

            int distance = Distance(self, foe);

            // ---- punish what was just blocked
            if (_wasBlocking)
            {
                _wasBlocking = false;
                var blocked = _lastBlocked;
                _lastBlocked = null;
                if (blocked != null && blocked.OnBlock <= -4 && Rng.Chance(ref _rng, _p.PunishPercent))
                {
                    int window = -blocked.OnBlock;
                    if (StartAttack(self, foeNow, Distance(self, foeNow), window, "punish")) return Run(self, foeNow);
                }
            }

            // ---- incoming attacks, as perceived
            int threat = ThreatKey(in seen, foe, self, distance, out bool low, out bool fromAir);
            if (threat >= 0)
            {
                if (threat != _threatKey)
                {
                    _threatKey = threat;
                    if (fromAir && _moves.AntiAir != null && distance < Units.Cm(220) && Rng.Chance(ref _rng, _p.AntiAirPercent))
                    {
                        _guarding = false;
                        return Start(Step.Press(_moves.AntiAir), "anti-air", self, foeNow);
                    }
                    _guarding = Rng.Chance(ref _rng, _p.BlockPercent);
                    // Picking the right height is part of blocking well: wrong guesses scale with the level.
                    _guardLow = fromAir ? false : Rng.Chance(ref _rng, _p.BlockPercent) ? low : !low;
                    if (!fromAir && !_guardLow && !low && Rng.Chance(ref _rng, 50)) _guardLow = true; // crouch guard covers mids too
                    _guardHold = 8;
                }
                if (_guarding) return Pad(_guardLow ? 1 : 4, self);
            }
            else if (_guarding && --_guardHold > 0)
            {
                return Pad(_guardLow ? 1 : 4, self);
            }
            else
            {
                _guarding = false;
                _threatKey = -1;
            }

            // ---- whiffed move in recovery: punish it
            if (foe.InMove && _foeMoves.Table.IsMove(foe.Action) && foe.HitsLanded == 0)
            {
                var m = _foeMoves.Table.MoveFor(foe.Action);
                int key = foe.Action * 1000 + (_ticks - foe.ActionFrame) % 1000;
                int left = m.Total - foe.ActionFrame - _p.ReactionFrames;
                if (foe.ActionFrame >= m.Startup + m.Active && left >= 4 && key != _whiffKey && !foeNow.ActionId.IsReaction())
                {
                    _whiffKey = key;
                    if (Rng.Chance(ref _rng, _p.PunishPercent * 3 / 4) && StartAttack(self, foeNow, Distance(self, foeNow), left, "whiff punish"))
                        return Run(self, foeNow);
                }
            }

            // ---- neutral
            if (--_thinkIn > 0 && _idleFrames-- > 0) return Pad(_idleNumpad, self);
            _thinkIn = _p.ThinkInterval + Rng.Range(ref _rng, _p.ThinkInterval);
            return Decide(self, foe, foeNow, distance, c);
        }

        // ------------------------------------------------------------------ neutral decisions

        InputFrame Decide(in FighterState self, in FighterState foe, in FighterState foeNow, int distance, in RulesConfig c)
        {
            int noise() => _p.Noise > 0 ? Rng.Range(ref _rng, _p.Noise) : 0;
            var poke = _moves.PokeFor(distance);
            bool foeAir = foe.Airborne;
            bool foeBurnout = foe.Burnout;

            int attack = poke != null && !foeAir ? 55 + noise() : -1;
            int walk = poke == null ? 45 + noise() : 5 + noise();
            int back = distance < Units.Cm(120) ? 10 + noise() : -1;
            int guard = _p.GuardPercent + noise();
            int fireball = _moves.Fireball != null && distance > Units.Cm(320) && !OwnProjectileOut(_player) ? 30 + _p.Level * 2 + noise() : -1;
            int jump = distance > Units.Cm(150) && distance < Units.Cm(300) && !foeAir ? 12 + noise() : -1;
            int throwIt = _moves.Throw != null && distance <= _moves.Throw.Reach + _moves.BodyFront && !foeAir && !foe.InMove
                ? 25 + _p.Level * 2 + noise() : -1;
            int di = -1;
            if (_moves.DriveImpact != null && _p.DriveImpactPercent > 0 && CanAfford(self, _moves.DriveImpact) && _moves.Reaches(_moves.DriveImpact, distance) && !foeAir)
                di = foeBurnout ? 90 + noise() : Rng.Chance(ref _rng, _p.DriveImpactPercent) ? 60 + noise() : -1;

            int best = Max(attack, walk, back, guard, fireball, jump, throwIt, di);

            if (best == di) return Start(Step.Press(_moves.DriveImpact), "Drive Impact", self, foeNow);
            if (best == attack && StartAttack(self, foeNow, distance, int.MaxValue, "poke")) return Run(self, foeNow);
            if (best == throwIt) return Start(Step.Press(_moves.Throw), "throw", self, foeNow);
            if (best == fireball) return Start(Step.Press(_moves.Fireball), "fireball", self, foeNow);
            if (best == jump)
            {
                var route = _p.Combos >= ComboTier.Short ? PickRoute(self, foeNow, int.MaxValue, 0, RouteNeeds.JumpIn) : null;
                if (route != null) return StartRoute(route, self, foeNow);
                var air = _moves.Find("j.HK");
                if (air != null) return Start(Step.JumpIn(air), "jump-in", self, foeNow);
            }
            if (best == guard)
            {
                _idleNumpad = 1;
                _idleFrames = _thinkIn;
                Doing = "guard";
                return Pad(1, self);
            }
            if (best == back)
            {
                _idleNumpad = 4;
                _idleFrames = _thinkIn / 2;
                Doing = "back off";
                return Pad(4, self);
            }
            _idleNumpad = 6;
            _idleFrames = _thinkIn;
            Doing = "walk";
            return Pad(6, self);
        }

        /// <summary>The best affordable route or poke that reaches and starts within <paramref name="maxStartup"/>.</summary>
        bool StartAttack(in FighterState self, in FighterState foeNow, int distance, int maxStartup, string why)
        {
            var route = _p.Combos >= ComboTier.Chain ? PickRoute(self, foeNow, maxStartup, distance, RouteNeeds.None) : null;
            if (route != null)
            {
                _exec.Begin(route.Steps, route.Steps.Length, foeNow.ComboHits);
                Doing = why + ": " + route.Name;
                return true;
            }
            var poke = _moves.PokeFor(distance, maxStartup);
            if (poke == null) return false;
            _exec.Begin(Step.Press(poke));
            Doing = why + ": " + poke.Id;
            return true;
        }

        ComboRoute PickRoute(in FighterState self, in FighterState foeNow, int maxStartup, int distance, RouteNeeds kind)
        {
            var c = _data.Rules.Config;
            bool corner = NearWall(foeNow.X, c);
            ComboRoute best = null;
            var routes = _moves.Routes;
            for (int i = 0; i < routes.Count; i++)
            {
                var r = routes[i];
                if (r.Tier > _p.Combos || r.Starter == null) continue;
                var needs = r.Needs & ~RouteNeeds.Corner;
                if (needs != kind) continue;
                if ((r.Needs & RouteNeeds.Corner) != 0 && !corner) continue;
                if (kind != RouteNeeds.JumpIn && (r.Starter.Startup > maxStartup || !_moves.Reaches(r.Starter, distance))) continue;
                if (r.DriveCost > 0 && (!_p.Overdrive || self.Burnout || self.Drive < r.DriveCost + c.DriveBar)) continue;
                if (r.SuperBars > 0 && (!_p.Super || self.Super < r.SuperBars * c.SuperBar)) continue;
                // Higher levels take the strongest route; lower ones sometimes settle for less.
                if (best == null || r.Tier > best.Tier || (r.Tier == best.Tier && Rng.Chance(ref _rng, 50)))
                    if (best == null || _p.Level >= 6 || Rng.Chance(ref _rng, 70)) best = r;
            }
            return best;
        }

        InputFrame StartRoute(ComboRoute route, in FighterState self, in FighterState foeNow)
        {
            _exec.Begin(route.Steps, route.Steps.Length, foeNow.ComboHits);
            Doing = route.Name;
            return Run(self, foeNow);
        }

        InputFrame Start(Step step, string what, in FighterState self, in FighterState foeNow)
        {
            _exec.Begin(step);
            Doing = what;
            return Run(self, foeNow);
        }

        InputFrame Run(in FighterState self, in FighterState foeNow) =>
            _exec.Next(self, foeNow, _moves.Table, _data.Rules.Config, ref _rng, _p.DropPercent);

        // ------------------------------------------------------------------ perception

        ref readonly GameState Perceived()
        {
            int back = _p.ReactionFrames;
            if (back >= HistorySize) back = HistorySize - 1;
            if (back > _ticks - 1) back = _ticks - 1;
            return ref _history[(_ticks - 1 - back) % HistorySize];
        }

        /// <summary>
        /// A key identifying an attack that is coming, or -1: a move in startup or active within reach, a jump
        /// toward us, or a fireball on its way.
        /// </summary>
        int ThreatKey(in GameState seen, in FighterState foe, in FighterState self, int distance, out bool low, out bool fromAir)
        {
            low = false;
            fromAir = false;
            if (foe.InMove && _foeMoves.Table.IsMove(foe.Action))
            {
                var m = _foeMoves.Table.MoveFor(foe.Action);
                var info = _foeMoves.Find(m.Id);
                bool striking = m.Hits.Length > 0 && foe.ActionFrame <= m.Startup + m.Active;
                if (striking && info != null && (info.Reach + _moves.BodyFront + Units.Cm(40) >= distance || foe.Airborne))
                {
                    low = m.Hits[0].Height == HitHeight.Low;
                    fromAir = foe.Airborne;
                    return foe.Action * 4 + 1 + (seen.Frame - foe.ActionFrame) * 8;
                }
            }
            if (foe.Airborne && foe.ActionId == ActionId.Jump && distance < Units.Cm(320) &&
                (foe.VelX * (self.X - foe.X) > 0))
            {
                fromAir = true;
                return 2 + (seen.Frame - foe.ActionFrame) * 8;
            }
            for (int i = 0; i < ProjectileSet.Capacity; i++)
            {
                var p = ProjectileSet.At(ref Unsafe(seen).Projectiles, i);
                if (!p.Active || p.Owner == _player) continue;
                int dx = self.X - p.X;
                if (dx * p.Facing > 0 && (dx < 0 ? -dx : dx) < Units.Cm(320)) return 3 + i * 8;
            }
            return -1;
        }

        // ProjectileSet.At takes a ref; reading through a copy keeps the history untouched.
        GameState _scratch;
        ref GameState Unsafe(in GameState s)
        {
            _scratch = s;
            return ref _scratch;
        }

        bool OwnProjectileOut(int player)
        {
            ref readonly var now = ref _history[(_ticks - 1) % HistorySize];
            var copy = now;
            for (int i = 0; i < ProjectileSet.Capacity; i++)
            {
                var p = ProjectileSet.At(ref copy.Projectiles, i);
                if (p.Active && p.Owner == player) return true;
            }
            return false;
        }

        bool CanAfford(in FighterState self, MoveInfo m)
        {
            if (m.DriveCost > 0 && (self.Burnout || self.Drive < m.DriveCost)) return false;
            if (m.SuperCost > 0 && self.Super < m.SuperCost * _data.Rules.Config.SuperBar) return false;
            return true;
        }

        static bool NearWall(int x, in RulesConfig c) => (x < 0 ? -x : x) >= c.StageHalfWidth - Units.Cm(150);

        static int Distance(in FighterState a, in FighterState b)
        {
            int d = a.X - b.X;
            return d < 0 ? -d : d;
        }

        static InputFrame Pad(int numpad, in FighterState self) => InputFrame.FromNumpad(numpad, self.Facing);

        static int Max(params int[] v)
        {
            int m = int.MinValue;
            for (int i = 0; i < v.Length; i++) if (v[i] > m) m = v[i];
            return m;
        }
    }
}
