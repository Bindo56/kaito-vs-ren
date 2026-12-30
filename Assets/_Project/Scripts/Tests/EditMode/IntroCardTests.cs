using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using ConceptHaus.Fighting.Editor;
using ConceptHaus.Fighting.Game;
using ConceptHaus.Fighting.View;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace ConceptHaus.Fighting.Tests
{
    /// <summary>The profile cards of the match entrance leave the fighter they are about in the clear.</summary>
    public class IntroCardTests
    {
        const BindingFlags Private = BindingFlags.NonPublic | BindingFlags.Instance;

        [Test]
        public void Card_NeverCoversItsFightersHands([Values(true, false)] bool kaitoLeft)
        {
            var hudObject = new GameObject("HUD");
            var eye = new GameObject("Eye").AddComponent<Camera>();
            var fighter = new GameObject("Fighter");
            try
            {
                var hud = hudObject.AddComponent<FightHud>();
                typeof(FightHud).GetMethod("Build", Private).Invoke(hud, null);
                var roster = AssetDatabase.LoadAssetAtPath<CharacterRoster>(TestStageBuilder.RosterPath).entries;
                int left = kaitoLeft ? 0 : 1, right = 1 - left;
                hud.SetNames(roster[left].character.name.ToUpperInvariant(), roster[right].character.name.ToUpperInvariant(), roster[left].tagline, roster[right].tagline);
                hud.SetProfiles(roster[left].profile, roster[right].profile);
                var show = typeof(FightHud).GetMethod("ShowCard", Private);
                var card = (RectTransform)typeof(FightHud).GetField("_introCard", Private).GetValue(hud);
                eye.aspect = 16f / 9f;

                var views = new FighterView[2];
                for (int i = 0; i < 2; i++)
                {
                    var go = new GameObject("View");
                    go.transform.SetParent(fighter.transform);
                    views[i] = go.AddComponent<FighterView>();
                    views[i].SetCharacter(roster[i == 0 ? left : right].model, roster[i == 0 ? left : right].animations, Color.white, Color.white);
                    views[i].Model.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                }
                int looked = 0;
                for (float t = 0f; t < WalkInIntro.BumpTime; t += 1f / 30f)
                {
                    var shot = MatchIntro.First.ShotAt(t, !kaitoLeft);
                    if (shot != MatchIntro.Shot.P1Close && shot != MatchIntro.Shot.P2Close) continue;
                    int player = shot == MatchIntro.Shot.P1Close ? 1 : 2;
                    MatchIntro.First.Fighter(t, player, out var p, !kaitoLeft);
                    views[player - 1].RenderStaged(p.Feet, p.Yaw, p.Key, p.Fallback, p.Seconds, player == 1);
                    MatchIntro.First.Camera(t, !kaitoLeft, out var from, out var turn, out float lens);
                    eye.fieldOfView = lens;
                    eye.transform.SetPositionAndRotation(from, turn);
                    show.Invoke(hud, new object[] { player == 1, MatchIntro.First.ShotProgress(t) });

                    // in the canvas's own units, from the middle of the picture
                    float outer = 960f + card.anchoredPosition.x * (player == 1 ? 1f : -1f);
                    float inner = outer - card.sizeDelta.x, middle = card.anchoredPosition.y;
                    foreach (var bone in new[] { HumanBodyBones.LeftHand, HumanBodyBones.LeftMiddleProximal, HumanBodyBones.LeftMiddleDistal,
                                 HumanBodyBones.RightHand, HumanBodyBones.RightMiddleProximal, HumanBodyBones.RightMiddleDistal })
                    {
                        var at = eye.WorldToViewportPoint(views[player - 1].Model.GetBoneTransform(bone).position);
                        float x = (at.x - 0.5f) * 1920f * (player == 1 ? 1f : -1f), y = (at.y - 0.5f) * 1080f;
                        if (Mathf.Abs(y - middle) > card.sizeDelta.y * 0.5f) continue;
                        looked++;
                        Assert.Less(x, inner, $"{shot} {bone} at {t:0.00} s");
                    }
                    // and their eyes, seen from in front, and the emblem between the shoulder blades, seen from behind
                    var model = views[player - 1].Model;
                    var head = model.GetBoneTransform(HumanBodyBones.Head).position;
                    foreach (var place in new[] { head + new Vector3(0.035f, 0.10f, -0.08f), head + new Vector3(-0.035f, 0.10f, -0.08f),
                                 model.GetBoneTransform(HumanBodyBones.UpperChest).position + new Vector3(0f, 0f, 0.12f) })
                    {
                        if ((place.y > head.y) != (from.z < head.z)) continue;
                        var seen = eye.WorldToViewportPoint(place);
                        Assert.Less((seen.x - 0.5f) * 1920f * (player == 1 ? 1f : -1f), inner, $"{shot} face or emblem at {t:0.00} s");
                    }
                }
                Assert.Greater(looked, 50);
            }
            finally
            {
                Object.DestroyImmediate(hudObject);
                Object.DestroyImmediate(eye.gameObject);
                Object.DestroyImmediate(fighter);
            }
        }

        [Test]
        public void Card_ShowsEveryWordInsideItsWidth([Values(true, false)] bool first)
        {
            var parent = new GameObject("Card", typeof(RectTransform));
            try
            {
                foreach (var entry in AssetDatabase.LoadAssetAtPath<CharacterRoster>(TestStageBuilder.RosterPath).entries)
                {
                    // the same card again for the next fighter, as after a rematch with other fighters
                    foreach (Transform old in parent.transform.Cast<Transform>().ToArray()) Object.DestroyImmediate(old.gameObject);
                    var card = new ProfileCard(parent.transform, first);
                    card.Fill("SOMEBODY", "Somebody else", "Style  None");
                    card.Fill(entry.displayName.ToUpperInvariant(), entry.tagline, entry.profile);
                    card.Stamp(1f);

                    var texts = parent.GetComponentsInChildren<Text>();
                    string Plain(string words) => Regex.Replace(words, @"\s+", " ").Trim().ToUpperInvariant();
                    string shown = Plain(string.Join(" ", texts.Select(t => t.text)));
                    StringAssert.Contains(Plain(entry.tagline), shown);
                    StringAssert.Contains(Plain(entry.profile), shown);
                    StringAssert.Contains(first ? "PLAYER 1" : "PLAYER 2", shown);
                    StringAssert.DoesNotContain("SOMEBODY", shown);
                    foreach (var text in texts)
                    {
                        var at = text.rectTransform;
                        Assert.LessOrEqual(text.preferredWidth, at.sizeDelta.x + 0.5f, $"{text.text} is wider than its place");
                        Assert.GreaterOrEqual(at.anchoredPosition.x - at.sizeDelta.x * 0.5f, 0f, text.text);
                        Assert.LessOrEqual(at.anchoredPosition.x + at.sizeDelta.x * 0.5f, card.Width + 0.5f, text.text);
                        Assert.LessOrEqual(-at.anchoredPosition.y + at.sizeDelta.y * 0.5f, ProfileCard.Height, text.text);
                    }
                }
            }
            finally
            {
                Object.DestroyImmediate(parent);
            }
        }

        [Test]
        public void Card_WithoutAProfile_IsJustTheName()
        {
            var parent = new GameObject("Card", typeof(RectTransform));
            try
            {
                var card = new ProfileCard(parent.transform, true);
                card.Fill("KAITO", "", "");
                card.Stamp(1f);
                Assert.AreEqual("PLAYER 1", string.Join("|", parent.GetComponentsInChildren<Text>().Select(t => t.text)));
                Assert.IsFalse(parent.GetComponentsInChildren<Image>().Any(i => i.name == "Paper"));
                Assert.IsTrue(parent.GetComponentsInChildren<Image>().Any(i => i.sprite == MenuArt.Of("Name", "Kaito")));
            }
            finally
            {
                Object.DestroyImmediate(parent);
            }
        }
    }
}
