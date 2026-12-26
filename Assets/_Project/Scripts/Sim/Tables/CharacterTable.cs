using System;
using System.Collections.Generic;

namespace ConceptHaus.Fighting.Sim
{
    /// <summary>
    /// One character's baked moves and body boxes. Actions at or above <see cref="ActionId.FirstMove"/> index
    /// into <see cref="Moves"/>. Commands are pre-sorted by priority so input reading is a single pass.
    /// </summary>
    public sealed class CharacterTable
    {
        public readonly string Name;
        public readonly MoveDef[] Moves;
        public readonly Box StandHurtbox, CrouchHurtbox, AirHurtbox, JuggleHurtbox;
        public readonly uint Checksum;
        readonly short[] _commandOrder;

        public static readonly CharacterTable Empty = new CharacterTable("Empty", Array.Empty<MoveDef>(), DefaultBodies());

        public struct Bodies
        {
            public Box Stand, Crouch, Air, Juggle;
        }

        public static Bodies DefaultBodies() => new Bodies
        {
            Stand = new Box(Units.Cm(-35), Units.Cm(35), 0, Units.Cm(175)),
            Crouch = new Box(Units.Cm(-40), Units.Cm(40), 0, Units.Cm(110)),
            Air = new Box(Units.Cm(-30), Units.Cm(30), Units.Cm(20), Units.Cm(160)),
            Juggle = new Box(Units.Cm(-60), Units.Cm(60), Units.Cm(-10), Units.Cm(80)),
        };

        public CharacterTable(string name, MoveDef[] moves, Bodies bodies)
        {
            Name = name;
            Moves = moves;
            StandHurtbox = bodies.Stand;
            CrouchHurtbox = bodies.Crouch;
            AirHurtbox = bodies.Air;
            JuggleHurtbox = bodies.Juggle;

            var errors = new List<string>();
            foreach (var m in moves)
            {
                FrameData.DeriveStun(m);
                errors.AddRange(FrameData.Validate(m));
            }
            if (moves.Length > 255) errors.Add("at most 255 moves per character");
            if (errors.Count > 0) throw new ArgumentException($"{name} move data is invalid:\n" + string.Join("\n", errors));

            var order = new List<short>();
            for (short i = 0; i < moves.Length; i++) order.Add(i);
            // Stable sort by descending priority; ties keep authoring order.
            order.Sort((a, b) =>
            {
                int p = moves[b].Command.Priority.CompareTo(moves[a].Command.Priority);
                return p != 0 ? p : a.CompareTo(b);
            });
            _commandOrder = order.ToArray();
            Checksum = ComputeChecksum();
        }

        public int CommandCount => _commandOrder.Length;
        public int CommandAt(int i) => _commandOrder[i];

        public bool IsMove(short action) => action >= (short)ActionId.FirstMove && action - (short)ActionId.FirstMove < Moves.Length;
        public MoveDef MoveFor(short action) => Moves[action - (short)ActionId.FirstMove];
        public static short ActionFor(int moveIndex) => (short)((int)ActionId.FirstMove + moveIndex);

        public int IndexOf(string id)
        {
            for (int i = 0; i < Moves.Length; i++) if (Moves[i].Id == id) return i;
            return -1;
        }

        uint ComputeChecksum()
        {
            var h = StateHasher.Create();
            AddBox(ref h, StandHurtbox); AddBox(ref h, CrouchHurtbox); AddBox(ref h, AirHurtbox); AddBox(ref h, JuggleHurtbox);
            h.Add(Moves.Length);
            foreach (var m in Moves)
            {
                h.Add((byte)m.Kind); h.Add((byte)m.Posture); h.Add(m.IsLight);
                h.Add(m.Startup); h.Add(m.Active); h.Add(m.Recovery); h.Add(m.OnHit); h.Add(m.OnBlock);
                foreach (var x in m.Hits) AddHit(ref h, x);
                h.Add(m.HitsInSequence);
                foreach (var x in m.Hurtboxes) { h.Add(x.From); h.Add(x.To); AddBox(ref h, x.Box); }
                foreach (var x in m.Cancels) { h.Add(x.From); h.Add(x.To); h.Add((byte)x.Kinds); }
                foreach (var x in m.Invulnerable) { h.Add(x.From); h.Add(x.To); h.Add((byte)x.Kinds); }
                foreach (var x in m.Motion) { h.Add(x.From); h.Add(x.To); h.Add(x.VelX); h.Add(x.TakeOffVelY); }
                if (m.Projectile != null)
                {
                    var p = m.Projectile;
                    h.Add(p.SpawnFrame); h.Add(p.OffsetX); h.Add(p.OffsetY); h.Add(p.Speed); h.Add(p.Lifetime);
                    AddBox(ref h, p.Box); AddHit(ref h, p.Hit); h.Add(p.Hits); h.Add(p.HitInterval);
                    h.Add((byte)p.LastReaction);
                }
                if (m.Throw != null)
                {
                    AddBox(ref h, m.Throw.Range); h.Add(m.Throw.Back); h.Add(m.Throw.Damage); h.Add(m.Throw.HoldFrames);
                }
                var c = m.Command;
                h.Add((byte)c.Motion); h.Add((ushort)c.Buttons); h.Add(c.ButtonCount); h.Add((byte)c.Posture);
                h.Add(c.DriveCost); h.Add(c.RequireBack); h.Add(c.Priority);
                h.Add(c.SuperCost); h.Add(c.CriticalArt);
                h.Add(m.ArmorFrom); h.Add(m.ArmorTo); h.Add(m.ArmorHits);
            }
            return h.Value;
        }

        static void AddBox(ref StateHasher h, Box b) { h.Add(b.Left); h.Add(b.Right); h.Add(b.Bottom); h.Add(b.Top); }

        static void AddHit(ref StateHasher h, HitDef x)
        {
            h.Add(x.From); h.Add(x.To); AddBox(ref h, x.Box); h.Add(x.Damage); h.Add((byte)x.Height); h.Add((byte)x.Reaction);
            h.Add(x.Hitstun); h.Add(x.Blockstun); h.Add((byte)x.Strength); h.Add(x.Hitstop); h.Add(x.Pushback); h.Add(x.BlockPushback);
            h.Add(x.LaunchVelX); h.Add(x.LaunchVelY); h.Add(x.JuggleStart); h.Add(x.JuggleLimit); h.Add(x.JuggleIncrease);
            h.Add(x.StarterScaling); h.Add(x.ImmediateScaling);
            h.Add(x.DriveDamage); h.Add(x.MinDamagePercent); h.Add((byte)x.Effects);
        }
    }
}
