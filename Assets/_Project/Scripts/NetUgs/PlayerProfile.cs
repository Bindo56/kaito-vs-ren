using System;
using System.IO;
using UnityEngine;

namespace ConceptHaus.Fighting.Net.Ugs
{
    /// <summary>
    /// Picks the sign-in profile. Each profile is a separate online player, so two copies of the game on one
    /// PC need different ones or they would be the same person trying to join their own room.
    /// </summary>
    public static class PlayerProfile
    {
        const int MaxCopies = 8;
        static FileStream _claim; // held until the process exits

        /// <summary>"-profile name" on the command line wins; otherwise the first free slot on this PC.</summary>
        public static string Pick()
        {
            string[] args = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(args, "-profile");
            if (i >= 0 && i + 1 < args.Length) return args[i + 1];

            // Editors open on different project folders share saved data, so each folder gets its own player.
            if (Application.isEditor) return "editor-" + Animator.StringToHash(Application.dataPath).ToString("x8");

            for (int slot = 1; slot <= MaxCopies; slot++)
            {
                try
                {
                    _claim ??= new FileStream(Path.Combine(Application.persistentDataPath, $"player{slot}.lock"),
                        FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
                    return "player" + slot;
                }
                catch (IOException)
                {
                    // Another running copy holds this slot.
                }
            }
            return "player" + MaxCopies;
        }
    }
}
