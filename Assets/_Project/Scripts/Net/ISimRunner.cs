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
        GameState _state;

        public SimEvents Events { get; } = new SimEvents();
        public ref GameState State => ref _state;

        public SimRunner(GameState initial, SimData data, int capacity = RollbackSettings.DefaultStateRing)
        {
            _state = initial;
            _data = data;
            _saved = new GameState[capacity];
            _savedFrame = new int[capacity];
            for (int i = 0; i < capacity; i++) _savedFrame[i] = -1;
        }

        public void Save(int frame)
        {
            int slot = frame % _saved.Length;
            _saved[slot] = _state;
            _savedFrame[slot] = frame;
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
        }

        public uint Hash() => GameState.Hash(ref _state);
    }
}
