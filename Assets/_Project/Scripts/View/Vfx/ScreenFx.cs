using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace ConceptHaus.Fighting.View.Vfx
{
    /// <summary>
    /// Full-screen cinematic effects that game code triggers: the round-start greyscale ink wipe, the super
    /// backdrop (dim, vignette and character speed lines), the KO flash and drain, and white flashes.
    /// Only the look lives here: cameras, freezes and slow motion stay with whoever calls these.
    /// Runs on the game clock: hit-stop and super freeze only stop the sim, so it keeps playing through them.
    /// The super's dim and speed lines are drawn by the camera, after the fight and before the HUD, and leave out what is
    /// marked in the stencil buffer: the painted text, so that a super's name stays bright. Ink and flashes are uGUI images
    /// on overlay canvases: ink sits under the fight HUD (sort order 5), full-screen flashes above every menu.
    /// Saturation and vignette go through a runtime URP Volume.
    /// </summary>
    public sealed class ScreenFx : MonoBehaviour
    {
        public enum Backdrop { Kaito, Ren }

        static ScreenFx _instance;

        /// <summary>Canvas sort orders: under the fight HUD (5) for backdrops, above menus (10) for flashes.</summary>
        public const int BackdropSortOrder = 1;
        public const int FlashSortOrder = 20;

        RawImage _dimImage, _linesImage, _inkImage, _flashImage;

        /// <summary>The mark that the painted text leaves in the stencil buffer (VfxPaintLetters, VfxPaint).</summary>
        const int TextMark = 64;
        Canvas _behind;
        Material _inkWipe, _speedLines, _solid, _dimMaterial;
        Texture _inkTex, _linesTex;
        Volume _volume;
        ColorAdjustments _color;
        Vignette _vignette;

        // timelines (seconds; start < 0 = idle)
        float _wipeStart = -1f, _wipeLength;
        float _superStart = -1f, _superLength;
        Backdrop _superWho;
        float _koStart = -1f, _koLength;
        float _flashStart = -1f, _flashLength;
        Color _flashColor;
        float? _clock;

        // evaluated each frame
        float _sat, _vig, _dim, _ink, _lines, _flash;
        Color _vigColor = Color.black, _linesColor;

        /// <summary>The scene's ScreenFx, created on first use from the library's screen materials.</summary>
        public static ScreenFx Ensure(VfxLibrary library)
        {
            if (_instance != null) return _instance;
            var go = new GameObject("ScreenFx");
            _instance = go.AddComponent<ScreenFx>();
            _instance.Init(library);
            return _instance;
        }

        public void Init(VfxLibrary library)
        {
            if (library != null)
            {
                if (library.ScreenInkWipe != null) _inkWipe = new Material(library.ScreenInkWipe);
                if (library.ScreenSpeedLines != null) _speedLines = new Material(library.ScreenSpeedLines);
            }
            _solid = new Material(Shader.Find("Hidden/Internal-Colored")) { hideFlags = HideFlags.HideAndDontSave };
            _solid.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            _solid.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
            _solid.SetInt("_Cull", (int)CullMode.Off);
            _solid.SetInt("_ZWrite", 0);
            _solid.SetInt("_ZTest", (int)CompareFunction.Always);
            _inkTex = _inkWipe != null ? _inkWipe.mainTexture : null;
            _linesTex = _speedLines != null ? _speedLines.mainTexture : null;

            _volume = gameObject.AddComponent<Volume>();
            _volume.isGlobal = true;
            _volume.priority = 100f;
            _volume.weight = 0f;
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            _color = profile.Add<ColorAdjustments>(true);
            _vignette = profile.Add<Vignette>(true);
            _vignette.smoothness.Override(0.6f);
            _volume.sharedProfile = profile;

            var back = MakeCanvas("ScreenFx Backdrop", BackdropSortOrder);
            _dimMaterial = new Material(Shader.Find("UI/Default")) { hideFlags = HideFlags.HideAndDontSave };
            LeaveTextOut(_dimMaterial);
            if (_speedLines != null) LeaveTextOut(_speedLines);
            var behind = MakeCanvas("ScreenFx Super", BackdropSortOrder);
            _behind = behind.GetComponent<Canvas>();
            _behind.renderMode = RenderMode.ScreenSpaceCamera;
            _behind.planeDistance = 0.15f;
            _dimImage = MakeImage(behind, "Dim", null, _dimMaterial);
            _linesImage = MakeImage(behind, "SpeedLines", _linesTex, _speedLines);
            _inkImage = MakeImage(back, "InkWipe", _inkTex, _inkWipe);
            _flashImage = MakeImage(MakeCanvas("ScreenFx Flash", FlashSortOrder), "Flash", null, null);
            Evaluate();
        }

        static void LeaveTextOut(Material m)
        {
            m.SetFloat("_Stencil", TextMark);
            m.SetFloat("_StencilComp", (float)CompareFunction.NotEqual);
            m.SetFloat("_StencilReadMask", TextMark);
        }

        Transform MakeCanvas(string name, int order)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(transform, false);
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = order;
            return go.transform;
        }

        static RawImage MakeImage(Transform canvas, string name, Texture tex, Material mat)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(canvas, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            var img = go.AddComponent<RawImage>();
            img.raycastTarget = false;
            if (tex != null) img.texture = tex;
            if (mat != null) img.material = mat;
            img.enabled = false;
            return img;
        }

        // ------------------------------------------------------------------ triggers

        /// <summary>Round start: the scene drops to black and white, a purple ink brush sweeps across, colour returns behind it.</summary>
        public void RoundStartWipe(float seconds = 0.9f) { _wipeStart = Now; _wipeLength = seconds; }

        /// <summary>Super / Critical Art backdrop: dim, vignette, and speed lines in the character's colour.</summary>
        public void SuperBackdrop(Backdrop who, float seconds = 0.6f) { _superStart = Now; _superLength = seconds; _superWho = who; }

        /// <summary>KO: white flash, then a colour drain with a heavy vignette that eases back.</summary>
        public void KoFlash(float seconds = 1.6f) { _koStart = Now; _koLength = seconds; }

        /// <summary>A plain full-screen flash that fades out (white-out into the intro, hit flashes).</summary>
        public void Flash(Color color, float seconds = 0.25f) { _flashStart = Now; _flashLength = seconds; _flashColor = color; }

        public void StopAll() { _wipeStart = _superStart = _koStart = _flashStart = -1f; }

        /// <summary>Editor previews: evaluate at a fixed clock instead of game time.</summary>
        public void SetClock(float? seconds) { _clock = seconds; Evaluate(); }

        float Now => _clock ?? Time.time;

        // ------------------------------------------------------------------ evaluation

        void LateUpdate() => Evaluate();

        void Evaluate()
        {
            _sat = 0f; _vig = 0f; _dim = 0f; _ink = -1f; _lines = 0f; _flash = 0f;
            _vigColor = Color.black;

            if (Active(_wipeStart, _wipeLength, out float w))
            {
                // grey hold, then the brush sweeps and colour comes back behind it
                _ink = Mathf.Lerp(-0.1f, 1.5f, Mathf.InverseLerp(0.12f, 0.95f, w));
                _sat = Mathf.Max(_sat, 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.3f, 0.9f, w)));
            }
            if (Active(_superStart, _superLength, out float s))
            {
                float env = Envelope(s * _superLength, _superLength, 0.06f, 0.2f);
                _dim = Mathf.Max(_dim, 0.6f * env);
                _vig = Mathf.Max(_vig, 0.45f * env);
                _sat = Mathf.Max(_sat, 0.35f * env);
                _lines = env;
                _linesColor = _superWho == Backdrop.Ren ? new Color(1f, 0.82f, 0.15f, 0.9f) : new Color(0.45f, 0.7f, 1f, 0.8f);
                _vigColor = _superWho == Backdrop.Ren ? new Color(0.25f, 0.05f, 0f) : new Color(0.05f, 0.02f, 0.2f);
            }
            if (Active(_koStart, _koLength, out float k))
            {
                float t = k * _koLength;
                _flash = Mathf.Max(_flash, Mathf.Clamp01(1f - t / 0.18f) * 0.85f);
                if (_flash > 0f) _flashColor = Color.white;
                float drain = Envelope(t, _koLength, 0.1f, 0.6f);
                _sat = Mathf.Max(_sat, 0.75f * drain);
                _vig = Mathf.Max(_vig, 0.3f * drain);
            }
            if (Active(_flashStart, _flashLength, out float f))
                _flash = Mathf.Max(_flash, 1f - f);

            if (_volume != null)
            {
                bool on = _sat > 0.001f || _vig > 0.001f;
                _volume.weight = on ? 1f : 0f;
                _color.saturation.Override(-100f * _sat);
                _vignette.intensity.Override(_vig);
                _vignette.color.Override(_vigColor);
            }
            UpdateImages();
        }

        bool Active(float start, float length, out float t)
        {
            t = 0f;
            if (start < 0f || length <= 0f) return false;
            t = (Now - start) / length;
            return t >= 0f && t <= 1f;
        }

        static float Envelope(float t, float length, float fadeIn, float fadeOut)
            => Mathf.Clamp01(t / fadeIn) * Mathf.Clamp01((length - t) / fadeOut);

        // ------------------------------------------------------------------ drawing

        /// <summary>Pushes the evaluated layers onto the canvas images.</summary>
        void UpdateImages()
        {
            if (_dimImage == null) return;
            if (_behind.worldCamera == null) _behind.worldCamera = FindFirstObjectByType<FightCamera>() is FightCamera fight ? fight.GetComponent<Camera>() : Camera.main;
            _dimImage.enabled = _dim > 0.001f;
            if (_dimImage.enabled) _dimImage.color = new Color(0f, 0f, 0f, _dim);

            _linesImage.enabled = _lines > 0.001f && _speedLines != null && _linesTex != null;
            if (_linesImage.enabled)
            {
                var c = _linesColor;
                c.a *= _lines;
                _speedLines.SetColor("_Color", c);
                _speedLines.SetFloat("_Aspect", Screen.width / Mathf.Max(1f, Screen.height));
                _speedLines.SetFloat("_Frame", Mathf.Floor(Now * 12f));
            }

            _inkImage.enabled = _ink > -1f && _inkWipe != null && _inkTex != null;
            if (_inkImage.enabled) _inkWipe.SetFloat("_Progress", _ink);

            _flashImage.enabled = _flash > 0.001f;
            if (_flashImage.enabled) _flashImage.color = new Color(_flashColor.r, _flashColor.g, _flashColor.b, _flash * _flashColor.a);
        }

        /// <summary>Draws the overlay layers into the current render target (editor previews; at runtime the canvases draw them).</summary>
        public void Draw(Rect screen)
        {
            if (_dim > 0.001f) Solid(screen, new Color(0f, 0f, 0f, _dim));
            if (_lines > 0.001f && _speedLines != null && _linesTex != null)
            {
                var c = _linesColor;
                c.a *= _lines;
                _speedLines.SetColor("_Color", c);
                _speedLines.SetFloat("_Aspect", screen.width / Mathf.Max(1f, screen.height));
                _speedLines.SetFloat("_Frame", Mathf.Floor(Now * 12f));
                Graphics.DrawTexture(screen, _linesTex, _speedLines);
            }
            if (_ink > -1f && _inkWipe != null && _inkTex != null)
            {
                _inkWipe.SetFloat("_Progress", _ink);
                Graphics.DrawTexture(screen, _inkTex, _inkWipe);
            }
            if (_flash > 0.001f) Solid(screen, new Color(_flashColor.r, _flashColor.g, _flashColor.b, _flash * _flashColor.a));
        }

        void Solid(Rect r, Color c)
        {
            if (_solid == null) return;
            _solid.SetColor("_Color", c);
            Graphics.DrawTexture(r, Texture2D.whiteTexture, _solid);
        }

        void OnDestroy()
        {
            if (_instance == this) _instance = null;
            if (_volume != null && _volume.sharedProfile != null) DestroyImmediate(_volume.sharedProfile);
            if (_inkWipe != null) DestroyImmediate(_inkWipe);
            if (_speedLines != null) DestroyImmediate(_speedLines);
            if (_solid != null) DestroyImmediate(_solid);
            if (_dimMaterial != null) DestroyImmediate(_dimMaterial);
        }
    }
}
