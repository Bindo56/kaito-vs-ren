using System.Collections.Generic;
using UnityEngine;

namespace ConceptHaus.Fighting.View.Outfit
{
    /// <summary>
    /// Modular fighter: one bare body with the Humanoid skeleton, plus clothing pieces that are skinned to the
    /// same skeleton. <see cref="Wear"/> binds a piece's skinned meshes to the body's bones (so every piece bends
    /// with the body and plays every clip), grafts the piece's own extra bones (Phys_* rope tails) onto the body,
    /// and hides the skin the outfit covers by dropping those body triangles from a per-fighter copy of the mesh.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ModularOutfit : MonoBehaviour
    {
        /// <summary>Body UV channel that carries the hide bits (Blender's UV3_Hide layer).</summary>
        public const int HideChannel = 2;

        [System.Serializable]
        public sealed class Worn
        {
            public OutfitPiece piece;
            public GameObject root;
        }

        [Tooltip("The bare body's skin renderer; its UV3 channel says which outfit areas cover each vertex.")]
        public SkinnedMeshRenderer body;
        [Tooltip("Pieces worn now, one per slot.")]
        public List<Worn> worn = new List<Worn>();

        Mesh _sourceMesh, _maskedMesh;
        int _appliedMask = -1;

        void Awake() => Refresh();

        /// <summary>Wears a piece, replacing the one in its slot. Returns the new piece's root object.</summary>
        public GameObject Wear(OutfitPiece piece)
        {
            if (piece == null || piece.model == null) return null;
            Remove(piece.slot);

            var instance = Instantiate(piece.model, transform);
            instance.name = piece.name;
            Bind(instance);
            worn.Add(new Worn { piece = piece, root = instance });
            Refresh();
            return instance;
        }

        /// <summary>Takes off whatever is worn in a slot.</summary>
        public void Remove(string slot)
        {
            for (int i = worn.Count - 1; i >= 0; i--)
            {
                if (worn[i].piece != null && worn[i].piece.slot != slot) continue;
                if (worn[i].root != null) Kill(worn[i].root);
                worn.RemoveAt(i);
            }
            Refresh();
        }

        public bool IsWorn(string slot) => worn.Exists(w => w.piece != null && w.piece.slot == slot);

        /// <summary>Re-applies piece visibility and the body skin mask after the worn list changed.</summary>
        public void Refresh()
        {
            int mask = 0;
            var covered = new HashSet<string>();
            foreach (var w in worn)
            {
                if (w.piece == null) continue;
                mask |= w.piece.hideBits;
                foreach (var s in w.piece.hidesSlots) covered.Add(s);
            }
            foreach (var w in worn)
                if (w.root != null && w.piece != null) w.root.SetActive(!covered.Contains(w.piece.slot));
            ApplyMask(mask);
        }

        // ------------------------------------------------------------------ binding

        void Bind(GameObject instance)
        {
            var bones = new Dictionary<string, Transform>();
            foreach (var t in GetComponentsInChildren<Transform>(true))
                if (!t.IsChildOf(instance.transform) && !bones.ContainsKey(t.name)) bones[t.name] = t;

            var renderers = instance.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            // Extra bones (rope tails) that the body lacks move onto the body, parents first.
            foreach (var smr in renderers)
                foreach (var b in smr.bones)
                    Graft(b, bones, instance.transform);

            foreach (var smr in renderers)
            {
                var src = smr.bones;
                var dst = new Transform[src.Length];
                for (int i = 0; i < src.Length; i++)
                    dst[i] = src[i] != null && bones.TryGetValue(src[i].name, out var t) ? t : null;
                smr.bones = dst;
                if (smr.rootBone != null && bones.TryGetValue(smr.rootBone.name, out var root)) smr.rootBone = root;
                if (body != null) smr.localBounds = body.localBounds;
                smr.transform.SetParent(instance.transform, false);
            }

            // The piece's own skeleton copy is no longer used.
            var dead = new List<GameObject>();
            foreach (Transform c in instance.transform)
                if (c.GetComponent<SkinnedMeshRenderer>() == null) dead.Add(c.gameObject);
            foreach (var d in dead) Kill(d);
        }

        static void Graft(Transform bone, Dictionary<string, Transform> bones, Transform pieceRoot)
        {
            if (bone == null || bones.ContainsKey(bone.name)) return;
            var parent = bone.parent;
            if (parent == null || parent == pieceRoot) return;
            Graft(parent, bones, pieceRoot);
            if (!bones.TryGetValue(parent.name, out var newParent)) return;
            bone.SetParent(newParent, true);
            bones[bone.name] = bone;
        }

        // ------------------------------------------------------------------ skin mask

        void ApplyMask(int mask)
        {
            if (body == null || mask == _appliedMask) return;
            if (_sourceMesh == null) _sourceMesh = body.sharedMesh;
            if (_sourceMesh == null) return;
            _appliedMask = mask;
            if (mask == 0 || !_sourceMesh.isReadable)
            {
                body.sharedMesh = _sourceMesh;
                return;
            }

            var uv = new List<Vector2>();
            _sourceMesh.GetUVs(HideChannel, uv);
            if (uv.Count != _sourceMesh.vertexCount)
            {
                body.sharedMesh = _sourceMesh;
                return;
            }
            var hidden = new bool[uv.Count];
            for (int i = 0; i < uv.Count; i++)
                hidden[i] = ((int)Mathf.Round(uv[i].x) & mask) != 0;
            var tucked = KeepARim(hidden);

            if (_maskedMesh == null)
            {
                _maskedMesh = Instantiate(_sourceMesh);
                _maskedMesh.name = _sourceMesh.name + " (outfit mask)";
                _maskedMesh.hideFlags = HideFlags.DontSave;
            }
            _maskedMesh.vertices = tucked;
            for (int s = 0; s < _sourceMesh.subMeshCount; s++)
            {
                var tris = _sourceMesh.GetTriangles(s);
                var keep = new List<int>(tris.Length);
                for (int i = 0; i < tris.Length; i += 3)
                {
                    // a triangle goes only when all its corners are covered, so the edge of the cut stays under cloth
                    if (hidden[tris[i]] && hidden[tris[i + 1]] && hidden[tris[i + 2]]) continue;
                    keep.Add(tris[i]); keep.Add(tris[i + 1]); keep.Add(tris[i + 2]);
                }
                _maskedMesh.SetTriangles(keep, s, false);
            }
            body.sharedMesh = _maskedMesh;
        }

        /// <summary>Rows of covered skin that stay past the edge of the cut, and how far each is tucked in further than the one before, in metres.</summary>
        const int Rim = 2;
        const float Tuck = 0.006f;

        /// <summary>
        /// A cuff or a hem stands off the skin, and a look in under it met the ragged edge of the cut. Takes a few rows of
        /// covered skin off <paramref name="hidden"/> and returns the vertices with those rows drawn in, clear of the cloth.
        /// </summary>
        Vector3[] KeepARim(bool[] hidden)
        {
            var at = _sourceMesh.vertices;
            var normals = _sourceMesh.normals;
            // corners that share a spot are split along the texture seams: they go together
            var spots = new Dictionary<Vector3Int, int>();
            var spot = new int[at.Length];
            for (int i = 0; i < at.Length; i++)
            {
                var key = Vector3Int.RoundToInt(at[i] * 20000f);
                if (!spots.TryGetValue(key, out spot[i])) spots[key] = spot[i] = spots.Count;
            }
            var row = new int[spots.Count]; // 0 on show, then the rows under the cloth, counted from the edge
            for (int i = 0; i < at.Length; i++) row[spot[i]] = hidden[i] ? int.MaxValue : row[spot[i]];
            for (int i = 0; i < at.Length; i++) if (!hidden[i]) row[spot[i]] = 0;

            var triangles = _sourceMesh.triangles;
            for (int r = 1; r <= Rim; r++)
                for (int i = 0; i < triangles.Length; i += 3)
                {
                    int a = spot[triangles[i]], b = spot[triangles[i + 1]], c = spot[triangles[i + 2]];
                    if (Mathf.Min(row[a], row[b], row[c]) != r - 1) continue;
                    if (row[a] > r) row[a] = r;
                    if (row[b] > r) row[b] = r;
                    if (row[c] > r) row[c] = r;
                }
            for (int i = 0; i < at.Length; i++)
            {
                int r = row[spot[i]];
                if (!hidden[i] || r > Rim) continue;
                hidden[i] = false;
                if (r > 0 && i < normals.Length) at[i] -= normals[i] * (Tuck * r);
            }
            return at;
        }

        // ------------------------------------------------------------------ the face

        /// <summary>Body blend shapes of the face: lids half way and closed, and a grin that is stronger on one side.</summary>
        public const string LidsHalf = "LidsHalf", LidsClosed = "Lids", Grin = "Grin";

        /// <summary>Lids from 0 open to 1 closed, over the ball of the eye; grin from 0 to 1.</summary>
        public void SetFace(float lids, float grin)
        {
            if (body == null || body.sharedMesh == null) return;
            lids = Mathf.Clamp01(lids);
            Weigh(LidsHalf, 1f - Mathf.Abs(lids * 2f - 1f));
            Weigh(LidsClosed, lids * 2f - 1f);
            Weigh(Grin, grin);
        }

        void Weigh(string shape, float weight)
        {
            int index = body.sharedMesh.GetBlendShapeIndex(shape);
            if (index < 0) return;
            weight = Mathf.Clamp01(weight) * 100f;
            if (body.GetBlendShapeWeight(index) != weight) body.SetBlendShapeWeight(index, weight);
        }

        // ------------------------------------------------------------------ closed fists

        /// <summary>Body blend shapes (Blender's shape keys) with the flesh a closed hand squeezes up between palm and fingers.</summary>
        public const string LeftFist = "Fist_L", RightFist = "Fist_R";
        /// <summary>Bend of the middle finger's first two joints, in degrees, from which that flesh rises, and at which it is all there.</summary>
        const float FistFrom = 165f, FistFull = 205f;

        /// <summary>Fills both hands as far as they are closed. Call after posing the body.</summary>
        public void ShapeFists(Animator animator)
        {
            if (body == null || body.sharedMesh == null || body.sharedMesh.blendShapeCount == 0 || animator == null || !animator.isHuman) return;
            ShapeFist(animator, LeftFist, HumanBodyBones.LeftHand, HumanBodyBones.LeftMiddleProximal, HumanBodyBones.LeftMiddleIntermediate, HumanBodyBones.LeftMiddleDistal);
            ShapeFist(animator, RightFist, HumanBodyBones.RightHand, HumanBodyBones.RightMiddleProximal, HumanBodyBones.RightMiddleIntermediate, HumanBodyBones.RightMiddleDistal);
        }

        void ShapeFist(Animator animator, string shape, HumanBodyBones hand, HumanBodyBones knuckle, HumanBodyBones middle, HumanBodyBones end)
        {
            int index = body.sharedMesh.GetBlendShapeIndex(shape);
            if (index < 0) return;
            Vector3 a = animator.GetBoneTransform(hand).position, b = animator.GetBoneTransform(knuckle).position;
            Vector3 c = animator.GetBoneTransform(middle).position, d = animator.GetBoneTransform(end).position;
            float bend = Vector3.Angle(b - a, c - b) + Vector3.Angle(c - b, d - c);
            body.SetBlendShapeWeight(index, 100f * Mathf.SmoothStep(0f, 1f, (bend - FistFrom) / (FistFull - FistFrom)));
        }

        /// <summary>Puts the body's imported mesh back (before saving a prefab: the masked copy is never saved).</summary>
        public void RestoreSourceMesh()
        {
            if (body != null && _sourceMesh != null) body.sharedMesh = _sourceMesh;
            _appliedMask = -1;
        }

        /// <summary>The whole body mesh, covered skin included.</summary>
        public Mesh SourceMesh => _sourceMesh != null ? _sourceMesh : body != null ? body.sharedMesh : null;

        /// <summary>Triangles of the body drawn now (for tests and the editor preview).</summary>
        public int VisibleBodyTriangles => body == null || body.sharedMesh == null ? 0 : CountTriangles(body.sharedMesh);

        static int CountTriangles(Mesh m)
        {
            int n = 0;
            for (int s = 0; s < m.subMeshCount; s++) n += (int)m.GetIndexCount(s) / 3;
            return n;
        }

        static void Kill(Object o)
        {
            if (Application.isPlaying) Destroy(o); else DestroyImmediate(o);
        }

        void OnDestroy()
        {
            if (_maskedMesh != null) Kill(_maskedMesh);
        }
    }
}
