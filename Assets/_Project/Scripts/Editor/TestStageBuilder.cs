using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using ConceptHaus.Fighting.Game;
using ConceptHaus.Fighting.View;

namespace ConceptHaus.Fighting.Editor
{
    /// <summary>
    /// Builds (or rebuilds) the greybox test stage: floor, invisible side walls, side-view camera,
    /// lighting and two placeholder fighters wired to the fighter input actions.
    /// Menu: Concept Haus > Build Test Stage.
    /// </summary>
    public static class TestStageBuilder
    {
        public const string ScenePath = "Assets/_Project/Scenes/TestStage.unity";
        const string ControlsPath = "Assets/_Project/Input/FighterControls.inputactions";
        const string MaterialsDir = "Assets/_Project/Art/Materials";
        const float StageHalfWidth = 10f;

        [MenuItem("Concept Haus/Build Test Stage")]
        public static void Build()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            BuildScene();
        }

        /// <summary>Non-interactive entry point (used from the CLI).</summary>
        public static string BuildScene()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var floorMat = GetOrCreateMaterial("M_TestFloor", new Color(0.32f, 0.34f, 0.38f));
            var lineMat = GetOrCreateMaterial("M_TestCentreLine", new Color(0.95f, 0.8f, 0.2f));
            var p1Mat = GetOrCreateMaterial("M_P1_Blue", new Color(0.2f, 0.45f, 0.95f));
            var p2Mat = GetOrCreateMaterial("M_P2_Red", new Color(0.9f, 0.22f, 0.2f));
            var backdropMat = GetOrCreateMaterial("M_TestBackdrop", new Color(0.18f, 0.2f, 0.26f));

            // --- Lighting ---
            var sun = new GameObject("Directional Light").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.intensity = 1.2f;
            sun.shadows = LightShadows.Soft;
            sun.transform.rotation = Quaternion.Euler(45f, -30f, 0f);
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.55f, 0.6f, 0.7f);
            RenderSettings.ambientEquatorColor = new Color(0.35f, 0.35f, 0.4f);
            RenderSettings.ambientGroundColor = new Color(0.2f, 0.2f, 0.2f);

            // --- Stage ---
            var stage = new GameObject("Stage");
            var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            floor.name = "Floor";
            floor.transform.SetParent(stage.transform);
            floor.transform.localPosition = new Vector3(0f, -0.5f, 0f);
            floor.transform.localScale = new Vector3(StageHalfWidth * 2f, 1f, 6f);
            floor.GetComponent<Renderer>().sharedMaterial = floorMat;

            var centre = GameObject.CreatePrimitive(PrimitiveType.Cube);
            centre.name = "CentreLine";
            centre.transform.SetParent(stage.transform);
            centre.transform.localPosition = new Vector3(0f, 0.005f, 0f);
            centre.transform.localScale = new Vector3(0.08f, 0.01f, 6f);
            centre.GetComponent<Renderer>().sharedMaterial = lineMat;
            Object.DestroyImmediate(centre.GetComponent<Collider>());

            var backdrop = GameObject.CreatePrimitive(PrimitiveType.Quad);
            backdrop.name = "Backdrop";
            backdrop.transform.SetParent(stage.transform);
            backdrop.transform.localPosition = new Vector3(0f, 4f, 3f);
            backdrop.transform.localScale = new Vector3(StageHalfWidth * 2.6f, 10f, 1f);
            backdrop.GetComponent<Renderer>().sharedMaterial = backdropMat;
            Object.DestroyImmediate(backdrop.GetComponent<Collider>());

            CreateWall(stage.transform, "Wall_Left", -StageHalfWidth - 0.5f);
            CreateWall(stage.transform, "Wall_Right", StageHalfWidth + 0.5f);

            // --- Fighters ---
            var controls = AssetDatabase.LoadAssetAtPath<InputActionAsset>(ControlsPath);
            var p1 = CreateFighter("Fighter_P1", new Vector3(-2f, 1f, 0f), p1Mat);
            var p2 = CreateFighter("Fighter_P2", new Vector3(2f, 1f, 0f), p2Mat);
            p1.GetComponent<TestFighterMover>().Configure(controls, "KeyboardP1", p2.transform);
            p2.GetComponent<TestFighterMover>().Configure(controls, "KeyboardP2", p1.transform);

            // --- Camera ---
            var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
            var cam = camGo.AddComponent<Camera>();
            cam.fieldOfView = 40f;
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 100f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.1f, 0.11f, 0.14f);
            camGo.AddComponent<AudioListener>();
            camGo.transform.SetPositionAndRotation(new Vector3(0f, 1.6f, -7f), Quaternion.identity);
            var fightCam = camGo.AddComponent<FightCamera>();
            fightCam.SetTargets(p1.transform, p2.transform);
            fightCam.SetStageLimits(-StageHalfWidth, StageHalfWidth);

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, ScenePath);
            AddToBuildSettings(ScenePath);
            return ScenePath;
        }

        static GameObject CreateFighter(string name, Vector3 position, Material mat)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            go.name = name;
            go.transform.position = position;
            go.GetComponent<Renderer>().sharedMaterial = mat;

            // Nose marker shows facing direction.
            var nose = GameObject.CreatePrimitive(PrimitiveType.Cube);
            nose.name = "FacingMarker";
            nose.transform.SetParent(go.transform, false);
            nose.transform.localPosition = new Vector3(0f, 0.5f, 0.5f);
            nose.transform.localScale = new Vector3(0.2f, 0.2f, 0.3f);
            Object.DestroyImmediate(nose.GetComponent<Collider>());

            var rb = go.AddComponent<Rigidbody>();
            rb.mass = 70f;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode.Continuous;
            go.AddComponent<TestFighterMover>();
            return go;
        }

        static void CreateWall(Transform parent, string name, float x)
        {
            var wall = new GameObject(name);
            wall.transform.SetParent(parent);
            wall.transform.localPosition = new Vector3(x, 5f, 0f);
            var box = wall.AddComponent<BoxCollider>();
            box.size = new Vector3(1f, 10f, 6f);
            // Frictionless so fighters slide down walls instead of sticking.
            box.sharedMaterial = GetOrCreateNoFriction();
        }

        static PhysicsMaterial GetOrCreateNoFriction()
        {
            string path = $"{MaterialsDir}/PM_NoFriction.physicMaterial";
            var pm = AssetDatabase.LoadAssetAtPath<PhysicsMaterial>(path);
            if (pm != null) return pm;
            pm = new PhysicsMaterial("PM_NoFriction")
            {
                dynamicFriction = 0f, staticFriction = 0f,
                frictionCombine = PhysicsMaterialCombine.Minimum
            };
            AssetDatabase.CreateAsset(pm, path);
            return pm;
        }

        static Material GetOrCreateMaterial(string name, Color color)
        {
            string path = $"{MaterialsDir}/{name}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, path);
            }
            mat.SetColor("_BaseColor", color);
            mat.color = color;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        static void AddToBuildSettings(string path)
        {
            var scenes = new System.Collections.Generic.List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            if (scenes.Exists(s => s.path == path)) return;
            scenes.Insert(0, new EditorBuildSettingsScene(path, true));
            EditorBuildSettings.scenes = scenes.ToArray();
        }
    }
}
