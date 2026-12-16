using UnityEditor;
using UnityEngine;

namespace ConceptHaus.Fighting.Editor.MoveEditor
{
    /// <summary>
    /// Renders the fighter model, posed at a clip time, in side view with an orthographic camera whose scale
    /// matches the Move Editor canvas, so boxes drawn over it line up with the body.
    /// </summary>
    internal sealed class MovePosePreview
    {
        readonly PreviewRenderUtility _utility;
        readonly GameObject _instance;

        public MovePosePreview(GameObject modelPrefab)
        {
            _utility = new PreviewRenderUtility();
            _utility.camera.orthographic = true;
            _utility.camera.clearFlags = CameraClearFlags.SolidColor;
            _utility.camera.backgroundColor = Color.clear;
            _utility.camera.nearClipPlane = 0.1f;
            _utility.camera.farClipPlane = 50f;
            _utility.lights[0].intensity = 1.2f;
            _utility.lights[0].transform.rotation = Quaternion.Euler(30f, 30f, 0f);
            _utility.ambientColor = new Color(0.35f, 0.35f, 0.4f);

            _instance = _utility.InstantiatePrefabInScene(modelPrefab);
            _instance.transform.SetPositionAndRotation(Vector3.zero, Quaternion.Euler(0f, 90f, 0f)); // face +X like the sim
            var animator = _instance.GetComponentInChildren<Animator>();
            if (animator != null) animator.applyRootMotion = false;
        }

        public void Dispose() => _utility.Cleanup();

        /// <summary>
        /// Draws the model so that its feet sit at <paramref name="originPixels"/> in a canvas of
        /// <paramref name="canvas"/> size, at <paramref name="pixelsPerMeter"/>.
        /// </summary>
        public Texture Render(Rect canvas, AnimationClip clip, float time, Vector2 originPixels, float pixelsPerMeter, bool crouch)
        {
            if (Event.current.type != EventType.Repaint) return null;
            if (clip != null)
            {
                AnimationMode.StartAnimationMode();
                AnimationMode.BeginSampling();
                AnimationMode.SampleAnimationClip(_instance, clip, time);
                AnimationMode.EndSampling();
            }

            // Orthographic camera looking down +Z; place it so the world origin lands on the canvas origin.
            var cam = _utility.camera;
            float halfHeight = canvas.height / pixelsPerMeter * 0.5f;
            cam.orthographicSize = halfHeight;
            float worldCenterX = (canvas.width * 0.5f - originPixels.x) / pixelsPerMeter;
            float worldCenterY = (originPixels.y - canvas.height * 0.5f) / pixelsPerMeter;
            cam.transform.SetPositionAndRotation(new Vector3(worldCenterX, worldCenterY, -10f), Quaternion.identity);

            _utility.BeginPreview(canvas, GUIStyle.none);
            _utility.Render(true);
            var tex = _utility.EndPreview();
            if (clip != null) AnimationMode.StopAnimationMode();
            return tex;
        }
    }
}
