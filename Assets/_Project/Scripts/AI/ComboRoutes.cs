using System;
using System.Collections.Generic;

namespace ConceptHaus.Fighting.AI
{
    /// <summary>When a route can be used.</summary>
    [Flags]
    public enum RouteNeeds : byte
    {
        None = 0,
        Corner = 1 << 0,    // the opponent must be near a wall
        JumpIn = 1 << 1,    // starts with a jump-in
        FollowUp = 1 << 2,  // continues a combo already running (after a crumple or wall splat)
    }

    /// <summary>
    /// A combo the CPU can perform, written in the same notation as the combo tests: move ids, "h" to wait
    /// for the next hit, "rN" to wait until N frames of recovery are left, "DR" for a Drive Rush cancel,
    /// "l" to wait for landing. A route starting with a "j." move is a jump-in.
    /// </summary>
    public sealed class ComboRoute
    {
        public string Name;
        public ComboTier Tier;
        public RouteNeeds Needs;
        public string Script;
        public Step[] Steps;
        /// <summary>The first move: its reach and startup decide when the route can start.</summary>
        public MoveInfo Starter;
        public int DriveCost;
        public int SuperBars;
        /// <summary>Hits the route lands when nothing drops (counted waits).</summary>
        public int Hits;

        // Measured by RouteBook, which plays the route out on the sim before the match.
        /// <summary>Distances (sim units, position to position) from which the whole route lands on a standing opponent.</summary>
        public int MinRange, MaxRange = int.MaxValue;
        /// <summary>The same for a crouching opponent; -1 when it does not land.</summary>
        public int CrouchMaxRange = int.MaxValue;
        /// <summary>Damage of the whole route, scaling included.</summary>
        public int Damage;

        public override string ToString() => $"{Name} [{Tier}] {Script}";
    }

    public static class ComboRoutes
    {
        /// <summary>Routes per character, lowest tier first. Each one is checked by the CPU route tests.</summary>
        static readonly Dictionary<string, (string name, ComboTier tier, RouteNeeds needs, string script)[]> Data =
            new Dictionary<string, (string, ComboTier, RouteNeeds, string)[]>
        {
            ["Kaito"] = new[]
            {
                ("c.MP > Cyclone M", ComboTier.Chain, RouteNeeds.None, "2MP h 214MK h"),
                ("Lights > Cyclone M", ComboTier.Short, RouteNeeds.None, "2LK h 2LP h 214MK h"),
                ("Low confirm > OD Cyclone > Rising Fist", ComboTier.BnB, RouteNeeds.None, "2LK h 2LP h 2LP h 214KK h r3 623HP h"),
                ("c.MP > OD Cyclone > Rising Fist", ComboTier.BnB, RouteNeeds.None, "2MP h 214KK h r3 623HP h"),
                ("c.MP > SA1", ComboTier.Super, RouteNeeds.None, "2MP h SA1 h"),
                ("c.MK > Ki Blast", ComboTier.Short, RouteNeeds.None, "2MK h 236HP h"),
                ("s.HP > Cyclone H", ComboTier.BnB, RouteNeeds.None, "5HP h 214HK h"),
                ("s.HP > SA3", ComboTier.DriveRush, RouteNeeds.None, "5HP h SA3 h"),
                ("c.MP > SA3", ComboTier.DriveRush, RouteNeeds.None, "2MP h SA3 h"),
                ("c.MK > Drive Rush > Cyclone", ComboTier.DriveRush, RouteNeeds.None, "2MK h DR 5MP h r2 2MP h 214MK h"),
                ("Drive Rush > SA1", ComboTier.DriveRush, RouteNeeds.None, "5MP h DR 5MP h r2 2MP h SA1 h"),
                ("Double Drive Rush > SA1", ComboTier.Full, RouteNeeds.None, "5MP h DR 5MP h r2 2MP h DR 5MP h r2 2MP h SA1 h"),
                ("Corner double OD Ki Blast", ComboTier.Full, RouteNeeds.Corner, "5MP h r2 2MP h 236PP h r3 236PP h r3 623HP h"),
                ("Jump-in > c.MP > Cyclone M", ComboTier.Short, RouteNeeds.JumpIn, "j.HK h l 2MP h 214MK h"),
                ("Jump-in > s.MP > OD Cyclone > Rising Fist", ComboTier.BnB, RouteNeeds.JumpIn, "j.HP h l 5MP h 214KK h r3 623HP h"),
                ("Crumple > c.MP > OD Cyclone > Rising Fist", ComboTier.BnB, RouteNeeds.FollowUp, "2MP h 214KK h r3 623HP h"),
            },
            ["Ren"] = new[]
            {
                ("Lights", ComboTier.Chain, RouteNeeds.None, "2LK h 2LP h"),
                ("Lights > Cyclone L", ComboTier.Short, RouteNeeds.None, "2LK h 2LP h 214LK h"),
                ("Lights > Cyclone L > Rising Fist M", ComboTier.BnB, RouteNeeds.None, "2LK h 2LP h 214LK h r3 623MP h"),
                ("c.HP > SA1", ComboTier.Super, RouteNeeds.None, "2HP h SA1 h"),
                ("s.MP > Cyclone L", ComboTier.Short, RouteNeeds.None, "5MP h 214LK h"),
                ("c.HP > Cyclone L > Rising Fist M", ComboTier.BnB, RouteNeeds.None, "2HP h 214LK h r3 623MP h"),
                ("c.HP > SA3", ComboTier.DriveRush, RouteNeeds.None, "2HP h SA3 h"),
                ("s.MP > SA3", ComboTier.DriveRush, RouteNeeds.None, "5MP h SA3 h"),
                ("c.MK > Drive Rush > c.HP > Rising Fist M", ComboTier.DriveRush, RouteNeeds.None, "2MK h DR 5MP h r2 2HP h 214LK h r3 623MP h"),
                ("Drive Rush carry", ComboTier.DriveRush, RouteNeeds.None, "2LK h 5LP h DR 2LP h r2 2HP h 214LK h r3 623MP h"),
                ("Jump-in > lights > Cyclone L", ComboTier.Short, RouteNeeds.JumpIn, "j.HK h l 2LK h 2LP h 214LK h"),
                ("Wall splat > s.HP > Cyclone L > Rising Fist M", ComboTier.BnB, RouteNeeds.FollowUp, "5HP h 214LK h r3 623MP h"),
            },
        };

        /// <summary>Routes written for a character, parsed or not (a test checks none is dropped).</summary>
        public static int Declared(string character) => character != null && Data.TryGetValue(character, out var list) ? list.Length : 0;

        public static IReadOnlyList<ComboRoute> For(string character, ActionLibrary moves)
        {
            var result = new List<ComboRoute>();
            if (character == null || !Data.TryGetValue(character, out var list)) return result;
            foreach (var (name, tier, needs, script) in list)
            {
                var route = Parse(name, tier, needs, script, moves);
                if (route != null) result.Add(route);
            }
            return result;
        }

        /// <summary>Turns a route script into executor steps. Null if it names a move the character lacks.</summary>
        public static ComboRoute Parse(string name, ComboTier tier, RouteNeeds needs, string script, ActionLibrary moves)
        {
            var steps = new List<Step>();
            var route = new ComboRoute { Name = name, Tier = tier, Needs = needs, Script = script };
            foreach (var token in script.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries))
            {
                if (token == "h") { steps.Add(Step.WaitHit()); route.Hits++; continue; }
                if (token == "l") { steps.Add(Step.WaitLanding()); continue; }
                if (token == "DR")
                {
                    steps.Add(Step.DriveRush());
                    route.DriveCost += moves.CancelDriveRushCost;
                    continue;
                }
                if (token.Length > 1 && token[0] == 'r' && char.IsDigit(token[1]))
                {
                    steps.Add(Step.WaitRecovery(int.Parse(token.Substring(1))));
                    continue;
                }
                var move = moves.Find(token);
                if (move == null) return null;
                steps.Add(move.Airborne ? Step.JumpIn(move) : Step.Press(move));
                route.Starter ??= move;
                route.DriveCost += move.DriveCost;
                route.SuperBars += move.SuperCost;
            }
            route.Steps = steps.ToArray();
            return route;
        }
    }
}
