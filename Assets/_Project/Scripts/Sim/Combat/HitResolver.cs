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
                    // Blocked, parried and armored hits keep to their own frames.
                    bool sequence = m.HitsInSequence && (a.Move & MoveFlags.Blocked) == 0;
                    int following = sequence && a.HitsLanded != 0 ? BitCount(a.HitsLanded) : -1;
                    for (int i = Units.Max(0, following); i < m.Hits.Length; i++)
                    {
                        var h = m.Hits[i];
                        if (following >= 0 && i != following) break;
                        int until = following >= 0 ? m.LastSequenceFrame : h.To;
                        if (a.ActionFrame < h.From || a.ActionFrame > until || (a.HitsLanded & (1 << i)) != 0) continue;
                        var box = Boxes.ToWorld(h.Box, a.X, a.Y, a.Facing);
                        if (!hurt.FirstOverlap(box, out contact.X, out contact.Y)) continue;
                        if (v.ActionId == ActionId.AirHit && v.Juggle > h.JuggleLimit) continue; // passes through
                        contact.Kind = ContactKind.Strike;
                        contact.Hit = (sbyte)(sequence && following < 0 && LandsCleanly(v, tv, a.X, h) ? 0 : i);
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
                var m = ta.MoveFor(snapA.Action);
                a.HitsLanded |= (byte)(1 << contact.Hit);
                var info = new StrikeInfo
                {
                    Kind = m.Kind, AttackerX = snapA.X, X = contact.X, Y = contact.Y,
                    PriorHits = BitCount(snapA.HitsLanded),
                    Carries = m.HitsInSequence && contact.Hit < m.Hits.Length - 1,
                    Row = snapA.MoveIndex, Critical = m.Command.CriticalArt,
                };
                Strike(ref a, ref v, ref s.Slow, m.Hits[contact.Hit], info, snapA, snapV, tv, attacker, s.Frame, data, events);
            }

            if (contact.Projectile >= 0)
            {
                ref var p = ref ProjectileSet.At(ref s.Projectiles, contact.Projectile);
                var def = Projectiles.Def(p, data);
                var info = new StrikeInfo
                {
                    Kind = ta.Moves[p.Move].Kind,
                    Projectile = true,
                    AttackerX = p.X - p.Facing * Units.Cm(100), // projectiles push away along their flight direction
                    X = contact.ProjectileX,
                    Y = contact.ProjectileY,
                    PriorHits = def.Hits - p.HitsLeft,
                    Finishes = ta.Moves[p.Move].Kind == MoveKind.Super && p.HitsLeft == 1,
                    Row = p.Move, Critical = ta.Moves[p.Move].Command.CriticalArt,
                };
                Strike(ref a, ref v, ref s.Slow, def.HitWith(p.HitsLeft), info, snapA, snapV, tv, attacker, s.Frame, data, events);
                p.Cooldown = def.HitInterval;
                if (--p.HitsLeft == 0) p.Active = false;
            }
        }

        struct StrikeInfo
        {
            public MoveKind Kind;
            public bool Projectile;
            public int AttackerX;
            public int X, Y;        // contact point
            /// <summary>Hits of the same move or projectile that already connected.</summary>
            public int PriorHits;
            /// <summary>More of the sequence follows: a victim in the air goes the attack's way, even from right overhead.</summary>
            public bool Carries;
            /// <summary>The last hit of a super's ball: the clean one stops both fighters, like that of any super.</summary>
            public bool Finishes;
            /// <summary>The move this hit comes from.</summary>
            public int Row;
            public bool Critical;
        }

        static int BitCount(byte bits)
        {
            int n = 0;
            for (; bits != 0; bits &= (byte)(bits - 1)) n++;
            return n;
        }

        /// <summary>
        /// Counter type from the victim's own action at the moment of contact: startup and active frames are
        /// a Counter, recovery and anything Drive Parry a Punish Counter.
        /// </summary>
        public static CounterKind CounterOf(in FighterState v, CharacterTable t)
        {
            if (v.ActionId == ActionId.Parry || v.ActionId == ActionId.ParryRecovery) return CounterKind.PunishCounter;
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

        /// <summary>Drive Parry stops everything except a crumpling hit (Drive Impact).</summary>
        static bool Parries(in FighterState v, in HitDef h) =>
            v.ActionId == ActionId.Parry && (h.Effects & HitEffects.Crumple) == 0;

        static bool Armors(in FighterState v, CharacterTable t) =>
            v.InMove && t.IsMove(v.Action) && t.MoveFor(v.Action).ArmoredAt(v.ActionFrame, v.ArmorUsed);

        static bool LandsCleanly(in FighterState v, CharacterTable t, int attackerX, in HitDef h) =>
            !Parries(v, h) && !Armors(v, t) && !Blocks(v, attackerX, h.Height);

        /// <summary>Whether a fighter pushed in direction <paramref name="away"/> is close to that wall.</summary>
        public static bool NearWall(int x, int away, in RulesConfig c)
        {
            int toWall = away > 0 ? c.StageHalfWidth - x : x + c.StageHalfWidth;
            return toWall <= c.StandPushHalfWidth + c.WallSplatDistance;
        }

        static void Strike(ref FighterState a, ref FighterState v, ref SlowMotion slow, in HitDef h, in StrikeInfo info,
            in FighterState snapA, in FighterState snapV, CharacterTable tv, int attacker, int frame, SimData data, SimEvents events)
        {
            var c = data.Rules.Config;
            int victim = 1 - attacker;
            int away = Units.Sign(snapV.X - info.AttackerX);
            if (away == 0) away = -snapV.Facing;
            bool super = info.Kind == MoveKind.Super;
            bool driveRushNormal = !info.Projectile && (snapA.Flags & FighterFlags.DriveRushBonus) != 0;

            // Drive Parry: strikes and projectiles are stopped outright, except Drive Impact, which crumples it.
            if (Parries(snapV, h))
            {
                v.Flags |= FighterFlags.Parried;
                Gauges.GainDrive(ref v, c.ParryDriveGain, c);
                v.Pushback = h.BlockPushback;
                v.PushDir = (sbyte)away;
                Freeze(ref a, ref v, HitPause.Blocked(h, c), false, info, c, MoveFlags.Blocked);
                events.Add(SimEventType.Parry, victim, frame, 0, info.X, info.Y);
                return;
            }

            // Super armor: the hit lands (damage, never a KO) but causes no reaction.
            if (Armors(snapV, tv))
            {
                v.ArmorUsed++;
                v.Health = Units.Max(1, v.Health - h.Damage);
                Freeze(ref a, ref v, HitPause.Clean(h, c), false, info, c, MoveFlags.Blocked);
                events.Add(SimEventType.Armor, victim, frame, h.Damage, info.X, info.Y);
                return;
            }

            if (Blocks(snapV, info.AttackerX, h.Height))
            {
                bool crouch = v.Input.Held(InputBits.Down);
                v.Start(crouch ? ActionId.CrouchBlockstun : ActionId.Blockstun);
                int bonus = (snapV.Burnout ? c.BurnoutBlockstunBonus : 0) + (driveRushNormal ? c.DriveRushStunBonus : 0);
                v.Stun = (short)(h.Blockstun + bonus);
                v.Pushback = h.BlockPushback;
                v.PushDir = (sbyte)away;
                v.HitZone = HitZones.At(info.Y - snapV.Y);
                v.HitHeavy = HitZones.IsHeavy(h);
                v.VelX = 0;

                int chipPercent = super ? c.SuperChipPercent
                                : info.Kind == MoveKind.Special && snapV.Burnout ? c.BurnoutChipPercent : 0;
                int chip = h.Damage * chipPercent / 100;
                v.Health = Units.Max(0, v.Health - chip);
                Gauges.LoseDrive(ref v, h.DriveDamage > 0 ? h.DriveDamage : h.Damage * c.BlockDriveDamagePercent / 100,
                    victim, frame, c, events);
                Gauges.GainDrive(ref a, h.Damage * c.DriveGainOnBlockPercent / 100, c);
                if (!super) Gauges.GainSuper(ref a, h.Damage * c.SuperGainOnBlockPercent / 100, c);
                events.Add(SimEventType.Block, attacker, frame, chip, info.X, info.Y);

                bool stands = true;
                if (v.Health <= 0)
                {
                    KnockOut(ref v, away);
                    stands = false;
                }
                else if ((h.Effects & HitEffects.BurnoutStun) != 0 && snapV.Burnout && NearWall(snapV.X, away, c))
                {
                    v.Start(ActionId.Crumple);
                    v.Stun = (short)c.BurnoutStunFrames;
                    v.Pushback = 0;
                    stands = false;
                    events.Add(SimEventType.Crumple, victim, frame);
                }
                Freeze(ref a, ref v, HitPause.Blocked(h, c), stands, info, c, MoveFlags.Blocked);
                if (v.Health <= 0) SlowDown(ref slow, ref v, snapV, h, info, counter: false, far: false, attacker, c);
                return;
            }

            var counter = CounterOf(snapV, tv);
            bool firstHit = v.ComboHits == 0;

            // A Drive Rush used mid-combo scales the rest of it.
            if (!info.Projectile && (snapA.Flags & FighterFlags.DriveRushScaling) != 0)
            {
                if (!firstHit) v.ComboMultiplier = (byte)(v.Multiplier * c.DriveRushScalingPercent / 100);
                a.Flags &= ~FighterFlags.DriveRushScaling;
            }

            // A super's own hits all scale like its first, so its damage holds up as a combo ender.
            int scaledHits = super ? Units.Max(0, v.ComboHits - info.PriorHits) : v.ComboHits;
            int percent = Scaling.Percent(scaledHits, v.ComboScaling);
            int damage = Scaling.Apply(h.Damage, percent) * v.Multiplier / 100;
            if (counter != CounterKind.None && firstHit) damage = damage * c.CounterDamagePercent / 100;
            if (h.MinDamagePercent > 0) damage = Units.Max(damage, h.Damage * h.MinDamagePercent / 100);
            if (firstHit) v.ComboScaling = h.StarterScaling;
            v.ComboScaling = (byte)Units.Min(255, v.ComboScaling + h.ImmediateScaling);
            v.ComboHits = (byte)Units.Min(255, v.ComboHits + 1);
            v.ComboDamage += damage;
            v.Health = Units.Max(0, v.Health - damage);

            if (counter == CounterKind.PunishCounter && firstHit) Gauges.LoseDrive(ref v, c.PunishCounterDriveDrain, victim, frame, c, events);
            Gauges.GainDrive(ref a, damage * c.DriveGainOnHitPercent / 100, c);
            if (!super) Gauges.GainSuper(ref a, damage * c.SuperGainOnHitPercent / 100, c);
            Gauges.GainSuper(ref v, damage * c.SuperGainWhenHitPercent / 100, c);

            bool wasJuggled = snapV.ActionId == ActionId.AirHit;
            bool grounded = !snapV.Airborne && !snapV.ActionId.IsJuggleable();
            bool crouching = Boxes.IsCrouching(snapV, tv) || (snapV.ActionId.IsNeutral() && snapV.Input.Held(InputBits.Down));
            v.Move = MoveFlags.None;
            v.HitsLanded = 0;
            v.Pushback = 0;
            v.Stun = 0;
            v.HitZone = HitZones.At(info.Y - snapV.Y);
            // a juggled body lies across a low box, so its height says nothing about the legs
            if (snapV.ActionId == ActionId.AirHit && v.HitZone == HitZone.Leg) v.HitZone = HitZone.Body;
            v.HitHeavy = HitZones.IsHeavy(h);

            if (v.Health > 0 && grounded && (h.Effects & HitEffects.Crumple) != 0 &&
                (counter == CounterKind.PunishCounter || snapA.ArmorUsed > 0))
            {
                v.Start(ActionId.Crumple);
                v.Stun = (short)c.CrumpleFrames;
                v.VelX = 0;
                events.Add(SimEventType.Crumple, victim, frame);
            }
            else if (v.Health > 0 && grounded && (h.Effects & HitEffects.WallSplat) != 0 && NearWall(snapV.X, away, c))
            {
                v.Start(ActionId.WallSplat);
                v.Stun = (short)c.WallSplatFrames;
                v.Pushback = Units.Max(0, c.WallSplatRoom - Units.Abs(v.X - a.X)); // the wall hands it on to the attacker
                v.PushDir = (sbyte)away;
                v.Flags |= FighterFlags.Airborne;
                v.Y = Units.Max(v.Y, Units.Cm(20));
                v.VelX = 0;
                v.VelY = 0;
                v.Juggle = 0;
                events.Add(SimEventType.WallSplat, victim, frame);
            }
            else if (v.Health <= 0 || !grounded || h.Reaction == HitReaction.Launch)
            {
                // Into the air: juggle (or the KO fall).
                v.Start(v.Health <= 0 ? ActionId.KO : ActionId.AirHit);
                v.Flags |= FighterFlags.Airborne;
                if (v.Y <= 0) v.Y = 1;
                v.VelX = (info.Carries ? snapA.Facing : away) * (h.LaunchVelX != 0 ? h.LaunchVelX : Units.Cm(2));
                v.VelY = h.LaunchVelY != 0 ? h.LaunchVelY : Units.Cm(4);
                if (h.Reaction != HitReaction.Stun || v.Health <= 0) v.Flags |= FighterFlags.KnockdownOnLanding;
                // Air resets start at 1 so normals (limit 0) cannot juggle them; launchers, and the first hit on
                // a crumpled or wall-splatted victim, use the hit's own start.
                int juggle = wasJuggled ? v.Juggle + h.JuggleIncrease
                           : h.Reaction == HitReaction.Launch || snapV.ActionId.IsJuggleable() ? h.JuggleStart
                           : Units.Max(1, h.JuggleStart);
                v.Juggle = (byte)Units.Min(255, juggle);
            }
            else if (h.Reaction == HitReaction.Knockdown)
            {
                v.Start(ActionId.Knockdown);
                v.Stun = (short)c.KnockdownFrames;
                v.VelX = 0;
                events.Add(SimEventType.Knockdown, victim, frame);
            }
            else
            {
                v.Start(crouching ? ActionId.CrouchHitstun : ActionId.Hitstun);
                int bonus = counter == CounterKind.Counter ? c.CounterHitstunBonus
                          : counter == CounterKind.PunishCounter ? c.PunishCounterHitstunBonus : 0;
                if (driveRushNormal) bonus += c.DriveRushStunBonus;
                v.Stun = (short)(h.Hitstun + bonus);
                v.VelX = 0;
                v.Pushback = h.Pushback;
                v.PushDir = (sbyte)away;
            }

            Freeze(ref a, ref v, HitPause.Clean(h, c), v.ActionId == ActionId.Hitstun || v.ActionId == ActionId.CrouchHitstun, info, c, MoveFlags.Hit);
            events.Add(SimEventType.Hit, attacker, frame, damage, info.X, info.Y);
            SlowDown(ref slow, ref v, snapV, h, info, counter != CounterKind.None && firstHit,
                info.Projectile && Units.Abs(snapV.X - snapA.X) > c.SlowFarDistance, attacker, c);
        }

        /// <summary>
        /// Slow motion for the hits that deserve it: a heavy that begins a combo, the first of a special in a combo, a Drive Impact that crumples, splats or
        /// counters, the first and the last of a super, and the one that ends the round.
        /// </summary>
        static void SlowDown(ref SlowMotion slow, ref FighterState v, in FighterState snapV, in HitDef h, in StrikeInfo info, bool counter, bool far, int attacker, in RulesConfig c)
        {
            if (snapV.Health <= 0) return; // the round is over already
            if (v.Health <= 0) slow.Begin(SlowKind.RoundEnd, attacker, info.Row, c.SlowRoundEndPercent, c.SlowRoundEndFrames, c.SlowEaseFrames);
            else if (info.Kind == MoveKind.Super)
            {
                bool last = h.Strength == HitStrength.SuperLast;
                if (last && info.Critical) slow.Begin(SlowKind.CriticalLast, attacker, info.Row, c.SlowCriticalLastPercent, c.SlowCriticalLastFrames, c.SlowEaseFrames);
                else if (last) slow.Begin(SlowKind.SuperLast, attacker, info.Row, c.SlowSuperLastPercent, c.SlowSuperLastFrames, c.SlowEaseFrames);
                else if (info.PriorHits == 0) slow.Begin(SlowKind.SuperFirst, attacker, info.Row, c.SlowSuperFirstPercent, c.SlowSuperFirstFrames, c.SlowEaseFrames);
            }
            else if (h.Strength == HitStrength.DriveImpact)
            {
                if (counter || v.ActionId == ActionId.Crumple || v.ActionId == ActionId.WallSplat)
                    slow.Begin(SlowKind.DriveImpact, attacker, info.Row, c.SlowDriveImpactPercent, c.SlowDriveImpactFrames, c.SlowEaseFrames);
            }
            else if (info.Kind == MoveKind.Normal && h.Strength == HitStrength.Heavy)
            {
                if (v.ComboHits <= 1) slow.Begin(SlowKind.Heavy, attacker, info.Row, c.SlowHeavyPercent, c.SlowHeavyFrames, c.SlowEaseFrames);
            }
            else if (info.Kind == MoveKind.Special && !v.ComboSlowed)
            {
                v.ComboSlowed = true;
                if (far) slow.Begin(SlowKind.SpecialFar, attacker, info.Row, c.SlowSpecialFarPercent, c.SlowSpecialFarFrames, c.SlowEaseFrames);
                else slow.Begin(SlowKind.Special, attacker, info.Row, c.SlowSpecialPercent, c.SlowSpecialFrames, c.SlowEaseFrames);
            }
        }

        /// <summary>
        /// Stops both fighters where they touch. A ball leaves its thrower moving for as long as the victim's stun can
        /// pay for it (<paramref name="takesStun"/>), except for the blow that ends the round.
        /// </summary>
        static void Freeze(ref FighterState a, ref FighterState v, int pause, bool takesStun, in StrikeInfo info,
            in RulesConfig c, MoveFlags result)
        {
            if (v.Health <= 0) pause = c.PauseRoundEnd;
            v.Hitstop = (byte)pause;
            int shared = pause;
            if (info.Projectile)
            {
                int alone = v.Health <= 0 || info.Finishes ? 0 : HitPause.AloneFor(pause, v.Stun, takesStun);
                if (takesStun) v.Stun = (short)(v.Stun - alone);
                shared = a.ActionId == ActionId.Thrown ? 0 : pause - alone;
            }
            else a.Move |= MoveFlags.Contact | result;
            a.Hitstop = (byte)Units.Max(a.Hitstop, shared);
        }

        internal static void KnockOut(ref FighterState v, int away)
        {
            v.Start(ActionId.KO);
            v.Flags |= FighterFlags.Airborne | FighterFlags.KnockdownOnLanding;
            if (v.Y <= 0) v.Y = 1;
            v.VelX = away * Units.Cm(2);
            v.VelY = Units.Cm(4);
            v.Pushback = 0;
        }
    }
}
