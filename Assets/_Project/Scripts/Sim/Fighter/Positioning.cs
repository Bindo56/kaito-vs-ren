namespace ConceptHaus.Fighting.Sim
{
    /// <summary>
    /// Keeps the fighters on the stage and out of each other: pushboxes, stage walls, the maximum
    /// separation (so both stay on screen) and facing / side switching.
    /// </summary>
    public static class Positioning
    {
        public static Box Pushbox(in FighterState f, in RulesConfig c)
        {
            if (f.Airborne)
                return new Box(f.X - c.AirPushHalfWidth, f.X + c.AirPushHalfWidth,
                               f.Y + c.AirPushBottom, f.Y + c.AirPushBottom + c.AirPushHeight);
            int height = f.ActionId == ActionId.Crouch ? c.CrouchPushHeight : c.StandPushHeight;
            return new Box(f.X - c.StandPushHalfWidth, f.X + c.StandPushHalfWidth, f.Y, f.Y + height);
        }

        public static int HalfWidth(in FighterState f, in RulesConfig c) =>
            f.Airborne ? c.AirPushHalfWidth : c.StandPushHalfWidth;

        /// <summary>
        /// Runs after both fighters moved. <paramref name="prevX1"/> / <paramref name="prevX2"/> are the positions
        /// at the start of the tick, used to tell who walked away when the separation limit is hit.
        /// </summary>
        public static void Resolve(ref FighterState a, ref FighterState b, int prevX1, int prevX2,
            bool frozenA, bool frozenB, RulesTable rules)
        {
            var c = rules.Config;
            if (!frozenA) ApplyPushback(ref a, ref b, c);
            if (!frozenB) ApplyPushback(ref b, ref a, c);
            ClampToStage(ref a, c);
            ClampToStage(ref b, c);
            LimitSeparation(ref a, ref b, prevX1, prevX2, c);
            SeparatePushboxes(ref a, ref b, c);
        }

        /// <summary>
        /// Slides a hit or blocking fighter away from the attacker, fast at first and slowing down. When the
        /// victim is stopped by the wall, the rest of the push moves the attacker back instead (corner rule).
        /// </summary>
        static void ApplyPushback(ref FighterState victim, ref FighterState other, in RulesConfig c)
        {
            if (victim.Pushback <= 0) return;
            int step = (victim.Pushback + 2) / 3;
            victim.Pushback -= step;
            victim.X += victim.PushDir * step;
            int stopped = ClampToStage(ref victim, c);
            if (stopped != 0)
            {
                other.X += stopped;
                ClampToStage(ref other, c);
            }
        }

        /// <summary>Faces each fighter toward the other, only in actions that are allowed to turn.</summary>
        public static void UpdateFacing(ref FighterState a, ref FighterState b)
        {
            int toB = Units.Sign(b.X - a.X);
            if (toB != 0)
            {
                if (a.ActionId.CanTurn()) a.Facing = (sbyte)toB;
                if (b.ActionId.CanTurn()) b.Facing = (sbyte)(-toB);
            }
        }

        /// <summary>Clamps to the walls and returns how far the fighter was moved back.</summary>
        static int ClampToStage(ref FighterState f, in RulesConfig c)
        {
            int half = HalfWidth(f, c);
            int x = Units.Clamp(f.X, -c.StageHalfWidth + half, c.StageHalfWidth - half);
            int moved = x - f.X;
            f.X = x;
            return moved;
        }

        static void LimitSeparation(ref FighterState a, ref FighterState b, int prevA, int prevB, in RulesConfig c)
        {
            int dist = Units.Abs(a.X - b.X);
            int excess = dist - c.MaxSeparation;
            if (excess <= 0) return;

            int aSide = Units.Sign(a.X - b.X); // direction pointing away from b
            if (aSide == 0) return;
            int awayA = Units.Max(0, (a.X - prevA) * aSide);
            int awayB = Units.Max(0, (b.X - prevB) * -aSide);
            int away = awayA + awayB;

            int backA, backB;
            if (away >= excess)
            {
                // Take back only the movement that pulled them apart, shared by how much each moved away.
                backA = (int)((long)excess * awayA / away);
                backB = excess - backA;
            }
            else
            {
                backA = excess / 2;
                backB = excess - backA;
            }

            a.X -= aSide * backA;
            b.X += aSide * backB;
        }

        static void SeparatePushboxes(ref FighterState a, ref FighterState b, in RulesConfig c)
        {
            var boxA = Pushbox(a, c);
            var boxB = Pushbox(b, c);
            if (!boxA.Overlaps(boxB)) return;

            int overlap = Units.Min(boxA.Right, boxB.Right) - Units.Max(boxA.Left, boxB.Left);
            int dir = Units.Sign(a.X - b.X); // the way a gets pushed
            if (dir == 0) dir = TieBreak(a, b);

            // Never push a fighter behind an opponent who is against the wall (landing cross-ups in the corner).
            if (AtWall(b, c) && dir == Units.Sign(b.X)) dir = -dir;
            else if (AtWall(a, c) && -dir == Units.Sign(a.X)) dir = -dir;

            int half = overlap / 2;
            a.X += dir * half;
            b.X -= dir * (overlap - half);

            // A fighter stopped by the wall hands the rest of the push to the other one.
            int fixA = ClampToStage(ref a, c);
            if (fixA != 0) b.X += fixA;
            int fixB = ClampToStage(ref b, c);
            if (fixB != 0)
            {
                a.X += fixB;
                ClampToStage(ref a, c);
            }

            // Still overlapping means one is pinned in the corner and the other is on top of it:
            // put the free fighter on the centre side of the cornered one.
            boxA = Pushbox(a, c);
            boxB = Pushbox(b, c);
            if (!boxA.Overlaps(boxB)) return;
            if (AtWall(a, c)) MoveToCentreSide(ref b, a, c);
            else MoveToCentreSide(ref a, b, c);
        }

        static bool AtWall(in FighterState f, in RulesConfig c) =>
            Units.Abs(f.X) >= c.StageHalfWidth - HalfWidth(f, c);

        static void MoveToCentreSide(ref FighterState free, in FighterState cornered, in RulesConfig c)
        {
            int inward = cornered.X < 0 ? 1 : -1;
            free.X = cornered.X + inward * (HalfWidth(cornered, c) + HalfWidth(free, c));
            ClampToStage(ref free, c);
        }

        /// <summary>Exactly overlapping centres: push each fighter backward from where it faces.</summary>
        static int TieBreak(in FighterState a, in FighterState b)
        {
            if (a.Facing != b.Facing) return -a.Facing;
            if (a.VelX != b.VelX) return Units.Sign(a.VelX - b.VelX);
            return -1; // identical states: fixed rule, still deterministic
        }
    }
}
