using ConceptHaus.Fighting.Sim;

namespace ConceptHaus.Fighting.Game
{
    /// <summary>What a reader found in the newest state, compared with the picture before.</summary>
    public enum TextChange : byte
    {
        None,
        /// <summary>Something new to show.</summary>
        New,
        /// <summary>What was shown last had another value after all; it is put right in place.</summary>
        Corrected,
        /// <summary>What was shown last has not happened after all, or was broken off at once.</summary>
        Withdrawn,
    }

    /// <summary>
    /// The damage of each hit on one fighter, read from the combo in their state rather than from events. Online, the last
    /// few frames can be played again with other inputs: reading the outcome keeps every number right, and never shows one twice.
    /// Read-only: nothing here goes back into the simulation.
    /// </summary>
    public sealed class DamageReader
    {
        /// <summary>A state that goes back on a hit this many frames after it was seen is a rollback, not the end of the combo.</summary>
        const int Undo = 10;

        readonly int[] _totals = new int[256];
        int _last, _from, _seen = int.MinValue / 2;

        /// <summary>Damage of the newest hit (of all the hits since the last picture, if there were several).</summary>
        public int Damage { get; private set; }
        /// <summary>The newest hit's place in the combo, from 1.</summary>
        public int Hit => _last;
        /// <summary>Damage of the whole combo so far.</summary>
        public int Total => _totals[_last];
        /// <summary>The newest hit began the combo.</summary>
        public bool First => _from == 0;

        public void Reset()
        {
            _last = _from = Damage = 0;
            _seen = int.MinValue / 2;
        }

        public TextChange Read(in FighterState victim, int frame)
        {
            int hits = victim.ComboHits, total = victim.ComboDamage;
            bool recent = frame - _seen <= Undo;
            if (hits == _last)
            {
                if (hits == 0 || total == _totals[hits]) return TextChange.None;
                if (!recent) return Start(0, hits, total, frame); // another combo of as many hits
                _totals[hits] = total;
                Damage = total - _totals[_from];
                return TextChange.Corrected;
            }
            if (hits > _last) return Start(_last, hits, total, frame);
            if (recent)
            {
                _last = hits;
                if (hits > 0) _totals[hits] = total;
                if (hits > _from) { Damage = total - _totals[_from]; return TextChange.Corrected; }
                _from = System.Math.Max(0, hits - 1);
                return TextChange.Withdrawn;
            }
            _last = 0;
            return hits == 0 ? TextChange.None : Start(0, hits, total, frame);
        }

        TextChange Start(int from, int hits, int total, int frame)
        {
            _totals[0] = 0;
            for (int i = from + 1; i <= hits; i++) _totals[i] = total;
            _from = from;
            _last = hits;
            _seen = frame;
            Damage = total - _totals[from];
            return TextChange.New;
        }
    }

    /// <summary>What a fighter began to do that is called out by name. Read from the state, like <see cref="DamageReader"/>.</summary>
    public sealed class ActionReader
    {
        public enum Call : byte { None, Special, Super, DriveImpact, DriveRush, ThrowEscape }

        /// <summary>A start that moves by no more than this is the same one, seen again after a rollback.</summary>
        const int Same = 8;
        /// <summary>An action given up within these frames never really happened.</summary>
        const int Early = 8;

        short _action = -1, _actionFrame;
        int _frame;
        int _free = int.MinValue / 2;   // the frame on which the reaction the fighter was last seen in ends
        bool _shown;

        public Call Kind { get; private set; }
        /// <summary>Row of the move that began, or -1.</summary>
        public int Move { get; private set; }
        /// <summary>It came out on the first frame after being hit, blocking or getting up.</summary>
        public bool Reversal { get; private set; }

        public void Reset()
        {
            _action = -1;
            _free = int.MinValue / 2;
            _shown = false;
            Kind = Call.None;
        }

        /// <param name="wasThrown">Whether this fighter is the one who gets out of a throw.</param>
        public TextChange Read(in FighterState f, CharacterTable table, int frame, bool wasThrown)
        {
            short lastAction = _action, lastActionFrame = _actionFrame;
            int lastFrame = _frame, free = _free;
            _action = f.Action;
            _actionFrame = f.ActionFrame;
            _frame = frame;
            if (f.ActionId.IsReaction() && f.ActionId != ActionId.ThrowTech && f.ActionId != ActionId.KO) _free = frame + f.Stun + f.Hitstop;
            if (f.Action == lastAction && (f.ActionFrame >= lastActionFrame || lastActionFrame - f.ActionFrame <= Same)) return TextChange.None;

            var kind = KindOf(f, table, wasThrown);
            if (kind == Call.None)
            {
                bool early = _shown && lastActionFrame <= Early;
                _shown = false;
                return early ? TextChange.Withdrawn : TextChange.None;
            }
            int start = frame - f.ActionFrame + 1;
            Kind = kind;
            Move = f.InMove ? f.MoveIndex : -1;
            Reversal = f.InMove && start <= free + 1 && lastFrame < start;
            _shown = true;
            return TextChange.New;
        }

        static Call KindOf(in FighterState f, CharacterTable table, bool wasThrown)
        {
            if (f.ActionId == ActionId.DriveRush) return Call.DriveRush;
            if (f.ActionId == ActionId.ThrowTech) return wasThrown ? Call.ThrowEscape : Call.None;
            if (!f.InMove || !table.IsMove(f.Action)) return Call.None;
            var m = table.MoveFor(f.Action);
            if (m.Id == "DI") return Call.DriveImpact;
            return m.Kind == MoveKind.Super ? Call.Super : m.Kind == MoveKind.Special ? Call.Special : Call.None;
        }
    }

    /// <summary>Whether the first hit of a combo was a counter, from what the victim was doing and from what the hit took off.</summary>
    public static class CounterReader
    {
        /// <param name="before">The victim as last seen before the hit.</param>
        public static HitResolver.CounterKind Read(in FighterState before, CharacterTable victim, in FighterState attacker, CharacterTable moves, int damage, in RulesConfig c)
        {
            var seen = HitResolver.CounterOf(before, victim);
            if (!attacker.InMove || !moves.IsMove(attacker.Action)) return seen; // a projectile, or the throw has its own rule
            bool plain = false, raised = false;
            foreach (var h in moves.MoveFor(attacker.Action).Hits)
            {
                plain |= damage == h.Damage;
                raised |= damage == h.Damage * c.CounterDamagePercent / 100;
            }
            if (plain == raised) return seen;
            // online, the victim can turn out to have been doing something else than the last picture showed
            return plain ? HitResolver.CounterKind.None : seen == HitResolver.CounterKind.None ? HitResolver.CounterKind.Counter : seen;
        }

        /// <summary>A throw that caught someone recovering, which will take off more.</summary>
        public static bool PunishThrow(in FighterState thrown, CharacterTable thrower, in RulesConfig c)
        {
            if (thrown.ActionId != ActionId.Thrown) return false;
            foreach (var m in thrower.Moves)
                if (m.Throw != null && thrown.PendingDamage == m.Throw.Damage * c.PunishCounterThrowDamagePercent / 100) return true;
            return false;
        }
    }

    /// <summary>
    /// Lets one big call at a time onto the screen: a stronger or newer one takes the place of the one before, a weaker one
    /// is dropped while a stronger one still stands.
    /// </summary>
    public sealed class CallOrder
    {
        public enum Rank : byte { None, Small, Special, Counter, Super, Round }

        public Rank Now { get; private set; }
        /// <summary>1 or 2: whose call it is, 0 for the round's.</summary>
        public int Player { get; private set; }

        public bool Take(Rank rank, int player)
        {
            if (rank < Now) return false;
            Now = rank;
            Player = player;
            return true;
        }

        public void Free() { Now = Rank.None; Player = 0; }
    }
}
