using System;
using UnityEngine;

namespace ConceptHaus.Fighting.View.Vfx
{
    /// <summary>Four flat colours of one fighter's paint.</summary>
    [Serializable]
    public struct PaintColors
    {
        [Tooltip("Most of the paint.")] public Color main;
        [Tooltip("The second ribbon colour.")] public Color second;
        [Tooltip("Small flicks and streaks.")] public Color accent;
        [Tooltip("Shadow side, outlines and the ink ribbon.")] public Color ink;
    }

    /// <summary>
    /// Paint colours of the graffiti effects, one set per fighter. Tick <see cref="useSharedDriveColors"/> to give
    /// both fighters the same Drive green instead.
    /// </summary>
    [CreateAssetMenu(menuName = "Concept Haus/Paint Palette", fileName = "PaintPalette")]
    public sealed class PaintPalette : ScriptableObject
    {
        [Tooltip("On: both fighters paint in the shared Drive colours. Off: each in their own.")]
        public bool useSharedDriveColors;
        public PaintColors kaito = new PaintColors
        {
            main = new Color(0.03f, 0.30f, 1f), second = new Color(0.72f, 0.93f, 1f), accent = new Color(1f, 0.84f, 0.05f), ink = new Color(0.02f, 0.03f, 0.14f),
        };
        public PaintColors ren = new PaintColors
        {
            main = new Color(1f, 0.16f, 0.01f), second = new Color(1f, 0.56f, 0f), accent = new Color(1f, 0.93f, 0.12f), ink = new Color(0.09f, 0.01f, 0.03f),
        };
        public PaintColors sharedDrive = new PaintColors
        {
            main = new Color(0.02f, 0.85f, 0.42f), second = new Color(0.03f, 0.85f, 0.85f), accent = new Color(0.85f, 1f, 0.1f), ink = new Color(0.01f, 0.08f, 0.08f),
        };

        public PaintColors For(string character) => useSharedDriveColors ? sharedDrive : character == "Ren" ? ren : kaito;
    }
}
