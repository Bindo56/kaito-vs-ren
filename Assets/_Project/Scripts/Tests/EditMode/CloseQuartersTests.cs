using System.Collections.Generic;
using System.Linq;
using ConceptHaus.Fighting.Editor;
using ConceptHaus.Fighting.Game;
using ConceptHaus.Fighting.Sim;
using ConceptHaus.Fighting.View;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace ConceptHaus.Fighting.Tests
{
    /// <summary>
    /// Two fighters standing close, as the fight camera sees them: the guards stay apart, the arms of a struck fighter stay out of
    /// the attacker's face and so do the feet of a launched one, without a limb ever jumping. Sizes are in metres.
    /// </summary>
    public class CloseQuartersTests
    {
        /// <summary>Bone to bone in the picture: two fists that just touch are 10 cm apart, a foot or a fist and a face 15 cm.</summary>
        const float FistsApart = 0.1f, OffTheFace = 0.15f;

        [Test]
        public void Guards_StayApart([Values("Kaito", "Ren")] string left, [Values(false, true)] bool crouch)
        {
            var h = Sim(left, 100);
            using var stage = new Stage(left);
            var bad = new List<string>();
            for (int cm = 130; cm >= 88; cm -= 6) // closer than that the fists are against the chests
            {
                h.Place(-Units.Cm(cm) / 2, Units.Cm(cm) / 2);
                for (int i = 0; i < 14; i++)
                {
                    h.Step(h.P1Dir(crouch ? 2 : 5), h.P2Dir(crouch ? 2 : 5));
                    stage.Draw(h);
                }
                float ahead = new[] { true, false }.Max(l => stage.Fist(0, l).x), other = new[] { true, false }.Min(l => stage.Fist(1, l).x);
                if (other - ahead < FistsApart) bad.Add($"{cm} cm: {other - ahead:0.000}");
            }
            CollectionAssert.IsEmpty(bad);
        }

        [Test]
        public void FarApart_NothingIsDrawnIn([Values("Kaito", "Ren")] string left)
        {
            var h = Sim(left, 170);
            using var stage = new Stage(left);
            for (int i = 0; i < 10; i++)
            {
                h.Step(1);
                stage.Draw(h);
                for (int limb = 0; limb < 4; limb++) Assert.AreEqual(0f, stage.Views[0].DrawnIn(limb));
            }
        }

        /// <summary>Walking in, a jab and a heavy punch that hit, and everything after them until both stand again.</summary>
        [Test]
        public void Fists_AreDrawnIn_WithoutAJump([Values("Kaito", "Ren")] string left)
        {
            var h = Sim(left, 190);
            using var stage = new Stage(left);
            var last = new Vector3[2];
            float most = 0f;
            var bad = new List<string>();
            void Draw()
            {
                stage.Draw(h);
                for (int p = 0; p < 2; p++)
                {
                    float drawn = stage.Views[p].DrawnIn(0), moved = Mathf.Abs(drawn - last[p].x);
                    var f = p == 0 ? h.P1 : h.P2;
                    most = Mathf.Max(most, drawn);
                    // a hit throws the arms about, and an arm on its way out to strike is let go of quickly
                    if (last[p].z > 0f && moved > (f.InMove ? 0.121f : 0.051f) && !f.ActionId.IsReaction()) bad.Add($"P{p + 1} {f.ActionId} frame {f.ActionFrame}: {moved:0.000}");
                    last[p] = new Vector3(drawn, 0f, 1f);
                }
            }
            for (int i = 0; i < 55; i++) { h.Step(h.P1Dir(6)); Draw(); }
            Assert.Greater(most, 0.08f, "the guard gives way");
            foreach (var button in new[] { InputBits.LP, InputBits.HP })
            {
                h.Step(h.P1Dir(5, button)); Draw();
                for (int i = 0; i < 70; i++) { h.Step(1); Draw(); }
            }
            CollectionAssert.IsEmpty(bad);
        }

        /// <summary>A jump punch lands in the face at 1.4 m; on the way down the attacker's face passes the arm that was thrown forward.</summary>
        [Test]
        public void StruckArms_StayOffAFallingAttackersFace([Values("Kaito", "Ren")] string attacker, [Values(InputBits.MP, InputBits.HP)] InputBits button)
        {
            var h = Sim(attacker, 230);
            using var stage = new Stage(attacker);
            var run = new ComboRunner(h);
            run.Hold(9, 2).WaitUntil(s => s.P1.Airborne && s.P1.VelY < 0, 5);
            for (int i = 0; i < 40 && h.P2.ComboHits == 0 && h.P1.Airborne; i++) run.Tap(5, i % 12 == 5 ? button : InputBits.None);
            Assert.Greater(h.P2.ComboHits, 0, "it hits");
            Watch(h, stage, feet: false, ticks: 40);
        }

        /// <summary>Launches by the specials of both fighters, on their own and juggled with a Rising Fist.</summary>
        [Test]
        public void LaunchedFeetAndArms_StayOffTheAttackersFace([Values("Kaito", "Ren")] string attacker,
            [Values("214LK", "214MK", "214HK", "214KK", "623LP", "623HP", "DI")] string launch, [Values(false, true)] bool juggle)
        {
            var h = Sim(attacker, 100);
            using var stage = new Stage(attacker);
            var run = new ComboRunner(h);
            for (int i = 0; i < 4; i++) { run.Tap(5); stage.Draw(h); }
            if (launch == "DI") run.Tap(5, InputBits.HP | InputBits.HK);
            else run.Motion(launch.Substring(0, 3), Button(launch.Substring(3)));
            Assert.IsTrue(h.StepUntil(s => s.P2.ActionId == ActionId.AirHit || s.P2.ActionId == ActionId.Knockdown || s.P2.ActionId == ActionId.Crumple || s.P2.ActionId == ActionId.WallSplat || s.P2.ComboHits > 0, 60), "it hits");
            Watch(h, stage, feet: true, ticks: 90, juggle ? run : null);
        }

        static InputBits Button(string s) => s == "LP" ? InputBits.LP : s == "MP" ? InputBits.MP : s == "HP" ? InputBits.HP : s == "LK" ? InputBits.LK
            : s == "MK" ? InputBits.MK : s == "HK" ? InputBits.HK : InputBits.LK | InputBits.MK;

        /// <summary>Draws on and measures, in the picture, how near the victim's free limbs come to the attacker's face.</summary>
        static void Watch(SimHarness h, Stage stage, bool feet, int ticks, ComboRunner juggle = null)
        {
            var bad = new List<string>();
            for (int i = 0; i < ticks; i++)
            {
                stage.Draw(h);
                var v = h.P2;
                if (v.Airborne && v.ActionId == ActionId.AirHit || v.ActionId.IsHitstun())
                {
                    Vector3 face = stage.Face(0);
                    for (int side = 0; side < 2; side++)
                    {
                        float fist = Flat(stage.Fist(1, side == 0) - face), foot = Flat(stage.Foot(1, side == 0) - face);
                        if (fist < OffTheFace) bad.Add($"{v.ActionId} frame {v.ActionFrame} fist {side}: {fist:0.000}, drawn in {stage.Views[1].DrawnIn(side):0.00}");
                        if (feet && foot < OffTheFace) bad.Add($"{v.ActionId} frame {v.ActionFrame} foot {side}: {foot:0.000}, drawn in {stage.Views[1].DrawnIn(2 + side):0.00}");
                    }
                }
                if (juggle != null && h.P1.ActionId.IsNeutral() && v.Airborne) { juggle.Motion("623", InputBits.HP); juggle = null; }
                else h.Step(1);
            }
            CollectionAssert.IsEmpty(bad);
        }

        static float Flat(Vector3 v) => new Vector2(v.x, v.y).magnitude;

        static SimHarness Sim(string left, int cm)
        {
            var h = new SimHarness(null, TestCharacters.ByName(left), TestCharacters.ByName(Other(left)));
            h.Place(-Units.Cm(cm) / 2, Units.Cm(cm) / 2);
            return h;
        }

        static string Other(string fighter) => fighter == "Ren" ? "Kaito" : "Ren";

        /// <summary>Both fighters drawn from the sim with their real models, as the match runner does.</summary>
        sealed class Stage : System.IDisposable
        {
            public readonly FighterView[] Views;

            public Stage(string fighter) => Views = new[] { Make(fighter), Make(Other(fighter)) };

            static FighterView Make(string fighter)
            {
                var entry = AssetDatabase.LoadAssetAtPath<CharacterRoster>(TestStageBuilder.RosterPath).entries.First(e => e.character.name == fighter);
                var view = new GameObject(fighter).AddComponent<FighterView>();
                view.SetCharacter(entry.model, entry.animations, Color.white, Color.white);
                view.Model.cullingMode = AnimatorCullingMode.AlwaysAnimate; // nothing renders here, or the pose is not written
                return view;
            }

            public void Draw(SimHarness h)
            {
                FighterView.Pair(Views[0], Views[1], h.State);
                Views[0].Render(h.P1, h.Data.P1, h.Rules.Config);
                Views[1].Render(h.P2, h.Data.P2, h.Rules.Config);
                FighterView.Interact(Views[0], Views[1], h.State, h.Data);
            }

            Vector3 Bone(int player, HumanBodyBones bone) => Views[player].Model.GetBoneTransform(bone).position;

            public Vector3 Fist(int player, bool left) => Bone(player, left ? HumanBodyBones.LeftMiddleProximal : HumanBodyBones.RightMiddleProximal);

            public Vector3 Foot(int player, bool left) =>
                (Bone(player, left ? HumanBodyBones.LeftFoot : HumanBodyBones.RightFoot) + Bone(player, left ? HumanBodyBones.LeftToes : HumanBodyBones.RightToes)) * 0.5f;

            public Vector3 Face(int player) => BodyClearance.Shape.Of(Views[player].Model).HeadMiddle;

            public void Dispose()
            {
                foreach (var view in Views)
                {
                    var field = typeof(FighterView).GetField("_animator", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                    (field.GetValue(view) as FighterAnimator)?.Dispose();
                    Object.DestroyImmediate(view.gameObject);
                }
            }
        }
    }
}
