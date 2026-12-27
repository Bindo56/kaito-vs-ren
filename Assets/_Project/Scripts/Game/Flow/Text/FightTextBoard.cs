using System.Collections.Generic;
using ConceptHaus.Fighting.Sim;
using ConceptHaus.Fighting.View;
using ConceptHaus.Fighting.View.Sound;
using ConceptHaus.Fighting.View.Vfx;
using UnityEngine;

namespace ConceptHaus.Fighting.Game
{
    /// <summary>
    /// The graffiti text over the fight: damage numbers, move names, counters and small calls, the hit counters, the round
    /// calls and the Burnout signs. <see cref="FightHud"/> makes it and tells it the round calls. It only reads the match; what it reads
    /// is explained at <see cref="DamageReader"/>. Every word is made at the start and used again.
    /// Places are shares of the picture. The fighters' heads are at about 0.54 of its height and the gauges end at
    /// 0.85, so calls stand between the two; the words are behind the bodies in any case.
    /// </summary>
    [DefaultExecutionOrder(200)] // after the fight camera
    public sealed class FightTextBoard : MonoBehaviour
    {
        const float Margin = 0.035f;
        const float CallY = 0.765f, HitsY = 0.64f, TotalY = 0.57f;
        const float SpecialHeight = 0.09f, SmallHeight = 0.07f, CounterHeight = 0.1f, PunishHeight = 0.092f;
        const float SpecialFrames = 48f, SmallFrames = 40f, CounterFrames = 50f, SuperFrames = 56f;
        /// <summary>The block of a super's name on the empty side behind the fighter.</summary>
        const float SuperWidth = 0.23f, SuperTall = 0.44f, SuperY = 0.5f;
        const float HitsSeconds = 1.6f;
        const float NumberFrames = 34f, SmallNumber = 0.048f, BigNumber = 0.085f, BigDamage = 2200f;
        const int NumbersEach = 3, RestartFrames = 30, WarmPictures = 3;
        const float Quick = 4f;
        /// <summary>Metres from the middle of a body to its number, and how far a body that is pushed back takes it along;
        /// a body that flies is stretched out and needs more room.</summary>
        const float FromBody = 0.66f, TakenAlong = 1.8f, Stretched = 0.4f;

        sealed class Side
        {
            public readonly DamageReader Damage = new DamageReader();   // taken by this fighter
            public readonly ActionReader Action = new ActionReader();
            public readonly PaintWord[] Numbers = new PaintWord[NumbersEach];
            public readonly Vector3[] NumberAt = new Vector3[NumbersEach];
            public readonly float[] NumberWay = new float[NumbersEach], NumberMoved = new float[NumbersEach];
            public readonly bool[] NumberPainted = new bool[NumbersEach]; // the hit throws up fire or ki behind the back
            public readonly bool[] NumberOver = new bool[NumbersEach];    // no room behind a cornered body: it stands over it, and stays there
            public int Number;
            public PaintWord Hits, Total, Burnout;
            public bool Waiting;         // hits of a shot whose number is still to be shown, and the combo's damage before them
            public int WaitingFrom;
            public bool HitsCovered;     // in this shot a body is in front of the counter
            public int HitsShown;
            public float HitsTime = -10f;
            public bool NewHit;
            public FighterState Before;
            public string[][] Names;     // of each move, in capitals, cut into the lines of a super's name
            public string[] Name;
            public LetterColors Colors;
        }

        MatchRunner _runner;
        FightTextStyle _style;
        Camera _cam;
        readonly Side[] _sides = { new Side(), new Side() };
        readonly List<PaintWord> _all = new List<PaintWord>();
        readonly CallOrder _order = new CallOrder();
        PaintWord[] _calls;             // two, so that one can break up while the next comes in
        int _call;
        PaintWord _versus, _super;      // the last super's name, for as long as its paint is there
        SimData _data;
        string _round;
        int _lastFrame, _warm;
        RoundPhase _lastPhase;

        public static FightTextBoard Create(MatchRunner runner, FightTextStyle style)
        {
            var board = new GameObject("Fight Text").AddComponent<FightTextBoard>();
            board._runner = runner;
            board._style = style;
            board.Make();
            return board;
        }

        PaintWord New(string name)
        {
            var w = PaintWord.Create(transform, _style, name);
            _all.Add(w);
            return w;
        }

        void Make()
        {
            _calls = new[] { New("Call 1"), New("Call 2") };
            _versus = New("Versus");
            for (int i = 0; i < 2; i++)
            {
                var s = _sides[i];
                for (int n = 0; n < NumbersEach; n++) s.Numbers[n] = New($"P{i + 1} Damage {n + 1}");
                s.Hits = New($"P{i + 1} Hits");
                s.Total = New($"P{i + 1} Total");
                s.Burnout = New($"P{i + 1} Burnout");
            }
        }

        /// <summary>The words on the screen now, for reviews and tests.</summary>
        public IEnumerable<PaintWord> Words => _all;

        public void CutAll()
        {
            foreach (var w in _all) w.Cut();
            foreach (var s in _sides) { s.Damage.Reset(); s.Action.Reset(); s.Before = default; s.Waiting = false; s.HitsShown = 0; s.HitsTime = -10f; }
            _order.Free();
            _round = null;
        }

        void OnDisable() { if (_calls != null) CutAll(); }

        // ------------------------------------------------------------------ each picture

        void LateUpdate()
        {
            if (_runner == null || _runner.Rules == null || _runner.Data == null) return;
            if (_cam == null) _cam = _runner.Eye;
            if (_cam == null) return;
            if (_data != _runner.Data) { NewFighters(); CutAll(); }
            if (_warm < WarmPictures) { WarmUp(); return; }

            ref readonly var s = ref _runner.State;
            if (s.Frame + RestartFrames < _lastFrame || (s.Round.Phase != _lastPhase && s.Round.Phase is (RoundPhase.Ready or RoundPhase.Finisher))) CutAll();
            _lastFrame = s.Frame;
            _lastPhase = s.Round.Phase;

            FollowShot(s);
            if (!_runner.InIntro)
            {
                ReadActions(s);
                ReadDamage(0, s.P1, s);
                ReadDamage(1, s.P2, s);
                _sides[0].Before = s.P1;
                _sides[1].Before = s.P2;
            }
            ShowWaiting(0, s.P1, s);
            ShowWaiting(1, s.P2, s);
            ShowHits(0);
            ShowHits(1);
            ShowBurnout(0, s.P1.Burnout && !_runner.InIntro);
            ShowBurnout(1, s.P2.Burnout && !_runner.InIntro);
            if (_order.Now != CallOrder.Rank.None && !_calls[_call].Holding) _order.Free();
            Draw();
        }

        // ------------------------------------------------------------------ shots

        /// <summary>Degrees that the picture may still be turned when a number comes up after a shot.</summary>
        const float Settled = 2.5f;
        /// <summary>A shot of a hit is on the screen or about to be, or the camera is not back from it.</summary>
        bool _shot;
        int _line = -1;

        /// <summary>
        /// While the camera is close to a hit, a call goes as soon as a fighter stands in front of it: a super's name with the
        /// cut to the blow, others when a body gets there. The numbers wait (<see cref="ShowWaiting"/>).
        /// </summary>
        void FollowShot(in GameState s)
        {
            var ask = _runner.InIntro ? null : HitShots.For(s, _data);
            _shot = ask != null || (_shot && Quaternion.Angle(_cam.transform.rotation, Quaternion.identity) > Settled);
            int line = ask != null ? ask.Value.Shot : -1;
            if (!_shot || line != _line) _sides[0].HitsCovered = _sides[1].HitsCovered = false; // seen from elsewhere
            _line = line;
            if (!_shot) return;
            bool cut = ask is HitShots.Request r && HitShots.Table[r.Shot].In <= 0 && HitShots.Table[r.Shot].Moment != ShotMoment.WindUp;
            if (_super != null && _super.Visible && cut) { _super.Cut(); if (_order.Now == CallOrder.Rank.Super) _order.Free(); }
            if (_order.Now != CallOrder.Rank.Round)
                foreach (var w in _calls)
                    if (w.Holding && Covered(w)) w.Stop(Quick);
            foreach (var side in _sides) side.HitsCovered |= side.Hits.Visible && (Covered(side.Hits) || Covered(side.Total));
        }

        static readonly HumanBodyBones[] Body = { HumanBodyBones.Head, HumanBodyBones.Chest, HumanBodyBones.Hips, HumanBodyBones.LeftHand, HumanBodyBones.RightHand,
            HumanBodyBones.LeftLowerArm, HumanBodyBones.RightLowerArm, HumanBodyBones.LeftFoot, HumanBodyBones.RightFoot, HumanBodyBones.LeftLowerLeg, HumanBodyBones.RightLowerLeg };

        /// <summary>Whether a part of one of the fighters is in front of a word.</summary>
        bool Covered(PaintWord w)
        {
            const float Flesh = 0.13f, Skull = 0.26f, Hair = 0.12f; // metres; the head with the hair that stands up on it
            var r = w.Covers;
            for (int i = 0; i < 2; i++)
            {
                var who = _runner.Fighter(i);
                var model = who != null && who.TryGetComponent<FighterView>(out var view) ? view.Model : null;
                if (model == null || !model.isHuman) continue;
                foreach (var bone in Body)
                {
                    var t = model.GetBoneTransform(bone);
                    if (t == null) continue;
                    Vector3 at = _cam.WorldToViewportPoint(bone == HumanBodyBones.Head ? t.position + Vector3.up * Hair : t.position);
                    if (at.z < 0.1f) continue;
                    float high = (bone == HumanBodyBones.Head ? Skull : Flesh) / (2f * at.z * Mathf.Tan(_cam.fieldOfView * 0.5f * Mathf.Deg2Rad)), wide = high / _cam.aspect;
                    if (at.x + wide > r.xMin && at.x - wide < r.xMax && at.y + high > r.yMin && at.y - high < r.yMax) return true;
                }
            }
            return false;
        }

        /// <summary>The damage of the hits in a shot comes up as one number when the camera is back in the fight view.</summary>
        void ShowWaiting(int victim, in FighterState v, in GameState s)
        {
            var side = _sides[victim];
            if (!side.Waiting || _shot) return;
            side.Waiting = false;
            int damage = side.Damage.Total - side.WaitingFrom;
            if (damage > 0 && FightTextOptions.DamageNumbers(_style)) Put(NextNumber(side, victim, v, s), side, _sides[1 - victim], damage, true);
        }

        void NewFighters()
        {
            _data = _runner.Data;
            for (int i = 0; i < 2; i++)
            {
                var side = _sides[i];
                var moves = _data.Character(i).Moves;
                side.Colors = _style.For(_data.Character(i).Name);
                side.Name = new string[moves.Length];
                side.Names = new string[moves.Length][];
                for (int m = 0; m < moves.Length; m++)
                {
                    side.Name[m] = Shout(_runner.MoveName(i, m));
                    side.Names[m] = Lines(side.Name[m]);
                }
            }
        }

        /// <summary>A move's name without what stands in brackets (its strength), in capitals.</summary>
        public static string Shout(string name)
        {
            int at = (name ?? "").IndexOf('(');
            return (at >= 0 ? name.Substring(0, at) : name ?? "").Trim().ToUpperInvariant();
        }

        /// <summary>One word to a line; the very short ones stay with the next.</summary>
        public static string[] Lines(string name)
        {
            var lines = new List<string>();
            string kept = "";
            foreach (string word in name.Split(' '))
            {
                kept += kept == "" ? word : " " + word;
                if (word.Length <= 2) continue;
                lines.Add(kept);
                kept = "";
            }
            if (kept != "") lines.Add(kept);
            return lines.ToArray();
        }

        // ------------------------------------------------------------------ sound

        /// <summary>Every word is heard once, as it slams in; one that is put right afterwards is not. Tests listen in here.</summary>
        internal System.Action<string, Vector3> Heard = (id, at) => GameSound.PlayAt(SoundArea.Effects, id, at);

        /// <summary>From where the middle of the word stands in the picture.</summary>
        void Say(string id, PaintWord w)
        {
            float wide = Mathf.Min(w.Size.x * w.Height / _cam.aspect, w.MaxWidth);
            Heard(id, _cam.ViewportToWorldPoint(new Vector3(w.Place.x - w.Pivot * wide * 0.5f, w.Place.y, 5f)));
        }

        // ------------------------------------------------------------------ calls

        /// <summary>The word for a new call if nothing stronger stands there; the old one breaks up.</summary>
        PaintWord Take(CallOrder.Rank rank, int player)
        {
            int before = _order.Player;
            if (!_order.Take(rank, player)) return null;
            // on the same spot the old word would only be in the way of the new one
            if (before == player || rank == CallOrder.Rank.Round) _calls[_call].Cut(); else _calls[_call].Stop(Quick);
            _call = 1 - _call;
            var w = _calls[_call];
            w.Cut();
            if (rank == CallOrder.Rank.Super) _super = w; else if (_super == w) _super = null;
            w.MaxWidth = 1f;
            w.Pivot = w.Tilt = w.Life = 0f;
            w.Impact = rank == CallOrder.Rank.Super ? 0.6f : rank == CallOrder.Rank.Round ? 0.7f : 1f;
            return w;
        }

        /// <summary>A call at a fighter's own side of the picture, from the edge inwards.</summary>
        void AtSide(PaintWord w, bool left, float height, float frames)
        {
            w.Place = new Vector2(left ? Margin : 1f - Margin, CallY);
            w.Pivot = left ? -1f : 1f;
            w.Height = height;
            w.MaxWidth = 0.46f;
            w.Tilt = 2.5f;
            w.Life = frames;
            w.Show();
        }

        /// <summary>Whether a fighter is the one further left in the picture.</summary>
        bool OnLeft(int player)
        {
            ref readonly var s = ref _runner.State;
            int own = player == 0 ? s.P1.X : s.P2.X, other = player == 0 ? s.P2.X : s.P1.X;
            return own == other ? player == 0 : own < other;
        }

        /// <summary>
        /// The side for the name of a special: the fighter's own. A rising fist goes up to the height of the names, so one that
        /// starts under its own name has it on the empty side.
        /// </summary>
        bool NameOnLeft(int player, string move)
        {
            const float Under = 0.4f;
            bool left = OnLeft(player);
            var body = _runner.Fighter(player);
            if (body == null || !move.StartsWith("623")) return left;
            float x = _cam.WorldToViewportPoint(body.position).x;
            return left ? x >= Under : x > 1f - Under;
        }

        void ReadActions(in GameState s)
        {
            bool thrown1 = _sides[0].Before.ActionId == ActionId.Thrown, thrown2 = _sides[1].Before.ActionId == ActionId.Thrown;
            for (int i = 0; i < 2; i++)
            {
                var side = _sides[i];
                ref readonly var f = ref i == 0 ? ref s.P1 : ref s.P2;
                // two throws at once: neither was caught first, and the call goes to player 1's side
                bool escaped = i == 0 ? thrown1 || !thrown2 : thrown2;
                if (f.ActionId == ActionId.Thrown && side.Before.ActionId != ActionId.Thrown && s.Round.Phase == RoundPhase.Fight &&
                    CounterReader.PunishThrow(f, _data.Character(1 - i), _runner.Rules.Config)) Counter(1 - i, true);
                var change = side.Action.Read(f, _data.Character(i), s.Frame, escaped);
                if (change == TextChange.Withdrawn)
                {
                    if (_order.Player == i + 1 && _order.Now != CallOrder.Rank.Counter && _order.Now != CallOrder.Rank.Round) { _calls[_call].Stop(Quick); _order.Free(); }
                }
                else if (change == TextChange.New && s.Round.Phase == RoundPhase.Fight) Began(i, side);
            }
        }

        void Began(int player, Side side)
        {
            var a = side.Action;
            float size = FightTextOptions.MoveNameSize(_style);
            switch (a.Kind)
            {
                case ActionReader.Call.DriveRush: Small(player, "DRIVE RUSH", sound: EffectSounds.Move); break;
                case ActionReader.Call.DriveImpact: Small(player, "DRIVE IMPACT", a.Reversal, EffectSounds.Move); break;
                case ActionReader.Call.ThrowEscape: Small(player, "THROW ESCAPE"); break;
                case ActionReader.Call.Special when !FightTextOptions.MoveNames(_style):
                    if (a.Reversal) Small(player, "REVERSAL");
                    break;
                case ActionReader.Call.Special:
                {
                    var w = Take(CallOrder.Rank.Special, player + 1);
                    if (w == null) return;
                    w.Clear();
                    if (a.Reversal) w.Line("REVERSAL", 0.55f);
                    bool left = NameOnLeft(player, _data.Character(player).Moves[a.Move].Id);
                    w.Line(side.Name[a.Move]).Build(side.Colors, left ? -1f : 1f);
                    AtSide(w, left, SpecialHeight * size, SpecialFrames);
                    Say(EffectSounds.Move, w);
                    break;
                }
                case ActionReader.Call.Super when FightTextOptions.MoveNames(_style):
                {
                    var w = Take(CallOrder.Rank.Super, player + 1);
                    if (w == null) return;
                    w.Clear();
                    foreach (string line in side.Names[a.Move]) w.Line(line);
                    w.Justify().Build(side.Colors);
                    // behind the fighter's back, where neither body is while the camera looks at them
                    bool facesRight = (player == 0 ? _runner.State.P1 : _runner.State.P2).Facing > 0;
                    w.Place = new Vector2(facesRight ? Margin + 0.01f : 1f - Margin - 0.01f, SuperY);
                    w.Pivot = facesRight ? -1f : 1f;
                    w.Height = SuperTall * size / w.Size.y;
                    w.MaxWidth = SuperWidth; // clear of the shoulder in the shot of the wind-up
                    w.Tilt = 5f;
                    w.Life = SuperFrames;
                    w.Show();
                    Say(EffectSounds.Super, w);
                    break;
                }
            }
        }

        void Small(int player, string text, bool reversal = false, string sound = null)
        {
            var w = Take(CallOrder.Rank.Small, player + 1);
            if (w == null) return;
            w.Clear();
            if (reversal) w.Line("REVERSAL", 0.6f);
            w.Line(text).Build(_sides[player].Colors, OnLeft(player) ? -1f : 1f);
            AtSide(w, OnLeft(player), SmallHeight, SmallFrames);
            if (sound != null) Say(sound, w);
        }

        void Counter(int player, bool punish)
        {
            var w = Take(CallOrder.Rank.Counter, player + 1);
            if (w == null) return;
            // in the yellow of the fighter's paint
            var c = _sides[player].Colors;
            c.top = _style.calls.top2;
            c.bottom = _style.calls.bottom2;
            w.Clear();
            if (punish) w.Line("PUNISH", 1f).Line("COUNTER", 0.62f); else w.Line("COUNTER");
            w.Build(c, OnLeft(player) ? -1f : 1f);
            AtSide(w, OnLeft(player), punish ? PunishHeight : CounterHeight, CounterFrames);
            Say(punish ? EffectSounds.Punish : EffectSounds.Counter, w);
        }

        /// <summary>
        /// The round call that should stand now, or null. <paramref name="second"/> is a smaller second line.
        /// Called by the HUD for every picture; the word changes only when the call does.
        /// </summary>
        public void Round(string call, string second, int posing)
        {
            if (_warm < WarmPictures || call == _round) return;
            _round = call;
            if (call == null)
            {
                if (_order.Now == CallOrder.Rank.Round) { _calls[_call].Stop(12f); _order.Free(); }
                return;
            }
            var w = Take(CallOrder.Rank.Round, 0);
            foreach (var s in _sides) s.HitsTime = -10f;
            w.Clear().Line(call);
            if (second != null) w.Line(second, posing != 0 ? 0.8f : 0.5f);
            if (posing != 0)
            {
                // beside the winner, and above a loser who lies on the floor there (WinShot)
                w.Build(_sides[posing - 1].Colors);
                w.Place = new Vector2(_runner.WinNameAt, 0.61f);
                w.Height = 0.175f;
                w.MaxWidth = 0.36f;
                w.Tilt = 4f;
            }
            else
            {
                bool ko = call.EndsWith("K.O.");
                w.Build(_style.calls, 0f, true);
                w.Place = new Vector2(0.5f, second != null ? 0.695f : 0.7f);
                w.Height = ko ? (second != null ? 0.165f : 0.19f) : call == "FIGHT!" ? 0.17f : 0.13f;
                w.MaxWidth = 0.62f;
                w.Tilt = 2f;
            }
            w.Show();
        }

        /// <summary>VS between the two fighters at the end of the walk-in.</summary>
        public void Versus(bool on)
        {
            if (_warm < WarmPictures) return;
            if (!on) { _versus.Cut(); return; } // the wipe covers the picture when it goes
            if (_versus.Holding) return;
            _versus.Clear().Line("VS").Build(_style.calls);
            _versus.Place = new Vector2(0.5f, 0.71f); // between their heads, clear of the fists
            _versus.Height = 0.24f;
            _versus.Tilt = 4f;
            bool split = _runner != null && _runner.Intro == MatchIntro.Second; // two faces fill that picture: it stays off them from the first drawing on
            if (split) _versus.Place = new Vector2(0.5f, 0.735f);
            _versus.Impact = split ? 0.4f : 1f;
            _versus.SlamFrom = split ? -1f : 0f;
            _versus.Show();
        }

        // ------------------------------------------------------------------ numbers

        void ReadDamage(int victim, in FighterState v, in GameState s)
        {
            var side = _sides[victim];
            var change = side.Damage.Read(v, s.Frame);
            if (change == TextChange.None) return;
            int attacker = 1 - victim;
            var word = side.Numbers[side.Number];
            var other = _sides[attacker];
            int hits = side.Damage.Hit;
            if (change == TextChange.Withdrawn)
            {
                word.Cut();
                other.HitsShown = hits;
                if (hits >= 2) Refresh(other, side, attacker); else other.HitsTime = -10f;
                return;
            }
            bool isNew = change == TextChange.New;
            if (hits >= 2)
            {
                if (isNew) { other.HitsTime = FightClock.Now; other.NewHit = true; }
                other.HitsShown = hits;
                Refresh(other, side, attacker);
            }
            if (isNew && side.Damage.First)
            {
                ref readonly var a = ref attacker == 0 ? ref s.P1 : ref s.P2;
                var counter = CounterReader.Read(side.Before, _data.Character(victim), a, _data.Character(attacker), side.Damage.Damage, _runner.Rules.Config);
                if (counter != HitResolver.CounterKind.None) Counter(attacker, counter == HitResolver.CounterKind.PunishCounter);
            }
            if (isNew && side.Damage.First) side.Waiting = false; // a new combo
            if (_shot)
            {
                if (isNew && !side.Waiting) { side.Waiting = true; side.WaitingFrom = side.Damage.Total - side.Damage.Damage; }
                return;
            }
            if (!FightTextOptions.DamageNumbers(_style)) return;
            if (isNew) word = NextNumber(side, victim, v, s);
            else if (!word.Visible) return;
            Put(word, side, other, side.Damage.Damage, isNew);
        }

        /// <summary>The word for a new number, at its place behind the one who was hit.</summary>
        PaintWord NextNumber(Side side, int victim, in FighterState v, in GameState s)
        {
            int attacker = 1 - victim;
            var word = side.Numbers[side.Number];
            word.Stop(Quick);
            side.Number = (side.Number + 1) % NumbersEach;
            word = side.Numbers[side.Number];
            word.Cut();
            Vector3 at = HitAt(attacker, v);
            float away = v.X == (attacker == 0 ? s.P1.X : s.P2.X) ? -v.Facing : Mathf.Sign(v.X - (attacker == 0 ? s.P1.X : s.P2.X));
            side.NumberWay[side.Number] = away;
            side.NumberMoved[side.Number] = 0f;
            bool painted = side.NumberPainted[side.Number] = Painted(attacker == 0 ? s.P1 : s.P2, _data.Character(attacker));
            side.NumberOver[side.Number] = false;
            // behind the back at the height of the hit, a little above it; further back if a special's fire or ki breaks out there
            float high = NumberHeight(at.y);
            side.NumberAt[side.Number] = new Vector3(SimSpace.ToMeters(v.X) + away * (painted ? FromPaint : FromBody), high, 0f);
            return word;
        }

        void Put(PaintWord word, Side side, Side other, int damage, bool isNew)
        {
            word.Clear().Number(damage).Build(other.Colors, 0f, false, false);
            word.Height = Mathf.Lerp(SmallNumber, BigNumber, Mathf.Sqrt(Mathf.Clamp01(damage / BigDamage))) * FightTextOptions.DamageNumberSize(_style);
            word.Pivot = -side.NumberWay[side.Number];
            word.Tilt = 6f * side.NumberWay[side.Number];
            word.Life = NumberFrames;
            word.Impact = 0.7f;
            if (!isNew) return;
            word.Show();
            Heard(EffectSounds.Number, side.NumberAt[side.Number]);
        }

        /// <summary>Metres behind the middle of the body where nothing of a painted hit stands, and the least when the picture ends there.</summary>
        const float FromPaint = 1.12f, FromPaintAtLeast = 0.95f;
        /// <summary>A body that is thrown back flies to where such a number stands: metres it then keeps away, metres it goes at most and metres per second.</summary>
        const float FromFalling = 1.6f, TakenFar = 3f, GetsAway = 7f;
        /// <summary>Lowest and highest a number stands over the floor, in metres, however low or high the hit.</summary>
        public const float LowestNumber = 0.95f, HighestNumber = 2.4f;

        /// <summary>Metres over the floor at which the number of a hit at this height stands.</summary>
        public static float NumberHeight(float hit) => Mathf.Clamp(hit + 0.15f, LowestNumber, HighestNumber);

        /// <summary>The hit is by a special, a super or a projectile, whose paint breaks out behind the body.</summary>
        static bool Painted(in FighterState attacker, CharacterTable moves)
        {
            if (!attacker.InMove || !moves.IsMove(attacker.Action)) return attacker.ActionId != ActionId.ThrowHold;
            var kind = moves.MoveFor(attacker.Action).Kind;
            return kind == MoveKind.Special || kind == MoveKind.Super;
        }

        /// <summary>Where the hit landed: from its event if it is one of this picture's, else the middle of the body.</summary>
        Vector3 HitAt(int attacker, in FighterState v)
        {
            for (int i = _runner.FrameEventCount - 1; i >= 0; i--)
            {
                var e = _runner.FrameEvent(i);
                if (e.Type == SimEventType.Hit && e.Player == attacker) return SimSpace.ToWorld(e.X, e.Y);
            }
            return SimSpace.ToWorld(v.X, v.Y) + Vector3.up;
        }

        void Refresh(Side attacker, Side victim, int player)
        {
            float align = player == 0 ? -1f : 1f;
            attacker.Hits.Clear().Number(attacker.HitsShown, " HITS").Build(attacker.Colors, align, true);
            attacker.Total.Clear().Number(victim.Damage.Total, " DAMAGE").Build(attacker.Colors, align, false, false);
        }

        void ShowHits(int player)
        {
            var side = _sides[player];
            bool on = side.HitsShown >= 2 && FightClock.Now - side.HitsTime < HitsSeconds && !side.HitsCovered && _order.Now < CallOrder.Rank.Super && (_super == null || !_super.Visible);
            if (!on)
            {
                side.Hits.Stop(8f);
                side.Total.Stop(8f);
                return;
            }
            float edge = player == 0 ? Margin : 1f - Margin;
            Fix(side.Hits, player, edge, HitsY, 0.055f);
            Fix(side.Total, player, edge, TotalY, 0.034f);
            if (!side.Hits.Holding) // it comes once nobody stands in front of it
            {
                side.Hits.Settle(_cam.aspect);
                side.Total.Settle(_cam.aspect);
                if (Covered(side.Hits) || Covered(side.Total)) { side.HitsCovered = true; return; }
            }
            // every new hit knocks the counter again
            if (!side.Hits.Holding || side.NewHit) { side.Hits.Impact = 0.5f; side.Hits.Show(); }
            if (side.NewHit) Say(EffectSounds.Hits, side.Hits);
            side.NewHit = false;
            if (!side.Total.Holding) { side.Total.Impact = 0f; side.Total.Show(); }
        }

        static void Fix(PaintWord w, int player, float edge, float y, float height)
        {
            w.Place = new Vector2(edge, y);
            w.Pivot = player == 0 ? -1f : 1f;
            w.Height = height;
            w.Tilt = 2f;
            w.MaxWidth = 0.3f;
        }

        void ShowBurnout(int player, bool on)
        {
            var w = _sides[player].Burnout;
            if (!on) { w.Stop(8f); return; }
            if (w.Holding) return;
            w.Clear().Line("BURNOUT").Build(_style.burnout, 0f, false, false);
            w.Show();
        }

        // ------------------------------------------------------------------ drawing

        void Draw()
        {
            var eye = _cam.transform;
            // behind whichever of the two stands further back, seen from the camera
            float depth = 0f;
            for (int i = 0; i < 2; i++)
            {
                var who = _runner.Fighter(i);
                if (who != null) depth = Mathf.Max(depth, Vector3.Dot(who.position - eye.position, eye.forward));
            }
            depth = Mathf.Max(1f, depth + PaintWord.Behind);
            float aspect = _cam.aspect, unit = FightHud.Unit(aspect);
            for (int i = 0; i < 2; i++)
            {
                var side = _sides[i];
                // next to the Drive gauge, whose place comes from the HUD's own scaling
                side.Burnout.Place = new Vector2(i == 0 ? FightHud.BurnoutX * unit / aspect : 1f - FightHud.BurnoutX * unit / aspect, 1f - FightHud.BurnoutY * unit);
                side.Burnout.Pivot = i == 0 ? -1f : 1f;
                side.Burnout.Height = 44f * unit;
            }
            foreach (var w in _calls) w.Draw(_cam, depth);
            // before the split picture of the second entrance, which hangs close to the camera
            _versus.Draw(_cam, _runner.InIntro && _runner.Intro == MatchIntro.Second ? IntroSplit.Depth * 0.85f : depth);
            for (int i = 0; i < 2; i++)
            {
                _sides[i].Hits.Draw(_cam, depth);
                _sides[i].Total.Draw(_cam, depth);
                _sides[i].Burnout.Draw(_cam, depth);
            }
            for (int i = 0; i < 2; i++)
                for (int n = 0; n < NumbersEach; n++) DrawNumber(_sides[i], n, depth, aspect);
        }

        void DrawNumber(Side side, int n, float depth, float aspect)
        {
            var w = side.Numbers[n];
            if (!w.Visible) return;
            var victim = _runner.Fighter(side == _sides[0] ? 0 : 1);
            bool painted = side.NumberPainted[n];
            float way = side.NumberWay[n];
            if (victim != null)
            {
                var action = (side == _sides[0] ? _runner.State.P1 : _runner.State.P2).ActionId;
                float room = !painted ? FromBody + (victim.position.y > 0.05f ? Stretched : 0f) : action == ActionId.AirHit || action == ActionId.Knockdown ? FromFalling : FromPaint;
                float behind = (victim.position.x - side.NumberAt[n].x) * way + room;
                float move = Mathf.Clamp(behind, 0f, (painted ? TakenFar : TakenAlong) - side.NumberMoved[n]);
                if (painted) move = Mathf.Min(move, GetsAway * FightClock.Delta);
                side.NumberMoved[n] += move;
                side.NumberAt[n].x += move * way;
            }
            Vector3 at = _cam.WorldToViewportPoint(side.NumberAt[n]);
            float wide = w.Size.x * w.Height / aspect, high = w.Height;
            // the edge of the picture pushes it back towards the body, as far as that leaves the body and its paint free
            float x = Mathf.Clamp(at.x, Margin + (way > 0f ? 0f : wide), 1f - Margin - (way > 0f ? wide : 0f)), y = at.y;
            if (victim != null)
            {
                float body = _cam.WorldToViewportPoint(new Vector3(victim.position.x, 1f, 0f)).x;
                float metre = _cam.WorldToViewportPoint(new Vector3(victim.position.x + 1f, 1f, 0f)).x - body;
                if ((x - body) * way < (painted ? FromPaintAtLeast : FromBody) * metre - 0.002f && x != at.x) side.NumberOver[n] = true;
                if (side.NumberOver[n])
                {
                    // no room behind a cornered fighter: over the head instead
                    float top = victim.TryGetComponent<FighterView>(out var view) ? view.Outline().yMax : victim.position.y + 1.9f;
                    y = Mathf.Max(y, _cam.WorldToViewportPoint(new Vector3(victim.position.x, top + (painted ? OverPaint : 0f), 0f)).y + high * 0.5f + 0.01f);
                    y = Mathf.Min(y, UnderBars - high * 0.5f);
                    x = Mathf.Clamp(body - way * 0.1f * metre, Margin + (way > 0f ? 0f : wide), 1f - Margin - (way > 0f ? wide : 0f));
                    w.Impact = OverHead;
                    if (painted) depth *= InFront; // flames may still reach up there
                }
            }
            float left = way > 0f ? x : x - wide;
            float lowest = _cam.WorldToViewportPoint(new Vector3(side.NumberAt[n].x, LowestNumber, 0f)).y;
            y = Clear(y, left, wide, high, Mathf.Min(lowest, y));
            w.Place = new Vector2(x, y);
            w.Draw(_cam, depth);
        }

        /// <summary>Metres over the head that the flames of a painted hit take up, and the share of the picture where the gauges begin.</summary>
        const float OverPaint = 0.2f, UnderBars = 0.85f;
        /// <summary>Share of the fighters' distance at which a number stands that has to be read over paint.</summary>
        const float InFront = 0.75f;
        /// <summary>How much of the slam-in a number over a head plays, so that it does not come down on the face.</summary>
        const float OverHead = 0.2f;

        /// <summary>Moves a number until it is clear of the calls and the hit counters: down, or up where that would bring it near the floor.</summary>
        float Clear(float y, float left, float wide, float high, float lowest)
        {
            float under = Clear(y, left, wide, high, false);
            if (under >= lowest - 0.001f) return under;
            float over = Clear(y, left, wide, high, true);
            return over <= UnderBars - high * 0.5f ? over : Mathf.Max(under, lowest);
        }

        float Clear(float y, float left, float wide, float high, bool up)
        {
            const float Gap = 0.015f;
            for (int pass = 0; pass < 3; pass++) // clear of one it may meet the next
            {
                bool moved = false;
                for (int i = 0; i < _all.Count; i++)
                {
                    var w = _all[i];
                    if (!w.Holding || !Solid(w)) continue;
                    var r = w.Covers;
                    if (left > r.xMax + Gap || left + wide < r.xMin - Gap || y - high * 0.5f > r.yMax + Gap - 1e-4f || y + high * 0.5f < r.yMin - Gap + 1e-4f) continue;
                    y = up ? r.yMax + Gap + high * 0.5f : r.yMin - Gap - high * 0.5f;
                    moved = true;
                }
                if (!moved) break;
            }
            return y;
        }

        bool Solid(PaintWord w) => w == _calls[0] || w == _calls[1] || w == _sides[0].Hits || w == _sides[0].Total || w == _sides[1].Hits || w == _sides[1].Total;

        /// <summary>Draws one word behind the backdrop for the first pictures: the graphics card sets a shader up when it is first used.</summary>
        void WarmUp()
        {
            var w = _calls[0];
            if (_warm == 0)
            {
                foreach (var each in _all) each.Clear().Line("0123456789").Build(_style.calls); // meshes at their size from the start
                w.Place = new Vector2(0.5f, 0.6f);
                w.Height = 0.0002f; // drawn, but smaller than a pixel: an entrance may already be in the picture
                w.Show();
            }
            w.Draw(_cam, 30f);
            if (++_warm == WarmPictures) CutAll();
        }
    }
}
