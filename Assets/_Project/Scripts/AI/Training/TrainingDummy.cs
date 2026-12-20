using ConceptHaus.Fighting.Sim;

namespace ConceptHaus.Fighting.AI
{
    public enum DummyStance : byte { Stand, Crouch, Jump }

    public enum DummyGuard : byte { None, All, AfterFirstHit, Random }

    /// <summary>What the training dummy does; changed from the pause menu while the match runs.</summary>
    public sealed class DummySettings
    {
        public DummyStance Stance = DummyStance.Stand;
        public DummyGuard Guard = DummyGuard.None;
    }

    /// <summary>
    /// The training-mode opponent. Holds its stance, and when guarding blocks at the right height: it looks
    /// at the attacker's next hit (or an incoming projectile) the way a player who knows the move would.
    /// "After first hit" blocks everything once hit until it has been left alone for a moment; "random"
    /// flips a coin each time the attacker starts a move.
    /// </summary>
    public sealed class TrainingDummy
    {
        /// <summary>Frames of being left alone before "after first hit" stops blocking.</summary>
        public const int GuardHoldFrames = 60;
        /// <summary>Projectiles closer than this are blocked.</summary>
        const int ProjectileThreatRange = 300_000;
        /// <summary>Frames before a hit becomes active that the dummy starts holding back.</summary>
        const int ContactLead = 2;

        readonly SimData _data;
        readonly int _player;
        readonly DummySettings _settings;
        uint _rng;
        int _guardFrames;
        short _lastOppAction;
        bool _coin;

        public TrainingDummy(SimData data, int player, DummySettings settings, uint seed = 1)
        {
            _data = data;
            _player = player;
            _settings = settings;
            _rng = seed == 0 ? 1u : seed;
        }

        public InputFrame Tick(in GameState s)
        {
            var me = _player == 0 ? s.P1 : s.P2;
            var opp = _player == 0 ? s.P2 : s.P1;

            if (me.ActionId.IsHitstun() || me.ComboHits > 0) _guardFrames = GuardHoldFrames;

            bool threat = Threat(in s, in me, in opp, out HitHeight height);
            if (threat) { if (_guardFrames > 0) _guardFrames = GuardHoldFrames; }
            else if (_guardFrames > 0) _guardFrames--;

            if (opp.Action != _lastOppAction && opp.ActionId.IsMove()) _coin = (Next() & 1) == 0;
            _lastOppAction = opp.Action;

            bool guard = _settings.Guard switch
            {
                DummyGuard.All => true,
                DummyGuard.AfterFirstHit => _guardFrames > 0,
                DummyGuard.Random => _coin,
                _ => false,
            };

            if (guard && threat && !me.Airborne)
            {
                int away = Units.Sign(me.X - opp.X);
                if (away == 0) away = -me.Facing;
                var bits = away > 0 ? InputBits.Right : InputBits.Left;
                bool crouch = height == HitHeight.Low || (height == HitHeight.Mid && _settings.Stance == DummyStance.Crouch);
                if (crouch) bits |= InputBits.Down;
                return new InputFrame(bits);
            }

            switch (_settings.Stance)
            {
                case DummyStance.Crouch: return new InputFrame(InputBits.Down);
                case DummyStance.Jump: return new InputFrame(InputBits.Up);
                default: return InputFrame.Neutral;
            }
        }

        /// <summary>Whether something is about to hit (or is hitting) the dummy, and at what height.</summary>
        bool Threat(in GameState s, in FighterState me, in FighterState opp, out HitHeight height)
        {
            height = HitHeight.Mid;
            var table = _data.Character(1 - _player);

            if (opp.ActionId.IsMove() && opp.Action - (short)ActionId.FirstMove < table.Moves.Length)
            {
                var move = table.MoveFor(opp.Action);
                foreach (var h in move.Hits)
                {
                    if (h.To < opp.ActionFrame) continue;
                    // Only just before contact, so the dummy doesn't walk back out of range during startup.
                    if (h.From - opp.ActionFrame > ContactLead) break;
                    height = h.Height;
                    return true;
                }
            }

            var set = s.Projectiles;
            for (int i = 0; i < ProjectileSet.Capacity; i++)
            {
                ref var p = ref ProjectileSet.At(ref set, i);
                if (!p.Active || p.Owner == _player) continue;
                if (Units.Abs(p.X - me.X) > ProjectileThreatRange) continue;
                var def = table.Moves[p.Move].Projectile;
                height = def != null ? def.Hit.Height : HitHeight.Mid;
                return true;
            }

            if (me.ActionId.IsBlockstun()) return true;
            return false;
        }

        uint Next()
        {
            _rng ^= _rng << 13; _rng ^= _rng >> 17; _rng ^= _rng << 5;
            return _rng;
        }
    }
}
