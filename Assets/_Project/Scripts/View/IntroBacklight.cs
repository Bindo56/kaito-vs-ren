using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace ConceptHaus.Fighting.View
{
    /// <summary>
    /// For the entrance shots that look out past the stage wall, where there is nothing: a lighter backdrop, a cool light along the
    /// fighters' edges and a soft blur far behind them. <see cref="Clear"/> puts everything back as it was.
    /// </summary>
    public sealed class IntroBacklight
    {
        static readonly Color Backdrop = new Color(0.15f, 0.17f, 0.22f), Rim = new Color(0.8f, 0.88f, 1f);
        const float RimStrength = 0.8f, RimPitch = 35f, RimYaw = 215f;
        // Metres from the camera: both fighters stay sharp, the floor's far edge goes soft.
        const float BlurFrom = 3.2f, BlurFull = 7f;

        Camera _eye;
        Color _background;
        bool _post;
        Light _sun;
        GameObject _rig;
        Light _rim;
        VolumeProfile _profile;

        public bool Shown => _eye != null;

        /// <summary>Call every frame of the shot. <paramref name="sun"/> stays the light that casts the shadows.</summary>
        public void Show(Camera eye, Light sun, bool mirrored)
        {
            if (eye == null || Shown) return;
            _eye = eye;
            _background = eye.backgroundColor;
            eye.backgroundColor = Backdrop;
            var data = eye.GetUniversalAdditionalCameraData();
            _post = data.renderPostProcessing;
            data.renderPostProcessing = true;
            _sun = RenderSettings.sun;
            if (sun != null) RenderSettings.sun = sun;
            if (_rig == null) Build();
            _rim.transform.rotation = Quaternion.Euler(RimPitch, mirrored ? -RimYaw : RimYaw, 0f);
            _rig.SetActive(true);
        }

        public void Clear()
        {
            if (_rig != null) _rig.SetActive(false);
            if (!Shown) return;
            _eye.backgroundColor = _background;
            _eye.GetUniversalAdditionalCameraData().renderPostProcessing = _post;
            RenderSettings.sun = _sun;
            _eye = null;
        }

        /// <summary>For the end of the match scene.</summary>
        public void Dispose()
        {
            Clear();
            if (_rig != null) Object.DestroyImmediate(_rig);
            if (_profile != null) Object.DestroyImmediate(_profile);
        }

        void Build()
        {
            _rig = new GameObject("Intro Backlight");
            _rim = _rig.AddComponent<Light>();
            _rim.type = LightType.Directional;
            _rim.color = Rim;
            _rim.intensity = RimStrength;
            _rim.shadows = LightShadows.None;

            var volume = _rig.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 50f;
            _profile = ScriptableObject.CreateInstance<VolumeProfile>();
            var blur = _profile.Add<DepthOfField>(true);
            blur.mode.Override(DepthOfFieldMode.Gaussian);
            blur.gaussianStart.Override(BlurFrom);
            blur.gaussianEnd.Override(BlurFull);
            blur.gaussianMaxRadius.Override(1f);
            blur.highQualitySampling.Override(false);
            // only the blur: the project's default grading would turn the paper of the street grey for these shots alone
            _profile.Add<Tonemapping>(true).mode.Override(TonemappingMode.None);
            _profile.Add<Bloom>(true).intensity.Override(0f);
            _profile.Add<Vignette>(true).intensity.Override(0f);
            volume.sharedProfile = _profile;
        }
    }
}
