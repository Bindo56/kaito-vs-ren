namespace ConceptHaus.Fighting.Sim
{
    /// <summary>
    /// A recognised player intent waiting in the input buffer until the fighter can act on it.
    /// Attack commands (normals, specials, supers, throws) join this list with the combat core.
    /// </summary>
    public enum Command : byte
    {
        None = 0,
        DashForward,
        DashBack,
    }
}
