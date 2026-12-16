namespace ConceptHaus.Fighting.Sim
{
    /// <summary>Axis-aligned box on the fight plane, in world sim units.</summary>
    public struct Box
    {
        public int Left, Right, Bottom, Top;

        public Box(int left, int right, int bottom, int top)
        {
            Left = left; Right = right; Bottom = bottom; Top = top;
        }

        public int Width => Right - Left;
        public int Height => Top - Bottom;

        public bool Overlaps(in Box o) => Left < o.Right && o.Left < Right && Bottom < o.Top && o.Bottom < Top;

        public override string ToString() => $"[{Left}..{Right}] x [{Bottom}..{Top}]";
    }
}
