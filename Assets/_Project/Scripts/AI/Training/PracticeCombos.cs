using System.Collections.Generic;
using ConceptHaus.Fighting.Sim;

namespace ConceptHaus.Fighting.AI
{
    /// <summary>
    /// The combos the practice scene teaches: every route the CPU can start by itself, plus routes that open
    /// with a Drive Impact against the wall. Same notation as <see cref="ComboRoutes"/>; "r0" waits for the
    /// whole recovery.
    /// </summary>
    public static class PracticeCombos
    {
        static readonly Dictionary<string, (string name, string script)[]> WallRoutes = new Dictionary<string, (string, string)[]>
        {
            ["Kaito"] = new[] { ("Drive Impact > c.MP > OD Cyclone > Rising Fist", "DI h r0 2MP h 214KK h r3 623HP h") },
            ["Ren"] = new[] { ("Drive Impact > s.HP > Cyclone L > Rising Fist M", "DI h r0 5HP h 214LK h r3 623MP h") },
        };

        public static List<ComboRoute> For(CharacterTable table, in RulesConfig rules)
        {
            var library = new ActionLibrary(table, rules);
            var list = new List<ComboRoute>();
            foreach (var route in library.Routes)
                if ((route.Needs & RouteNeeds.FollowUp) == 0) list.Add(route);
            if (WallRoutes.TryGetValue(table.Name, out var wall))
                foreach (var (name, script) in wall)
                {
                    var route = ComboRoutes.Parse(name, ComboTier.BnB, RouteNeeds.Corner, script, library);
                    if (route != null) list.Add(route);
                }
            return list;
        }

        /// <summary>Where both fighters stand to start a route, the attacker on the left.</summary>
        public static void StartPositions(ComboRoute route, in RulesConfig rules, out int attacker, out int victim)
        {
            if ((route.Needs & RouteNeeds.Corner) != 0)
            {
                victim = rules.StageHalfWidth - rules.StandPushHalfWidth;
                attacker = victim - Units.Cm(70);
            }
            else if ((route.Needs & RouteNeeds.JumpIn) != 0)
            {
                attacker = Units.Cm(-170);
                victim = 0;
            }
            else
            {
                attacker = Units.Cm(-35);
                victim = Units.Cm(35);
            }
        }
    }
}
