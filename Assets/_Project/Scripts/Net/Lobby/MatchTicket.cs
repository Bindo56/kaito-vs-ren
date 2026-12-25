using System;
using System.Globalization;

namespace ConceptHaus.Fighting.Net
{
    /// <summary>
    /// What both machines must agree on before frame 0: the seed, who plays which side, and the fighters.
    /// The host writes it once and both sides read it, so neither works out sides on its own.
    /// </summary>
    public sealed class MatchTicket
    {
        const char Separator = '|';

        public readonly uint Seed;
        public readonly string P1Id, P2Id;
        public readonly string P1Character, P2Character;

        public MatchTicket(uint seed, string p1Id, string p2Id, string p1Character, string p2Character)
        {
            Seed = seed;
            P1Id = Checked(p1Id);
            P2Id = Checked(p2Id);
            P1Character = Checked(p1Character);
            P2Character = Checked(p2Character);
        }

        /// <summary>
        /// A seed for the host's next match. Its lowest bit goes back and forth from match to match: both machines read out of
        /// it which entrance plays, so that two in a row differ. The first one is as it comes.
        /// </summary>
        public static uint NextSeed(uint random, uint? last) => last is uint before ? (random & ~1u) | (~before & 1u) : random;

        /// <summary>The host plays side 1.</summary>
        public static MatchTicket For(LobbyRoom room, uint seed)
        {
            if (!room.EveryoneReady) throw new InvalidOperationException("Both players must be ready.");
            LobbyPlayer a = room.Players[0], b = room.Players[1];
            return new MatchTicket(seed, a.Id, b.Id, a.Character, b.Character);
        }

        /// <summary>1 or 2, or 0 for someone who is not in this match.</summary>
        public int SideOf(string playerId) => playerId == P1Id ? 1 : playerId == P2Id ? 2 : 0;

        public string Encode() => string.Join(Separator.ToString(),
            Seed.ToString(CultureInfo.InvariantCulture), P1Id, P2Id, P1Character, P2Character);

        /// <summary>Null when the text is empty or malformed.</summary>
        public static MatchTicket Decode(string text)
        {
            if (string.IsNullOrEmpty(text)) return null;
            string[] parts = text.Split(Separator);
            if (parts.Length != 5) return null;
            if (!uint.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out uint seed)) return null;
            for (int i = 1; i < parts.Length; i++)
                if (parts[i].Length == 0) return null;
            return new MatchTicket(seed, parts[1], parts[2], parts[3], parts[4]);
        }

        static string Checked(string value)
        {
            if (string.IsNullOrEmpty(value) || value.IndexOf(Separator) >= 0)
                throw new ArgumentException("Match ticket fields must be non-empty and free of '|'.");
            return value;
        }
    }
}
