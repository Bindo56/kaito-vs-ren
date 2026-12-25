using System.Collections.Generic;
using ConceptHaus.Fighting.Sim;

namespace ConceptHaus.Fighting.AI
{
    /// <summary>What the CPU knows about one move, read from the same frame data the sim runs on.</summary>
    public sealed class MoveInfo
    {
        public string Id;
        public int Index;
        public MoveDef Def;
        /// <summary>How far in front of the attacker's position the first hit reaches, travel included.</summary>
        public int Reach;
        public int Startup;
        public int OnBlock;
        public bool Projectile;
        public bool AntiAir;
        public bool HitsLow;
        /// <summary>The hitbox is low enough to touch a crouching opponent.</summary>
        public bool HitsCrouchers;
        public int Damage;
        /// <summary>A normal that a special can follow on contact.</summary>
        public bool Cancelable;
        public bool Airborne;
        public int DriveCost;
        public int SuperCost;
    }

    /// <summary>
    /// A character's moves as the CPU sees them: reach, startup, safety and how to input each one,
    /// plus the anti-air, fireball and poke choices derived from them.
    /// </summary>
    public sealed class ActionLibrary
    {
        readonly Dictionary<string, MoveInfo> _byId = new Dictionary<string, MoveInfo>();
        readonly MoveInfo[] _byRow;
        readonly List<MoveInfo> _pokes = new List<MoveInfo>();

        public CharacterTable Table { get; }
        public IReadOnlyList<MoveInfo> Pokes => _pokes;
        public MoveInfo AntiAir { get; }
        public MoveInfo Fireball { get; }
        public MoveInfo Throw { get; }
        public MoveInfo DriveImpact { get; }
        public MoveInfo Sweep { get; }
        /// <summary>The crouching heavy punch both fighters swat jumps with.</summary>
        public MoveInfo AntiAirNormal { get; }
        public MoveInfo OverdriveReversal { get; }
        public MoveInfo OverdriveFireball { get; }
        public MoveInfo JumpAttack { get; }
        public MoveInfo LightSuper { get; }
        public MoveInfo BigSuper { get; }
        public IReadOnlyList<ComboRoute> Routes { get; }
        /// <summary>The opponent's standing hurtbox depth towards us, added to every reach check.</summary>
        public int BodyFront { get; }

        /// <summary>Drive spent by a Drive Rush cancel.</summary>
        public int CancelDriveRushCost { get; }

        public ActionLibrary(CharacterTable table, in RulesConfig rules)
        {
            Table = table;
            CancelDriveRushCost = rules.CancelDriveRushCost;
            BodyFront = table.StandHurtbox.Right;
            _byRow = new MoveInfo[table.Moves.Length];
            for (int i = 0; i < table.Moves.Length; i++)
            {
                var m = table.Moves[i];
                var info = new MoveInfo
                {
                    Id = m.Id,
                    Index = i,
                    Def = m,
                    Startup = m.Startup,
                    OnBlock = m.OnBlock,
                    Projectile = m.Projectile != null,
                    Airborne = m.Posture == Posture.Airborne,
                    DriveCost = m.Command.DriveCost,
                    SuperCost = m.Command.SuperCost,
                    Reach = ReachOf(m),
                    HitsLow = m.Hits.Length > 0 && m.Hits[0].Height == HitHeight.Low,
                    HitsCrouchers = m.Projectile != null || (m.Hits.Length > 0 && m.Hits[0].Box.Bottom < table.CrouchHurtbox.Top),
                    Damage = DamageOf(m),
                };
                for (int k = 0; k < m.Cancels.Length; k++) info.Cancelable |= (m.Cancels[k].Kinds & CancelKinds.Special) != 0;
                for (int k = 0; k < m.Invulnerable.Length; k++)
                    if ((m.Invulnerable[k].Kinds & (Invulnerability.AirAttacks | Invulnerability.Strike)) != 0 && m.Invulnerable[k].From <= 1)
                        info.AntiAir = m.Command.Motion == Motion.DragonPunch;
                _byId[m.Id] = info;
                _byRow[i] = info;
                if (m.Kind == MoveKind.Normal && !info.Airborne && m.Hits.Length > 0) _pokes.Add(info);
            }
            _pokes.Sort((a, b) => a.Reach.CompareTo(b.Reach));

            AntiAir = Find("623HP") ?? Find("623MP") ?? Find("623LP");
            if (AntiAir != null && !AntiAir.AntiAir) AntiAir = null;
            Fireball = Find("236LP");
            if (Fireball != null && !Fireball.Projectile) Fireball = null;
            Throw = Find("Throw");
            DriveImpact = Find("DI");
            Sweep = Find("2HK");
            AntiAirNormal = Find("2HP");
            OverdriveReversal = Find("623PP");
            OverdriveFireball = Find("236PP");
            JumpAttack = Find("j.HK");
            LightSuper = Find("SA1");
            BigSuper = Find("SA3");
            Routes = ComboRoutes.For(table.Name, this);
        }

        public MoveInfo Find(string id) => id != null && _byId.TryGetValue(id, out var m) ? m : null;

        public MoveInfo ByRow(int row) => _byRow[row];

        /// <summary>The fastest poke that reaches <paramref name="distance"/>, or null.</summary>
        public MoveInfo PokeFor(int distance, int maxStartup = int.MaxValue)
        {
            MoveInfo best = null;
            for (int i = 0; i < _pokes.Count; i++)
            {
                var p = _pokes[i];
                if (p.Reach + BodyFront < distance || p.Startup > maxStartup) continue;
                if (best == null || p.Startup < best.Startup || (p.Startup == best.Startup && p.OnBlock > best.OnBlock)) best = p;
            }
            return best;
        }

        public bool Reaches(MoveInfo m, int distance) => m != null && (m.Projectile || m.Reach + BodyFront >= distance);

        static int DamageOf(MoveDef m)
        {
            if (m.Throw != null) return m.Throw.Damage;
            if (m.Projectile != null) return m.Projectile.Hit.Damage * m.Projectile.Hits;
            int sum = 0;
            for (int i = 0; i < m.Hits.Length; i++) sum += m.Hits[i].Damage;
            return sum;
        }

        static int ReachOf(MoveDef m)
        {
            if (m.Hits.Length == 0)
            {
                if (m.Throw != null) return m.Throw.Range.Right;
                return 0;
            }
            int reach = int.MinValue;
            for (int i = 0; i < m.Hits.Length; i++)
                if (m.Hits[i].Box.Right > reach) reach = m.Hits[i].Box.Right;

            // Forward travel during startup carries the hitbox further.
            int travel = 0;
            for (int f = 1; f <= m.Startup; f++)
                for (int k = 0; k < m.Motion.Length; k++)
                    if (f >= m.Motion[k].From && f <= m.Motion[k].To) travel += m.Motion[k].VelX;
            return reach + travel;
        }
    }
}
