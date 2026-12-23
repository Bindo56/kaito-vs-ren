using System.Collections.Generic;
using ConceptHaus.Fighting.Sim;

namespace ConceptHaus.Fighting.Net
{
    /// <summary>
    /// The game as <see cref="RollbackSession"/> sees it: a state that can be saved per frame, loaded back
    /// and stepped with both players' inputs.
    /// </summary>
    public interface ISimRunner
    {
        /// <summary>Stores the current state as the state at the start of <paramref name="frame"/>.</summary>
        void Save(int frame);
        /// <summary>Restores the state saved for <paramref name="frame"/>.</summary>
        void Load(int frame);
        void Step(InputFrame p1, InputFrame p2);
        uint Hash();
    }

    /// <summary>
    /// <see cref="ISimRunner"/> over <see cref="Simulation.Step"/> with a ring of saved
    /// <see cref="GameState"/> copies. A save is a struct copy; nothing allocates after construction.
    /// </summary>
    public sealed class SimRunner : ISimRunner
    {
        readonly SimData _data;
        readonly GameState[] _saved;
        readonly int[] _savedFrame;
        readonly List<SimEvent>[] _reported;
        readonly List<SimEvent> _fresh = new List<SimEvent>(64);
        GameState _state;
        int _frame;
        int _newestFrame = -1;

        public SimEvents Events { get; } = new SimEvents();
        public ref GameState State => ref _state;

        /// <summary>
        /// Events to play that have not been handed out yet, each once. A replayed frame adds only what its
        /// first run missed, such as a hit that a late remote input made real.
        /// </summary>
        public IReadOnlyList<SimEvent> FreshEvents => _fresh;
        public void ClearFreshEvents() => _fresh.Clear();

        public SimRunner(GameState initial, SimData data, int capacity = RollbackSettings.DefaultStateRing)
        {
            _state = initial;
            _data = data;
            _saved = new GameState[capacity];
            _savedFrame = new int[capacity];
            _reported = new List<SimEvent>[capacity];
            for (int i = 0; i < capacity; i++)
            {
                _savedFrame[i] = -1;
                _reported[i] = new List<SimEvent>(16);
            }
        }

        public void Save(int frame)
        {
            int slot = frame % _saved.Length;
            _saved[slot] = _state;
            _savedFrame[slot] = frame;
            _frame = frame;
        }

        public void Load(int frame)
        {
            int slot = frame % _saved.Length;
            if (_savedFrame[slot] != frame)
                throw new System.InvalidOperationException($"No saved state for frame {frame}");
            _state = _saved[slot];
        }

        public void Step(InputFrame p1, InputFrame p2)
        {
            Events.Clear();
            Simulation.Step(ref _state, p1, p2, _data, Events);
            ReportNewEvents();
        }

        void ReportNewEvents()
        {
            var reported = _reported[_frame % _reported.Length];
            if (_frame > _newestFrame)
            {
                _newestFrame = _frame;
                reported.Clear();
            }
            for (int i = 0; i < Events.Count; i++)
            {
                var e = Events[i];
                // The contact point may shift a little on a replay; that is still the same event.
                bool known = false;
                foreach (var r in reported)
                    if (r.Type == e.Type && r.Player == e.Player && r.Value == e.Value) { known = true; break; }
                if (known) continue;
                reported.Add(e);
                if (_fresh.Count < _fresh.Capacity) _fresh.Add(e); // full: nobody is playing them
            }
        }

        public uint Hash() => GameState.Hash(ref _state);
    }
}
