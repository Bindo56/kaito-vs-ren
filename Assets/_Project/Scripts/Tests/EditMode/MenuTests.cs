using System.Collections.Generic;
using ConceptHaus.Fighting.Editor;
using ConceptHaus.Fighting.Game;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace ConceptHaus.Fighting.Tests
{
    /// <summary>The menus: the slot machine deals fairly, every fighter has their pictures, and every screen can be left with the keys alone.</summary>
    public class MenuTests
    {
        static List<CharacterRoster.Entry> Roster => AssetDatabase.LoadAssetAtPath<CharacterRoster>(TestStageBuilder.RosterPath).entries;

        [Test]
        public void Reel_StopsOnTheFighterDrawnForIt([Values(0, 1)] int fighter, [Values(0, 8)] int turns, [Values(0f, 0.4f, 3.7f)] float idled)
        {
            var reel = new SlotReel(2);
            reel.Step(idled);
            float before = reel.Position;
            reel.Spin(fighter, turns, 1.2f);
            float last = reel.Position;
            for (int i = 0; i < 300 && reel.Spinning; i++) reel.Step(1f / 60f);
            Assert.IsFalse(reel.Spinning);
            Assert.AreEqual(fighter, reel.Landed);
            Assert.AreEqual(fighter, reel.At(Mathf.RoundToInt(reel.Position)));
            Assert.AreEqual(0f, reel.Position - Mathf.Round(reel.Position), 1e-4f, "it stands between two pictures");
            Assert.GreaterOrEqual(last, before);
            Assert.GreaterOrEqual(reel.Position - before, turns * 2);
        }

        [Test]
        public void Reel_CanBeSpunAgainAndPut()
        {
            var reel = new SlotReel(2);
            reel.Put(1);
            Assert.AreEqual(1, reel.Landed);
            reel.Step(5f);
            Assert.AreEqual(1, reel.Landed, "a reel that has been drawn no longer idles");
            reel.Spin(0, 0, 0.3f);
            for (int i = 0; i < 60; i++) reel.Step(1f / 60f);
            Assert.AreEqual(0, reel.Landed);
        }

        [Test]
        public void Draw_GivesEachPlayerTheirOwnFighter([Values(2, 3, 5)] int count)
        {
            var firsts = new HashSet<int>();
            var random = new System.Random(4);
            for (int i = 0; i < 200; i++)
            {
                var (first, second) = SlotReel.Draw(count, below => random.Next(below));
                Assert.AreNotEqual(first, second);
                Assert.That(second, Is.InRange(0, count - 1));
                firsts.Add(first);
            }
            Assert.AreEqual(count, firsts.Count, "somebody is never drawn for player 1");
            Assert.AreEqual((0, 0), SlotReel.Draw(1, below => 0));
        }

        [Test]
        public void EveryFighter_HasTheirPictures()
        {
            foreach (var entry in Roster)
            {
                foreach (var kind in new[] { "Hero", "Ready", "Paint", "Splash", "Tile", "Name" })
                    Assert.IsNotNull(MenuArt.Of(kind, entry.displayName), $"{kind} of {entry.displayName}");
                foreach (var kind in new[] { "Portrait", "Versus" })
                    foreach (var side in new[] { "_L", "_R" })
                        Assert.IsNotNull(MenuArt.Of(kind, entry.displayName.ToUpperInvariant(), side), $"{kind}{side} of {entry.displayName}");
                for (int stock = 0; stock <= 3; stock++) Assert.IsNotNull(MenuArt.Of("Stock", entry.displayName, "_" + stock), $"Super stock {stock} of {entry.displayName}");
            }
        }

        [Test]
        public void Letters_AreTheMenusOwn()
        {
            Assert.AreEqual("Anton", MenuArt.Letters.name);
            Assert.AreEqual("BarlowCondensed", MenuArt.Small.name);
        }

        [Test]
        public void EveryScreen_HasAllItsPictures()
        {
            var screen = NewScreen();
            try
            {
                MainMenuScreen.Build(screen, new MainMenuScreen.Item("ONE", "", () => { }), new MainMenuScreen.Item("TWO", "", () => { }));
                StageSelectScreen.Build(screen, 4, level => { }, () => { });
                FighterSelectScreen.Build(screen, Roster.Count, i => Roster[i].displayName, i => Roster[i].tagline, i => new[] { "A|236 + P" }, "CPU", (0, 1), (a, b) => { }, () => { });
                FighterSelectScreen.Build(screen, Roster.Count, i => Roster[i].displayName, i => Roster[i].tagline, i => new[] { "A|236 + P" }, "CPU", (1, 0), (a, b) => { }, () => { });
                VersusScreen.Build(screen, ("Kaito", "PLAYER 1", "KARATE"), ("Ren", "CPU", "KARATE"), "FIRST TO 2 ROUNDS", 2f);
                foreach (var image in screen.GetComponentsInChildren<Image>(true)) Assert.AreNotEqual("Missing Picture", image.name);
            }
            finally
            {
                Object.DestroyImmediate(screen.gameObject);
            }
        }

        [Test]
        public void SlotMachine_OffersOnlyFightAndFlipAfterThePull()
        {
            var screen = NewScreen();
            try
            {
                FighterSelectScreen.Build(screen, Roster.Count, i => Roster[i].displayName, i => Roster[i].tagline, i => new[] { "A|236 + P" }, "CPU", (0, 1), (a, b) => { }, () => { });
                var offered = new List<string>();
                foreach (var button in screen.GetComponentsInChildren<Button>()) offered.Add(button.name);
                CollectionAssert.AreEquivalent(new[] { "Button FIGHT", "Button FLIP" }, offered);
            }
            finally
            {
                Object.DestroyImmediate(screen.gameObject);
            }
        }

        [Test]
        public void Button_IsTheSameStrokeInBlackAndInRed([Values(260f, 460f, 1000f)] float width)
        {
            var screen = NewScreen();
            try
            {
                var button = UiKit.Button(screen, "DAMAGE NUMBERS: NORMAL", () => { }, width);
                Assert.AreEqual(1, button.GetComponentsInChildren<Image>().Length, "nothing else is drawn behind the words");
                Assert.AreSame(button.GetComponentInChildren<Image>(), button.targetGraphic);
                Assert.AreEqual(MenuArt.Ink, button.colors.normalColor);
                Assert.AreEqual(MenuArt.Red, button.colors.selectedColor);
            }
            finally
            {
                Object.DestroyImmediate(screen.gameObject);
            }
        }

        [Test]
        public void Stage_LeadsToEveryCpuLevelAndBack()
        {
            var screen = NewScreen();
            try
            {
                int level = 4;
                bool fight = false;
                StageSelectScreen.Build(screen, level, l => level = l, () => fight = true);
                var stage = screen.GetComponentInChildren<Button>();
                var bar = (LevelBar)stage.navigation.selectOnUp;
                var pointer = new BaseEventData(null);
                bar.GetComponent<SelectionWatch>().OnSelect(pointer);
                Assert.AreEqual(4, level);
                for (int wanted = 5; wanted <= StageSelectScreen.Levels; wanted++)
                {
                    bar = (LevelBar)bar.navigation.selectOnRight;
                    bar.GetComponent<SelectionWatch>().OnSelect(pointer);
                    Assert.AreEqual(wanted, level);
                }
                for (int i = 0; i < 12; i++) bar = (LevelBar)bar.navigation.selectOnLeft;
                bar.GetComponent<SelectionWatch>().OnSelect(pointer);
                Assert.AreEqual(1, level);
                Assert.AreSame(stage, bar.navigation.selectOnDown);
                Assert.AreSame(bar, stage.navigation.selectOnUp, "the way up leads to the level that is set");
                Assert.IsFalse(fight);
                bar.OnSubmit(pointer);
                Assert.IsTrue(fight);
            }
            finally
            {
                Object.DestroyImmediate(screen.gameObject);
            }
        }

        [Test]
        public void ComingSoon_CannotBeChosen()
        {
            var screen = NewScreen();
            try
            {
                StageSelectScreen.Build(screen, 0, level => { }, () => { });
                Assert.AreEqual(1, screen.GetComponentsInChildren<Selectable>().Length, "only the finished stage can be picked, and there is no level without a CPU");
            }
            finally
            {
                Object.DestroyImmediate(screen.gameObject);
            }
        }

        static RectTransform NewScreen()
        {
            var screen = new GameObject("Screen", typeof(RectTransform), typeof(Canvas)).GetComponent<RectTransform>();
            screen.sizeDelta = new Vector2(1920f, 1080f);
            return screen;
        }
    }
}
