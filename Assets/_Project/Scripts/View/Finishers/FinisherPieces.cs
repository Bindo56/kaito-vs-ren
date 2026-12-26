using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Rendering;

namespace ConceptHaus.Fighting.View
{
    /// <summary>
    /// Meshes that move by themselves (VfxFinisherBody.shader): a posed body cut into pieces that each know where they fly and
    /// when they land, and crystals that each know when they grow. One mesh each, so there is nothing to do per picture.
    /// Cutting a body takes a while, so it is worked out on another thread while it still stands.
    /// </summary>
    public sealed class FinisherPieces
    {
        struct Skin { public Vector3[] At, Normals; public Vector2[] Uv; public int[][] Triangles; public Matrix4x4 Place; public int FirstSlot; }

        sealed class Builder
        {
            public readonly List<Vector3> At = new List<Vector3>(), Normals = new List<Vector3>();
            public readonly List<Vector2> Uv = new List<Vector2>();
            public readonly List<Vector4> Middle = new List<Vector4>(), Way = new List<Vector4>(), Spin = new List<Vector4>();
            public readonly List<List<int>> Slots = new List<List<int>>();

            public Mesh ToMesh(string name)
            {
                var m = new Mesh { name = name, indexFormat = IndexFormat.UInt32, hideFlags = HideFlags.DontSave };
                m.SetVertices(At);
                m.SetNormals(Normals);
                m.SetUVs(0, Uv);
                m.SetUVs(1, Middle);
                m.SetUVs(2, Way);
                m.SetUVs(3, Spin);
                m.subMeshCount = Slots.Count;
                for (int i = 0; i < Slots.Count; i++) m.SetTriangles(Slots[i], i, false);
                m.bounds = new Bounds(Vector3.zero, Vector3.one * 60f); // they fly
                return m;
            }
        }

        Task<Builder> _work;
        Mesh _mesh;

        /// <summary>The materials of the pieces, one for each part of the mesh, as slots of the body's own; the last is for the crumbs.</summary>
        public readonly List<Material> Own = new List<Material>();
        public bool Started => _work != null || _mesh != null;

        /// <summary>Takes the pose of a body as it stands now and begins to cut it.</summary>
        public void Begin(IReadOnlyList<(Renderer renderer, Material[] own)> body, Vector3 feet, float ahead, in FinisherFilm.Burst burst)
        {
            Clear();
            var skins = new List<Skin>();
            foreach (var (renderer, own) in body)
            {
                if (renderer == null || !renderer.enabled || !renderer.gameObject.activeInHierarchy) continue;
                Mesh mesh;
                bool baked = renderer is SkinnedMeshRenderer;
                if (renderer is SkinnedMeshRenderer s)
                {
                    if (s.sharedMesh == null) continue;
                    mesh = new Mesh();
                    s.BakeMesh(mesh, true);
                }
                else
                {
                    var filter = renderer.GetComponent<MeshFilter>();
                    if (filter == null || filter.sharedMesh == null || !filter.sharedMesh.isReadable) continue;
                    mesh = filter.sharedMesh;
                }
                var triangles = new int[mesh.subMeshCount][];
                for (int i = 0; i < triangles.Length; i++)
                    triangles[i] = own.Length > 0 && FinisherStage.SeeThrough(own[Mathf.Min(i, own.Length - 1)]) ? System.Array.Empty<int>() : mesh.GetTriangles(i);
                skins.Add(new Skin { At = mesh.vertices, Normals = mesh.normals, Uv = mesh.uv, Triangles = triangles, Place = renderer.transform.localToWorldMatrix, FirstSlot = Own.Count });
                for (int i = 0; i < triangles.Length; i++) Own.Add(own.Length > 0 ? own[Mathf.Min(i, own.Length - 1)] : null);
                if (baked) Object.Destroy(mesh);
            }
            Own.Add(null);
            int slots = Own.Count;
            var how = burst;
            _work = Task.Run(() => Cut(skins, slots, feet, ahead, how));
        }

        /// <summary>The pieces, waiting for them if need be. Null while they are still being cut and nobody is in a hurry.</summary>
        public Mesh Take(bool now)
        {
            if (_mesh != null || _work == null) return _mesh;
            if (!now && !_work.IsCompleted) return null;
            _mesh = _work.GetAwaiter().GetResult().ToMesh("Pieces");
            _work = null;
            return _mesh;
        }

        public void Clear()
        {
            if (_mesh != null) Object.Destroy(_mesh);
            _mesh = null;
            _work = null;
            Own.Clear();
        }

        /// <summary>Radius under which a piece comes to rest on the road, as a share of its size.</summary>
        const float Rests = 0.45f;

        static Builder Cut(List<Skin> skins, int slots, Vector3 feet, float ahead, in FinisherFilm.Burst how)
        {
            var chance = new System.Random(5);
            float R() => (float)chance.NextDouble();
            var b = new Builder();
            for (int i = 0; i < slots; i++) b.Slots.Add(new List<int>());

            // where the pieces are: seeds spread over the skin
            var world = new List<Vector3[]>();
            var corners = new List<Vector3>();
            foreach (var s in skins)
            {
                var at = new Vector3[s.At.Length];
                for (int i = 0; i < at.Length; i++) at[i] = s.Place.MultiplyPoint3x4(s.At[i]);
                world.Add(at);
                foreach (var t in s.Triangles) for (int i = 0; i < t.Length; i += 30) corners.Add(at[t[i]]);
            }
            if (corners.Count == 0) return b;
            var seeds = new List<Vector3>();
            for (int i = 0; i < how.Pieces; i++) seeds.Add(corners[chance.Next(corners.Count)]);

            var pieceOf = new List<int[]>(); // of each vertex, found through the seed next to it
            var sum = new Vector3[seeds.Count];
            var count = new int[seeds.Count];
            var far = new float[seeds.Count];
            for (int k = 0; k < skins.Count; k++)
            {
                var at = world[k];
                var of = new int[at.Length];
                Parallel.For(0, at.Length, i =>
                {
                    int best = 0;
                    float near = float.MaxValue;
                    for (int s = 0; s < seeds.Count; s++)
                    {
                        float d = (seeds[s] - at[i]).sqrMagnitude;
                        if (d < near) { near = d; best = s; }
                    }
                    of[i] = best;
                });
                for (int i = 0; i < at.Length; i++) { sum[of[i]] += at[i]; count[of[i]]++; }
                pieceOf.Add(of);
            }
            for (int s = 0; s < seeds.Count; s++) if (count[s] > 0) sum[s] /= count[s];
            for (int k = 0; k < skins.Count; k++)
                for (int i = 0; i < world[k].Length; i++) far[pieceOf[k][i]] = Mathf.Max(far[pieceOf[k][i]], (world[k][i] - sum[pieceOf[k][i]]).magnitude);

            var hit = feet + new Vector3(-0.3f * ahead, how.Height, 0f);
            var middle = new Vector4[seeds.Count];
            var way = new Vector4[seeds.Count];
            var spin = new Vector4[seeds.Count];
            for (int s = 0; s < seeds.Count; s++) Fly(sum[s], far[s], hit, ahead, how, R, out middle[s], out way[s], out spin[s]);

            // a triangle goes with its first corner; corners that belong to another piece are doubled
            for (int k = 0; k < skins.Count; k++)
            {
                var skin = skins[k];
                var made = new Dictionary<long, int>();
                for (int part = 0; part < skin.Triangles.Length; part++)
                {
                    var t = skin.Triangles[part];
                    if (skin.Place.determinant < 0f) System.Array.Reverse(t); // a mirrored body: inside out otherwise
                    var into = b.Slots[skin.FirstSlot + part];
                    for (int i = 0; i < t.Length; i++)
                    {
                        int piece = pieceOf[k][t[i - i % 3]], v = t[i];
                        long key = (long)piece << 32 | (uint)v;
                        if (!made.TryGetValue(key, out int index))
                        {
                            made[key] = index = b.At.Count;
                            b.At.Add(world[k][v]);
                            b.Normals.Add(v < skin.Normals.Length ? skin.Place.MultiplyVector(skin.Normals[v]).normalized : Vector3.up);
                            b.Uv.Add(v < skin.Uv.Length ? skin.Uv[v] : Vector2.zero);
                            b.Middle.Add(middle[piece]);
                            b.Way.Add(way[piece]);
                            b.Spin.Add(spin[piece]);
                        }
                        into.Add(index);
                    }
                }
            }

            // solid splinters between them
            for (int i = 0; i < how.Crumbs; i++)
            {
                var from = corners[chance.Next(corners.Count)];
                float size = 0.035f + 0.11f * R() * R();
                Fly(from, size * 0.4f, hit, ahead, how, R, out var m, out var w, out var turn);
                w = new Vector4(w.x * 1.35f, w.y * 1.2f, w.z * 1.35f, w.w);
                m.w = Lands(from.y, w.y, how.Gravity, size * 0.2f);
                Splinter(b, b.Slots[slots - 1], from, Vector3.up, size * (0.2f + 0.25f * R()), size, R, m, w, turn);
            }
            return b;
        }

        static void Fly(Vector3 from, float size, Vector3 hit, float ahead, in FinisherFilm.Burst how, System.Func<float> r, out Vector4 middle, out Vector4 way, out Vector4 spin)
        {
            var away = from - hit;
            float near = 1f / (0.75f + away.magnitude);
            var go = away.normalized * (how.Out * near * (0.6f + 0.8f * r()))
                     + new Vector3(ahead * how.Along * near * (0.5f + r()), how.Up * near * (0.3f + 1.2f * r()), (r() - 0.5f) * how.Out * 0.9f);
            middle = from;
            middle.w = Lands(from.y, go.y, how.Gravity, size * Rests);
            way = go;
            way.w = r();
            var axis = new Vector3(r() - 0.5f, r() - 0.5f, r() - 0.5f);
            spin = axis.sqrMagnitude < 1e-4f ? Vector3.up : axis.normalized;
            spin.w = how.Spin * (0.4f + r());
        }

        /// <summary>Seconds until something thrown up at a speed is down on the road.</summary>
        internal static float Lands(float height, float up, float gravity, float rest)
        {
            float drop = Mathf.Max(0f, height - rest);
            return gravity < 0.01f ? 1000f : (up + Mathf.Sqrt(Mathf.Max(0f, up * up + 2f * gravity * drop))) / gravity;
        }

        /// <summary>A five-sided crystal with a point, drawn with flat sides.</summary>
        static void Splinter(Builder b, List<int> into, Vector3 foot, Vector3 up, float wide, float tall, System.Func<float> r, Vector4 middle, Vector4 way, Vector4 spin)
        {
            const int Sides = 5;
            var turn = Quaternion.FromToRotation(Vector3.up, up);
            float first = r() * 6f;
            var low = new Vector3[Sides];
            var high = new Vector3[Sides];
            for (int i = 0; i < Sides; i++)
            {
                float a = first + i * Mathf.PI * 2f / Sides;
                low[i] = new Vector3(Mathf.Cos(a) * wide * 0.75f, 0f, Mathf.Sin(a) * wide * 0.75f);
                high[i] = new Vector3(Mathf.Cos(a) * wide, tall * (0.55f + r() * 0.12f), Mathf.Sin(a) * wide);
            }
            var top = new Vector3((r() - 0.5f) * wide, tall, (r() - 0.5f) * wide);
            void Face(Vector3 p, Vector3 q, Vector3 s)
            {
                var n = turn * Vector3.Cross(q - p, s - p).normalized;
                foreach (var v in new[] { p, q, s })
                {
                    into.Add(b.At.Count);
                    b.At.Add(foot + turn * v);
                    b.Normals.Add(n);
                    b.Uv.Add(Vector2.zero);
                    b.Middle.Add(middle);
                    b.Way.Add(way);
                    b.Spin.Add(spin);
                }
            }
            for (int i = 0; i < Sides; i++)
            {
                int j = (i + 1) % Sides;
                Face(low[i], high[i], high[j]);
                Face(low[i], high[j], low[j]);
                Face(high[i], top, high[j]);
            }
        }

        /// <summary>The crystals of a finisher, each group on its own clock (<see cref="FinisherFilm.Crystals.From"/>).</summary>
        public static Mesh Grow(in FinisherFilm.Crystals ice, bool mirror)
        {
            var chance = new System.Random(ice.Count + (int)(ice.X * 10f));
            float R() => (float)chance.NextDouble();
            var b = new Builder();
            b.Slots.Add(new List<int>());
            bool ring = Mathf.Abs(ice.Reach) < 0.01f;
            float side = mirror ? -1f : 1f;
            for (int i = 0; i < ice.Count; i++)
            {
                float share = (i + R()) / ice.Count, tall = ice.Size * (0.35f + R() * 0.75f), born = share * ice.Seconds;
                Vector3 foot, lean;
                if (ring)
                {
                    float a = i * Mathf.PI * 2f / ice.Count + R() * 0.5f, out1 = ice.Wide * (0.7f + R() * 0.5f);
                    lean = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                    foot = new Vector3(ice.X, 0f, 0f) + lean * out1;
                    born = R() * ice.Seconds;
                }
                else
                {
                    foot = new Vector3(ice.X + ice.Reach * share, 0f, (R() - 0.5f) * ice.Wide);
                    lean = new Vector3(Mathf.Sign(ice.Reach), 0f, R() - 0.5f);
                }
                foot.x *= side;
                lean.x *= side;
                Vector4 middle = foot;
                middle.w = born;
                Splinter(b, b.Slots[0], foot, (Vector3.up + lean * (0.25f + R() * 0.5f)).normalized, tall * (0.13f + R() * 0.08f), tall, R, middle, default, default);
            }
            return b.ToMesh("Crystals");
        }
    }
}
