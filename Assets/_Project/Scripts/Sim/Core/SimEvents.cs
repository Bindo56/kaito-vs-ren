namespace ConceptHaus.Fighting.Sim
{
    public enum SimEventType : byte
    {
        Jump,
        Land,
        DashForward,
        DashBack,
        MoveStart,
        Hit,
        Block,
        Throw,
        ThrowTech,
        ProjectileSpawn,
        Knockdown,
        RoundStart,
        KO,
        TimeOver,
        MatchOver,
        Parry,
        DriveRush,
        Burnout,
        BurnoutEnd,
        Armor,
        WallSplat,
        Crumple,
        SuperStart,
    }

    public struct SimEvent
    {
        public SimEventType Type;
        public byte Player;     // who the event is about (the attacker for Hit / Block)
        public int Frame;
        public int Value;       // damage for Hit, move row for MoveStart
        public int X, Y;        // contact point for Hit / Block
    }

    /// <summary>
    /// Output-only queue the sim appends to (sounds, effects, HUD). Never read back by the sim, so it is
    /// not part of the rolled-back state. Fixed capacity: no allocation per tick.
    /// </summary>
    public sealed class SimEvents
    {
        readonly SimEvent[] _events;

        public SimEvents(int capacity = 64) { _events = new SimEvent[capacity]; }

        public int Count { get; private set; }
        public SimEvent this[int index] => _events[index];

        public void Clear() => Count = 0;

        public void Add(SimEventType type, int player, int frame, int value = 0, int x = 0, int y = 0)
        {
            if (Count == _events.Length) return; // full: drop, presentation only
            _events[Count++] = new SimEvent { Type = type, Player = (byte)player, Frame = frame, Value = value, X = x, Y = y };
        }
    }
}
