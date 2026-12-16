namespace ConceptHaus.Fighting.Sim
{
    /// <summary>
    /// Box queries on the fight plane. Boxes are authored relative to the fighter's root, facing right,
    /// and mirrored in X when the fighter faces left.
    /// </summary>
    public static class Boxes
    {
        public static Box ToWorld(in Box local, int x, int y, int facing) => facing > 0
            ? new Box(x + local.Left, x + local.Right, y + local.Bottom, y + local.Top)
            : new Box(x - local.Right, x - local.Left, y + local.Bottom, y + local.Top);

        public static bool IsCrouching(in FighterState f, CharacterTable t)
        {
            if (f.ActionId.IsCrouching()) return true;
            return f.InMove && t.IsMove(f.Action) && t.MoveFor(f.Action).Posture == Posture.Crouching;
        }

        /// <summary>Where the fighter can be hit this frame. Knocked down, thrown and KO'd fighters have none.</summary>
        public static void Hurtboxes(in FighterState f, CharacterTable t, ref BoxList list)
        {
            list.Count = 0;
            switch (f.ActionId)
            {
                case ActionId.Knockdown:
                case ActionId.Thrown:
                case ActionId.KO:
                    return;
            }

            Box body = f.ActionId == ActionId.AirHit ? t.JuggleHurtbox
                     : f.Airborne ? t.AirHurtbox
                     : IsCrouching(f, t) ? t.CrouchHurtbox
                     : t.StandHurtbox;
            list.Add(ToWorld(body, f.X, f.Y, f.Facing));

            if (!f.InMove || !t.IsMove(f.Action)) return;
            var m = t.MoveFor(f.Action);
            for (int i = 0; i < m.Hurtboxes.Length; i++)
            {
                var k = m.Hurtboxes[i];
                if (f.ActionFrame >= k.From && f.ActionFrame <= k.To) list.Add(ToWorld(k.Box, f.X, f.Y, f.Facing));
            }
        }

        public static Invulnerability Invulnerable(in FighterState f, CharacterTable t, in RulesConfig c)
        {
            if (f.InMove && t.IsMove(f.Action)) return t.MoveFor(f.Action).InvulnerableAt(f.ActionFrame);
            if (f.ActionId == ActionId.DashBack && f.ActionFrame <= c.BackDashThrowInvulnFrames) return Invulnerability.Throw;
            return Invulnerability.None;
        }

        /// <summary>Grounded, not busy being hit, blocking, thrown or down, and not throw-invulnerable.</summary>
        public static bool Throwable(in FighterState f, CharacterTable t, in RulesConfig c)
        {
            if (f.Airborne || f.ActionId.IsReaction() || f.ActionId == ActionId.ThrowHold) return false;
            return (Invulnerable(f, t, c) & Invulnerability.Throw) == 0;
        }
    }
}
