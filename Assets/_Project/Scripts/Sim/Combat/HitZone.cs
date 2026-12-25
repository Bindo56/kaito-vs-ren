namespace ConceptHaus.Fighting.Sim
{
    /// <summary>Part of the body a strike landed on, by the height of the contact above the victim's feet.</summary>
    public enum HitZone : byte
    {
        None, Head, Body, Leg,
        /// <summary>Not struck where they stand: came down from the air or out of a throw.</summary>
        Falling,
        /// <summary>Folded up on the knees by a crumple, and falls forward.</summary>
        Slumped,
        /// <summary>Slides down the wall they were driven into.</summary>
        Walled,
        /// <summary>Thrown over the back: down with the head toward the thrower, and has to turn round on the way up.</summary>
        Turned,
    }

    public static class HitZones
    {
        /// <summary>Contacts at least this high on a standing fighter are to the head.</summary>
        public const int HeadCm = 132;
        /// <summary>Contacts below this are to the legs.</summary>
        public const int LegCm = 72;
        /// <summary>Hits of at least this base damage get the heavy reaction.</summary>
        public const int HeavyDamage = 700;

        /// <param name="height">Contact height above the victim's feet, in sim units.</param>
        public static HitZone At(int height) =>
            height >= Units.Cm(HeadCm) ? HitZone.Head : height < Units.Cm(LegCm) ? HitZone.Leg : HitZone.Body;

        public static bool IsHeavy(in HitDef hit) => hit.Damage >= HeavyDamage;
    }
}
