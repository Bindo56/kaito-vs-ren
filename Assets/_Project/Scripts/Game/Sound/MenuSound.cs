using ConceptHaus.Fighting.View.Sound;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace ConceptHaus.Fighting.Game
{
    /// <summary>The sounds of the menus. Every painted button has one of these, so a new screen is heard without doing anything for it.</summary>
    public sealed class MenuSound : MonoBehaviour, ISelectHandler
    {
        static bool _quiet;

        /// <summary>The sound of pressing it.</summary>
        public string Pressed = "Select";

        public static void Play(string id, float volume = 1f, float pan = 0f, float pitch = 1f)
        {
            var sound = GameSound.Play(SoundArea.Menu, id, volume, pan);
            if (pitch != 1f) sound.SetPitch(pitch);
        }

        /// <summary>Puts the cursor somewhere without a sound: the screen did it, not the player.</summary>
        public static void SelectQuietly(GameObject target)
        {
            _quiet = true;
            EventSystem.current.SetSelectedGameObject(null);
            EventSystem.current.SetSelectedGameObject(target);
            _quiet = false;
        }

        public static void AddTo(Button button)
        {
            var own = button.gameObject.AddComponent<MenuSound>();
            button.onClick.AddListener(() => Play(own.Pressed));
        }

        public void OnSelect(BaseEventData eventData)
        {
            if (!_quiet) Play("Move");
        }
    }
}
