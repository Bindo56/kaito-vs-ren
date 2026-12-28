using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace ConceptHaus.Fighting.View
{
    /// <summary>
    /// The split picture at the end of the second entrance: a second camera takes the other fighter, and its picture is laid over
    /// one side of the first one, up to a slanted line that brush strokes are painted along (the effect Intro_Split).
    /// Runs after the tails and cords have moved, so that both halves show the same moment.
    /// </summary>
    [DefaultExecutionOrder(1100)]
    public sealed class IntroSplit : MonoBehaviour
    {
        /// <summary>Metres before the camera at which the picture and the strokes hang: nearer than any hair, behind the lettering.</summary>
        public const float Depth = 1.3f;
        static readonly int Picture = Shader.PropertyToID("_MainTex");

        Camera _eye, _other;
        RenderTexture _picture;
        Transform _panel;
        MaterialPropertyBlock _block;
        bool _mirrored;

        public bool Shown => _panel != null;

        /// <summary>Call every frame of the shot, with the camera of the half that is laid over the picture.</summary>
        public void Show(Camera eye, Transform panel, Vector3 position, Quaternion rotation, float lens, Color back, bool mirrored)
        {
            _eye = eye;
            _panel = panel;
            _mirrored = mirrored;
            SetUp(eye, position, rotation, lens, back);
        }

        /// <summary>Takes one picture that nobody sees, from where the camera is: the first one takes half a second, and the split must not wait for it.</summary>
        public void WarmUp(Camera eye, Color back)
        {
            SetUp(eye, eye.transform.position, eye.transform.rotation, eye.fieldOfView, back);
            _other.Render();
            Free();
        }

        void SetUp(Camera eye, Vector3 position, Quaternion rotation, float lens, Color back)
        {
            if (_other == null)
            {
                _other = new GameObject("Intro Split Camera").AddComponent<Camera>();
                _other.transform.SetParent(transform, false);
            }
            _other.CopyFrom(eye);
            _other.enabled = false; // drawn by hand below
            _other.clearFlags = CameraClearFlags.SolidColor;
            _other.backgroundColor = back;
            _other.fieldOfView = lens;
            _other.GetUniversalAdditionalCameraData().renderPostProcessing = false;
            _other.transform.SetPositionAndRotation(position, rotation);
            int w = Mathf.Max(16, eye.pixelWidth), h = Mathf.Max(16, eye.pixelHeight);
            if (_picture == null || _picture.width != w || _picture.height != h)
            {
                Free();
                _picture = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4, name = "Intro Split" };
            }
            _other.targetTexture = _picture;
            _other.aspect = eye.aspect;
        }

        void LateUpdate() => Draw();

        /// <summary>Takes the second picture and hangs it before the camera.</summary>
        public void Draw()
        {
            if (!Shown || _eye == null) return;
            _other.Render(); // stands so far away that the panel is not in it
            var view = _eye.transform;
            float tall = 2f * Depth * Mathf.Tan(_eye.fieldOfView * 0.5f * Mathf.Deg2Rad);
            _panel.SetPositionAndRotation(view.position + view.forward * Depth, view.rotation);
            _panel.localScale = new Vector3(_mirrored ? -tall : tall, tall, tall);
            _block ??= new MaterialPropertyBlock();
            _block.SetTexture(Picture, _picture);
            foreach (var part in _panel.GetComponentsInChildren<MeshRenderer>(true))
                if (part.name == "Picture") part.SetPropertyBlock(_block);
        }

        public void Clear()
        {
            _panel = null;
            Free();
        }

        void Free()
        {
            if (_picture == null) return;
            if (_other != null) _other.targetTexture = null;
            _picture.Release();
            if (Application.isPlaying) Destroy(_picture); else DestroyImmediate(_picture);
            _picture = null;
        }

        void OnDestroy() => Free();
    }
}
