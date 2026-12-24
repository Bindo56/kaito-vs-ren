using ConceptHaus.Fighting.Sim;
using UnityEngine;

namespace ConceptHaus.Fighting.View
{
    /// <summary>
    /// For the bare test stage, which has no effects: shows the sim's projectiles with a fixed pool of placeholder spheres (one per projectile slot),
    /// tinted by owner. Reads state only; nothing is created or destroyed while the match runs.
    /// </summary>
    public sealed class ProjectileView : MonoBehaviour
    {
        [SerializeField] MonoBehaviour stateProvider;
        [SerializeField] Color p1Color = new Color(0.35f, 0.7f, 1f);
        [SerializeField] Color p2Color = new Color(1f, 0.45f, 0.2f);
        [SerializeField] float diameter = 0.45f;

        IMatchStateProvider _provider;
        readonly Transform[] _pool = new Transform[ProjectileSet.Capacity];
        readonly Renderer[] _renderers = new Renderer[ProjectileSet.Capacity];
        MaterialPropertyBlock _block;
        static readonly int ColorId = Shader.PropertyToID("_BaseColor");

        public void SetProvider(IMatchStateProvider provider)
        {
            _provider = provider;
            stateProvider = provider as MonoBehaviour;
        }

        void Awake()
        {
            _provider ??= stateProvider as IMatchStateProvider;
            _block = new MaterialPropertyBlock();
            for (int i = 0; i < _pool.Length; i++)
            {
                var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                go.name = $"Projectile {i}";
                Destroy(go.GetComponent<Collider>());
                go.transform.SetParent(transform, false);
                go.transform.localScale = Vector3.one * diameter;
                go.SetActive(false);
                _pool[i] = go.transform;
                _renderers[i] = go.GetComponent<Renderer>();
            }
        }

        void LateUpdate()
        {
            if (_provider == null) return;
            var projectiles = _provider.State.Projectiles;
            for (int i = 0; i < _pool.Length; i++)
            {
                var p = ProjectileSet.At(ref projectiles, i);
                var t = _pool[i];
                if (t.gameObject.activeSelf != p.Active) t.gameObject.SetActive(p.Active);
                if (!p.Active) continue;
                t.position = SimSpace.ToWorld(p.X, p.Y);
                _block.SetColor(ColorId, p.Owner == 0 ? p1Color : p2Color);
                _renderers[i].SetPropertyBlock(_block);
            }
        }
    }
}
