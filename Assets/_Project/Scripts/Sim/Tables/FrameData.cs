using System.Collections.Generic;

namespace ConceptHaus.Fighting.Sim
{
    /// <summary>
    /// Turns official frame advantage into stun, and checks a move's data for mistakes.
    /// </summary>
    public static class FrameData
    {
        /// <summary>
        /// Stun the victim needs so that, when the hit connects on frame <paramref name="contactFrame"/>, the attacker
        /// is <paramref name="advantage"/> frames ahead. The attacker acts again on frame Total + 1, the victim
        /// Stun frames after contact. The pause of a hit is not in here: a strike stops both fighters, and a ball
        /// takes the time it stops its victim alone out of the stun when it lands (<see cref="HitPause"/>).
        /// </summary>
        public static int StunFor(int advantage, int total, int contactFrame) =>
            advantage + total - contactFrame + 1;

        /// <summary>Fills Hitstun / Blockstun left at 0 from the move's OnHit / OnBlock.</summary>
        public static void DeriveStun(MoveDef m)
        {
            int total = m.Total;
            for (int i = 0; i < m.Hits.Length; i++)
            {
                ref var h = ref m.Hits[i];
                if (h.Hitstun == 0) h.Hitstun = (short)StunFor(m.OnHit, total, h.From);
                if (h.Blockstun == 0) h.Blockstun = (short)StunFor(m.OnBlock, total, h.From);
            }
            if (m.Projectile != null)
            {
                ref var h = ref m.Projectile.Hit;
                // A multi-hit projectile's advantage is set by its last hit.
                int contact = m.Projectile.SpawnFrame + (m.Projectile.Hits - 1) * m.Projectile.HitInterval;
                if (h.Hitstun == 0) h.Hitstun = (short)StunFor(m.OnHit, total, contact);
                if (h.Blockstun == 0) h.Blockstun = (short)StunFor(m.OnBlock, total, contact);
            }
        }

        /// <summary>Returns every problem with the move's data; empty when it is valid.</summary>
        public static List<string> Validate(MoveDef m)
        {
            var errors = new List<string>();
            void Error(string message) => errors.Add($"{m.Id}: {message}");

            if (m.Startup < 1) Error("startup must be at least 1");
            if (m.Active < 1) Error("active must be at least 1");
            if (m.Recovery < 0) Error("recovery cannot be negative");
            int total = m.Total;
            int lastActive = m.Startup + m.Active - 1;

            if (m.Hits.Length > 8) Error("at most 8 hits per move");
            if (m.Hits.Length > 0)
            {
                int first = int.MaxValue, last = 0;
                foreach (var h in m.Hits)
                {
                    if (h.From < 1 || h.To < h.From || h.To > total) Error($"hit frames {h.From}-{h.To} are outside the move");
                    if (h.Box.Width <= 0 || h.Box.Height <= 0) Error("hitbox has no area");
                    if (h.Damage < 0) Error("negative damage");
                    if (h.Hitstun < 0 || h.Blockstun < 1) Error($"derived stun is too small (hit {h.Hitstun}, block {h.Blockstun}); check advantage and recovery");
                    first = h.From < first ? h.From : first;
                    last = h.To > last ? h.To : last;
                }
                if (first != m.Startup) Error($"first hitbox frame {first} does not match startup {m.Startup}");
                if (last != lastActive) Error($"last hitbox frame {last} does not match the active frames (ends {lastActive})");
            }
            if (m.HitsInSequence)
            {
                for (int i = 1; i < m.Hits.Length; i++)
                    if (m.Hits[i].From <= m.Hits[i - 1].To) Error($"hit {i + 1} of the sequence starts before hit {i} ends");
                if (m.LastSequenceFrame > total) Error("not enough recovery for a late sequence to finish");
            }
            if (m.Projectile != null)
            {
                if (m.Projectile.SpawnFrame != m.Startup) Error("projectile must spawn on the startup frame");
                if (m.Projectile.Speed == 0 || m.Projectile.Lifetime < 1) Error("projectile needs speed and lifetime");
                if (m.Projectile.Hit.Blockstun <= HitPause.StunLeft) Error("projectile blockstun is too small");
            }
            if (m.Kind == MoveKind.Throw && m.Throw == null) Error("throw move without throw data");
            foreach (var c in m.Cancels)
                if (c.From < 1 || c.To > total || c.To < c.From) Error($"cancel window {c.From}-{c.To} is outside the move");
            foreach (var w in m.Invulnerable)
                if (w.From < 1 || w.To > total || w.To < w.From) Error($"invulnerable window {w.From}-{w.To} is outside the move");
            foreach (var k in m.Motion)
                if (k.From < 1 || k.To > total || k.To < k.From) Error($"motion key {k.From}-{k.To} is outside the move");
            if (m.ArmorHits > 0 && (m.ArmorFrom < 1 || m.ArmorTo > total || m.ArmorTo < m.ArmorFrom))
                Error($"armor window {m.ArmorFrom}-{m.ArmorTo} is outside the move");
            if (m.Command.SuperCost > 0 && m.Kind != MoveKind.Super) Error("only supers cost Super bars");
            if (m.Command.ButtonCount < 1 || m.Command.ButtonCount > 2) Error("command needs one or two buttons");
            if (m.Command.Buttons == InputBits.None) Error("command has no buttons");
            return errors;
        }
    }
}
