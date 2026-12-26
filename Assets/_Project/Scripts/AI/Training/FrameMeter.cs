using ConceptHaus.Fighting.Sim;

namespace ConceptHaus.Fighting.AI
{
    /// <summary>
    /// Training readout for P1: startup of the last move that connected, frame advantage after the last
    /// hit or block (positive means P1 recovers first), and the damage of the last hit and combo. Advantage
    /// is measured from the frames each fighter is free to act again, so hitstop and pushback are included,
    /// the same way the game plays.
    /// </summary>
    public sealed class FrameMeter
    {
        /// <summary>Give up measuring after this long (a knockdown or a long reset).</summary>
        const int MeasureLimit = 300;

        public int Startup { get; private set; }
        public int Advantage { get; private set; }
        public bool HasAdvantage { get; private set; }
        public bool OnBlock { get; private set; }
        public int LastDamage { get; private set; }
        public int ComboDamage { get; private set; }
        public int ComboHits { get; private set; }

        int _moveStart = -1;
        bool _connectedSinceStart;
        bool _measuring;
        bool _pendingBlock;
        int _frozenSinceStart;
        byte _prevFreeze;
        int _held;
        int _measureFrom;
        int _freeP1 = -1, _freeP2 = -1;

        public void Reset()
        {
            Startup = Advantage = LastDamage = ComboDamage = ComboHits = 0;
            HasAdvantage = OnBlock = false;
            _moveStart = -1;
            _measuring = false;
        }

        /// <summary>A hit or block is still being measured.</summary>
        public bool Measuring => _measuring;

        /// <summary>Call once per tick, after the tick ran, with the events it produced.</summary>
        public void Step(in GameState s, SimEvents events)
        {
            // Slow motion does not change the frames of a move, only how long one takes.
            if (s.Slow.Held) { _held++; return; }
            int now = s.Frame - _held;
            // A tick that ran while the fight was frozen for a super flash is not part of startup.
            if (_prevFreeze > 0) _frozenSinceStart++;
            _prevFreeze = s.SuperFreeze;

            for (int i = 0; i < events.Count; i++)
            {
                var e = events[i];
                switch (e.Type)
                {
                    case SimEventType.MoveStart when e.Player == 0:
                        _moveStart = now;
                        _connectedSinceStart = false;
                        _frozenSinceStart = 0;
                        break;
                    case SimEventType.Hit:
                    case SimEventType.Block:
                        if (e.Player != 0) break;
                        if (_moveStart >= 0 && !_connectedSinceStart) Startup = now - _moveStart + 1 - _frozenSinceStart;
                        _connectedSinceStart = true;
                        _pendingBlock = e.Type == SimEventType.Block;
                        if (!_pendingBlock) LastDamage = e.Value;
                        // The last finished reading stays up until this one is known.
                        _measuring = true;
                        _measureFrom = now;
                        _freeP1 = _freeP2 = -1;
                        break;
                }
            }

            if (s.P2.ComboHits > 0)
            {
                ComboHits = s.P2.ComboHits;
                ComboDamage = s.P2.ComboDamage;
            }

            if (!_measuring) return;
            if (_freeP1 < 0 && Free(in s.P1)) _freeP1 = now;
            if (_freeP2 < 0 && Free(in s.P2)) _freeP2 = now;
            if (_freeP1 >= 0 && _freeP2 >= 0)
            {
                Advantage = _freeP2 - _freeP1;
                OnBlock = _pendingBlock;
                HasAdvantage = true;
                _measuring = false;
            }
            else if (now - _measureFrom > MeasureLimit) _measuring = false;
        }

        /// <summary>Able to act: standing, crouching or walking.</summary>
        public static bool Free(in FighterState f) => f.ActionId.IsNeutral();
    }
}
