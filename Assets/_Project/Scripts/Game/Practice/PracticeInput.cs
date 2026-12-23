using System;
using System.Collections.Generic;
using ConceptHaus.Fighting.AI;
using ConceptHaus.Fighting.Sim;
using UnityEngine.InputSystem;

namespace ConceptHaus.Fighting.Game
{
    /// <summary>
    /// The player's side in the practice scene: keyboard and pad together, whichever is touched. Remembers the
    /// last inputs for the display, and can hand the controls to a script that shows a combo.
    /// </summary>
    public sealed class PracticeInput : IInputSource, IDisposable
    {
        public struct Entry
        {
            public InputFrame Input;
            public int Frames;
        }

        const int Remembered = 16;

        readonly MatchRunner _runner;
        readonly DeviceInputSource _keyboard, _pad;
        readonly InputScript _script = new InputScript();
        readonly List<Entry> _history = new List<Entry>();
        ComboRoute _demo;
        int _demoDelay, _demoTail;
        uint _rng = 1;

        /// <summary>Newest last.</summary>
        public IReadOnlyList<Entry> History => _history;
        /// <summary>The pad was touched more recently than the keyboard.</summary>
        public bool OnPad { get; private set; }
        /// <summary>A combo is being shown; the player's own inputs are ignored until it ends.</summary>
        public bool Demo => _demo != null;

        public PracticeInput(MatchRunner runner, InputActionAsset controls)
        {
            _runner = runner;
            _keyboard = new DeviceInputSource(controls, "KeyboardP1");
            _pad = new DeviceInputSource(controls, "Gamepad");
        }

        /// <summary>Plays a route after the fighters have stood still for a moment.</summary>
        public void Show(ComboRoute route, int delayFrames = 40)
        {
            _demo = route;
            _demoDelay = delayFrames;
            _demoTail = 50;
        }

        public void StopDemo()
        {
            _demo = null;
            _script.Clear();
        }

        public InputFrame Sample()
        {
            var keys = _keyboard.Sample();
            var pad = _pad.Sample();
            if (pad.Bits != 0) OnPad = true;
            else if (keys.Bits != 0) OnPad = false;
            var now = Demo ? NextOfDemo() : InputFrame.Clean((InputBits)(keys.Bits | pad.Bits));
            Remember(now);
            return now;
        }

        InputFrame NextOfDemo()
        {
            if (_demoDelay > 0)
            {
                if (--_demoDelay == 0) _script.Begin(_demo.Steps, _demo.Steps.Length, 0);
                return InputFrame.Neutral;
            }
            ref readonly var s = ref _runner.State;
            if (_script.Active) return _script.Next(s.P1, s.P2, _runner.Data.P1, _runner.Rules.Config, ref _rng, 0);
            if (s.P1.ActionId.IsNeutral() && --_demoTail <= 0) _demo = null;
            return InputFrame.Neutral;
        }

        void Remember(InputFrame now)
        {
            int last = _history.Count - 1;
            if (last >= 0 && _history[last].Input.Equals(now))
            {
                var e = _history[last];
                if (e.Frames < 99) e.Frames++;
                _history[last] = e;
                return;
            }
            if (_history.Count == Remembered) _history.RemoveAt(0);
            _history.Add(new Entry { Input = now, Frames = 1 });
        }

        public void Dispose()
        {
            _keyboard.Dispose();
            _pad.Dispose();
        }
    }
}
