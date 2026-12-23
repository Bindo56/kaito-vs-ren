using System.Collections.Generic;
using ConceptHaus.Fighting.Sim;

namespace ConceptHaus.Fighting.AI
{
    /// <summary>
    /// Follows P1 through one combo: which of its moves have been done in order, where it dropped, and
    /// whether it landed. Reads the state and events of each tick, and never changes them.
    /// </summary>
    public sealed class ComboDrill
    {
        /// <summary>One thing the player has to do: a move, or a Drive Rush when <see cref="Move"/> is null.</summary>
        public readonly struct Item
        {
            public readonly MoveInfo Move;
            public readonly bool FromJump;
            public Item(MoveInfo move, bool fromJump) { Move = move; FromJump = fromJump; }
            public bool IsDriveRush => Move == null;
        }

        readonly List<Item> _items = new List<Item>();
        bool _connected;

        public ComboRoute Route { get; private set; }
        public IReadOnlyList<Item> Items => _items;
        /// <summary>Items done so far in the current try.</summary>
        public int Progress { get; private set; }
        /// <summary>The last try landed every hit.</summary>
        public bool Landed { get; private set; }
        /// <summary>The item the last try failed to connect (0-based), or -1.</summary>
        public int DroppedAt { get; private set; } = -1;
        public int TimesLanded { get; private set; }
        /// <summary>Off while the combo is only being shown.</summary>
        public bool Counting { get; set; } = true;

        public void Set(ComboRoute route)
        {
            Route = route;
            _items.Clear();
            if (route != null)
                foreach (var s in route.Steps)
                {
                    if (s.Kind == StepKind.Press || s.Kind == StepKind.JumpIn) _items.Add(new Item(s.Move, s.Kind == StepKind.JumpIn));
                    else if (s.Kind == StepKind.DriveRush) _items.Add(new Item(null, false));
                }
            TimesLanded = 0;
            Restart();
        }

        /// <summary>Back to the first move, keeping the count of successes.</summary>
        public void Restart()
        {
            Progress = 0;
            Landed = false;
            DroppedAt = -1;
            _connected = false;
        }

        /// <summary>Call once per tick, after the tick ran, with the events it produced.</summary>
        public void Step(in GameState s, SimEvents events)
        {
            if (Route == null) return;
            for (int i = 0; i < events.Count; i++)
            {
                var e = events[i];
                if (e.Player != 0) continue;
                if (e.Type == SimEventType.MoveStart) Did(e.Value, in s);
                else if (e.Type == SimEventType.DriveRush) Did(-1, in s);
                else if (e.Type == SimEventType.Hit)
                {
                    _connected = true;
                    if (!Landed && Progress == _items.Count && s.P2.ComboHits >= Route.Hits)
                    {
                        Landed = true;
                        if (Counting) TimesLanded++;
                    }
                }
            }
            // The opponent is free again and nothing is on its way: the try is over.
            if (!Landed && Progress > 0 && s.P2.ComboHits == 0 && s.P1.ActionId.IsNeutral() && !s.P1.Airborne) Drop();
        }

        void Did(int row, in GameState s)
        {
            if (Landed) Restart();
            if (Progress > 0 && Progress < _items.Count && Is(_items[Progress], row) && StillRunning(in s))
            {
                Progress++;
                _connected = false;
                return;
            }
            if (Progress > 0) Drop();
            if (!Is(_items[0], row)) return;
            Progress = 1;
            _connected = false;
            DroppedAt = -1;
        }

        /// <summary>The last item hit (a Drive Rush has nothing to hit with) and the opponent is still in the combo.</summary>
        bool StillRunning(in GameState s) =>
            (_connected || _items[Progress - 1].IsDriveRush) && s.P2.ComboHits > 0;

        /// <summary>The failed item is the last one done if it never hit, else the one that should have followed.</summary>
        void Drop()
        {
            bool hit = _connected || _items[Progress - 1].IsDriveRush;
            DroppedAt = hit && Progress < _items.Count ? Progress : Progress - 1;
            Progress = 0;
            _connected = false;
        }

        static bool Is(in Item item, int row) => item.IsDriveRush ? row < 0 : item.Move.Index == row;
    }
}
