using ConceptHaus.Fighting.Sim;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;

namespace ConceptHaus.Fighting.View
{
    /// <summary>
    /// F1 toggles the collision box overlay: pushboxes in yellow, hurtboxes in blue, active hitboxes in red,
    /// throw ranges in magenta, projectiles, the stage walls and each fighter's origin, plus a readout of
    /// frame, actions, stun and state hash.
    /// </summary>
    public sealed class BoxDebugView : MonoBehaviour
    {
        static readonly Color PushColor = new Color(1f, 0.9f, 0.1f, 1f);
        static readonly Color WallColor = new Color(1f, 1f, 1f, 0.6f);
        static readonly Color OriginColor = new Color(0.2f, 1f, 1f, 1f);
        static readonly Color HurtColor = new Color(0.3f, 0.55f, 1f, 1f);
        static readonly Color HitColor = new Color(1f, 0.2f, 0.2f, 1f);
        static readonly Color ThrowColor = new Color(1f, 0.3f, 1f, 1f);
        static readonly Color InvulnColor = new Color(1f, 1f, 1f, 0.9f);

        [SerializeField] MonoBehaviour stateProvider;
        [SerializeField] bool visible;

        IMatchStateProvider _provider;
        Material _lineMaterial;
        GUIStyle _style;

        public bool Visible { get => visible; set => visible = value; }

        public void SetProvider(IMatchStateProvider provider)
        {
            _provider = provider;
            stateProvider = provider as MonoBehaviour;
        }

        void Awake() => _provider = stateProvider as IMatchStateProvider;

        void OnEnable() => RenderPipelineManager.endCameraRendering += OnEndCamera;
        void OnDisable() => RenderPipelineManager.endCameraRendering -= OnEndCamera;

        void Update()
        {
            var kb = Keyboard.current;
            if (kb != null && kb.f1Key.wasPressedThisFrame) visible = !visible;
        }

        void OnEndCamera(ScriptableRenderContext context, Camera cam)
        {
            if (!visible || _provider == null || cam.cameraType != CameraType.Game) return;
            EnsureMaterial();

            ref readonly var s = ref _provider.State;
            var c = _provider.Rules.Config;

            GL.PushMatrix();
            GL.LoadProjectionMatrix(cam.projectionMatrix);
            GL.modelview = cam.worldToCameraMatrix;
            _lineMaterial.SetPass(0);
            GL.Begin(GL.LINES);

            var data = _provider.Data;
            DrawFighter(s.P1, data.P1, c);
            DrawFighter(s.P2, data.P2, c);
            var projectiles = s.Projectiles; // read-only state: copy the small set to index it
            for (int i = 0; i < ProjectileSet.Capacity; i++)
            {
                var p = ProjectileSet.At(ref projectiles, i);
                if (p.Active) DrawBox(Projectiles.WorldBox(p, data), HitColor);
            }
            DrawCross(s.P1.X, s.P1.Y, OriginColor);
            DrawCross(s.P2.X, s.P2.Y, OriginColor);
            DrawWall(-c.StageHalfWidth);
            DrawWall(c.StageHalfWidth);

            GL.End();
            GL.PopMatrix();
        }

        static void DrawFighter(in FighterState f, CharacterTable t, in RulesConfig c)
        {
            DrawBox(Positioning.Pushbox(f, c), PushColor);

            var hurt = new BoxList();
            Boxes.Hurtboxes(f, t, ref hurt);
            bool invulnerable = (Boxes.Invulnerable(f, t, c) & Invulnerability.Strike) != 0;
            for (int i = 0; i < hurt.Count; i++) DrawBox(hurt[i], invulnerable ? InvulnColor : HurtColor);

            if (!f.InMove || !t.IsMove(f.Action)) return;
            var m = t.MoveFor(f.Action);
            for (int i = 0; i < m.Hits.Length; i++)
            {
                var h = m.Hits[i];
                if (f.ActionFrame >= h.From && f.ActionFrame <= h.To && (f.HitsLanded & (1 << i)) == 0)
                    DrawBox(Boxes.ToWorld(h.Box, f.X, f.Y, f.Facing), HitColor);
            }
            if (m.Throw != null && f.ActionFrame >= m.Startup && f.ActionFrame < m.Startup + m.Active)
                DrawBox(Boxes.ToWorld(m.Throw.Range, f.X, f.Y, f.Facing), ThrowColor);
        }

        void OnGUI()
        {
            if (!visible || _provider == null) return;
            _style ??= new GUIStyle(GUI.skin.label) { fontSize = 14, normal = { textColor = Color.white } };
            ref readonly var s = ref _provider.State;
            string sync = _provider.SyncTestEnabled ? $"   SyncTest mismatches: {_provider.SyncMismatches}" : string.Empty;
            GUI.Label(new Rect(10, 10, 900, 22), $"Frame {s.Frame}   Hash {_provider.StateHash:X8}{sync}", _style);
            GUI.Label(new Rect(10, 30, 900, 22), Describe("P1", s.P1), _style);
            GUI.Label(new Rect(10, 50, 900, 22), Describe("P2", s.P2), _style);
        }

        static string Describe(string label, in FighterState f) =>
            $"{label}  {f.ActionId} f{f.ActionFrame}  x {SimSpace.ToMeters(f.X):F2}  y {SimSpace.ToMeters(f.Y):F2}  " +
            $"facing {(f.Facing > 0 ? "R" : "L")}  stun {f.Stun}  hitstop {f.Hitstop}  juggle {f.Juggle}  buffer {f.Buffered}";

        static void DrawBox(in Box b, Color color)
        {
            GL.Color(color);
            Vector3 bl = SimSpace.ToWorld(b.Left, b.Bottom), br = SimSpace.ToWorld(b.Right, b.Bottom);
            Vector3 tl = SimSpace.ToWorld(b.Left, b.Top), tr = SimSpace.ToWorld(b.Right, b.Top);
            Line(bl, br); Line(br, tr); Line(tr, tl); Line(tl, bl);
        }

        static void DrawCross(int x, int y, Color color)
        {
            GL.Color(color);
            Vector3 p = SimSpace.ToWorld(x, y);
            const float s = 0.1f;
            Line(p + Vector3.left * s, p + Vector3.right * s);
            Line(p + Vector3.down * s, p + Vector3.up * s);
        }

        static void DrawWall(int x)
        {
            GL.Color(WallColor);
            Line(SimSpace.ToWorld(x, 0), SimSpace.ToWorld(x, Units.Cm(400)));
        }

        static void Line(Vector3 a, Vector3 b)
        {
            GL.Vertex(a);
            GL.Vertex(b);
        }

        void EnsureMaterial()
        {
            if (_lineMaterial != null) return;
            _lineMaterial = new Material(Shader.Find("Hidden/Internal-Colored")) { hideFlags = HideFlags.HideAndDontSave };
            _lineMaterial.SetInt("_ZTest", (int)CompareFunction.Always);
            _lineMaterial.SetInt("_ZWrite", 0);
            _lineMaterial.SetInt("_Cull", (int)CullMode.Off);
        }

        void OnDestroy()
        {
            if (_lineMaterial != null) DestroyImmediate(_lineMaterial);
        }
    }
}
