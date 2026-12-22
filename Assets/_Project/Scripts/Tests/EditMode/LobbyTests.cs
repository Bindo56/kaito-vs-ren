using System;
using ConceptHaus.Fighting.Net;
using NUnit.Framework;

namespace ConceptHaus.Fighting.Tests
{
    /// <summary>The lobby rules that do not need the online service: tickets, ready checks and typed text.</summary>
    public class LobbyTests
    {
        static LobbyRoom Room(bool hostReady = true, bool guestReady = true, bool isHost = true) => new LobbyRoom
        {
            IsHost = isHost,
            Players = new[]
            {
                new LobbyPlayer { Id = "a", Character = "Kaito", Ready = hostReady, IsHost = true, IsLocal = isHost },
                new LobbyPlayer { Id = "b", Character = "Ren", Ready = guestReady, IsLocal = !isHost },
            },
        };

        [Test]
        public void Ticket_survives_the_trip_and_puts_the_host_on_side_1()
        {
            var t = MatchTicket.Decode(MatchTicket.For(Room(), uint.MaxValue).Encode());
            Assert.AreEqual(uint.MaxValue, t.Seed);
            Assert.AreEqual("Kaito", t.P1Character);
            Assert.AreEqual("Ren", t.P2Character);
            Assert.AreEqual(1, t.SideOf("a"));
            Assert.AreEqual(2, t.SideOf("b"));
            Assert.AreEqual(0, t.SideOf("c"));
        }

        [TestCase(null)]
        [TestCase("")]
        [TestCase("1|a|b|Kaito")]
        [TestCase("1|a|b|Kaito|Ren|x")]
        [TestCase("-1|a|b|Kaito|Ren")]
        [TestCase("4294967296|a|b|Kaito|Ren")]
        [TestCase("1|a||Kaito|Ren")]
        public void Malformed_tickets_are_ignored(string text) => Assert.IsNull(MatchTicket.Decode(text));

        [Test]
        public void Ticket_fields_cannot_contain_the_separator() =>
            Assert.Throws<ArgumentException>(() => new MatchTicket(1, "a|b", "c", "Kaito", "Ren"));

        [Test]
        public void Only_the_host_can_start_and_only_with_both_players_ready()
        {
            Assert.IsTrue(Room().CanStart);
            Assert.IsFalse(Room(isHost: false).CanStart);
            Assert.IsFalse(Room(hostReady: false).CanStart);
            Assert.IsFalse(Room(guestReady: false).CanStart);

            var started = Room();
            started.Match = MatchTicket.For(started, 1);
            Assert.IsFalse(started.CanStart);

            var noFighter = Room();
            noFighter.Players[1].Character = null;
            Assert.IsFalse(noFighter.CanStart);

            var alone = Room();
            alone.Players = new[] { alone.Players[0] };
            Assert.IsFalse(alone.CanStart);
            Assert.Throws<InvalidOperationException>(() => MatchTicket.For(alone, 1));
        }

        [TestCase("  Saki  ", "Saki")]
        [TestCase("<b>Saki</b>", "bSaki/b")]
        [TestCase("a\nb", "ab")]
        [TestCase("   ", "Player")]
        [TestCase(null, "Player")]
        [TestCase("123456789012345678901234567890", "123456789012345678901234")]
        public void Names_are_cleaned(string typed, string expected) => Assert.AreEqual(expected, LobbyText.CleanName(typed, "Player"));

        [TestCase(" ab-c 12 ", "ABC12")]
        [TestCase(null, "")]
        public void Codes_are_cleaned(string typed, string expected) => Assert.AreEqual(expected, LobbyText.CleanCode(typed));
    }
}
