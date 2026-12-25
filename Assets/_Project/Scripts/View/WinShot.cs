using UnityEngine;

namespace ConceptHaus.Fighting.View
{
    /// <summary>
    /// The picture at the end of a match: the winner large, the whole loser beside them, and room for the winner's name that
    /// is clear of both. A loser who lies on the floor has the name above them; next to one who stands it goes to the winner's
    /// other side. If they are too far apart for one picture the winner is shown alone, and the loser is then wholly outside it.
    /// </summary>
    public readonly struct WinShot
    {
        /// <summary>Closest and furthest the camera stands. Further away the winner would be less than half the picture high.</summary>
        public const float Near = 4.3f, Far = 5.6f;
        /// <summary>Metres kept on either side of the winner's middle, past the loser's end, and for the name.</summary>
        public const float WinnerRoom = 0.85f, LoserRoom = 0.25f, NameRoom = 2.45f;
        /// <summary>Metres of floor under the fighters that the picture shows, whatever the distance.</summary>
        const float FloorRoom = 0.515f;
        const float HalfHeight = 0.36397f; // tan 20 degrees, half the camera's view
        /// <summary>Share of the picture beside the winner on the side without the name.</summary>
        const float Aside = 0.3f;

        public readonly float X, Distance;
        /// <summary>1 when the name goes right of the winner, -1 when left.</summary>
        public readonly int NameSide;
        public readonly bool Both;
        public float Height => Distance * HalfHeight - FloorRoom;

        WinShot(float x, float distance, int nameSide, bool both) { X = x; Distance = distance; NameSide = nameSide; Both = both; }

        /// <summary>Metres from the winner's middle to their elbows, where the name may begin.</summary>
        const float Elbows = 0.6f;

        /// <summary>The middle of the room for the name, as a share of the picture's width from the left.</summary>
        public float NameAt(float winner, float widthPerMetre)
        {
            float width = Distance * widthPerMetre, edge = X + NameSide * width * 0.5f;
            return 0.5f + ((winner + NameSide * Elbows + edge) * 0.5f - X) / width;
        }

        /// <param name="winner">World X of the winner.</param>
        /// <param name="loserLeft">World X of the loser's two ends as drawn, from head to foot or fist to fist.</param>
        /// <param name="lying">The loser is on the floor, so there is room above them.</param>
        /// <param name="widthPerMetre">Width of the picture at the fighters over the camera's distance.</param>
        public static WinShot Frame(float winner, float loserLeft, float loserRight, bool lying, float widthPerMetre)
        {
            int side = (loserLeft + loserRight) * 0.5f >= winner ? 1 : -1;
            // measured from the winner towards the loser
            float end = Mathf.Max(side > 0 ? loserRight - winner : winner - loserLeft, 0f) + LoserRoom;
            float other = Mathf.Max(side > 0 ? winner - loserLeft : loserRight - winner, 0f) + LoserRoom; // a body across the winner's feet
            float behind = Mathf.Max(lying ? WinnerRoom : NameRoom, other);
            if (lying) end = Mathf.Max(end, NameRoom);
            float distance = Mathf.Max(Near, (behind + end) / widthPerMetre);
            if (distance > Far) return new WinShot(winner, Near, side, false);
            float width = distance * widthPerMetre;
            // spare room goes behind the winner first, up to a third of the picture, then to the loser's side
            behind = Mathf.Clamp(lying ? Aside * width : behind, behind, width - end);
            return new WinShot(winner + side * (width * 0.5f - behind), distance, lying ? side : -side, true);
        }
    }
}
