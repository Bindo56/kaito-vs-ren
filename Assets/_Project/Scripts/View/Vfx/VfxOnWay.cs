using UnityEngine;

namespace ConceptHaus.Fighting.View.Vfx
{
    /// <summary>
    /// Bends the paint part beside it along a way that was laid out when the effect was built (VfxFire with _ALONG_PATH): a
    /// ribbon that stands, a stroke that lies on the floor, or one that flies after something that moved along the way.
    /// </summary>
    [RequireComponent(typeof(VfxPaintPart))]
    public sealed class VfxOnWay : VfxAnimated
    {
        const int Points = 32;
        const float Fps = 60f;

        public enum Stand { Facing = 0, Up = 2, Lying = 3 }

        [Tooltip("The way, in metres from the effect. A still one is evenly spaced, head first; a moving one has a point for each frame.")] public Vector3[] way;
        public float breadth = 1f;
        public Stand stand = Stand.Up;
        [Tooltip("The head moves on along the way, a point each frame.")] public bool moving;
        [Tooltip("Frame of the effect at which the head is at the first point.")] public float start;
        [Tooltip("Length of the mesh, in metres. Filled in by the builder.")] public float length = 1f;
        [Tooltip("Longest reach behind a moving head, in metres.")] public float reach = 3f;

        [Tooltip("How far the head of a still ribbon swings, in metres; its foot stays where it is.")] public float sway;
        [Tooltip("Where in the swing it begins, in turns.")] public float swayFrom;

        VfxPaintPart _part;
        readonly Vector4[] _points = new Vector4[Points];

        public override void Evaluate(float time, float stopTime)
        {
            if (way == null || way.Length < 2) return;
            if (_part == null) _part = GetComponent<VfxPaintPart>();
            float drawn = 1f;
            if (moving) drawn = Behind(Mathf.Clamp(time * Fps - start, 0f, way.Length - 1.001f));
            else for (int i = 0; i < Points; i++) Put(i, At(i * (way.Length - 1f) / (Points - 1f)) + Swing(1f - i / (Points - 1f), time));
            var size = transform.parent != null ? transform.parent.lossyScale : Vector3.one;
            _part.Along(_points, new Vector4(length / (Points - 1f), breadth * Mathf.Abs(size.y), Mathf.Sign(size.x), (float)stand), drawn, 0f);
            if (transform.parent == null || transform.parent.localToWorldMatrix == _laid) return;
            _laid = transform.parent.localToWorldMatrix;
            _part.Evaluate(time, stopTime); // it was drawn just before, still along the way of the last place
        }

        Matrix4x4 _laid;

        /// <summary>Lays the points from the head back the way it came, as far as it has come, and returns the share of the mesh there is a way for.</summary>
        float Behind(float head)
        {
            float come = 0f;
            Vector3 last = At(head);
            for (int i = (int)head; i >= 0; i--) { come += Vector3.Distance(way[i], last); last = way[i]; }
            // the mesh keeps its proportions: while there is less way than it is long, only its front is drawn
            float step = reach / (Points - 1f), next = step, far = 0f;
            last = At(head);
            Put(0, last);
            int n = 1;
            for (int i = (int)head; i >= 0 && n < Points; i--)
            {
                float leg = Vector3.Distance(way[i], last);
                while (n < Points && far + leg >= next && leg > 1e-6f) { Put(n++, Vector3.Lerp(last, way[i], (next - far) / leg)); next += step; }
                far += leg;
                last = way[i];
            }
            Vector3 on = (way[0] - way[1]).normalized;
            for (int k = 1; n < Points; n++, k++) Put(n, last + on * (step * k * 0.5f));
            return Mathf.Clamp01(come / reach);
        }

        /// <summary>A slow wave that runs up the ribbon.</summary>
        Vector3 Swing(float up, float time)
        {
            if (sway <= 0f) return Vector3.zero;
            float turn = (time * 0.55f + swayFrom - up * 0.35f) * 2f * Mathf.PI;
            return new Vector3(Mathf.Sin(turn), 0.45f * Mathf.Sin(turn + 1.1f), 0.6f * Mathf.Cos(turn)) * (sway * up * up);
        }

        Vector3 At(float x)
        {
            int i = Mathf.Clamp((int)x, 0, way.Length - 2);
            return Vector3.Lerp(way[i], way[i + 1], x - i);
        }

        void Put(int i, Vector3 at)
        {
            Vector3 world = transform.parent != null ? transform.parent.TransformPoint(at) : at;
            _points[i] = new Vector4(world.x, world.y, world.z, world.z);
        }
    }
}
