using System;
using ConceptHaus.Fighting.Sim;
using UnityEngine;
using UnityEngine.InputSystem;
using Object = UnityEngine.Object;

namespace ConceptHaus.Fighting.Game
{
    /// <summary>
    /// Reads one player's keyboard or gamepad through the Input System. Each player gets a private copy of
    /// the actions masked to its control scheme, so two players can share one keyboard. Shortcut buttons
    /// (Parry, Drive Impact, Throw) expand into their two attack buttons here, and SOCD cleaning is applied,
    /// so the sim only ever sees directions and the six attack buttons.
    /// </summary>
    public sealed class DeviceInputSource : IInputSource, IDisposable
    {
        const float StickThreshold = 0.5f;

        readonly InputActionAsset _actions;
        readonly InputAction _move, _lp, _mp, _hp, _lk, _mk, _hk, _parry, _driveImpact, _throw, _start;

        public string ControlScheme { get; }

        /// <param name="template">The FighterControls asset; it is cloned, never modified.</param>
        /// <param name="controlScheme">KeyboardP1, KeyboardP2 or Gamepad.</param>
        /// <param name="device">Optional device to pair (e.g. a specific gamepad for player 2).</param>
        public DeviceInputSource(InputActionAsset template, string controlScheme, InputDevice device = null)
        {
            if (template == null) throw new ArgumentNullException(nameof(template));
            ControlScheme = controlScheme;
            _actions = Object.Instantiate(template);
            _actions.bindingMask = InputBinding.MaskByGroup(controlScheme);
            if (device != null) _actions.devices = new[] { device };

            _move = Find("Move");
            _lp = Find("LP"); _mp = Find("MP"); _hp = Find("HP");
            _lk = Find("LK"); _mk = Find("MK"); _hk = Find("HK");
            _parry = Find("Parry"); _driveImpact = Find("DriveImpact"); _throw = Find("Throw");
            _start = Find("Start");
            _actions.Enable();
        }

        InputAction Find(string name) => _actions.FindAction("Fighter/" + name, throwIfNotFound: true);

        public InputFrame Sample()
        {
            var bits = InputBits.None;

            Vector2 stick = _move.ReadValue<Vector2>();
            if (stick.x > StickThreshold) bits |= InputBits.Right;
            if (stick.x < -StickThreshold) bits |= InputBits.Left;
            if (stick.y > StickThreshold) bits |= InputBits.Up;
            if (stick.y < -StickThreshold) bits |= InputBits.Down;

            if (_lp.IsPressed()) bits |= InputBits.LP;
            if (_mp.IsPressed()) bits |= InputBits.MP;
            if (_hp.IsPressed()) bits |= InputBits.HP;
            if (_lk.IsPressed()) bits |= InputBits.LK;
            if (_mk.IsPressed()) bits |= InputBits.MK;
            if (_hk.IsPressed()) bits |= InputBits.HK;
            if (_parry.IsPressed()) bits |= InputBits.MP | InputBits.MK;
            if (_driveImpact.IsPressed()) bits |= InputBits.HP | InputBits.HK;
            if (_throw.IsPressed()) bits |= InputBits.LP | InputBits.LK;
            if (_start.IsPressed()) bits |= InputBits.Start;

            return InputFrame.Clean(bits);
        }

        public void Dispose()
        {
            if (_actions == null) return;
            _actions.Disable();
            Object.Destroy(_actions);
        }
    }
}
