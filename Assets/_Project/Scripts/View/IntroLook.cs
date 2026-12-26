using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace ConceptHaus.Fighting.View
{
    /// <summary>A lamp of one shot: a spot from a place to a place, or a light all round.</summary>
    public sealed class IntroLamp
    {
        public bool Spot, Shadow;
        public Vector3 From, At;
        public Color Color;
        public float Strength, Range, Angle;
    }

    /// <summary>The room and the light of one shot of an entrance: the stage is dark, its wall is away and the floor goes on.</summary>
    public sealed class IntroLook
    {
        /// <summary>What is left of the stage's own light, as a share, and the strength of its sun.</summary>
        public float Dim, Sun;
        /// <summary>Pitch and yaw of the sun, when it has a strength.</summary>
        public Vector2 SunTurn;
        public Color Back;
        public bool NoFloor;
        public IntroLamp[] Lamps;
        /// <summary>Metres from the camera at which the picture is sharp, 0 for all of it, with the lens for the blur.</summary>
        public float Sharp, Focal, Aperture;
    }

    /// <summary>Paint of an entrance: what is seen from one frame to another, and where.</summary>
    public sealed class IntroPaint
    {
        public readonly float From, To;
        public readonly string Id;
        public readonly Vector3 At;
        public float Size = 1f;
        /// <summary>Left: mirrored. Turned: upside down, so that two halves of a splash do not make a flower.</summary>
        public bool Left, Turned;
        /// <summary>Seconds it has already run when it is first seen.</summary>
        public float Into;
        public IntroPaint(int from, int to, string id, float x, float y, float z) { From = from / 60f; To = to / 60f; Id = id; At = new Vector3(x, y, z); }
    }

    /// <summary>
    /// Sets the stage up for an <see cref="IntroLook"/>. <see cref="Clear"/> puts everything back as it was; call it on a cut to a
    /// shot without a look, when the entrance is skipped and at its end.
    /// </summary>
    public sealed class IntroRoom
    {
        IntroLook _look;
        bool _mirrored;
        Camera _eye;
        Color _background, _sky, _equator, _ground, _sunColor;
        float _reflection, _sunStrength;
        bool _post;
        Light _sun;
        Quaternion _sunTurn;
        Transform _floor;
        Vector3 _floorSize;
        readonly List<GameObject> _hidden = new List<GameObject>();
        readonly List<Light> _lamps = new List<Light>();
        GameObject _rig;
        Volume _blur;
        VolumeProfile _profile;
        DepthOfField _depth;

        public bool Shown => _look != null;

        /// <summary>Call every frame of the shot.</summary>
        public void Show(IntroLook look, Camera eye, Light sun, bool mirrored)
        {
            if (look == null || eye == null) { Clear(); return; }
            if (look == _look && mirrored == _mirrored) return;
            if (!Shown) Remember(eye, sun);
            _look = look;
            _mirrored = mirrored;
            if (_rig == null) Build();
            _rig.SetActive(true);

            eye.backgroundColor = look.Back;
            RenderSettings.ambientSkyColor = _sky * look.Dim;
            RenderSettings.ambientEquatorColor = _equator * look.Dim;
            RenderSettings.ambientGroundColor = _ground * look.Dim;
            RenderSettings.reflectionIntensity = _reflection * look.Dim;
            if (_sun != null)
            {
                _sun.intensity = look.Sun;
                _sun.transform.rotation = look.Sun > 0f ? Quaternion.Euler(look.SunTurn.x, mirrored ? -look.SunTurn.y : look.SunTurn.y, 0f) : _sunTurn;
            }
            foreach (var go in _hidden) if (go != null) go.SetActive(false);
            if (_floor != null)
            {
                _floor.localScale = new Vector3(60f, _floorSize.y, 60f);
                _floor.gameObject.SetActive(!look.NoFloor);
            }
            for (int i = 0; i < Mathf.Max(_lamps.Count, look.Lamps.Length); i++)
            {
                if (i == _lamps.Count) _lamps.Add(NewLamp());
                _lamps[i].gameObject.SetActive(i < look.Lamps.Length);
                if (i < look.Lamps.Length) Light(_lamps[i], look.Lamps[i], mirrored);
            }
            eye.GetUniversalAdditionalCameraData().renderPostProcessing = look.Sharp > 0f;
            _blur.enabled = look.Sharp > 0f;
            _depth.focusDistance.Override(Mathf.Max(0.1f, look.Sharp));
            _depth.focalLength.Override(Mathf.Max(1f, look.Focal));
            _depth.aperture.Override(Mathf.Max(1f, look.Aperture));
        }

        void Remember(Camera eye, Light sun)
        {
            _eye = eye;
            _background = eye.backgroundColor;
            _post = eye.GetUniversalAdditionalCameraData().renderPostProcessing;
            _sky = RenderSettings.ambientSkyColor;
            _equator = RenderSettings.ambientEquatorColor;
            _ground = RenderSettings.ambientGroundColor;
            _reflection = RenderSettings.reflectionIntensity;
            _sun = sun;
            if (sun != null) { _sunStrength = sun.intensity; _sunTurn = sun.transform.rotation; }
            _hidden.Clear();
            _floor = null;
            var stage = GameObject.Find("Stage");
            if (stage == null) return;
            foreach (Transform part in stage.transform)
            {
                if (part.name == "Floor") { _floor = part; _floorSize = part.localScale; }
                else if (part.gameObject.activeSelf && part.GetComponent<Renderer>() != null) _hidden.Add(part.gameObject);
            }
        }

        public void Clear()
        {
            if (_rig != null) _rig.SetActive(false);
            if (!Shown) return;
            _look = null;
            if (_eye != null)
            {
                _eye.backgroundColor = _background;
                _eye.GetUniversalAdditionalCameraData().renderPostProcessing = _post;
            }
            RenderSettings.ambientSkyColor = _sky;
            RenderSettings.ambientEquatorColor = _equator;
            RenderSettings.ambientGroundColor = _ground;
            RenderSettings.reflectionIntensity = _reflection;
            if (_sun != null) { _sun.intensity = _sunStrength; _sun.transform.rotation = _sunTurn; }
            foreach (var go in _hidden) if (go != null) go.SetActive(true);
            if (_floor != null) { _floor.localScale = _floorSize; _floor.gameObject.SetActive(true); }
            _eye = null;
        }

        /// <summary>For the end of the match scene.</summary>
        public void Dispose()
        {
            Clear();
            if (_rig != null) Object.DestroyImmediate(_rig);
            if (_profile != null) Object.DestroyImmediate(_profile);
            _lamps.Clear();
        }

        static void Light(Light lamp, IntroLamp want, bool mirrored)
        {
            Vector3 from = want.From, at = want.At;
            if (mirrored) { from.x = -from.x; at.x = -at.x; }
            lamp.type = want.Spot ? LightType.Spot : LightType.Point;
            lamp.transform.position = from;
            if (want.Spot)
            {
                lamp.transform.rotation = Quaternion.LookRotation(at - from);
                lamp.spotAngle = want.Angle;
                lamp.innerSpotAngle = want.Angle * 0.55f;
            }
            lamp.color = want.Color;
            lamp.intensity = want.Strength;
            lamp.range = want.Range;
            lamp.shadows = want.Shadow ? LightShadows.Soft : LightShadows.None;
            lamp.shadowStrength = 1f;
            lamp.shadowBias = 0.03f;
            lamp.shadowNormalBias = 0.3f;
        }

        Light NewLamp()
        {
            var lamp = new GameObject("Lamp").AddComponent<Light>();
            lamp.transform.SetParent(_rig.transform, false);
            return lamp;
        }

        void Build()
        {
            _rig = new GameObject("Intro Room");
            _blur = _rig.AddComponent<Volume>();
            _blur.isGlobal = true;
            _blur.priority = 60f;
            _profile = ScriptableObject.CreateInstance<VolumeProfile>();
            _depth = _profile.Add<DepthOfField>(true);
            _depth.mode.Override(DepthOfFieldMode.Bokeh);
            _blur.sharedProfile = _profile;
        }
    }
}
