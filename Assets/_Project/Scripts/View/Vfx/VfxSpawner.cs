using System.Collections.Generic;
using ConceptHaus.Fighting.View.Sound;
using UnityEngine;

namespace ConceptHaus.Fighting.View.Vfx
{
    /// <summary>
    /// Pooled spawner for library effects. One-shots return to the pool by themselves; looping effects
    /// (auras, projectiles, barriers) are returned after the caller stops them.
    /// <code>
    /// var orb = spawner.Spawn(VfxIds.KaitoKiOrb, pos, faceLeft);   // follow it with orb.transform
    /// orb.Stop();                                                  // when the projectile ends
    /// </code>
    /// </summary>
    public sealed class VfxSpawner : MonoBehaviour
    {
        [SerializeField] VfxLibrary library;
        [SerializeField] int prewarmPerEffect;

        readonly Dictionary<string, Stack<VfxEffect>> _free = new Dictionary<string, Stack<VfxEffect>>();

        public VfxLibrary Library
        {
            get => library;
            set => library = value;
        }

        void Awake()
        {
            if (library == null || prewarmPerEffect <= 0) return;
            foreach (var e in library.Entries)
                for (int i = 0; i < prewarmPerEffect; i++) Release(Create(e.id));
        }

        /// <summary>An effect is heard as well as seen when the Effects bank has a sound of the same id; a looping one ends with it.</summary>
        /// <param name="silent">Without its sound: warmed up out of sight, or part of a film with sound of its own.</param>
        public VfxEffect Spawn(string id, Vector3 position, bool faceLeft = false, Transform follow = null, bool silent = false)
        {
            var fx = Take(id);
            if (fx == null) return null;
            var t = fx.transform;
            t.SetParent(follow != null ? follow : transform, false);
            if (follow != null) t.localPosition = Vector3.zero;
            else t.position = position;
            fx.SetFacing(faceLeft);
            fx.gameObject.SetActive(true);
            fx.Play();
            if (!silent) fx.Sound = GameSound.PlayAt(SoundArea.Effects, id, t.position);
            return fx;
        }

        /// <summary>Makes one more instance ahead of time, so the first few hits of a match do not have to.</summary>
        public void PrewarmOne(string id)
        {
            if (library != null && library.Get(id) != null) Release(Create(id));
        }

        /// <summary>Takes every painted effect off the screen at once.</summary>
        public void CutPaint()
        {
            foreach (var fx in GetComponentsInChildren<VfxEffect>())
                if (fx.GetComponentInChildren<VfxPaintPart>(true) != null) fx.Cut();
        }

        VfxEffect Take(string id)
        {
            if (_free.TryGetValue(id, out var stack) && stack.Count > 0) return stack.Pop();
            return Create(id);
        }

        VfxEffect Create(string id)
        {
            var prefab = library != null ? library.Get(id) : null;
            if (prefab == null)
            {
                Debug.LogWarning($"VfxSpawner: no effect '{id}' in the library.");
                return null;
            }
            var fx = Instantiate(prefab, transform);
            fx.Id = id;
            fx.Finished += Release;
            fx.gameObject.SetActive(false);
            return fx;
        }

        void Release(VfxEffect fx)
        {
            if (fx == null) return;
            fx.Silence();
            fx.gameObject.SetActive(false);
            fx.transform.SetParent(transform, false);
            if (!_free.TryGetValue(fx.Id, out var stack)) _free[fx.Id] = stack = new Stack<VfxEffect>();
            stack.Push(fx);
        }
    }
}
