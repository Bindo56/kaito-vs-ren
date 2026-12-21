using System.Collections.Generic;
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
    /// </summary>
    public sealed class AnimationViewer : MonoBehaviour
    {
        [System.Serializable]
        public struct Fighter
        {
            public string name;
            public Animator animator;
            public FighterAnimationSet animations;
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
        GUIStyle _header, _button, _active, _label;

        // Transition preview: a frozen from-pose faded out over _blendFrames, as FighterAnimator does in fights.
        bool _transition;
        string _fromKey;
        double _fromTime;
        int _blendFrames;
        bool _blendFromTable = true;

        void Awake()
        {
            _selected = new bool[fighters.Length];
            for (int i = 0; i < _selected.Length; i++) _selected[i] = true;
            CollectKeys();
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
            if (_keys.Contains(FighterAnimationSet.Keys.Idle)) Play(FighterAnimationSet.Keys.Idle);
        }

        void OnDestroy()
        {
            foreach (var g in _graphs)
                if (g.IsValid()) g.Destroy();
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
            _current = key;
            _currentClip = fallback;
            _loop = fallback.isLooping;
            _time = 0;
            for (int i = 0; i < fighters.Length; i++)
            {
                if (!_selected[i] || fighters[i].animator == null) continue;
                // each fighter plays its own clip for the key when it has one (per-fighter overrides)
                _playables[i] = Rebind(i, _playables[i], ClipFor(i, key, fallback), 1);
            }
            if (_transition && _blendFromTable) _blendFrames = TableFrames(_fromKey, key);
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
            if (_current == null) return;
            _fromKey = _current;
            _fromTime = _time;
            _transition = true;
            var fallback = _clipsByKey[_current];
            for (int i = 0; i < fighters.Length; i++)
            {
                if (!_selected[i] || fighters[i].animator == null) continue;
                _fromPlayables[i] = Rebind(i, _fromPlayables[i], ClipFor(i, _current, fallback), 0);
            }
            _blendFrames = TableFrames(_fromKey, _current);
            Sample();
        }

        public void StopTransition()
        {
            _transition = false;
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
        public float BlendWeight => _transition ? FighterAnimator.BlendWeightAt(CurrentFrame + 1, _blendFrames) : 1f;

        void Update()
        {
            var kb = Keyboard.current;
            if (kb != null)
            {
                if (kb.f2Key.wasPressedThisFrame) menuOpen = !menuOpen;
                if (kb.spaceKey.wasPressedThisFrame) _paused = !_paused;
                if (_paused && kb.rightArrowKey.wasPressedThisFrame) Step(1);
                if (_paused && kb.leftArrowKey.wasPressedThisFrame) Step(-1);
            }
            if (_currentClip == null) return;
            if (!_paused) Advance(Time.deltaTime * _speed);
            Sample();
        }

        void Step(int frames) => Advance(frames * FrameTime);

        void Advance(double dt)
        {
            double length = _currentClip.length;
            _time += dt;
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
                bool from = _transition && _fromPlayables[i].IsValid();
                if (from) _fromPlayables[i].SetTime(_fromTime);
                _mixers[i].SetInputWeight(0, from ? 1f - w : 0f);
                _mixers[i].SetInputWeight(1, from ? w : 1f);
                _graphs[i].Evaluate(0f);
            }
        }

        int CurrentFrame => Mathf.RoundToInt((float)(_time / FrameTime));
        int FrameCount => _currentClip == null ? 0 : Mathf.RoundToInt(_currentClip.length / FrameTime);

        // ------------------------------------------------------------------ menu (IMGUI, like the match HUD)
        void OnGUI()
        {
            EnsureStyles();
            float w = 300f;
            GUI.Label(new Rect(Screen.width - 420, 10, 410, 24),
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
            _loop = GUILayout.Toggle(_loop, "Loop");

            GUILayout.Label(_transition ? $"Transition from {_fromKey} (frame {Mathf.RoundToInt((float)(_fromTime / FrameTime))})" : "Transition: off");
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("From = this frame")) { SetFromHere(); _time = 0; _paused = true; Sample(); }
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

            if (_currentClip != null)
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

        void EnsureStyles()
        {
            if (_header != null) return;
            _header = new GUIStyle(GUI.skin.label) { fontSize = 18, fontStyle = FontStyle.Bold };
            _label = new GUIStyle(GUI.skin.label) { fontSize = 14, alignment = TextAnchor.UpperRight };
            _button = new GUIStyle(GUI.skin.button) { alignment = TextAnchor.MiddleLeft, fontSize = 13 };
            _active = new GUIStyle(_button) { fontStyle = FontStyle.Bold };
            _active.normal.textColor = _active.hover.textColor = new Color(1f, 0.8f, 0.2f);
        }
    }
}
