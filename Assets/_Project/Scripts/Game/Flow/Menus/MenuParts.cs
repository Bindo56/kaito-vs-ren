using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace ConceptHaus.Fighting.Game
{
    /// <summary>Leans a picture or bar over: each unit of height moves it sideways by the slope.</summary>
    [RequireComponent(typeof(Graphic))]
    public sealed class Slant : BaseMeshEffect
    {
        [SerializeField] float slope = 0.1f;

        public static void Add(Graphic graphic, float slope)
        {
            if (slope != 0f) graphic.gameObject.AddComponent<Slant>().slope = slope;
        }

        public override void ModifyMesh(VertexHelper mesh)
        {
            if (!IsActive()) return;
            float middle = graphic.rectTransform.rect.center.y;
            var corner = default(UIVertex);
            for (int i = 0; i < mesh.currentVertCount; i++)
            {
                mesh.PopulateUIVertex(ref corner, i);
                corner.position.x += (corner.position.y - middle) * slope;
                mesh.SetUIVertex(corner, i);
            }
        }
    }

    /// <summary>Keeps a 1920 x 1080 layout whole and centred on any shape of screen.</summary>
    public sealed class FitFrame : MonoBehaviour
    {
        void OnEnable() => Fit();
        void LateUpdate() => Fit();

        void Fit()
        {
            var room = ((RectTransform)transform.parent).rect.size;
            if (room.x > 0f && room.y > 0f) transform.localScale = Vector3.one * Mathf.Min(room.x / 1920f, room.y / 1080f);
        }
    }

    /// <summary>Brings a piece of a menu in: from one side, or down from a larger size like a stamp.</summary>
    public sealed class Entrance : MonoBehaviour
    {
        Vector2 _home, _from;
        float _size = 1f, _wait, _seconds, _time;
        Vector3 _scale;

        public static void Slide(Component piece, Vector2 from, float wait = 0f, float seconds = 0.35f) => Add(piece, from, 1f, wait, seconds);
        public static void Stamp(Component piece, float wait = 0f, float seconds = 0.18f) => Add(piece, Vector2.zero, 1.9f, wait, seconds);

        static void Add(Component piece, Vector2 from, float size, float wait, float seconds)
        {
            // a second entrance starts from where the first one was going
            if (!piece.TryGetComponent(out Entrance e))
            {
                e = piece.gameObject.AddComponent<Entrance>();
                e._home = ((RectTransform)piece.transform).anchoredPosition;
                e._scale = piece.transform.localScale;
            }
            e._from = from;
            e._size = size;
            e._wait = wait;
            e._seconds = seconds;
            e._time = 0f;
            e.enabled = true;
            e.Show();
        }

        void Update()
        {
            _time += Mathf.Min(Time.unscaledDeltaTime, 0.05f); // a slow first frame must not skip it
            Show();
            if (_time >= _wait + _seconds) enabled = false;
        }

        void Show()
        {
            float left = 1f - Mathf.Clamp01((_time - _wait) / _seconds);
            left *= left * left;
            ((RectTransform)transform).anchoredPosition = _home + _from * left;
            // a stamp is not there at all until it falls
            transform.localScale = _size != 1f && _time < _wait ? Vector3.zero : _scale * Mathf.Lerp(1f, _size, left);
        }
    }

    /// <summary>One cursor for mouse, keys and pad: pointing at a button selects it.</summary>
    public sealed class SelectOnHover : MonoBehaviour, IPointerEnterHandler
    {
        public void OnPointerEnter(PointerEventData eventData)
        {
            if (TryGetComponent(out Selectable s) && s.IsInteractable() && EventSystem.current != null) EventSystem.current.SetSelectedGameObject(gameObject);
        }
    }

    /// <summary>Calls back when the cursor comes and goes.</summary>
    public sealed class SelectionWatch : MonoBehaviour, ISelectHandler, IDeselectHandler
    {
        public System.Action<bool> Changed;
        public void OnSelect(BaseEventData eventData) => Changed?.Invoke(true);
        public void OnDeselect(BaseEventData eventData) => Changed?.Invoke(false);
    }
}
