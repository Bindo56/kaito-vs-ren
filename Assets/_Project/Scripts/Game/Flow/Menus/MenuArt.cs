using System.Collections.Generic;
using UnityEngine;

namespace ConceptHaus.Fighting.Game
{
    /// <summary>
    /// The pictures, letters and colours of the menus and the fight HUD, by name from Resources/Menu. What belongs to a
    /// fighter is named after them ("Tile_Kaito"), so a new fighter needs pictures and no code.
    /// </summary>
    public static class MenuArt
    {
        public static readonly Color Paper = new Color32(244, 239, 228, 255);
        public static readonly Color Ink = new Color32(20, 18, 25, 255);
        public static readonly Color Red = new Color32(221, 27, 34, 255);
        public static readonly Color Yellow = new Color32(255, 210, 31, 255);
        public static readonly Color Empty = new Color32(58, 54, 66, 255);
        static readonly Color Blue = new Color32(74, 168, 255, 255);
        static readonly Color Orange = new Color32(255, 146, 0, 255);

        static readonly Dictionary<string, Sprite> Loaded = new Dictionary<string, Sprite>();
        static Font _letters, _small;

        /// <summary>The heavy letters of titles, buttons and bars.</summary>
        public static Font Letters => _letters != null ? _letters : (_letters = LoadFont("Anton"));
        /// <summary>The narrow letters of small text.</summary>
        public static Font Small => _small != null ? _small : (_small = LoadFont("BarlowCondensed"));

        static Font LoadFont(string name)
        {
            var font = Resources.Load<Font>("Menu/Fonts/" + name);
            return font != null ? font : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        }

        /// <summary>A picture by name, or null when there is none.</summary>
        public static Sprite Get(string name)
        {
            if (!Loaded.TryGetValue(name, out var sprite) || sprite == null)
                Loaded[name] = sprite = Resources.Load<Sprite>("Menu/" + name);
            return sprite;
        }

        /// <summary>A fighter's picture of a kind, such as their "Tile" on the slot machine.</summary>
        public static Sprite Of(string kind, string fighter, string suffix = "") => Get(kind + "_" + Key(fighter) + suffix);

        /// <summary>The name as the files have it, however it is written on screen.</summary>
        static string Key(string fighter) =>
            string.IsNullOrEmpty(fighter) ? "" : char.ToUpperInvariant(fighter[0]) + fighter.Substring(1).ToLowerInvariant();

        /// <summary>Which way a fighter looks in their pictures; on the other side of the screen the picture is mirrored.</summary>
        public static bool LooksLeft(string fighter) => Key(fighter) == "Ren";

        /// <summary>A fighter's own paint colour, on whichever side they stand.</summary>
        public static Color ColorOf(string fighter) => Key(fighter) == "Kaito" ? Blue : Orange;
    }
}
