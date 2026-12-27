using System.Collections.Generic;
using ConceptHaus.Fighting.Sim;

namespace ConceptHaus.Fighting.View.Sound
{
    /// <summary>
    /// Remembers what has been heard, so that a rollback, which runs the same frames again, never plays a sound twice.
    /// Holds the last few hundred keys. No Unity objects, so it can be tested alone.
    /// </summary>
    public sealed class SoundMemory
    {
        readonly HashSet<long> _keys = new HashSet<long>();
        readonly Queue<long> _order = new Queue<long>();
        readonly int _capacity;

        public SoundMemory(int capacity = 256) => _capacity = capacity;

        /// <summary>True the first time a key is asked for.</summary>
        public bool First(long key)
        {
            if (!_keys.Add(key)) return false;
            _order.Enqueue(key);
            if (_order.Count > _capacity) _keys.Remove(_order.Dequeue());
            return true;
        }

        /// <summary>A new match counts its frames from 0 again.</summary>
        public void Forget()
        {
            _keys.Clear();
            _order.Clear();
        }

        /// <summary>The key of something that happens on a frame of the fight. <paramref name="what"/> tells apart what falls on the same frame.</summary>
        public static long Key(int frame, int player, int what) => ((long)frame << 24) | ((long)(player & 0xF) << 20) | (long)(what & 0xFFFFF);

        /// <summary>The key of an event. After a rollback the same blow can do other damage; it is still the same blow.</summary>
        public static long Key(in SimEvent e) => Key(e.Frame, e.Player, ((int)e.Type << 12) | (e.Type == SimEventType.Hit || e.Type == SimEventType.Block ? 0 : e.Value & 0xFFF));
    }
}
