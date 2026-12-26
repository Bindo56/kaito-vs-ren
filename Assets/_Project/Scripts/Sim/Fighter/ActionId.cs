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
        Parry,          // Drive Parry, held
        ParryRecovery,
        DriveRush,

        // Reactions
        Hitstun = 16,
        CrouchHitstun,
        Blockstun,
        CrouchBlockstun,
        AirHit,         // juggled or air-reset; ballistic until landing
        Knockdown,      // on the floor, invulnerable, then wakes up
        Thrown,
        ThrowHold,      // the thrower while the throw plays out
        ThrowTech,
        KO,
        Crumple,        // slow collapse after a Punish Counter Drive Impact, or Burnout stun
        WallSplat,      // pinned to the wall by a Drive Impact, then falls
        Dazed,          // beaten and down on one knee, while the winner may enter a finisher

        FirstMove = 64,
    }

    public static class ActionIdExtensions
    {
        /// <summary>Neutral actions can be left on any frame.</summary>
        public static bool IsNeutral(this ActionId a) =>
            a == ActionId.Stand || a == ActionId.Crouch || a == ActionId.WalkForward || a == ActionId.WalkBack;

        /// <summary>Facing only updates in these actions, so cross-ups and side switches mid-move behave.</summary>
        public static bool CanTurn(this ActionId a) => a.IsNeutral() || a == ActionId.Landing || a == ActionId.Dazed;

        public static bool IsMove(this ActionId a) => a >= ActionId.FirstMove;

        public static bool IsCrouching(this ActionId a) =>
            a == ActionId.Crouch || a == ActionId.CrouchHitstun || a == ActionId.CrouchBlockstun;

        public static bool IsBlockstun(this ActionId a) => a == ActionId.Blockstun || a == ActionId.CrouchBlockstun;

        public static bool IsHitstun(this ActionId a) =>
            a == ActionId.Hitstun || a == ActionId.CrouchHitstun || a == ActionId.AirHit;

        /// <summary>Being hit, blocking, thrown or down: the victim side of a combo.</summary>
        public static bool IsReaction(this ActionId a) => a >= ActionId.Hitstun && a <= ActionId.WallSplat && a != ActionId.ThrowHold;

        /// <summary>Victims that the next hit puts into a juggle, like an airborne one.</summary>
        public static bool IsJuggleable(this ActionId a) => a == ActionId.Crumple || a == ActionId.WallSplat;
    }
}
