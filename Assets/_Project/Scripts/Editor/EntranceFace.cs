using System.Linq;
using UnityEngine;

namespace ConceptHaus.Fighting.Editor
{
    /// <summary>
    /// Closes the eyes and curls the mouth of a fighter for the entrance stills. The head has no face shapes: this moves the
    /// points of the upper lids down over the eyeballs, in the fighter's own copy of the body mesh. For the finished entrance the
    /// same movement belongs in the model as blend shapes.
    /// </summary>
    public sealed class EntranceFace
    {
        // The opening of the eye on the game's head, in metres: distance from the middle of the face, height of the upper and the lower rim.
        static readonly Vector3[] Rims =
        {
            new Vector3(0.0205f, 1.7278f, 1.7275f), new Vector3(0.0225f, 1.7302f, 1.7272f), new Vector3(0.0248f, 1.7322f, 1.7276f), new Vector3(0.0280f, 1.7343f, 1.7271f),
            new Vector3(0.0320f, 1.7356f, 1.7263f), new Vector3(0.0355f, 1.7361f, 1.7259f), new Vector3(0.0433f, 1.7361f, 1.7262f), new Vector3(0.0480f, 1.7348f, 1.7281f),
            new Vector3(0.0512f, 1.7330f, 1.7314f), new Vector3(0.0530f, 1.7322f, 1.7320f),
        };
        /// <summary>Height up to which the skin over the eye goes along, under the brow.</summary>
        const float Crease = 1.7480f;
        /// <summary>Thickness of a lid over the eye.</summary>
        const float Thick = 0.0012f;
        static readonly Vector2 Corner = new Vector2(0.0245f, 1.6500f), Cheek = new Vector2(0.036f, 1.674f);

        readonly SkinnedMeshRenderer _body;
        readonly Vector3[] _points, _normals, _plain;
        readonly bool[] _head;
        readonly Vector3 _eye;
        readonly float _front;

        public EntranceFace(SkinnedMeshRenderer body, Animator model)
        {
            _body = body;
            var mesh = body.sharedMesh;
            _points = mesh.vertices;
            _normals = mesh.normals;
            int head = System.Array.IndexOf(body.bones, model.GetBoneTransform(HumanBodyBones.Head));
            _head = mesh.boneWeights.Select(w => w.boneIndex0 == head).ToArray();
            Vector3[] Of(string part) => model.GetComponentsInChildren<SkinnedMeshRenderer>().First(r => r.name == part).sharedMesh.vertices.Where(p => p.x > 0f).ToArray();
            var ball = Of("Eyeballs");
            _eye = new Vector3((ball.Min(p => p.x) + ball.Max(p => p.x)) * 0.5f, (ball.Min(p => p.y) + ball.Max(p => p.y)) * 0.5f, ball.Max(p => p.z));
            _front = Of("Cornea").Min(p => p.z);
            _plain = Smoothed(mesh, _points);
        }

        static Vector3[] Smoothed(Mesh like, Vector3[] points)
        {
            var copy = Object.Instantiate(like);
            copy.vertices = points;
            copy.RecalculateNormals();
            var normals = copy.normals;
            Object.DestroyImmediate(copy);
            return normals;
        }

        /// <summary>lids: 0 open to 1 closed. smile: 0 none to 1 a grin, more on the fighter's left.</summary>
        public void Set(float lids, float smile)
        {
            var at = (Vector3[])_points.Clone();
            for (int i = 0; i < at.Length; i++)
            {
                if (!_head[i] || at[i].z > -0.06f) continue;
                if (lids > 0f) at[i] = Lid(at[i], lids);
                if (smile > 0f) at[i] = Grin(at[i], smile);
            }
            var turned = Smoothed(_body.sharedMesh, at);
            var normals = (Vector3[])_normals.Clone();
            for (int i = 0; i < at.Length; i++)
                if (at[i] != _points[i] || (turned[i] - _plain[i]).sqrMagnitude > 1e-6f) normals[i] = (normals[i] + turned[i] - _plain[i]).normalized;
            _body.sharedMesh.vertices = at;
            _body.sharedMesh.normals = normals;
        }

        Vector3 Lid(Vector3 p, float lids)
        {
            float x = Mathf.Abs(p.x);
            if (x < Rims[0].x || x > Rims[Rims.Length - 1].x || p.y > Crease || p.z > -0.095f) return p;
            int k = 0;
            while (x > Rims[k + 1].x) k++;
            Vector3 rim = Vector3.Lerp(Rims[k], Rims[k + 1], Mathf.InverseLerp(Rims[k].x, Rims[k + 1].x, x));
            if (p.y < rim.y - 0.0012f) return p; // the lower lid stays
            float share = Mathf.Clamp01((Crease - p.y) / (Crease - rim.y));
            share *= share * (3f - 2f * share) * 0.35f + 0.65f;
            p.y -= (rim.y - rim.z + 0.0002f) * share * lids;
            // over the round of the eye, not through it
            float deep = _front - Thick, wide = 0.0225f;
            float off = new Vector2(x - _eye.x, (p.y - _eye.y) * 0.9f).sqrMagnitude / (wide * wide);
            float skin = deep + wide * (1f - Mathf.Sqrt(Mathf.Max(0f, 1f - off)));
            float corner = Mathf.SmoothStep(0f, 1f, Mathf.Min(x - Rims[0].x, Rims[Rims.Length - 1].x - x) / 0.007f);
            p.z = Mathf.Lerp(p.z, Mathf.Min(p.z, skin), share * lids * corner);
            return p;
        }

        static Vector3 Grin(Vector3 p, float smile)
        {
            float own = smile * (p.x < 0f ? 1f : 0.6f), side = Mathf.Sign(p.x);
            var q = new Vector2(Mathf.Abs(p.x), p.y);
            float corner = Mathf.Exp(-(q - Corner).sqrMagnitude / (2f * 0.0085f * 0.0085f)) * own, cheek = Mathf.Exp(-(q - Cheek).sqrMagnitude / (2f * 0.012f * 0.012f)) * own;
            return p + new Vector3(side * 0.0075f * corner, 0.0115f * corner + 0.0040f * cheek, 0.0035f * corner - 0.0040f * cheek);
        }
    }
}
