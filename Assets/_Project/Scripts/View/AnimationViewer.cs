using System.Collections.Generic;
using ConceptHaus.Fighting.Data;
using ConceptHaus.Fighting.Sim;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.InputSystem;
using UnityEngine.Playables;

namespace ConceptHaus.Fighting.View
{
    /// <summary>
    /// Animation viewer for the AnimationViewer scene: F2 opens a menu with every clip in the fighters'
    /// animation sets; clicking one plays it on the selected fighters. Speed, pause, frame stepping and
    /// looping are on the menu; Space pauses, Left/Right step one frame (60 fps) while paused.
    /// Transitions: "From = this frame" freezes the pose on screen; every clip played after that crossfades out
    /// of it exactly as in a fight (blend weight from the frame, length from the blend table), with the weight
    /// shown in the header.
    /// "Blending: ON / OFF" (B) switches between the blended look and plain cuts at any time. "Play demo sequence"
    /// (P) runs both fighters through a scripted set of states with the same sampler fights use.
    /// </summary>
    public sealed class AnimationViewer : MonoBehaviour
    {
        [System.Serializable]
        public struct Fighter
        {
            public string name;
            public Animator animator;
            public FighterAnimationSet animations;
            [Tooltip("Frame data for the demo sequence.")]
            public CharacterData character;
        }

        [SerializeField] Fighter[] fighters = new Fighter[0];
        [SerializeField] bool menuOpen = true;

        const float FrameTime = 1f / 60f;

        readonly List<PlayableGraph> _graphs = new List<PlayableGraph>();
        readonly List<AnimationClipPlayable> _playables = new List<AnimationClipPlayable>();
        readonly List<AnimationClipPlayable> _fromPlayables = new List<AnimationClipPlayable>();
        readonly List<AnimationMixerPlayable> _mixers = new List<AnimationMixerPlayable>();
        readonly List<string> _keys = new List<string>();
        readonly Dictionary<string, AnimationClip> _clipsByKey = new Dictionary<string, AnimationClip>();
        bool[] _selected;
        string _current;
        AnimationClip _currentClip;
        double _time;
        float _speed = 1f;
        bool _paused, _loop = true;
        Vector2 _scroll;
        GUIStyle _header, _button, _active, _label, _big;

        // Transition preview: a frozen from-pose faded out over _blendFrames, as FighterAnimator does in fights.
        bool _transition;
        string _fromKey;
        double _fromTime;
        int _blendFrames;
        bool _blendFromTable = true;

        // Clicking a clip with blending on fades out of the pose on screen; timed apart from the clip, which may loop.
        bool _blending = true;
        bool _autoBlend;
        double _autoClock;

        // Demo sequence: one state per sim frame, posed by the fight sampler. It replaces the clip graphs while on.
        sealed class DemoRun
        {
            public Transform Model;
            public Vector3 Home;
            public FighterAnimator Sampler;
            public CharacterTable Table;
            public List<FighterState> States;
        }

        const int DemoWarmUp = 30; // frames replayed before a jump, longer than any blend
        readonly List<DemoRun> _demo = new List<DemoRun>();
        int _demoLength, _demoShown = -1;
        double _demoFrame;
        bool _demoRequested; // started from Update: the menu layout must not change in the middle of a GUI event

        void Awake()
        {
            _selected = new bool[fighters.Length];
            for (int i = 0; i < _selected.Length; i++) _selected[i] = true;
            CollectKeys();
            BuildGraphs();
            if (_keys.Contains(FighterAnimationSet.Keys.Idle)) Play(FighterAnimationSet.Keys.Idle);
        }

        void BuildGraphs()
        {
            foreach (var f in fighters)
            {
                var graph = PlayableGraph.Create($"AnimationViewer_{f.name}");
                graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
                _graphs.Add(graph);
                _playables.Add(default);
                _fromPlayables.Add(default);
                var mixer = AnimationMixerPlayable.Create(graph, 2);
                _mixers.Add(mixer);
                if (f.animator != null)
                {
                    f.animator.applyRootMotion = false;
                    f.animator.runtimeAnimatorController = null;
                    AnimationPlayableOutput.Create(graph, "Pose", f.animator).SetSourcePlayable(mixer);
                }
            }
        }

        void DestroyGraphs()
        {
            foreach (var g in _graphs)
                if (g.IsValid()) g.Destroy();
            _graphs.Clear();
            _playables.Clear();
            _fromPlayables.Clear();
            _mixers.Clear();
        }

        void OnDestroy()
        {
            foreach (var d in _demo) d.Sampler.Dispose();
            DestroyGraphs();
        }

        /// <summary>Every key with a clip in any fighter's set, in the set's order (states first, then moves).</summary>
        void CollectKeys()
        {
            _keys.Clear();
            _clipsByKey.Clear();
            foreach (var f in fighters)
            {
                if (f.animations == null) continue;
                foreach (var e in f.animations.entries)
                {
                    if (e.clip == null || string.IsNullOrEmpty(e.key) || _clipsByKey.ContainsKey(e.key)) continue;
                    _keys.Add(e.key);
                    _clipsByKey[e.key] = e.clip;
                }
            }
        }

        public IReadOnlyList<string> Keys => _keys;
        public string Current => _current;

        /// <summary>Plays the clip stored under the key on every selected fighter, from the start.</summary>
        public void Play(string key)
        {
            if (!_clipsByKey.TryGetValue(key, out var fallback)) return;
            StopDemo();
            if (!_transition)
            {
                _autoBlend = _blending && _current != null;
                if (_autoBlend) HoldFromPose();
            }
            _current = key;
            _currentClip = fallback;
            _loop = fallback.isLooping;
            // Reactions open on their impact key, as in a fight.
            _time = _blending && fighters[0].animations != null && fighters[0].animations.TryGet(key, out var first)
                ? first.startFrame * FrameTime : 0;
            for (int i = 0; i < fighters.Length; i++)
            {
                if (!_selected[i] || fighters[i].animator == null) continue;
                // each fighter plays its own clip for the key when it has one (per-fighter overrides)
                _playables[i] = Rebind(i, _playables[i], ClipFor(i, key, fallback), 1);
            }
            if (_autoBlend || _transition && _blendFromTable) _blendFrames = TableFrames(_fromKey, key);
            Sample();
        }

        AnimationClip ClipFor(int fighter, string key, AnimationClip fallback) =>
            fighters[fighter].animations != null && fighters[fighter].animations.TryGet(key, out var e) ? e.clip : fallback;

        AnimationClipPlayable Rebind(int fighter, AnimationClipPlayable old, AnimationClip clip, int input)
        {
            var graph = _graphs[fighter];
            if (old.IsValid())
            {
                graph.Disconnect(_mixers[fighter], input);
                old.Destroy();
            }
            if (clip == null) return default;
            var playable = AnimationClipPlayable.Create(graph, clip);
            playable.SetApplyFootIK(false);
            graph.Connect(playable, 0, _mixers[fighter], input);
            return playable;
        }

        /// <summary>Freezes the current pose as the from-pose; clips played next blend out of it.</summary>
        public void SetFromHere()
        {
            if (_current == null || _demo.Count > 0) return;
            HoldFromPose();
            _transition = true;
            _autoBlend = false;
            _blendFrames = TableFrames(_fromKey, _current);
            Sample();
        }

        void HoldFromPose()
        {
            _fromKey = _current;
            _fromTime = _time;
            _autoClock = 0;
            var fallback = _clipsByKey[_current];
            for (int i = 0; i < fighters.Length; i++)
            {
                if (!_selected[i] || fighters[i].animator == null) continue;
                _fromPlayables[i] = Rebind(i, _fromPlayables[i], ClipFor(i, _current, fallback), 0);
            }
        }

        public void StopTransition()
        {
            _transition = false;
            _autoBlend = false;
            _fromKey = null;
            for (int i = 0; i < _fromPlayables.Count; i++) _fromPlayables[i] = Rebind(i, _fromPlayables[i], null, 0);
            Sample();
        }

        /// <summary>
        /// Blend-table frames for the pair, using the first fighter's table; into a move with strike markers it is
        /// clamped so the strike is at full weight on its first active frame, as in a fight.
        /// </summary>
        int TableFrames(string from, string to)
        {
            if (from == null || to == null) return 0;
            var set = fighters.Length > 0 ? fighters[0].animations : null;
            var table = set != null && set.blendTable != null ? set.blendTable : AnimationBlendTable.Defaults;
            int frames = table.FramesFor(AnimationBlendTable.CategoryOf(from), from, AnimationBlendTable.CategoryOf(to), to);
            if (set != null && set.TryGet(to, out var e))
            {
                if (e.BlendInOverride >= 0) frames = e.BlendInOverride;
                if (e.HasStrikeMarkers) frames = Mathf.Min(frames, e.strikeStart);
            }
            return frames;
        }

        /// <summary>Weight of the played clip: the transition's frame 1 is the first frame shown after the switch.</summary>
        public float BlendWeight =>
            !_blending ? 1f
            : _transition ? FighterAnimator.BlendWeightAt(CurrentFrame + 1, _blendFrames)
            : _autoBlend ? FighterAnimator.BlendWeightAt((int)(_autoClock / FrameTime + 1e-4) + 1, _blendFrames)
            : 1f;

        /// <summary>On: the look fights use. Off: plain cuts and evenly stretched clips. Switches live.</summary>
        public bool Blending
        {
            get => _blending;
            set
            {
                _blending = value;
                foreach (var d in _demo) d.Sampler.Blending = value;
                if (_demo.Count > 0) ShowDemo(true);
                else Sample();
            }
        }

        public bool DemoPlaying => _demo.Count > 0;

        /// <summary>Runs every selected fighter through <see cref="BlendDemo"/>, looping.</summary>
        public void PlayDemo()
        {
            StopDemo();
            if (_transition) StopTransition();
            DestroyGraphs(); // one graph per Animator at a time
            _demoLength = 0;
            for (int i = 0; i < fighters.Length; i++)
            {
                var f = fighters[i];
                if (!_selected[i] || f.animator == null || f.animations == null || f.character == null) continue;
                var table = f.character.Bake();
                var run = new DemoRun
                {
                    Model = f.animator.transform,
                    Home = f.animator.transform.position,
                    Sampler = new FighterAnimator(f.animator, f.animations) { Blending = _blending },
                    Table = table,
                    States = BlendDemo.Build(table),
                };
                _demo.Add(run);
                _demoLength = Mathf.Max(_demoLength, run.States.Count);
            }
            if (_demo.Count == 0)
            {
                Debug.LogWarning("Animation viewer: no selected fighter has a model, clips and character data for the demo.");
                StopDemo();
                BuildGraphs();
                if (_current != null) Play(_current);
                return;
            }
            // A fighter with faster moves waits in idle, so both start each loop together.
            foreach (var d in _demo)
                for (int frame = d.States[d.States.Count - 1].ActionFrame + 1; d.States.Count < _demoLength; frame++)
                    d.States.Add(new FighterState { Action = (short)ActionId.Stand, ActionFrame = (short)frame, Facing = 1 });
            _demoFrame = 0;
            _demoShown = -1;
            _paused = false;
            ShowDemo(false);
        }

        /// <summary>Ends the demo and gives the fighters back to the clip graphs.</summary>
        void StopDemo()
        {
            if (_demo.Count == 0) return;
            foreach (var d in _demo)
            {
                d.Sampler.Dispose();
                if (d.Model != null) d.Model.position = d.Home;
            }
            _demo.Clear();
            BuildGraphs();
        }

        /// <summary>
        /// Shows the demo's current frame. The sampler remembers the last pose, so frames are played in order; a
        /// jump (scrubbing, stepping back) replays the ones just before it.
        /// </summary>
        void ShowDemo(bool replay)
        {
            int target = Mathf.Clamp((int)(_demoFrame + 1e-4), 0, _demoLength - 1);
            if (!replay && target == _demoShown) return;
            int from = !replay && target > _demoShown && target - _demoShown <= DemoWarmUp
                ? _demoShown + 1 : Mathf.Max(0, target - DemoWarmUp);
            foreach (var d in _demo)
            {
                for (int i = from; i <= target; i++) d.Sampler.Pose(d.States[i], d.Table, RulesConfig.Default);
                d.Model.position = d.Home +
                    (_blending ? FighterView.HitstopShake(d.States[target], FighterView.DefaultHitstopShake) : Vector3.zero);
            }
            _demoShown = target;
        }

        void Update()
        {
            var kb = Keyboard.current;
            if (kb != null)
            {
                if (kb.f2Key.wasPressedThisFrame) menuOpen = !menuOpen;
                if (kb.bKey.wasPressedThisFrame) Blending = !_blending;
                if (kb.pKey.wasPressedThisFrame) PlayDemo();
                if (kb.spaceKey.wasPressedThisFrame) _paused = !_paused;
                if (_paused && kb.rightArrowKey.wasPressedThisFrame) Step(1);
                if (_paused && kb.leftArrowKey.wasPressedThisFrame) Step(-1);
            }
            if (_demoRequested) { _demoRequested = false; PlayDemo(); }
            if (_demo.Count > 0)
            {
                if (!_paused) Advance(Time.deltaTime * _speed);
                ShowDemo(false);
                return;
            }
            if (_currentClip == null) return;
            if (!_paused) Advance(Time.deltaTime * _speed);
            Sample();
        }

        void Step(int frames) => Advance(frames * FrameTime);

        void Advance(double dt)
        {
            if (_demo.Count > 0)
            {
                _demoFrame = (_demoFrame + dt / FrameTime) % _demoLength;
                if (_demoFrame < 0) _demoFrame += _demoLength;
                return;
            }
            double length = _currentClip.length;
            _time += dt;
            _autoClock = System.Math.Max(0, _autoClock + dt);
            if (_loop) _time = length > 0 ? ((_time % length) + length) % length : 0;
            else _time = System.Math.Max(0, System.Math.Min(_time, length));
        }

        void Sample()
        {
            float w = BlendWeight;
            for (int i = 0; i < _graphs.Count; i++)
            {
                if (!_playables[i].IsValid()) continue;
                _playables[i].SetTime(_time);
                bool from = (_transition || _autoBlend) && _fromPlayables[i].IsValid();
                if (from) _fromPlayables[i].SetTime(_fromTime);
                _mixers[i].SetInputWeight(0, from ? 1f - w : 0f);
                _mixers[i].SetInputWeight(1, from ? w : 1f);
                _graphs[i].Evaluate(0f);
                if (fighters[i].animator != null && fighters[i].animator.TryGetComponent(out Outfit.ModularOutfit outfit)) outfit.ShapeFists(fighters[i].animator);
            }
        }

        int CurrentFrame => Mathf.RoundToInt((float)(_time / FrameTime));
        int FrameCount => _currentClip == null ? 0 : Mathf.RoundToInt(_currentClip.length / FrameTime);

        // ------------------------------------------------------------------ menu (IMGUI, like the match HUD)
        void OnGUI()
        {
            EnsureStyles();
            float w = 300f;
            DrawBlendingButtons();
            GUI.Label(new Rect(Screen.width - 420, 10, 410, 24),
                      _demo.Count > 0 ? $"Demo   frame {_demoShown}/{_demoLength - 1}   x{_speed:0.00}{(_paused ? "   paused" : "")}   (F2 menu)" :
                      _current == null ? "F2: animations" : $"{_current}   frame {CurrentFrame}/{FrameCount}   x{_speed:0.00}{(_paused ? "   paused" : "")}   (F2 menu)",
                      _label);
            if (_transition)
                GUI.Label(new Rect(Screen.width - 420, 34, 410, 24),
                          $"{_fromKey} @ {Mathf.RoundToInt((float)(_fromTime / FrameTime))} > {_current}   frame {CurrentFrame + 1}/{_blendFrames}   weight {BlendWeight:0.00}",
                          _label);
            if (!menuOpen) return;

            GUILayout.BeginArea(new Rect(10, 10, w, Screen.height - 20), GUI.skin.box);
            GUILayout.Label("Animations (F2)", _header);

            GUILayout.BeginHorizontal();
            for (int i = 0; i < fighters.Length; i++)
            {
                bool on = GUILayout.Toggle(_selected[i], fighters[i].name, GUILayout.Width(90));
                if (on != _selected[i])
                {
                    _selected[i] = on;
                    if (_current != null) Play(_current);
                }
            }
            GUILayout.EndHorizontal();

            GUILayout.BeginHorizontal();
            GUILayout.Label($"Speed x{_speed:0.00}", GUILayout.Width(90));
            _speed = GUILayout.HorizontalSlider(_speed, 0.05f, 2f);
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("0.25x")) _speed = 0.25f;
            if (GUILayout.Button("0.5x")) _speed = 0.5f;
            if (GUILayout.Button("1x")) _speed = 1f;
            GUILayout.EndHorizontal();

            GUILayout.BeginHorizontal();
            if (GUILayout.Button(_paused ? "Play" : "Pause")) _paused = !_paused;
            if (GUILayout.Button("< Frame")) { _paused = true; Step(-1); }
            if (GUILayout.Button("Frame >")) { _paused = true; Step(1); }
            if (GUILayout.Button("Restart") && _current != null) Play(_current);
            GUILayout.EndHorizontal();
            if (_demo.Count > 0)
            {
                int at = Mathf.RoundToInt(GUILayout.HorizontalSlider(_demoShown, 0, _demoLength - 1));
                if (at != _demoShown) { _paused = true; _demoFrame = at; }
                GUILayout.Label("Click a clip below to leave the demo.");
            }
            _loop = GUILayout.Toggle(_loop, "Loop");

            GUILayout.Label(_transition ? $"Transition from {_fromKey} (frame {Mathf.RoundToInt((float)(_fromTime / FrameTime))})" : "Transition: off");
            GUILayout.BeginHorizontal();
            if (_demo.Count == 0 && GUILayout.Button("From = this frame")) { SetFromHere(); _time = 0; _paused = true; Sample(); }
            if (_transition && GUILayout.Button("Off")) StopTransition();
            GUILayout.EndHorizontal();
            if (_transition)
            {
                GUILayout.BeginHorizontal();
                GUILayout.Label($"Blend {_blendFrames}f", GUILayout.Width(70));
                int n = Mathf.RoundToInt(GUILayout.HorizontalSlider(_blendFrames, 0, 12));
                if (n != _blendFrames) { _blendFrames = n; _blendFromTable = false; }
                if (GUILayout.Button("Table", GUILayout.Width(60))) { _blendFromTable = true; _blendFrames = TableFrames(_fromKey, _current); }
                GUILayout.EndHorizontal();
                GUILayout.Label($"Weight on frame {CurrentFrame + 1}: {BlendWeight:0.00}");
            }

            if (_currentClip != null && _demo.Count == 0)
            {
                float t = GUILayout.HorizontalSlider(CurrentFrame, 0, FrameCount);
                if (Mathf.RoundToInt(t) != CurrentFrame) { _paused = true; _time = Mathf.RoundToInt(t) * FrameTime; }
            }

            _scroll = GUILayout.BeginScrollView(_scroll);
            foreach (var key in _keys)
            {
                var clip = _clipsByKey[key];
                string text = $"{key}   ({Mathf.RoundToInt(clip.length / FrameTime)}f{(clip.isLooping ? ", loop" : "")})";
                if (GUILayout.Button(text, key == _current ? _active : _button)) Play(key);
            }
            if (_keys.Count == 0) GUILayout.Label("No clips assigned in the animation sets.");
            GUILayout.EndScrollView();
            GUILayout.EndArea();
        }

        /// <summary>Always on screen, menu open or not, so the two looks can be compared while watching.</summary>
        void DrawBlendingButtons()
        {
            var old = GUI.backgroundColor;
            GUI.backgroundColor = _blending ? new Color(0.3f, 0.9f, 0.4f) : new Color(0.95f, 0.4f, 0.35f);
            float x = Screen.width - 270;
            if (GUI.Button(new Rect(x, 64, 260, 44), _blending ? "Blending: ON (new)   [B]" : "Blending: OFF (old)   [B]", _big))
                Blending = !_blending;
            GUI.backgroundColor = old;
            if (GUI.Button(new Rect(x, 112, 260, 32), _demo.Count > 0 ? "Restart demo sequence   [P]" : "Play demo sequence   [P]"))
                _demoRequested = true;
            for (int i = 0; i < _demo.Count; i++)
            {
                var s = _demo[i].Sampler;
                string fade = s.FromKey != null ? $"{s.FromKey} > {s.CurrentKey}   {s.BlendWeight:P0}" : s.CurrentKey;
                GUI.Label(new Rect(Screen.width - 420, 150 + i * 22, 410, 24), $"{_demo[i].Table.Name}: {fade}", _label);
            }
        }

        void EnsureStyles()
        {
            if (_header != null) return;
            _header = new GUIStyle(GUI.skin.label) { fontSize = 18, fontStyle = FontStyle.Bold };
            _label = new GUIStyle(GUI.skin.label) { fontSize = 14, alignment = TextAnchor.UpperRight };
            _big = new GUIStyle(GUI.skin.button) { fontSize = 16, fontStyle = FontStyle.Bold };
            _button = new GUIStyle(GUI.skin.button) { alignment = TextAnchor.MiddleLeft, fontSize = 13 };
            _active = new GUIStyle(_button) { fontStyle = FontStyle.Bold };
            _active.normal.textColor = _active.hover.textColor = new Color(1f, 0.8f, 0.2f);
        }
    }
}
