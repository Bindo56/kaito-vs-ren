namespace ConceptHaus.Fighting.Sim
{
    /// <summary>
    /// Throw connect, tech and finish. A grabbed fighter can tech by pressing LP+LK within the tech window;
    /// otherwise the throw deals its damage when the hold ends and leaves them knocked down.
    /// </summary>
    public static class Throws
    {
        public static void Connect(ref FighterState thrower, ref FighterState victim, ThrowDef t, bool punishCounter,
            int throwerPlayer, int frame, RulesTable rules, SimEvents events)
        {
            var c = rules.Config;
            int damage = t.Damage;
            if (punishCounter) damage = damage * c.PunishCounterThrowDamagePercent / 100;

            thrower.Start(ActionId.ThrowHold);
            thrower.Stun = (short)(t.HoldFrames + c.ThrowHoldFrames);
            thrower.Move |= MoveFlags.Contact | MoveFlags.Hit;
            thrower.VelX = 0;
            thrower.Pushback = 0;

            victim.Start(ActionId.Thrown);
            victim.Stun = t.HoldFrames;
            victim.PendingDamage = damage;
            victim.Flags = (victim.Flags & ~FighterFlags.ThrowIsBack) | (t.Back ? FighterFlags.ThrowIsBack : 0);
            victim.VelX = 0;
            victim.Pushback = 0;
            victim.Hitstop = 0;
            CommandBuffer.Clear(ref victim);

            events.Add(SimEventType.Throw, throwerPlayer, frame, damage, victim.X, victim.Y + Units.Cm(100));
        }

        public static void Tech(ref FighterState a, ref FighterState b, int frame, RulesTable rules, SimEvents events)
        {
            var c = rules.Config;
            int dir = Units.Sign(a.X - b.X);
            if (dir == 0) dir = -a.Facing;
            StartTech(ref a, dir, c);
            StartTech(ref b, -dir, c);
            events.Add(SimEventType.ThrowTech, 0, frame);
        }

        /// <summary>Extra distance behind the thrower at which a back throw puts the victim down.</summary>
        public static readonly int BackThrowClearance = Units.Cm(105);

        static void StartTech(ref FighterState f, int dir, in RulesConfig c)
        {
            f.Start(ActionId.ThrowTech);
            f.Stun = (short)c.ThrowTechFrames;
            f.Pushback = c.ThrowTechPushback;
            f.PushDir = (sbyte)dir;
            f.PendingDamage = 0;
            f.VelX = 0;
            CommandBuffer.Clear(ref f);
        }

        /// <summary>Runs a grabbed victim: tech check, then damage and knockdown when the hold ends.</summary>
        public static void Update(ref FighterState victim, ref FighterState thrower, int victimPlayer, int frame,
            RulesTable rules, SimEvents events)
        {
            if (victim.ActionId != ActionId.Thrown) return;
            var c = rules.Config;

            if (victim.ActionFrame <= c.ThrowTechWindow && victim.Input.PressedTogether(InputBits.LP | InputBits.LK, c.TwoButtonWindow))
            {
                Tech(ref victim, ref thrower, frame, rules, events);
                return;
            }

            if (--victim.Stun > 0) return;

            // A back throw lands them clear of the thrower's legs, head toward them, so they slide less.
            bool back = (victim.Flags & FighterFlags.ThrowIsBack) != 0;
            if (back) victim.X = thrower.X - thrower.Facing * (2 * c.StandPushHalfWidth + BackThrowClearance);
            victim.Health -= victim.PendingDamage;
            if (victim.Health < 0) victim.Health = 0;
            victim.ComboHits++;
            victim.ComboDamage += victim.PendingDamage;
            victim.PendingDamage = 0;
            victim.HitZone = back ? HitZone.Turned : HitZone.Falling;
            victim.Flags &= ~FighterFlags.ThrowIsBack;
            victim.Pushback = Units.Cm(back ? 10 : 60);
            victim.PushDir = (sbyte)(Units.Sign(victim.X - thrower.X) == 0 ? thrower.Facing : Units.Sign(victim.X - thrower.X));

            if (victim.Health <= 0)
            {
                victim.Start(ActionId.KO);
            }
            else
            {
                victim.Start(ActionId.Knockdown);
                victim.Stun = (short)c.KnockdownFrames;
                events.Add(SimEventType.Knockdown, victimPlayer, frame);
            }
        }

        /// <summary>Frame of the fall after a throw on which the back hits the floor, as the clips have it.</summary>
        public const int SlamFrame = 6;

        /// <summary>The thrown body hits the floor: both hold still for a moment.</summary>
        public static void Slam(ref FighterState victim, ref FighterState thrower, bool frozen, in RulesConfig c, ref SlowMotion slow, int throwerPlayer)
        {
            if (frozen || thrower.ActionId != ActionId.ThrowHold || victim.ActionFrame != SlamFrame) return;
            if (victim.ActionId != ActionId.Knockdown && victim.ActionId != ActionId.KO) return;
            victim.Hitstop = thrower.Hitstop = (byte)(victim.Health <= 0 ? c.PauseRoundEnd : c.PauseThrow);
            if (victim.Health <= 0) slow.Begin(SlowKind.RoundEnd, throwerPlayer, -1, c.SlowRoundEndPercent, c.SlowRoundEndFrames, c.SlowEaseFrames);
        }
    }
}
