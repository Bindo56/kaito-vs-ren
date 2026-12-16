using ConceptHaus.Fighting.Sim;
using UnityEngine;

namespace ConceptHaus.Fighting.View
{
    /// <summary>Converts sim integers to Unity world space. The fight plane is world XY at Z = 0.</summary>
    public static class SimSpace
    {
        public static float ToMeters(int units) => units / (float)Units.PerMeter;

        public static Vector3 ToWorld(int x, int y) => new Vector3(ToMeters(x), ToMeters(y), 0f);
    }
}
