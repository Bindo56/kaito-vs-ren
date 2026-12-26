namespace ConceptHaus.Fighting.Sim
{
    /// <summary>
    /// Round flow inside the sim: Ready (inputs ignored), Fight with the timer, KO / Time Over play-out,
    /// best of N, and a restart when Start is pressed after the match.
    /// </summary>
    public static class RoundLogic
    {
        public static void StartMatch(ref GameState s, in RulesConfig c)
        {
            s.Round = new RoundState { Round = 0 };
            StartRound(ref s, c);
        }

        public static void StartRound(ref GameState s, in RulesConfig c)
        {
            int half = c.StartDistance / 2;
            // Super carries over between rounds of a match; everything else starts fresh.
            bool firstRound = s.Round.Round == 0;
            int super1 = firstRound ? 0 : s.P1.Super, super2 = firstRound ? 0 : s.P2.Super;
            s.P1 = FighterState.Create(-half, +1, c);
            s.P2 = FighterState.Create(+half, -1, c);
            s.P1.Super = super1;
            s.P2.Super = super2;
            s.Projectiles = default;
            s.Slow = default;
            s.Round.Round++;
            s.Round.Phase = RoundPhase.Ready;
            s.Round.PhaseFrame = 0;
            s.Round.Timer = c.RoundTimerCounts * c.FramesPerTimerCount;
        }

        /// <summary>Before the fighters act: masks inputs outside the Fight phase and handles restart.</summary>
        public static void PreTick(ref GameState s, ref InputFrame p1, ref InputFrame p2, in RulesConfig c)
        {
            if (s.Round.Phase == RoundPhase.MatchOver && (p1.Has(InputBits.Start) || p2.Has(InputBits.Start)))
            {
                StartMatch(ref s, c);
            }

            if (s.Round.Phase != RoundPhase.Fight)
            {
                p1 = InputFrame.Neutral;
                p2 = InputFrame.Neutral;
            }
        }

        /// <summary>After hits are applied: timer, KO and time-over checks, phase changes.</summary>
        public static void PostTick(ref GameState s, in RulesConfig c, SimEvents events)
        {
            ref var r = ref s.Round;
            r.PhaseFrame++;
            switch (r.Phase)
            {
                case RoundPhase.Ready:
                    if (r.PhaseFrame >= c.RoundReadyFrames)
                    {
                        r.Phase = RoundPhase.Fight;
                        r.PhaseFrame = 0;
                        events.Add(SimEventType.RoundStart, 0, s.Frame);
                    }
                    break;

                case RoundPhase.Fight:
                    bool p1Down = s.P1.Health <= 0, p2Down = s.P2.Health <= 0;
                    if (p1Down || p2Down)
                    {
                        r.LastWinner = (byte)(p1Down && p2Down ? 3 : p2Down ? 1 : 2);
                        r.Phase = RoundPhase.KO;
                        r.PhaseFrame = 0;
                        events.Add(SimEventType.KO, p1Down ? 0 : 1, s.Frame);
                        break;
                    }
                    if (r.Timer > 0) r.Timer--;
                    if (r.Timer == 0)
                    {
                        r.LastWinner = (byte)(s.P1.Health == s.P2.Health ? 3 : s.P1.Health > s.P2.Health ? 1 : 2);
                        r.Phase = RoundPhase.TimeOver;
                        r.PhaseFrame = 0;
                        events.Add(SimEventType.TimeOver, 0, s.Frame);
                    }
                    break;

                case RoundPhase.KO:
                case RoundPhase.TimeOver:
                    // the pause of the last blow comes on top: the fall and the pose after it keep their time
                    if (s.P1.Hitstop > 0 || s.P2.Hitstop > 0) r.PhaseFrame--;
                    if (r.PhaseFrame >= c.RoundEndFrames) EndRound(ref s, c, events);
                    break;
            }
        }

        static void EndRound(ref GameState s, in RulesConfig c, SimEvents events)
        {
            ref var r = ref s.Round;
            if (r.LastWinner == 1 || r.LastWinner == 3) r.P1Wins++;
            if (r.LastWinner == 2 || r.LastWinner == 3) r.P2Wins++;

            bool p1Done = r.P1Wins >= c.RoundsToWin, p2Done = r.P2Wins >= c.RoundsToWin;
            if (p1Done || p2Done)
            {
                r.MatchWinner = (byte)(p1Done && p2Done ? 3 : p1Done ? 1 : 2);
                r.Phase = RoundPhase.MatchOver;
                r.PhaseFrame = 0;
                events.Add(SimEventType.MatchOver, r.MatchWinner == 2 ? 1 : 0, s.Frame);
                return;
            }
            StartRound(ref s, c);
        }
    }
}
