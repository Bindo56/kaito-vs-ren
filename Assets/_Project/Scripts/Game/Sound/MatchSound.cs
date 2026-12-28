using ConceptHaus.Fighting.Sim;
using ConceptHaus.Fighting.View.Sound;
using ConceptHaus.Fighting.View.Stage;
using UnityEngine;

namespace ConceptHaus.Fighting.Game
{
    /// <summary>
    /// The music, the calls and the street of a match, read from the runner once per picture. Sits beside the <see cref="MatchRunner"/>,
    /// which adds it.
    /// </summary>
    [DefaultExecutionOrder(1060)] // after the street
    public sealed class MatchSound : MonoBehaviour
    {
        const float SuperRoom = 0.65f;

        MatchRunner _runner;
        readonly StreetSound _street = new StreetSound();
        bool _superHeld;
        int _second = -1;

        /// <summary>A match is on the screen, and not a menu in front of an empty stage.</summary>
        public bool InMatch { get; set; }

        void Awake() => _runner = GetComponent<MatchRunner>();

        void LateUpdate()
        {
            if (_runner == null || _runner.Data == null) return;
            ref readonly var s = ref _runner.State;
            var r = s.Round;
            bool over = r.Phase == RoundPhase.MatchOver, paused = InMatch && _runner.Paused && !over;
            GameSound.FightPaused = paused;
            bool film = _runner.Film != null, intro = _runner.InIntro;
            _street.Picture(InkStreet.Current, !InMatch || intro || film ? 0f : paused ? 0.4f : 1f, Mathf.Min(Time.unscaledDeltaTime, 0.1f));
            if (!InMatch) return;

            // The entrances and the finishers bring their own sound.
            bool entering = intro && _runner.IntroTime < _runner.Intro.CutTime; // the fight music comes in under the wipe
            GameMusic.Show(entering || film || over ? GameMusic.Tune.None : GameMusic.Tune.Fight, r.Round);
            GameMusic.Muffle = paused || s.SuperFreeze > 0 || r.Phase == RoundPhase.Finish; // END IT: only a low pulse is left
            if (s.SuperFreeze > 0 && !_superHeld) GameSound.Energy.Duck(SuperRoom, s.SuperFreeze / (float)Simulation.TicksPerSecond);
            _superHeld = s.SuperFreeze > 0;

            var c = _runner.Rules.Config;
            float lowest = Mathf.Min(s.P1.Health, s.P2.Health) / (float)c.MaxHealth;
            bool training = _runner.Setup.Mode == GameMode.Training;
            int left = r.TimerSeconds(c);
            bool hurry = !training && r.Phase == RoundPhase.Fight && left <= 10;
            GameSound.Energy.Floor = r.Phase == RoundPhase.Ready ? 0.3f : r.Phase == RoundPhase.Fight ? FightStir.Floor(training ? 1f : lowest, r.P1Wins + 1 >= c.RoundsToWin && r.P2Wins + 1 >= c.RoundsToWin, hurry) : 0f;
            if (!paused && !intro) Calls(s, r, hurry, left);
        }

        /// <summary>The big words of the HUD. Read from the state, so each is asked for only once a match.</summary>
        void Calls(in GameState s, in RoundState r, bool hurry, int left)
        {
            if (hurry && left != _second && left > 0) Call(s, 100 + left, left <= 3 ? "Timer_Last" : "Timer");
            _second = left;
            // the sim's frame does not go on in these phases' first picture on every machine alike, so the round stands for it
            switch (r.Phase)
            {
                case RoundPhase.Ready when _runner.Setup.Mode != GameMode.Training:
                    Call(s, 1, "Call_Round");
                    if (r.PhaseFrame >= _runner.Rules.Config.RoundReadyFrames * 2 / 3) Call(s, 2, "Call_Fight");
                    break;
                case RoundPhase.KO when _runner.PhaseIsFinal: Call(s, 3, "Call_KO"); break;
                case RoundPhase.TimeOver: Call(s, 4, "Call_Time"); break;
                case RoundPhase.Finish: Call(s, 5, "Call_EndIt"); break;
            }
            if (_runner.PosingWinner != 0) Call(s, 6, "Win");
        }

        static void Call(in GameState s, int which, string id)
        {
            if (GameSound.Once(SoundMemory.Key(-1 - s.Round.Round, 0, which))) GameSound.Play(SoundArea.Menu, id);
        }
    }
}
