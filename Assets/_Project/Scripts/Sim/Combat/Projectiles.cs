namespace ConceptHaus.Fighting.Sim
{
    /// <summary>Spawning, flight, lifetime and clashes. Hits on fighters are resolved by HitResolver.</summary>
    public static class Projectiles
    {
        public static void Spawn(ref GameState s, int player, bool frozen, SimData data, SimEvents events)
        {
            if (frozen) return;
            ref var f = ref GameState.Fighter(ref s, player);
            var t = data.Character(player);
            if (!f.InMove || !t.IsMove(f.Action)) return;
            var m = t.MoveFor(f.Action);
            var def = m.Projectile;
            if (def == null || f.ActionFrame != def.SpawnFrame) return;

            for (int i = 0; i < ProjectileSet.Capacity; i++)
            {
                ref var p = ref ProjectileSet.At(ref s.Projectiles, i);
                if (p.Active) continue;
                p = new ProjectileState
                {
                    Active = true,
                    Owner = (byte)player,
                    Facing = f.Facing,
                    HitsLeft = def.Hits,
                    Move = (short)f.MoveIndex,
                    Life = def.Lifetime,
                    X = f.X + f.Facing * def.OffsetX,
                    Y = f.Y + def.OffsetY,
                };
                events.Add(SimEventType.ProjectileSpawn, player, s.Frame, f.MoveIndex, p.X, p.Y);
                return;
            }
        }

        public static ProjectileDef Def(in ProjectileState p, SimData data) => data.Character(p.Owner).Moves[p.Move].Projectile;

        public static Box WorldBox(in ProjectileState p, SimData data) => Boxes.ToWorld(Def(p, data).Box, p.X, p.Y, p.Facing);

        /// <summary>Moves every projectile, expires old ones and lets opposing projectiles cancel each other.</summary>
        public static void Update(ref GameState s, SimData data)
        {
            int limit = data.Rules.Config.StageHalfWidth + Units.Cm(200);
            for (int i = 0; i < ProjectileSet.Capacity; i++)
            {
                ref var p = ref ProjectileSet.At(ref s.Projectiles, i);
                if (!p.Active) continue;
                // A multi-hit projectile holds still between its hits so every hit lands on the victim.
                if (p.Cooldown > 0) p.Cooldown--;
                else p.X += p.Facing * Def(p, data).Speed;
                if (--p.Life <= 0 || Units.Abs(p.X) > limit) p.Active = false;
            }

            for (int i = 0; i < ProjectileSet.Capacity; i++)
            {
                ref var a = ref ProjectileSet.At(ref s.Projectiles, i);
                if (!a.Active) continue;
                for (int j = i + 1; j < ProjectileSet.Capacity; j++)
                {
                    ref var b = ref ProjectileSet.At(ref s.Projectiles, j);
                    if (!b.Active || b.Owner == a.Owner) continue;
                    if (!WorldBox(a, data).Overlaps(WorldBox(b, data))) continue;
                    // Clash: each loses a hit; the one with more hits (Overdrive) survives.
                    a.HitsLeft--;
                    b.HitsLeft--;
                    if (a.HitsLeft == 0) a.Active = false;
                    if (b.HitsLeft == 0) b.Active = false;
                    if (!a.Active) break;
                }
            }
        }
    }
}
