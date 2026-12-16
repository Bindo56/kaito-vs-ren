namespace ConceptHaus.Fighting.Sim
{
    /// <summary>
    /// Universal actions every fighter shares. Character moves (normals, specials, supers) are rows of the
    /// character's move table and start after <see cref="FirstMove"/>.
    /// </summary>
    public enum ActionId : short
    {
        Stand = 0,
        Crouch,
        WalkForward,
        WalkBack,
        PreJump,
        Jump,
        Landing,
        DashForward,
        DashBack,

        FirstMove = 64,
    }

    public static class ActionIdExtensions
    {
        /// <summary>Neutral actions can be left on any frame.</summary>
        public static bool IsNeutral(this ActionId a) =>
            a == ActionId.Stand || a == ActionId.Crouch || a == ActionId.WalkForward || a == ActionId.WalkBack;

        /// <summary>Facing only updates in these actions, so cross-ups and side switches mid-move behave.</summary>
        public static bool CanTurn(this ActionId a) => a.IsNeutral() || a == ActionId.Landing;
    }
}
