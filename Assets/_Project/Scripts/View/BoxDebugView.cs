using ConceptHaus.Fighting.Sim;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;

namespace ConceptHaus.Fighting.View
{
    /// <summary>
    /// F1 toggles the collision box overlay: pushboxes in yellow, the stage walls and each fighter's origin,
    /// plus a readout of frame, actions and state hash. Hurt, hit and throw boxes join with the combat core.
    /// </summary>
    public sealed class BoxDebugView : MonoBehaviour
    {
        static readonly Color PushColor = new Color(1f, 0.9f, 0.1f, 1f);
        static readonly Color WallColor = new Color(1f, 1f, 1f, 0.6f);
        static readonly Color OriginColor = new Color(0.2f, 1f, 1f, 1f);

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

            DrawBox(Positioning.Pushbox(s.P1, c), PushColor);
            DrawBox(Positioning.Pushbox(s.P2, c), PushColor);
            DrawCross(s.P1.X, s.P1.Y, OriginColor);
            DrawCross(s.P2.X, s.P2.Y, OriginColor);
            DrawWall(-c.StageHalfWidth);
            DrawWall(c.StageHalfWidth);

            GL.End();
            GL.PopMatrix();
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
            $"facing {(f.Facing > 0 ? "R" : "L")}  buffer {f.Buffered}";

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
