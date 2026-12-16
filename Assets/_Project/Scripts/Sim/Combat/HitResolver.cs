namespace ConceptHaus.Fighting.Sim
{
    /// <summary>
    /// Gathers every contact for both fighters, decides each outcome from the state at the moment of
    /// contact, then applies them all. Neither player wins a tie by being processed first, and trades
    /// happen naturally. Rules: strike beats throw on the same frame, both throwing is a tech, blocking
    /// is decided by holding away from the attacker's position (so cross-ups work), airborne victims can
    /// only be hit while their juggle counter allows it.
    /// </summary>
    public static class HitResolver
    {
        enum ContactKind : byte { None, Strike, Throw }

        struct Contact
        {
            public ContactKind Kind;
            public sbyte Hit;           // strike: index into the move's hits
            public sbyte Projectile;    // projectile slot hitting the victim, or -1
            public int X, Y;            // contact point
            public int ProjectileX, ProjectileY;
        }

        public enum CounterKind : byte { None, Counter, PunishCounter }

        public static void Run(ref GameState s, SimData data, SimEvents events)
        {
            var c = data.Rules.Config;
            var fromP1 = Gather(ref s, 0, data);
            var fromP2 = Gather(ref s, 1, data);

            bool p1StruckP2 = fromP1.Kind == ContactKind.Strike || fromP1.Projectile >= 0;
            bool p2StruckP1 = fromP2.Kind == ContactKind.Strike || fromP2.Projectile >= 0;

            // Throws: both throwing at once is a tech; a thrower struck on the same frame loses the throw.
            if (fromP1.Kind == ContactKind.Throw && fromP2.Kind == ContactKind.Throw)
            {
                Throws.Tech(ref s.P1, ref s.P2, s.Frame, data.Rules, events);
                fromP1.Kind = fromP2.Kind = ContactKind.None;
            }
            if (fromP1.Kind == ContactKind.Throw && p2StruckP1) fromP1.Kind = ContactKind.None;
            if (fromP2.Kind == ContactKind.Throw && p1StruckP2) fromP2.Kind = ContactKind.None;

            // Decide everything from the state at contact, then apply.
            var snapP1 = s.P1;
            var snapP2 = s.P2;
            Apply(ref s, 0, fromP1, snapP1, snapP2, data, events);
            Apply(ref s, 1, fromP2, snapP2, snapP1, data, events);
        }

        static Contact Gather(ref GameState s, int attacker, SimData data)
        {
            var contact = new Contact { Projectile = -1 };
            ref var a = ref GameState.Fighter(ref s, attacker);
            ref var v = ref GameState.Fighter(ref s, 1 - attacker);
            var ta = data.Character(attacker);
            var tv = data.Character(1 - attacker);
            var c = data.Rules.Config;

            var hurt = new BoxList();
            Boxes.Hurtboxes(v, tv, ref hurt);
            var invuln = Boxes.Invulnerable(v, tv, c);

            if (a.InMove && ta.IsMove(a.Action) && a.Hitstop == 0)
            {
                var m = ta.MoveFor(a.Action);
                bool strikeInvuln = (invuln & Invulnerability.Strike) != 0 ||
                                    (a.Airborne && (invuln & Invulnerability.AirAttacks) != 0);
                if (!strikeInvuln && hurt.Count > 0)
                {
                    for (int i = 0; i < m.Hits.Length; i++)
                    {
                        var h = m.Hits[i];
                        if (a.ActionFrame < h.From || a.ActionFrame > h.To || (a.HitsLanded & (1 << i)) != 0) continue;
                        var box = Boxes.ToWorld(h.Box, a.X, a.Y, a.Facing);
                        if (!hurt.FirstOverlap(box, out contact.X, out contact.Y)) continue;
                        if (v.ActionId == ActionId.AirHit && v.Juggle > h.JuggleLimit) continue; // passes through
                        contact.Kind = ContactKind.Strike;
                        contact.Hit = (sbyte)i;
                        break;
                    }
                }

                if (m.Kind == MoveKind.Throw && m.Throw != null && a.Move == MoveFlags.None &&
                    a.ActionFrame >= m.Startup && a.ActionFrame < m.Startup + m.Active &&
                    Boxes.Throwable(v, tv, c))
                {
                    var range = Boxes.ToWorld(m.Throw.Range, a.X, a.Y, a.Facing);
                    if (range.Overlaps(Positioning.Pushbox(v, c)))
                    {
                        contact.Kind = ContactKind.Throw;
                        contact.X = v.X;
                        contact.Y = v.Y + Units.Cm(100);
                    }
                }
            }

            if ((invuln & Invulnerability.Projectile) == 0 && hurt.Count > 0)
            {
                for (int i = 0; i < ProjectileSet.Capacity; i++)
                {
                    ref var p = ref ProjectileSet.At(ref s.Projectiles, i);
                    if (!p.Active || p.Owner != attacker || p.Cooldown > 0) continue;
                    var def = Projectiles.Def(p, data);
                    if (v.ActionId == ActionId.AirHit && v.Juggle > def.Hit.JuggleLimit) continue;
                    if (!hurt.FirstOverlap(Projectiles.WorldBox(p, data), out contact.ProjectileX, out contact.ProjectileY)) continue;
                    contact.Projectile = (sbyte)i;
                    break;
                }
            }
            return contact;
        }

        static void Apply(ref GameState s, int attacker, Contact contact, in FighterState snapA, in FighterState snapV,
            SimData data, SimEvents events)
        {
            ref var a = ref GameState.Fighter(ref s, attacker);
            ref var v = ref GameState.Fighter(ref s, 1 - attacker);
            var ta = data.Character(attacker);
            var tv = data.Character(1 - attacker);

            if (contact.Kind == ContactKind.Throw)
            {
                var m = ta.MoveFor(a.Action);
                Throws.Connect(ref a, ref v, m.Throw, CounterOf(snapV, tv) == CounterKind.PunishCounter,
                    attacker, s.Frame, data.Rules, events);
                return;
            }

            if (contact.Kind == ContactKind.Strike)
            {
                var h = ta.MoveFor(snapA.Action).Hits[contact.Hit];
                a.HitsLanded |= (byte)(1 << contact.Hit);
                Strike(ref a, ref v, h, snapA.X, false, snapV, tv, attacker, contact.X, contact.Y, s.Frame, data, events);
            }

            if (contact.Projectile >= 0)
            {
                ref var p = ref ProjectileSet.At(ref s.Projectiles, contact.Projectile);
                var def = Projectiles.Def(p, data);
                int fromX = p.X - p.Facing * Units.Cm(100); // projectiles push away along their flight direction
                Strike(ref a, ref v, def.Hit, fromX, true, snapV, tv, attacker, contact.ProjectileX, contact.ProjectileY, s.Frame, data, events);
                p.Cooldown = def.HitInterval;
                if (--p.HitsLeft == 0) p.Active = false;
            }
        }

        /// <summary>Counter type from the victim's own move at the moment of contact.</summary>
        public static CounterKind CounterOf(in FighterState v, CharacterTable t)
        {
            if (!v.InMove || !t.IsMove(v.Action)) return CounterKind.None;
            return t.MoveFor(v.Action).InStartupOrActive(v.ActionFrame) ? CounterKind.Counter : CounterKind.PunishCounter;
        }

        /// <summary>Holding away from the attacker, able to block, and at the right height.</summary>
        public static bool Blocks(in FighterState v, int attackerX, HitHeight height)
        {
            if (v.Airborne) return false;
            if (!v.ActionId.IsNeutral() && !v.ActionId.IsBlockstun()) return false;

            int away = Units.Sign(v.X - attackerX);
            if (away == 0) away = -v.Facing;
            var input = v.Input.Get(0);
            bool holdingAway = away > 0 ? input.Has(InputBits.Right) : input.Has(InputBits.Left);
            if (!holdingAway) return false;

            bool crouching = input.Has(InputBits.Down);
            switch (height)
            {
                case HitHeight.Low: return crouching;
                case HitHeight.High:
                case HitHeight.Overhead: return !crouching;
                default: return true;
            }
        }

        static void Strike(ref FighterState a, ref FighterState v, in HitDef h, int attackerX, bool projectile,
            in FighterState snapV, CharacterTable tv, int attacker, int x, int y, int frame, SimData data, SimEvents events)
        {
            var c = data.Rules.Config;
            int away = Units.Sign(snapV.X - attackerX);
            if (away == 0) away = -snapV.Facing;

            if (Blocks(snapV, attackerX, h.Height))
            {
                bool crouch = v.Input.Held(InputBits.Down);
                v.Start(crouch ? ActionId.CrouchBlockstun : ActionId.Blockstun);
                v.Stun = h.Blockstun;
                v.Pushback = h.BlockPushback;
                v.PushDir = (sbyte)away;
                v.VelX = 0;
                v.Hitstop = h.Hitstop;
                if (!projectile)
                {
                    a.Hitstop = (byte)Units.Max(a.Hitstop, h.Hitstop);
                    a.Move |= MoveFlags.Contact | MoveFlags.Blocked;
                }
                events.Add(SimEventType.Block, attacker, frame, 0, x, y);
                return;
            }

            var counter = CounterOf(snapV, tv);
            int percent = Scaling.Percent(v.ComboHits, v.ComboScaling);
            int damage = Scaling.Apply(h.Damage, percent);
            if (counter != CounterKind.None && v.ComboHits == 0) damage = damage * c.CounterDamagePercent / 100;
            if (v.ComboHits == 0) v.ComboScaling = h.StarterScaling;
            v.ComboScaling = (byte)Units.Min(255, v.ComboScaling + h.ImmediateScaling);
            v.ComboHits = (byte)Units.Min(255, v.ComboHits + 1);
            v.ComboDamage += damage;
            v.Health -= damage;
            if (v.Health < 0) v.Health = 0;

            bool wasJuggled = snapV.ActionId == ActionId.AirHit;
            bool crouching = Boxes.IsCrouching(snapV, tv) || (snapV.ActionId.IsNeutral() && snapV.Input.Held(InputBits.Down));
            v.Move = MoveFlags.None;
            v.HitsLanded = 0;
            v.Pushback = 0;

            if (v.Health <= 0 || snapV.Airborne || h.Reaction == HitReaction.Launch)
            {
                // Into the air: juggle (or the KO fall).
                v.Start(v.Health <= 0 ? ActionId.KO : ActionId.AirHit);
                v.Flags |= FighterFlags.Airborne;
                if (v.Y <= 0) v.Y = 1;
                v.VelX = away * (h.LaunchVelX != 0 ? h.LaunchVelX : Units.Cm(2));
                v.VelY = h.LaunchVelY != 0 ? h.LaunchVelY : Units.Cm(4);
                if (h.Reaction != HitReaction.Stun || v.Health <= 0) v.Flags |= FighterFlags.KnockdownOnLanding;
                // Air resets start at 1 so normals (limit 0) cannot juggle them; launchers use their own start.
                int juggle = wasJuggled ? v.Juggle + h.JuggleIncrease
                           : h.Reaction == HitReaction.Launch ? h.JuggleStart : Units.Max(1, h.JuggleStart);
                v.Juggle = (byte)Units.Min(255, juggle);
            }
            else if (h.Reaction == HitReaction.Knockdown)
            {
                v.Start(ActionId.Knockdown);
                v.Stun = (short)c.KnockdownFrames;
                v.VelX = 0;
                events.Add(SimEventType.Knockdown, 1 - attacker, frame);
            }
            else
            {
                v.Start(crouching ? ActionId.CrouchHitstun : ActionId.Hitstun);
                int bonus = counter == CounterKind.Counter ? c.CounterHitstunBonus
                          : counter == CounterKind.PunishCounter ? c.PunishCounterHitstunBonus : 0;
                v.Stun = (short)(h.Hitstun + bonus);
                v.VelX = 0;
                v.Pushback = h.Pushback;
                v.PushDir = (sbyte)away;
            }

            v.Hitstop = h.Hitstop;
            if (!projectile)
            {
                a.Hitstop = (byte)Units.Max(a.Hitstop, h.Hitstop);
                a.Move |= MoveFlags.Contact | MoveFlags.Hit;
            }
            events.Add(SimEventType.Hit, attacker, frame, damage, x, y);
        }
    }
}
