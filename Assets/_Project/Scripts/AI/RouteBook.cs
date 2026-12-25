using System.Collections.Concurrent;
using ConceptHaus.Fighting.Sim;

namespace ConceptHaus.Fighting.AI
{
    /// <summary>
    /// Practises every combo route on the sim before the match: from which distances it lands on a standing and on a
    /// crouching opponent, and what it is worth. The CPU therefore never attempts a combo that the current frame data
    /// does not allow, and a change to a move's timing or boxes needs no change here. Results are kept per match-up.
    /// </summary>
    public static class RouteBook
    {
        static readonly ConcurrentDictionary<(uint self, uint foe, uint rules), ActionLibrary> Known =
            new ConcurrentDictionary<(uint, uint, uint), ActionLibrary>();

        static readonly int Nearest = Units.Cm(60), Step = Units.Cm(10), Farthest = Units.Cm(200);

        /// <summary>The moves and measured routes of <paramref name="player"/> (0 or 1) against the other fighter.</summary>
        public static ActionLibrary For(SimData data, int player)
        {
            CharacterTable self = data.Character(player), foe = data.Character(1 - player);
            return Known.GetOrAdd((self.Checksum, foe.Checksum, data.Rules.Checksum), _ => Measure(data.Rules, self, foe));
        }

        static ActionLibrary Measure(RulesTable rules, CharacterTable self, CharacterTable foe)
        {
            var library = new ActionLibrary(self, rules.Config);
            var data = new SimData(rules, self, foe);
            foreach (var route in library.Routes)
            {
                Range(data, route, false, out route.MinRange, out route.MaxRange, out route.Damage);
                Range(data, route, true, out _, out route.CrouchMaxRange, out _);
            }
            return library;
        }

        /// <summary>The first unbroken stretch of distances from which the route lands; max is -1 if there is none.</summary>
        static void Range(SimData data, ComboRoute route, bool crouching, out int min, out int max, out int damage)
        {
            min = 0;
            max = -1;
            damage = 0;
            for (int d = Nearest; d <= Farthest + ((route.Needs & RouteNeeds.JumpIn) != 0 ? Units.Cm(60) : 0); d += Step)
            {
                if (Lands(data, route, d, crouching, out int dealt))
                {
                    if (max < 0) min = d;
                    max = d;
                    if (dealt > damage) damage = dealt;
                }
                else if (max >= 0) return;
            }
        }

        /// <summary>Plays the route from <paramref name="distance"/> against an opponent who does nothing.</summary>
        public static bool Lands(SimData data, ComboRoute route, int distance, bool crouching, out int damage)
        {
            var c = data.Rules.Config;
            var s = GameState.CreateFighting(data.Rules);
            int wall = c.StageHalfWidth - c.StandPushHalfWidth;
            s.P2.X = (route.Needs & RouteNeeds.Corner) != 0 ? wall : distance / 2;
            s.P1.X = s.P2.X - distance;
            s.P1.Super = c.SuperBar * c.SuperBars;
            int before = s.P2.Health;

            int baseHits = 0;
            if ((route.Needs & RouteNeeds.FollowUp) != 0)
            {
                s.P2.Start(ActionId.Crumple);
                s.P2.Stun = (short)c.CrumpleFrames;
                s.P2.ComboHits = 1;
                baseHits = 1;
            }

            var hands = new InputScript();
            hands.Begin(route.Steps, route.Steps.Length, baseHits);
            var events = new SimEvents();
            var idle = crouching ? InputFrame.FromNumpad(2, s.P2.Facing) : InputFrame.Neutral;
            uint rng = 1;
            int most = 0;
            for (int t = 0; t < 400; t++)
            {
                if (s.SuperFreeze == 0 && !hands.Active && s.P1.ActionId.IsNeutral()) break;
                var input = hands.Active && s.SuperFreeze == 0 ? hands.Next(s.P1, s.P2, data.P1, c, ref rng, 0) : InputFrame.Neutral;
                if (hands.Aborted) break;
                events.Clear();
                Simulation.Step(ref s, input, idle, data, events);
                if (s.P2.ComboHits > most) most = s.P2.ComboHits;
            }
            damage = before - s.P2.Health;
            return !hands.Aborted && most >= baseHits + route.Hits;
        }
    }
}
