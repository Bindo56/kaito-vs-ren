using System;
using ConceptHaus.Fighting.Sim;
using UnityEngine.InputSystem;

namespace ConceptHaus.Fighting.Game
{
    /// <summary>For the only player at a machine: the keyboard and any connected controller, whichever is touched.</summary>
    public sealed class KeyboardOrPadInput : IInputSource, IDisposable
    {
        readonly DeviceInputSource _keyboard, _pad;

        public KeyboardOrPadInput(InputActionAsset controls, string keyboardScheme)
        {
            _keyboard = new DeviceInputSource(controls, keyboardScheme);
            _pad = new DeviceInputSource(controls, "Gamepad");
        }

        public InputFrame Sample() => InputFrame.Clean((InputBits)(_keyboard.Sample().Bits | _pad.Sample().Bits));

        public void Dispose()
        {
            _keyboard.Dispose();
            _pad.Dispose();
        }
    }
}
