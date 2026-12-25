using System.Collections.Generic;
using System.Linq;
using ConceptHaus.Fighting.Sim;
using ConceptHaus.Fighting.View;
using NUnit.Framework;
using UnityEngine;

namespace ConceptHaus.Fighting.Tests
{
    /// <summary>
    /// The hit pause as it is drawn: from the picture in which something lands to the last one of the pause no bone of
    /// either fighter moves, apart from the small shake of the one who is hit.
    /// </summary>
    public class HitPauseDrawnTests
    {
        /// <summary>Half a millimetre: what is left of rounding.</summary>
        const float Still = 5e-4f;

        static Vector3[] Bones(FighterView view, Vector3 shake)
        {
            var bones = new List<Vector3>();
            for (var b = HumanBodyBones.Hips; b < HumanBodyBones.LastBone; b++)
            {
                var t = view.Model.GetBoneTransform(b);
                if (t != null) bones.Add(t.position - shake);
            }
            return bones.ToArray();
        }

        static float Furthest(Vector3[] a, Vector3[] b) => a.Select((p, i) => Vector3.Distance(p, b[i])).Max();

        [Test]
        public void EveryMove_HoldsBothBodiesStill([Values("Kaito", "Ren")] string fighter, [Values(false, true)] bool guard, [Values(70, 105)] int cm)
        {
            string other = fighter == "Ren" ? "Kaito" : "Ren";
            var table = TestCharacters.ByName(fighter);
            var wrong = new List<string>();
            using var stage = new StrikeContactTests.Stage(fighter, other);
            int pauses = 0;
            for (int index = 0; index < table.Moves.Length; index++)
            {
                var m = table.Moves[index];
                bool throws = m.Kind == MoveKind.Throw;
                if (throws && guard) continue;
                var h = new SimHarness(null, table, TestCharacters.ByName(other));
                h.Place(-Units.Cm(throws ? 70 : cm) / 2, Units.Cm(throws ? 70 : cm) / 2);
                var c = h.Rules.Config;
                h.P1.Super = c.SuperBar * c.SuperBars;
                if (m.Command.CriticalArt) h.P1.Health = c.CriticalArtHealth;
                if (m.Posture == Posture.Airborne)
                {
                    h.P1.Y = Units.Cm(60);
                    h.P1.Flags |= FighterFlags.Airborne | FighterFlags.AirActionUsed;
                }
                stage.Draw(h);
                FighterLogic.StartMove(ref h.P1, index, 0, h.State.Frame, h.Data.P1, c, h.Events);
                bool low = m.Projectile == null && m.Hits.Length > 0 && m.Hits[0].Height == HitHeight.Low;
                Vector3[] one = null, two = null;
                float moved1 = 0f, moved2 = 0f;
                string where1 = "", where2 = "";
                int left1 = 0, left2 = 0, seen = 0;
                for (int i = 0; i < 260 && (seen == 0 || h.P1.InMove || h.P2.Hitstop > 0); i++)
                {
                    bool holds = guard && (h.P2.ActionId.IsBlockstun() || h.P1.ActionFrame >= m.Startup - 1);
                    h.Step(InputFrame.Neutral, holds ? h.P2Dir(low ? 1 : 4) : InputFrame.Neutral);
                    stage.Draw(h);
                    var now1 = Bones(stage.View(0), Vector3.zero);
                    var now2 = Bones(stage.View(1), FighterView.HitstopShake(h.P2, FighterView.DefaultHitstopShake));
                    // a hit restarts the pause; from its first picture on nothing may move
                    if (h.P1.Hitstop > left1) one = now1;
                    if (h.P2.Hitstop > left2) { two = now2; seen++; }
                    if (h.P1.Hitstop > 0 && Furthest(one, now1) > moved1) { moved1 = Furthest(one, now1); where1 = $"{h.P1.ActionId} {h.P1.ActionFrame}, {h.P1.Hitstop} left"; }
                    if (h.P2.Hitstop > 0 && Furthest(two, now2) > moved2) { moved2 = Furthest(two, now2); where2 = $"{h.P2.ActionId} {h.P2.ActionFrame}, {h.P2.Hitstop} left"; }
                    // a ball hits again before the pause of its last hit is over: that is a new one
                    left1 = h.P1.Hitstop;
                    left2 = h.P2.Hitstop;
                }
                pauses += seen;
                if (seen == 0 && cm == 70) wrong.Add($"{m.Id}: no pause at all");
                if (moved1 > Still) wrong.Add($"{m.Id}: the attacker moves {moved1 * 100f:0.00} cm ({where1})");
                if (moved2 > Still) wrong.Add($"{m.Id}: the victim moves {moved2 * 100f:0.00} cm ({where2})");
            }
            CollectionAssert.IsEmpty(wrong);
            Assert.Greater(pauses, 30);
        }

        /// <summary>The tails of belt and headband swing on in the picture of the hit, hang still through the pause and go on after it.</summary>
        [Test]
        public void Tails_KeepTheirShape_WhileHeld()
        {
            using var stage = new StrikeContactTests.Stage("Kaito", "Ren");
            var ropes = stage.View(0).GetComponentInChildren<SpringBoneChain>();
            Assume.That(ropes, Is.Not.Null);
            ropes.Build();
            var tails = ropes.GetComponentsInChildren<Transform>().Where(t => t.name.StartsWith(SpringBoneChain.Prefix)).ToArray();
            stage.View(0).transform.position += Vector3.right * 0.4f;
            ropes.Advance(1f / 60f);
            ropes.Held = true;
            ropes.Advance(1f / 60f);
            var held = tails.Select(t => t.localRotation).ToArray();
            for (int i = 0; i < 20; i++) ropes.Advance(1f / 60f);
            for (int i = 0; i < tails.Length; i++) Assert.AreEqual(0f, Quaternion.Angle(held[i], tails[i].localRotation), 0.05f, tails[i].name);
            ropes.Held = false;
            for (int i = 0; i < 4; i++) ropes.Advance(1f / 60f);
            Assert.Greater(tails.Select((t, i) => Quaternion.Angle(held[i], t.localRotation)).Max(), 0.1f, "they swing on afterwards");
        }
    }
}
