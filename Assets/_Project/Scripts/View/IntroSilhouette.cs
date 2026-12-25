using UnityEngine;

namespace ConceptHaus.Fighting.View
{
    /// <summary>
    /// For the far shot of the fist bump: the stage goes dark and one light glows on the wall behind the fighters, so that they
    /// stand as two dark shapes and the paint is the only colour. <see cref="Clear"/> puts the stage light back as it was.
    /// </summary>
    public sealed class IntroSilhouette
    {
        /// <summary>What is left of the stage's own light, as a share. The sun is set by whoever runs it.</summary>
        public const float Dark = 0.07f;
        static readonly Color Glow = new Color(0.75f, 0.85f, 1f);
        static readonly Vector3 Place = new Vector3(0f, 2.3f, 0.6f);
        const float Strength = 24f, Range = 10f;

        Color _sky, _equator, _ground;
        float _reflection;
        Light _glow;

        public bool Shown { get; private set; }

        /// <summary>Call every frame of the shot.</summary>
        public void Show()
        {
            if (Shown) return;
            Shown = true;
            _sky = RenderSettings.ambientSkyColor;
            _equator = RenderSettings.ambientEquatorColor;
            _ground = RenderSettings.ambientGroundColor;
            _reflection = RenderSettings.reflectionIntensity;
            RenderSettings.ambientSkyColor = _sky * Dark;
            RenderSettings.ambientEquatorColor = _equator * Dark;
            RenderSettings.ambientGroundColor = _ground * Dark;
            RenderSettings.reflectionIntensity = _reflection * Dark;
            if (_glow == null)
            {
                _glow = new GameObject("Intro Glow").AddComponent<Light>();
                _glow.type = LightType.Point;
                _glow.color = Glow;
                _glow.intensity = Strength;
                _glow.range = Range;
                _glow.shadows = LightShadows.None;
                _glow.transform.position = Place;
            }
            _glow.gameObject.SetActive(true);
        }

        public void Clear()
        {
            if (!Shown) return;
            Shown = false;
            RenderSettings.ambientSkyColor = _sky;
            RenderSettings.ambientEquatorColor = _equator;
            RenderSettings.ambientGroundColor = _ground;
            RenderSettings.reflectionIntensity = _reflection;
            if (_glow != null) _glow.gameObject.SetActive(false);
        }

        /// <summary>For the end of the match scene.</summary>
        public void Dispose()
        {
            Clear();
            if (_glow != null) Object.DestroyImmediate(_glow.gameObject);
        }
    }
}
