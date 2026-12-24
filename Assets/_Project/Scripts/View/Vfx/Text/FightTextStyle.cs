using System;
using UnityEngine;

namespace ConceptHaus.Fighting.View.Vfx
{
    /// <summary>Colours of one painted word and of the brush marks behind it.</summary>
    [Serializable]
    public struct LetterColors
    {
        [Tooltip("Upper and lower part of the letters' faces.")] public Color top, bottom;
        [Tooltip("The same for the letters that stand out, such as the number of a round.")] public Color top2, bottom2;
        [Tooltip("Sides of the letters.")] public Color block;
        [Tooltip("Outline, and the main brush mark behind the word.")] public Color ink;
        [Tooltip("The other brush marks.")] public Color plate, plateAccent;
    }

    /// <summary>
    /// Everything the on-screen text is made of: the 3D letters and brush marks (ArtSource/Blender/vfx/lettering.py), their
    /// materials and colours, and the settings of the damage numbers and the move names.
    /// Built by Concept Haus > VFX > Build Fight Text; colours and settings are then edited by hand.
    /// </summary>
    [CreateAssetMenu(menuName = "Concept Haus/Fight Text Style", fileName = "FightTextStyle")]
    public sealed class FightTextStyle : ScriptableObject
    {
        [Header("Settings (the pause menu can override them)")]
        [Tooltip("Show how much each hit took off.")] public bool damageNumbers = true;
        [Range(0.5f, 1.5f)] public float damageNumberSize = 1f;
        [Tooltip("Call out the names of specials and supers.")] public bool moveNames = true;
        [Range(0.5f, 1.5f)] public float moveNameSize = 1f;

        [Header("Colours")]
        public LetterColors kaito = new LetterColors
        {
            top = Color.white, bottom = new Color(0.45f, 0.8f, 1f), top2 = new Color(1f, 0.95f, 0.45f), bottom2 = new Color(1f, 0.76f, 0.05f),
            block = new Color(0.02f, 0.26f, 0.95f), ink = new Color(0.01f, 0.02f, 0.1f), plate = new Color(0.03f, 0.3f, 1f), plateAccent = new Color(1f, 0.84f, 0.05f),
        };
        public LetterColors ren = new LetterColors
        {
            top = new Color(1f, 0.93f, 0.3f), bottom = new Color(1f, 0.55f, 0.02f), top2 = Color.white, bottom2 = new Color(1f, 0.88f, 0.3f),
            block = new Color(0.9f, 0.08f, 0.01f), ink = new Color(0.08f, 0.01f, 0.02f), plate = new Color(1f, 0.16f, 0.01f), plateAccent = new Color(1f, 0.93f, 0.12f),
        };
        [Tooltip("Round calls and everything else that belongs to neither fighter.")]
        public LetterColors calls = new LetterColors
        {
            top = Color.white, bottom = new Color(1f, 0.9f, 0.35f), top2 = new Color(1f, 0.93f, 0.25f), bottom2 = new Color(1f, 0.66f, 0f),
            block = new Color(0.95f, 0.5f, 0f), ink = new Color(0.03f, 0.02f, 0.05f), plate = new Color(1f, 0.74f, 0f), plateAccent = Color.white,
        };
        public LetterColors burnout = new LetterColors
        {
            top = new Color(0.9f, 0.9f, 0.92f), bottom = new Color(0.6f, 0.6f, 0.64f), top2 = Color.white, bottom2 = Color.white,
            block = new Color(0.3f, 0.3f, 0.34f), ink = new Color(0.03f, 0.03f, 0.05f), plate = new Color(0.3f, 0.3f, 0.34f), plateAccent = Color.white,
        };

        [Header("Parts")]
        [Tooltip("One mesh per letter, named G_ and its character code.")] public Mesh[] letters = Array.Empty<Mesh>();
        public Mesh plateLong, plateShort;
        public Material letterMaterial, plateMaterial;

        public LetterColors For(string character) => character == "Ren" ? ren : kaito;

        /// <summary>One letter, read out of its mesh once.</summary>
        public sealed class Glyph
        {
            public float Advance, Left, Right;
            public Vector3[] At, Normals;
            public Vector2[] Part;
            public int[] Triangles;
        }

        /// <summary>Height of a capital letter in the letters' own units.</summary>
        public const float Cap = 0.72f;
        const float Space = 0.26f;
        Glyph[] _glyphs;

        /// <summary>The letter for a character, or null for a space and anything there is no letter for.</summary>
        public Glyph Get(char c)
        {
            if (_glyphs == null) Read();
            return c < _glyphs.Length ? _glyphs[c] : null;
        }

        public float Advance(char c) => Get(c)?.Advance ?? Space;

        void Read()
        {
            _glyphs = new Glyph[128];
            foreach (var mesh in letters)
            {
                if (mesh == null) continue;
                _glyphs[int.Parse(mesh.name.Substring(2))] = new Glyph
                {
                    Advance = mesh.uv2[0].x, Left = mesh.bounds.min.x, Right = mesh.bounds.max.x,
                    At = mesh.vertices, Normals = mesh.normals, Part = mesh.uv3, Triangles = mesh.triangles,
                };
            }
        }

        void OnValidate() => _glyphs = null;
    }

    /// <summary>
    /// The player's own choice for the damage numbers and move names, kept between sessions. Falls back to the style asset.
    /// </summary>
    public static class FightTextOptions
    {
        const string Numbers = "FightText.DamageNumbers", NumberSize = "FightText.DamageNumberSize", Names = "FightText.MoveNames", NameSize = "FightText.MoveNameSize";
        static readonly float[] Sizes = { 1f, 1.25f, 0.75f };

        public static bool DamageNumbers(FightTextStyle s) => PlayerPrefs.GetInt(Numbers, s.damageNumbers ? 1 : 0) != 0;
        public static bool MoveNames(FightTextStyle s) => PlayerPrefs.GetInt(Names, s.moveNames ? 1 : 0) != 0;
        public static float DamageNumberSize(FightTextStyle s) => PlayerPrefs.GetFloat(NumberSize, s.damageNumberSize);
        public static float MoveNameSize(FightTextStyle s) => PlayerPrefs.GetFloat(NameSize, s.moveNameSize);

        /// <summary>Goes through normal, large, small and off.</summary>
        public static void NextDamageNumbers(FightTextStyle s) => Next(DamageNumbers(s), DamageNumberSize(s), Numbers, NumberSize);
        public static void NextMoveNames(FightTextStyle s) => Next(MoveNames(s), MoveNameSize(s), Names, NameSize);

        public static string Describe(bool on, float size) => !on ? "OFF" : size > 1.01f ? "LARGE" : size < 0.99f ? "SMALL" : "NORMAL";

        static void Next(bool on, float size, string onKey, string sizeKey)
        {
            int at = !on ? -1 : size > 1.01f ? 1 : size < 0.99f ? 2 : 0;
            if (at == Sizes.Length - 1) { PlayerPrefs.SetInt(onKey, 0); return; }
            PlayerPrefs.SetInt(onKey, 1);
            PlayerPrefs.SetFloat(sizeKey, Sizes[at + 1]);
        }
    }
}
