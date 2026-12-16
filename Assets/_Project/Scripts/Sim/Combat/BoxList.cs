namespace ConceptHaus.Fighting.Sim
{
    /// <summary>Up to four boxes on the stack (hurtboxes for one fighter on one frame). No allocation.</summary>
    public struct BoxList
    {
        public const int Capacity = 4;
        Box _a, _b, _c, _d;
        public int Count;

        public void Add(in Box box)
        {
            switch (Count)
            {
                case 0: _a = box; break;
                case 1: _b = box; break;
                case 2: _c = box; break;
                case 3: _d = box; break;
                default: return;
            }
            Count++;
        }

        public Box this[int i] => i == 0 ? _a : i == 1 ? _b : i == 2 ? _c : _d;

        public bool Overlaps(in Box box)
        {
            for (int i = 0; i < Count; i++) if (this[i].Overlaps(box)) return true;
            return false;
        }

        /// <summary>Centre of the first overlap, for hit sparks.</summary>
        public bool FirstOverlap(in Box box, out int x, out int y)
        {
            for (int i = 0; i < Count; i++)
            {
                var h = this[i];
                if (!h.Overlaps(box)) continue;
                x = (Units.Max(h.Left, box.Left) + Units.Min(h.Right, box.Right)) / 2;
                y = (Units.Max(h.Bottom, box.Bottom) + Units.Min(h.Top, box.Top)) / 2;
                return true;
            }
            x = y = 0;
            return false;
        }
    }
}
