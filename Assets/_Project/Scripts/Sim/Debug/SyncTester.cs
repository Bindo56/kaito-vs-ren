namespace ConceptHaus.Fighting.Sim
{
    /// <summary>
    /// Rollback self-check. Every tick it saves the state, steps forward, then loads the state from
    /// <see cref="Depth"/> frames ago and re-simulates with the recorded inputs. Any hash difference means
    /// something outside <see cref="GameState"/> affected the result, or the sim is not deterministic.
    /// Allocation-free after construction.
    /// </summary>
    public sealed class SyncTester
    {
        readonly RulesTable _rules;
        readonly SimEvents _events;
        readonly SimEvents _scratchEvents = new SimEvents();
        readonly GameState[] _saved;
        readonly InputFrame[] _p1;
        readonly InputFrame[] _p2;
        readonly uint[] _hashes;
        readonly int _ring;

        GameState _state;
        int _ticks;

        public int Depth { get; }
        public int Mismatches { get; private set; }
        public int FirstMismatchFrame { get; private set; } = -1;
        public ref GameState State => ref _state;
        public SimEvents Events => _events;

        public SyncTester(GameState initial, RulesTable rules, int depth = 8)
        {
            if (depth < 1) depth = 1;
            Depth = depth;
            _rules = rules;
            _state = initial;
            _events = new SimEvents();
            _ring = depth + 2;
            _saved = new GameState[_ring];
            _p1 = new InputFrame[_ring];
            _p2 = new InputFrame[_ring];
            _hashes = new uint[_ring];
        }

        /// <summary>Steps one tick and runs the rollback check. Returns false on a mismatch.</summary>
        public bool Advance(InputFrame p1, InputFrame p2)
        {
            int slot = _ticks % _ring;
            _saved[slot] = _state;
            _p1[slot] = p1;
            _p2[slot] = p2;

            _events.Clear();
            Simulation.Step(ref _state, p1, p2, _rules, _events);
            _ticks++;
            _hashes[_ticks % _ring] = GameState.Hash(ref _state);

            if (_ticks < Depth) return true;

            // Load the state from Depth ticks ago and replay forward, checking every frame on the way.
            int from = _ticks - Depth;
            var replay = _saved[from % _ring];
            bool ok = true;
            for (int t = from; t < _ticks; t++)
            {
                _scratchEvents.Clear();
                Simulation.Step(ref replay, _p1[t % _ring], _p2[t % _ring], _rules, _scratchEvents);
                if (GameState.Hash(ref replay) != _hashes[(t + 1) % _ring]) ok = false;
            }

            if (!ok)
            {
                Mismatches++;
                if (FirstMismatchFrame < 0) FirstMismatchFrame = _state.Frame;
            }
            return ok;
        }
    }
}
