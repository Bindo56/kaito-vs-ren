using System.Collections.Generic;
using System.Reflection;
using ConceptHaus.Fighting.AI;
using ConceptHaus.Fighting.Sim;
using ConceptHaus.Fighting.View;
using NUnit.Framework;
using UnityEngine;

namespace ConceptHaus.Fighting.Tests
{
    /// <summary>The camera shots and the shake of hits: always outside the fighters and the stage, and always over in time.</summary>
    public class HitShotTests
    {
        const float Wall = 7.5f, BackdropSide = 12.5f, BackdropTop = 9f, BackdropDepth = 3f, Aspect = 16f / 9f;
        static readonly BindingFlags Hidden = BindingFlags.NonPublic | BindingFlags.Instance;

        readonly List<GameObject> _made = new List<GameObject>();
        FightCamera _cam;
        Camera _eye;
        FighterView _p1, _p2;

        [SetUp]
        public void SetUp()
        {
            _p1 = Make("P1").AddComponent<FighterView>();
            _p2 = Make("P2").AddComponent<FighterView>();
            var go = Make("Camera");
            _eye = go.AddComponent<Camera>();
            _eye.fieldOfView = 40f;
            _eye.aspect = Aspect;
            _cam = go.AddComponent<FightCamera>();
            typeof(FightCamera).GetMethod("Awake", Hidden).Invoke(_cam, null);
            _cam.SetTargets(_p1.transform, _p2.transform);
            _cam.SetStageLimits(-Wall, Wall);
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var go in _made) Object.DestroyImmediate(go);
            _made.Clear();
        }

        GameObject Make(string name) { var go = new GameObject(name); _made.Add(go); return go; }

        [Test]
        public void EveryShot_StaysOutsideTheFightersAndOnTheStage()
        {
            var past = new List<string>();
            foreach (var shot in HitShots.Table)
            foreach (int facing in new[] { 1, -1 })
            foreach (float x in new[] { -7.4f, -5f, -3f, 0f, 3f, 5f, 7.4f })
            foreach (float y in new[] { 0.5f, 1.4f, 2.4f })
            foreach (float along in new[] { 0f, 0.5f, 1f })
            {
                float side = HitShotCamera.SideFor(shot, facing, x, new Vector2(-Wall, Wall));
                HitShotCamera.Place(shot, new Vector3(x, y, 0f), side, along, out var eye, out var turn, out float lens);
                string what = $"{shot.Fighter} {shot.Move} {shot.Moment}, facing {facing}, x {x}, y {y}, {along}";
                Assert.GreaterOrEqual(eye.y, HitShotCamera.LowestEye, what);
                Assert.Less(eye.z, -1.5f, $"{what}: an arm's length clear of the fighters");
                Assert.Greater((turn * Vector3.right).x, 0.5f, $"{what}: left stays left");
                Assert.Less(Vector3.Angle(turn * Vector3.forward, new Vector3(x, y + shot.Up, 0f) - eye), 0.1f, $"{what}: the contact is the middle");
                PastTheBackdrop(eye, turn, lens, what, past);
            }
            Assert.IsEmpty(past, "past the side or the top of the backdrop");
        }

        static void PastTheBackdrop(Vector3 eye, Quaternion turn, float lens, string what, List<string> past)
        {
            float tan = Mathf.Tan(lens * 0.5f * Mathf.Deg2Rad);
            foreach (var corner in new[] { new Vector2(-1, -1), new Vector2(1, -1), new Vector2(-1, 1), new Vector2(1, 1) })
            {
                Vector3 way = turn * new Vector3(corner.x * tan * Aspect, corner.y * tan, 1f);
                if (way.y < 0f && eye.y - way.y / way.z * (eye.z - BackdropDepth) < 0f) continue; // meets the floor first
                Vector3 seen = eye + way * ((BackdropDepth - eye.z) / way.z);
                if (Mathf.Abs(seen.x) > BackdropSide || seen.y > BackdropTop) past.Add($"{what}: past the backdrop ({seen.x:0.0}, {seen.y:0.0})");
            }
        }

        /// <summary>From close to far, in the open and with either fighter at a wall, for both players and from both sides.</summary>
        [Test]
        public void NoSuper_ShowsAHeadCutByThePictureEdge([Values("Kaito", "Ren")] string who, [Values("SA1", "SA3", "CA")] string id, [Values(0, 1)] int player)
        {
            string other = who == "Ren" ? "Kaito" : "Ren";
            using var stage = new StrikeContactTests.Stage(player == 0 ? who : other, player == 0 ? other : who);
            FighterView attacker = stage.View(player), victim = stage.View(1 - player);
            _cam.SetTargets(stage.View(0).transform, stage.View(1).transform);
            var wrong = new List<string>();
            var points = new List<Vector3>();
            var late = typeof(FightCamera).GetMethod("LateUpdate", Hidden);
            int windUps = 0, others = 0, inside = 0, outside = 0;
            foreach (int facing in new[] { 1, -1 })
            foreach (string where in new[] { "open", "victim at the wall", "attacker at the wall" })
            foreach (int cm in new[] { 65, 80, 95, 110, 125, 140, 155, 170, 190, 210, 230, 300, 450 })
            {
                var h = new SimHarness(null, TestCharacters.ByName(player == 0 ? who : other), TestCharacters.ByName(player == 0 ? other : who));
                var c = h.Rules.Config;
                int apart = Units.Cm(cm), from = where == "open" ? -apart / 2 : where == "victim at the wall" ? c.StageHalfWidth - apart : -c.StageHalfWidth;
                int mine = from * facing, theirs = (from + apart) * facing;
                h.Place(player == 0 ? mine : theirs, player == 0 ? theirs : mine);
                void Start(ref FighterState f, SimHarness on)
                {
                    f.Super = c.SuperBar * c.SuperBars;
                    if (id == "CA") f.Health = c.CriticalArtHealth;
                    FighterLogic.StartMove(ref f, on.MoveIndex(player, id), player, on.State.Frame, on.Data.Character(player), c, on.Events);
                    f.ActionFrame = 0; // the tick that starts the move also starts its flash
                }
                h.Step(InputFrame.Neutral);
                stage.Draw(h);
                if (player == 0) Start(ref h.P1, h); else Start(ref h.P2, h);
                var shots = new HitShotCamera();
                for (int tick = 0; tick < 400; tick++)
                {
                    Simulation.Step(ref h.State, default, default, h.Data, h.Events);
                    stage.Draw(h);
                    shots.Follow(_cam, h.State, h.Data, stage.View(0), stage.View(1), 1f / 60f);
                    if (tick > 60 && shots.Shot < 0 && (player == 0 ? h.P1 : h.P2).ActionId.IsNeutral()) break;
                    if (shots.Shot < 0 || shots.Weight < 0.999f) continue;
                    bool windUp = HitShots.Table[shots.Shot].Moment == ShotMoment.WindUp;
                    if (h.State.SuperFreeze % 8 != 0 || !windUp && tick % 6 != 0) continue;
                    late.Invoke(_cam, null);
                    string what = $"{HitShots.Table[shots.Shot].Moment}, facing {facing}, {where}, {cm} cm, tick {tick}";
                    if (windUp) windUps++; else others++;
                    if (windUp) PastTheBackdrop(_eye.transform.position, _eye.transform.rotation, _eye.fieldOfView, what, wrong);
                    if (Head(victim, points, out var seen, out var shoulders)) inside++;
                    else if (windUp && (seen.xMin >= 1f || seen.xMax <= 0f)) { outside++; continue; }
                    else wrong.Add($"{what}: the opponent's head is cut, {seen}");
                    if (windUp && (shoulders.xMin < 0f || shoulders.xMax > 1f || seen.yMax > 0.97f)) wrong.Add($"{what}: the opponent has no margin, {seen}, shoulders {shoulders}");
                    if (windUp && !Head(attacker, points, out seen, out _)) wrong.Add($"{what}: the attacker's head is cut, {seen}");
                }
                shots.Clear(_cam);
            }
            Assert.IsEmpty(wrong, $"{wrong.Count} of {windUps + others} pictures");
            Assert.Greater(windUps, 78 * 4);
            Assert.Greater(others, 40);
            Assert.Greater(inside, 100);
            Assert.Greater(outside, 100, "far off the opponent is not in the shot");
        }

        /// <summary>Whether a whole head with its hair is in the picture, and where it and the shoulders are, 0 to 1.</summary>
        bool Head(FighterView view, List<Vector3> points, out Rect head, out Rect shoulders)
        {
            Assert.IsTrue(view.HeadAndShoulders(points));
            Assert.Greater(points.Count, 12);
            Rect Of(int from, int to)
            {
                Vector2 low = Vector2.positiveInfinity, high = Vector2.negativeInfinity;
                for (int i = from; i < to; i++)
                {
                    Vector2 at = _eye.WorldToViewportPoint(points[i]);
                    low = Vector2.Min(low, at);
                    high = Vector2.Max(high, at);
                }
                return Rect.MinMaxRect(low.x, low.y, high.x, high.y);
            }
            head = Of(0, points.Count - 2);
            shoulders = Of(points.Count - 2, points.Count);
            return head.xMin >= 0f && head.xMax <= 1f && head.yMin >= 0f && head.yMax <= 1f;
        }

        static IEnumerable<TestCaseData> Moves()
        {
            foreach (string who in new[] { "Kaito", "Ren" })
                foreach (var m in TestCharacters.ByName(who).Moves)
                    if (m.Command.Motion != Sim.Motion.None && m.Kind != MoveKind.Normal || m.Id == "DI")
                        foreach (int cm in new[] { 90, 170, 380 })
                            yield return new TestCaseData(who, m.Id, cm).SetName($"{who}_{m.Id}_{cm}");
        }

        SimHarness Fight(string who, string id, int cm, out InputFrame[] keys)
        {
            var h = new SimHarness(null, TestCharacters.ByName(who), TestCharacters.ByName(who == "Ren" ? "Kaito" : "Ren"));
            h.Place(-Units.Cm(cm) / 2, Units.Cm(cm) / 2);
            h.P1.Super = 30_000;
            var m = h.Data.P1.Moves[h.MoveIndex(0, id)];
            if (m.Command.CriticalArt) h.P1.Health = h.Rules.Config.CriticalArtHealth;
            string digits = InputScript.MotionDigits(m.Command.Motion);
            if (digits == "") digits = "5";
            keys = new InputFrame[digits.Length];
            for (int i = 0; i < keys.Length; i++) keys[i] = h.P1Dir(digits[i] - '0', i == keys.Length - 1 ? InputScript.ButtonsOf(m.Command) : InputBits.None);
            return h;
        }

        /// <summary>The fight view is back before either fighter can do anything, and a shot is never left behind.</summary>
        [TestCaseSource(nameof(Moves))]
        public void TheFightViewIsBack_BeforeAnybodyCanAct(string who, string id, int cm)
        {
            var h = Fight(who, id, cm, out var keys);
            var shots = new HitShotCamera();
            for (int i = 0; i < 420; i++)
            {
                Simulation.Step(ref h.State, i < keys.Length ? keys[i] : default, default, h.Data, h.Events);
                _p1.transform.position = SimSpace.ToWorld(h.P1.X, h.P1.Y);
                _p2.transform.position = SimSpace.ToWorld(h.P2.X, h.P2.Y);
                shots.Follow(_cam, h.State, h.Data, _p1, _p2, 1f / 60f);
                if (i > keys.Length && h.State.SuperFreeze == 0 && h.P1.ActionId.IsNeutral())
                    Assert.LessOrEqual(shots.Weight, 0.35f, $"tick {i}: {id} is over");
            }
            Assert.AreEqual(-1, shots.Shot);
            Assert.AreEqual(40f, _eye.fieldOfView, 1e-3f);
        }

        /// <summary>A rollback that takes the hit back also takes the shot back, within the way back of the shot.</summary>
        [Test]
        public void AShotWhoseHitNeverHappened_GoesBackByItself([Values("623HP", "SA3")] string id)
        {
            var h = Fight("Kaito", id, 90, out var keys);
            var shots = new HitShotCamera();
            var before = h.State;
            for (int i = 0; i < 160 && !(h.State.Slow.Active && h.State.Slow.Since > 9); i++)
            {
                Simulation.Step(ref h.State, i < keys.Length ? keys[i] : default, default, h.Data, h.Events);
                shots.Follow(_cam, h.State, h.Data, _p1, _p2, 1f / 60f);
            }
            Assert.Greater(shots.Weight, 0.9f);
            for (int i = 0; i < 20; i++) shots.Follow(_cam, before, h.Data, _p1, _p2, 1f / 60f);
            Assert.AreEqual(-1, shots.Shot);
            Assert.AreEqual(40f, _eye.fieldOfView, 1e-3f);
        }

        [Test]
        public void StrongerBlowsShakeMore_AndBlocksLess()
        {
            float Size(string id, int strength, bool blocked = false, bool last = false) => HitShake.For(id, strength, 1f, blocked, last).Metres;
            float[] rising = { Size("5LP", 0), Size("5MP", 1), Size("5HP", 2), Size("623LP", 1), Size("623HP", 2), Size("DI", 2), Size("SA3", 2, false, true) };
            for (int i = 1; i < rising.Length; i++) Assert.Greater(rising[i], rising[i - 1], $"{i}");
            foreach (string id in new[] { "5LP", "5HP", "623HP", "SA3" }) Assert.Less(Size(id, 2, true), Size(id, 2) * 0.5f);
            Assert.Greater(HitShake.For("623HP", 2, 1f, false, false).Way.y, 0.8f);
            Assert.Less(HitShake.For("2HK", 2, 1f, false, false).Way.y, -0.8f);
            Assert.Greater(HitShake.For("5HP", 2, 1f, false, false).Way.x, 0.9f);
            Assert.Less(HitShake.For("5HP", 2, -1f, false, false).Way.x, -0.9f);
        }

        [Test]
        public void AShake_StartsAtOnce_AndIsShort()
        {
            foreach (string id in new[] { "5LP", "5HP", "623HP", "DI", "SA3" })
            {
                var knock = HitShake.For(id, 2, 1f, false, true);
                Assert.AreEqual(knock.Metres, ((Vector2)knock.At(0f)).magnitude, 1e-4f);
                Assert.LessOrEqual(knock.Seconds, 0.5f);
                Assert.AreEqual(Vector3.zero, knock.At(knock.Seconds));
                for (float t = 0f; t < knock.Seconds; t += 0.01f) Assert.LessOrEqual(((Vector2)knock.At(t)).magnitude, knock.Metres * 1.001f);
            }
        }
    }
}
