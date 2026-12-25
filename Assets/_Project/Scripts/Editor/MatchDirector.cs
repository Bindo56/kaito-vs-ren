using System;
using System.Collections.Generic;
using ConceptHaus.Fighting.AI;
using ConceptHaus.Fighting.Sim;

namespace ConceptHaus.Fighting.Editor
{
    /// <summary>
    /// Plays a whole match from a written plan, with nothing but pad inputs for both players, so that one film shows every
    /// kind of move. The plan is a list of exchanges, one per line, with "round" before the ones of each round:
    ///   1 or 2 (who attacks) | distance in cm to start from | steps | answer
    /// Steps use the notation of <see cref="ComboRoutes"/>, plus "wN" to wait N frames, "RUSH" for a Drive Rush out of a parry and "PARRY".
    /// Answers: none, crouch, block, low, tech, parry, over (jump over the ball), or a move id and the frame it is pressed on (5LP@8).
    /// A "!" before the distance starts at once, without a breather; "+" starts while the opponent is still getting up.
    /// Between exchanges both fighters walk to the distance. When a round's list runs out, its last line repeats.
    /// </summary>
    public sealed class MatchDirector
    {
        sealed class Exchange
        {
            public int Who, Distance, Line;
            public bool AtOnce, OnTheFloor;
            public Step[] Steps;
            public string Text, Answer;
            public Step[] Reply;
            public int ReplyAt;
        }

        enum Stage { Breathe, Approach, Act }

        const int MotionGap = 14;
        const InputBits ParryButtons = InputBits.MP | InputBits.MK;

        readonly SimData _data;
        readonly List<List<Exchange>> _rounds = new List<List<Exchange>>();
        readonly InputScript _attack = new InputScript(), _reply = new InputScript();
        readonly Action<string> _log;
        Stage _stage;
        int _round = -1, _next, _timer, _acted, _drift, _driftPad = 5, _still;
        uint _rng = 77;
        bool _started;

        public MatchDirector(SimData data, IEnumerable<string> plan, Action<string> log = null)
        {
            _data = data;
            _log = log ?? (_ => { });
            var libraries = new[] { new ActionLibrary(data.P1, data.Rules.Config), new ActionLibrary(data.P2, data.Rules.Config) };
            int number = 0;
            foreach (var raw in plan)
            {
                number++;
                string line = raw.Trim();
                if (line == "" || line[0] == '#') continue;
                if (line.StartsWith("round")) { _rounds.Add(new List<Exchange>()); continue; }
                var part = line.Split('|');
                int who = int.Parse(part[0]) - 1;
                string where = part[1].Trim(), answer = part[3].Trim();
                var x = new Exchange
                {
                    Who = who, Line = number, Text = part[2].Trim(), Answer = answer,
                    AtOnce = where[0] == '!', OnTheFloor = where[0] == '+', Distance = Units.Cm(int.Parse(where.TrimStart('!', '+'))),
                    Steps = Read(part[2], libraries[who]),
                };
                int at = answer.IndexOf('@');
                if (at > 0) { x.Reply = Read(answer.Substring(0, at), libraries[1 - who]); x.ReplyAt = int.Parse(answer.Substring(at + 1)); x.Answer = "reply"; }
                _rounds[_rounds.Count - 1].Add(x);
            }
        }

        static Step[] Read(string text, ActionLibrary moves)
        {
            var steps = new List<Step>();
            foreach (var word in text.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries))
            {
                if (word == "PARRY") { steps.Add(Step.Hold(5, 26, ParryButtons)); continue; }
                if (word == "RUSH")
                {
                    steps.Add(Step.Hold(5, 4, ParryButtons)); steps.Add(Step.Hold(6, 2, ParryButtons)); steps.Add(Step.Hold(5, 2, ParryButtons));
                    steps.Add(Step.Hold(6, 2, ParryButtons)); steps.Add(Step.Hold(6, 9));
                    continue;
                }
                if (word[0] == 'w') { steps.Add(Step.Hold(5, int.Parse(word.Substring(1)))); continue; }
                var route = ComboRoutes.Parse(word, ComboTier.Best, RouteNeeds.None, word, moves) ?? throw new ArgumentException($"{moves.Table.Name} has no {word}");
                steps.AddRange(route.Steps);
            }
            return steps.ToArray();
        }

        /// <summary>Both start every round with full Super gauges, so that each round can show its supers.</summary>
        public static bool FillSuper(ref GameState g, in RulesConfig c)
        {
            if (g.Round.Phase != RoundPhase.Ready || g.Round.PhaseFrame > 1) return false;
            g.P1.Super = g.P2.Super = c.SuperBar * c.SuperBars;
            return true;
        }

        public void Tick(in GameState g, out InputFrame p1, out InputFrame p2)
        {
            p1 = p2 = InputFrame.Neutral;
            if (g.Round.Phase != RoundPhase.Fight) { _started = false; return; }
            if (!_started)
            {
                _started = true;
                _round++;
                _next = 0;
                Rest(10);
            }
            var list = _rounds[Math.Min(_round, _rounds.Count - 1)];
            var x = list[Math.Min(_next, list.Count - 1)];
            var me = x.Who == 0 ? g.P1 : g.P2;
            var foe = x.Who == 0 ? g.P2 : g.P1;
            InputFrame mine = InputFrame.Neutral, theirs = InputFrame.Neutral;
            int apart = Math.Abs(me.X - foe.X);

            if (_stage == Stage.Breathe && (x.AtOnce || --_timer <= 0)) { _stage = Stage.Approach; _timer = 0; }
            if (_stage == Stage.Approach)
            {
                bool ready = me.ActionId.IsNeutral() && (x.OnTheFloor || foe.ActionId.IsNeutral() || x.AtOnce && !foe.ActionId.IsReaction());
                int off = apart - x.Distance;
                _timer++;
                bool there = Math.Abs(off) <= Units.Cm(5) || _timer > 150;
                if (ready && there && _still < (x.Text.StartsWith("236") ? MotionGap : 0)) _still++;    // a step forward and then 236 would read as 623
                else if (ready && there)
                {
                    _stage = Stage.Act;
                    _acted = 0;
                    _still = 0;
                    _attack.Begin(x.Steps, x.Steps.Length, 0);
                    _reply.Clear();
                    _log($"{g.Frame,6} r{g.Round.Round} {g.Round.TimerSeconds(_data.Rules.Config),2}s L{x.Line,3} P{x.Who + 1} {x.Text} vs {x.Answer} at {apart / Units.Cm(1)} cm x {me.X / Units.Cm(1)}  health {g.P1.Health}/{g.P2.Health} drive {g.P1.Drive / 1000}/{g.P2.Drive / 1000} super {g.P1.Super / 1000}/{g.P2.Super / 1000}");
                }
                else Walk(g, me, foe, off, ref mine, ref theirs);
            }
            if (_stage == Stage.Act)
            {
                uint rng = 1;
                mine = _attack.Next(me, foe, _data.Character(x.Who), _data.Rules.Config, ref rng, 0);
                if (x.Reply != null && _acted == x.ReplyAt) _reply.Begin(x.Reply, x.Reply.Length, 0);
                theirs = x.Reply != null ? _reply.Next(foe, me, _data.Character(1 - x.Who), _data.Rules.Config, ref rng, 0) : Answer(x, g, me, foe);
                _acted++;
                bool busy = _attack.Active || _reply.Active || me.InMove || me.Airborne || Flying(g) || me.ActionId == ActionId.ThrowHold
                            || !me.ActionId.IsNeutral() && me.ActionId != ActionId.Landing || foe.InMove || foe.ActionId.IsBlockstun() || foe.ActionId.IsHitstun();
                if (!busy && _acted > 6 || _acted > 400)
                {
                    if (_attack.Aborted) _log($"         L{x.Line} CUT SHORT after {_attack.HitsConfirmed} hits");
                    _next++;
                    Rest(4 + Rng.Range(ref _rng, 9));
                }
            }
            p1 = x.Who == 0 ? mine : theirs;
            p2 = x.Who == 0 ? theirs : mine;
        }

        void Rest(int frames) { _stage = Stage.Breathe; _timer = frames; }

        /// <summary>To the distance: the attacker closes in (with a dash from far away); to get further apart both step back, the other one only when it must.</summary>
        void Walk(in GameState g, in FighterState me, in FighterState foe, int off, ref InputFrame mine, ref InputFrame theirs)
        {
            if (--_drift <= 0)
            {
                _drift = 9 + Rng.Range(ref _rng, 14);
                int pick = Rng.Range(ref _rng, 10);
                _driftPad = pick < 3 ? 6 : pick < 6 ? 4 : pick < 8 ? 2 : 5;
            }
            if (off > 0)
            {
                int beat = _timer % 24;
                bool dash = off > Units.Cm(130) && beat < 3;
                mine = Pad(dash && beat == 1 ? 5 : 6, me);
                theirs = off < Units.Cm(40) ? InputFrame.Neutral : Pad(_driftPad, foe);
            }
            else
            {
                int room = _data.Rules.Config.StageHalfWidth - Units.Cm(60);
                bool wall = me.Facing > 0 ? me.X < -room : me.X > room;
                int beat = _timer % 28;
                bool dash = off < -Units.Cm(80) && beat < 3;
                mine = wall ? Pad(5, me) : Pad(dash && beat == 1 ? 5 : 4, me);
                theirs = wall || off < -Units.Cm(120) ? Pad(4, foe) : InputFrame.Neutral;
            }
        }

        InputFrame Answer(Exchange x, in GameState g, in FighterState me, in FighterState foe)
        {
            float? ball = Ball(g, x.Who, foe);
            bool near = ball.HasValue && ball.Value < Units.Cm(110);
            bool striking = me.InMove && me.ActionFrame >= _data.Character(x.Who).MoveFor(me.Action).Startup - 3 && (!Shoots(me, x.Who) || near);
            bool threat = striking || near || foe.ActionId.IsBlockstun() || me.Airborne && me.VelY < 0;
            switch (x.Answer)
            {
                case "crouch": return Pad(2, foe);
                case "block": return threat ? Pad(4, foe) : InputFrame.Neutral;
                case "low": return Pad(threat ? 1 : 2, foe);
                case "tech": return foe.ActionId == ActionId.Thrown && foe.ActionFrame == 3 ? new InputFrame(InputBits.LP | InputBits.LK) : InputFrame.Neutral;
                case "parry": return threat || foe.ActionId == ActionId.Parry && ball.HasValue ? new InputFrame(ParryButtons) : InputFrame.Neutral;
                case "over": return ball.HasValue && ball.Value < Units.Cm(230) && ball.Value > 0 ? Pad(9, foe) : InputFrame.Neutral;
                default: return InputFrame.Neutral;
            }
        }

        bool Shoots(in FighterState f, int player) => _data.Character(player).MoveFor(f.Action).Projectile != null;

        /// <summary>How far the ball of a player still is from the opponent, or null.</summary>
        static float? Ball(in GameState g, int owner, in FighterState foe)
        {
            var set = g.Projectiles;
            for (int i = 0; i < ProjectileSet.Capacity; i++)
                if (ProjectileSet.At(ref set, i) is { Active: true } p && p.Owner == owner) return (foe.X - p.X) * p.Facing;
            return null;
        }

        static bool Flying(in GameState g)
        {
            var set = g.Projectiles;
            for (int i = 0; i < ProjectileSet.Capacity; i++)
                if (ProjectileSet.At(ref set, i).Active) return true;
            return false;
        }

        static InputFrame Pad(int numpad, in FighterState f) => InputFrame.FromNumpad(numpad, f.Facing);
    }
}
