namespace ConceptHaus.Fighting.Sim
{
    /// <summary>
    /// Round flow inside the sim: Ready (inputs ignored), Fight with the timer, KO / Time Over play-out,
    /// best of N, the finisher after the K.O. that decides the match, and a restart when Start is pressed after the match.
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
        public static void PreTick(ref GameState s, ref InputFrame p1, ref InputFrame p2, SimData data)
        {
            var c = data.Rules.Config;
            if (s.Round.Phase == RoundPhase.MatchOver && (p1.Has(InputBits.Start) || p2.Has(InputBits.Start)))
            {
                StartMatch(ref s, c);
            }

            if (s.Round.Phase == RoundPhase.Finish) ReadFinisher(ref s, p1, p2, data);
            if (s.Round.Phase != RoundPhase.Fight)
            {
                p1 = InputFrame.Neutral;
                p2 = InputFrame.Neutral;
            }
        }

        /// <summary>After hits are applied: timer, KO and time-over checks, phase changes.</summary>
        public static void PostTick(ref GameState s, SimData data, SimEvents events)
        {
            var c = data.Rules.Config;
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
                        if (EndsInFinish(s, data)) KeepUp(ref Loser(ref s), c);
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
                    if (EndsInFinish(s, data))
                    {
                        KeepUp(ref Loser(ref s), c);
                        GiveWay(ref Loser(ref s), Winner(ref s), data.Character(r.LastWinner - 1));
                        if (r.PhaseFrame >= FinishDelay && ReadyToFinish(ref s) || r.PhaseFrame >= LongestWait)
                        {
                            r.Phase = RoundPhase.Finish;
                            r.PhaseFrame = 0;
                            r.FinishInput = default;
                        }
                        break;
                    }
                    if (r.PhaseFrame >= c.RoundEndFrames) EndRound(ref s, c, events);
                    break;

                case RoundPhase.Finish:
                    if (r.PhaseFrame < c.FinishWindowFrames) break;
                    // nothing was entered: the loser goes down by themselves
                    ref var loser = ref Loser(ref s);
                    loser.Start(ActionId.KO);
                    loser.HitZone = HitZone.Slumped;
                    EndRound(ref s, c, events);
                    break;

                case RoundPhase.Finisher:
                    if (r.PhaseFrame >= Finishers.Get(r.Finisher).Frames) EndRound(ref s, c, events);
                    break;
            }
        }

        // ------------------------------------------------------------------ finishers

        /// <summary>Fight frames between the K.O. and the time for a finisher, at least and at most.</summary>
        const int FinishDelay = 75, LongestWait = 420;
        /// <summary>Frames it takes the beaten fighter to drop on one knee.</summary>
        public const int KneelFrames = 52;

        /// <summary>This K.O. has decided the match for one fighter, who has a finisher to end it with.</summary>
        public static bool EndsInFinish(in GameState s, SimData data)
        {
            var r = s.Round;
            var c = data.Rules.Config;
            if (r.Phase != RoundPhase.KO || c.FinishWindowFrames <= 0) return false;
            if (r.LastWinner is 1 or 2 && (r.LastWinner == 1 ? s.P1.Health : s.P2.Health) <= 0) return false; // hit by something still on its way
            if (r.LastWinner == 1) return r.P1Wins + 1 >= c.RoundsToWin && Finishers.Has(data.P1.Name);
            return r.LastWinner == 2 && r.P2Wins + 1 >= c.RoundsToWin && Finishers.Has(data.P2.Name);
        }

        static ref FighterState Loser(ref GameState s) => ref GameState.Fighter(ref s, s.Round.LastWinner == 1 ? 1 : 0);
        static ref FighterState Winner(ref GameState s) => ref GameState.Fighter(ref s, s.Round.LastWinner == 1 ? 0 : 1);

        /// <summary>
        /// The blow that decides the match does not put the loser down for good: hit on their feet they stagger and stay up, and out
        /// of the air or a throw they fall and get up once more. Asked every frame, as the rest of a super may still hit them.
        /// </summary>
        static void KeepUp(ref FighterState v, in RulesConfig c)
        {
            if (v.ActionId != ActionId.KO) return;
            if (!v.Airborne)
            {
                v.Start(ActionId.Knockdown);
                v.Stun = (short)c.KnockdownFrames;
            }
            else if (v.Y <= 1)
            {
                int away = v.VelX != 0 ? Units.Sign(v.VelX) : -v.Facing;
                v.Start(ActionId.Hitstun);
                v.Stun = StaggerFrames;
                v.HitHeavy = true;
                v.Flags &= ~(FighterFlags.Airborne | FighterFlags.KnockdownOnLanding);
                v.Y = v.VelX = v.VelY = 0;
                v.Pushback = Units.Cm(35);
                v.PushDir = (sbyte)away;
            }
            else v.Start(ActionId.AirHit);
        }

        const short StaggerFrames = 34;

        /// <summary>
        /// The loser does not come back to the stance from the last blow first: the legs give way while the body still leans back from it,
        /// as soon as the move that struck has no more hits to come.
        /// </summary>
        static void GiveWay(ref FighterState v, in FighterState winner, CharacterTable winners)
        {
            if (v.ActionId != ActionId.Hitstun && v.ActionId != ActionId.CrouchHitstun) return;
            if (v.Hitstop > 0 || v.ActionFrame <= ReelFrames) return;
            if (winner.InMove && winners.IsMove(winner.Action))
            {
                var m = winners.MoveFor(winner.Action);
                if (winner.ActionFrame < m.Startup + m.Active) return;
            }
            v.ResetCombo();
            v.Stun = 0;
            v.Start(ActionId.Dazed);
        }

        /// <summary>Frames of the hit reaction until the body has gone as far back as it goes.</summary>
        const int ReelFrames = 10;

        static bool ReadyToFinish(ref GameState s)
        {
            ref var winner = ref Winner(ref s);
            return Loser(ref s).ActionId == ActionId.Dazed && Loser(ref s).ActionFrame > KneelFrames && winner.ActionId.IsNeutral() && !winner.Airborne;
        }

        static void ReadFinisher(ref GameState s, InputFrame p1, InputFrame p2, SimData data)
        {
            ref var r = ref s.Round;
            r.FinishInput.Push(r.LastWinner == 1 ? p1 : p2);
            var id = Finishers.Read(ref r.FinishInput, Winner(ref s).Facing, data.Character(r.LastWinner - 1).Name);
            if (id == FinisherId.None) return;
            r.Finisher = id;
            r.Phase = RoundPhase.Finisher;
            r.PhaseFrame = 0;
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
