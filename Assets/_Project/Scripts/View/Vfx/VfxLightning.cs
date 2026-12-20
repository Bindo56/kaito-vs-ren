using UnityEngine;

namespace ConceptHaus.Fighting.View.Vfx
{
    /// <summary>
    /// Jagged lightning bolts on LineRenderers, re-rolled a few times a second. Either arcs crawling over a
    /// cylinder around a body, or beams fired along local +X. Randomness is seeded from time, so the gallery
    /// gets the same picture for the same moment.
    /// </summary>
    public sealed class VfxLightning : VfxAnimated
    {
        public enum Shape { Around, Beam }

        public Shape shape = Shape.Around;
        public Material material;
        public Gradient color = new Gradient();
        public int bolts = 3;
        public int segments = 8;
        public float radius = 0.5f;
        public float minHeight;
        public float maxHeight = 1.8f;
        public float length = 2f;
        public float jitter = 0.12f;
        public float width = 0.05f;
        public float refreshPerSecond = 20f;
        public float delay;
        [Tooltip("0 = loop until stopped.")]
        public float lifetime;
        [Range(0f, 1f)] public float showChance = 0.8f;

        LineRenderer[] _lines;

        void EnsureLines()
        {
            if (_lines != null && _lines.Length == bolts && (_lines.Length == 0 || _lines[0] != null)) return;
            for (int i = transform.childCount - 1; i >= 0; i--)
            {
                var c = transform.GetChild(i);
                if (c.name.StartsWith("Bolt")) DestroyImmediate(c.gameObject);
            }
            _lines = new LineRenderer[bolts];
            for (int i = 0; i < bolts; i++)
            {
                var go = new GameObject("Bolt" + i) { hideFlags = HideFlags.DontSave };
                go.transform.SetParent(transform, false);
                var lr = go.AddComponent<LineRenderer>();
                lr.useWorldSpace = false;
                lr.sharedMaterial = material;
                lr.positionCount = segments + 1;
                lr.textureMode = LineTextureMode.Stretch;
                lr.alignment = LineAlignment.View;
                lr.numCapVertices = 2;
                lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                lr.receiveShadows = false;
                _lines[i] = lr;
            }
        }

        public override void Evaluate(float time, float stopTime)
        {
            EnsureLines();
            float t = time - delay;
            bool alive = t >= 0f && (lifetime <= 0f || t <= lifetime) && time <= stopTime;
            float lifeFade = lifetime > 0f ? Mathf.Clamp01(1f - t / lifetime) : 1f;
            int tick = Mathf.FloorToInt(Mathf.Max(0f, t) * refreshPerSecond);

            for (int b = 0; b < _lines.Length; b++)
            {
                var lr = _lines[b];
                var rng = new System.Random(tick * 7919 + b * 104729 + GetInstanceID() % 1000);
                bool show = alive && rng.NextDouble() < showChance;
                lr.enabled = show;
                if (!show) continue;

                float w = width * (0.6f + 0.8f * (float)rng.NextDouble()) * (0.4f + 0.6f * lifeFade);
                lr.widthMultiplier = w;
                lr.colorGradient = color;

                Vector3 a, z;
                if (shape == Shape.Beam)
                {
                    a = Vector3.zero;
                    z = new Vector3(length * (0.7f + 0.3f * (float)rng.NextDouble()), ((float)rng.NextDouble() - 0.5f) * radius, 0f);
                }
                else
                {
                    float ang = (float)rng.NextDouble() * Mathf.PI * 2f;
                    float h = Mathf.Lerp(minHeight, maxHeight, (float)rng.NextDouble());
                    float span = 0.6f + (float)rng.NextDouble() * 1.2f;
                    a = new Vector3(Mathf.Cos(ang) * radius, h, Mathf.Sin(ang) * radius * 0.4f);
                    float ang2 = ang + span;
                    float h2 = h + ((float)rng.NextDouble() - 0.4f) * 0.6f;
                    z = new Vector3(Mathf.Cos(ang2) * radius, h2, Mathf.Sin(ang2) * radius * 0.4f);
                }

                for (int s = 0; s <= segments; s++)
                {
                    float f = s / (float)segments;
                    Vector3 p = Vector3.Lerp(a, z, f);
                    if (s > 0 && s < segments)
                    {
                        float j = jitter * Mathf.Sin(f * Mathf.PI);
                        p += new Vector3(((float)rng.NextDouble() - 0.5f) * 2f * j, ((float)rng.NextDouble() - 0.5f) * 2f * j, 0f);
                    }
                    lr.SetPosition(s, p);
                }
            }
        }
    }
}
