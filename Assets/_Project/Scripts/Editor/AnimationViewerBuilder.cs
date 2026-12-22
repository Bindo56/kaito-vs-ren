using ConceptHaus.Fighting.View;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace ConceptHaus.Fighting.Editor
{
    /// <summary>Builds the AnimationViewer scene: both fighters facing each other and the F2 clip menu.</summary>
    public static class AnimationViewerBuilder
    {
        public const string ScenePath = "Assets/_Project/Scenes/AnimationViewer.unity";
        const string KaitoSet = "Assets/_Project/ScriptableObjects/Animation/Kaito_Animations.asset";
        const string RenSet = "Assets/_Project/ScriptableObjects/Animation/Ren_Animations.asset";

        [MenuItem("Concept Haus/Animation/Build Animation Viewer Scene")]
        static void BuildMenu()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            BuildScene(true);
        }

        public static string BuildScene(bool open)
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var sun = new GameObject("Directional Light").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.intensity = 1.2f;
            sun.shadows = LightShadows.Soft;
            sun.transform.rotation = Quaternion.Euler(45f, -30f, 0f);
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.55f, 0.6f, 0.7f);
            RenderSettings.ambientEquatorColor = new Color(0.35f, 0.35f, 0.4f);
            RenderSettings.ambientGroundColor = new Color(0.2f, 0.2f, 0.2f);

            var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            floor.name = "Floor";
            floor.transform.position = new Vector3(0f, -0.5f, 0f);
            floor.transform.localScale = new Vector3(10f, 1f, 6f);
            var floorMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Art/Materials/M_TestFloor.mat"); // made by the test stage builder
            if (floorMat != null) floor.GetComponent<Renderer>().sharedMaterial = floorMat;
            Object.DestroyImmediate(floor.GetComponent<Collider>());

            var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.1f, 0.11f, 0.14f);
            cam.fieldOfView = 35f;
            camGo.transform.position = new Vector3(0.4f, 1.15f, -5.2f);
            camGo.transform.rotation = Quaternion.Euler(4f, 0f, 0f);

            var viewer = new GameObject("AnimationViewer").AddComponent<AnimationViewer>();
            var kaito = Spawn("Kaito", TestStageBuilder.KaitoModelPath, new Vector3(-0.6f, 0f, 0f), 90f);
            var ren = Spawn("Ren", TestStageBuilder.RenModelPath, new Vector3(1.4f, 0f, 0f), -90f);

            var so = new SerializedObject(viewer);
            var list = so.FindProperty("fighters");
            list.arraySize = 2;
            Fill(list.GetArrayElementAtIndex(0), "Kaito", kaito, KaitoSet, MoveSets.MoveSetGenerator.KaitoCharacterPath);
            Fill(list.GetArrayElementAtIndex(1), "Ren", ren, RenSet, MoveSets.MoveSetGenerator.RenCharacterPath);
            so.ApplyModifiedPropertiesWithoutUndo();

            EditorSceneManager.SaveScene(scene, ScenePath);
            if (!open) EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            return ScenePath;
        }

        static Animator Spawn(string name, string modelPath, Vector3 position, float yaw)
        {
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(modelPath);
            if (asset == null)
            {
                Debug.LogWarning($"Animation viewer: {modelPath} not found, {name} left out");
                return null;
            }
            var model = (GameObject)PrefabUtility.InstantiatePrefab(asset);
            model.name = name;
            model.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
            // The right-hand fighter faces left and is mirrored, as in a fight (FighterView.PoseScale).
            model.transform.localScale = FighterView.PoseScale(Vector3.one, yaw < 0f);
            var animator = model.GetComponent<Animator>() ?? model.AddComponent<Animator>();
            animator.applyRootMotion = false;
            animator.runtimeAnimatorController = null;
            return animator;
        }

        static void Fill(SerializedProperty element, string name, Animator animator, string setPath, string characterPath)
        {
            element.FindPropertyRelative("name").stringValue = name;
            element.FindPropertyRelative("animator").objectReferenceValue = animator;
            element.FindPropertyRelative("animations").objectReferenceValue =
                AssetDatabase.LoadAssetAtPath<FighterAnimationSet>(setPath);
            element.FindPropertyRelative("character").objectReferenceValue =
                AssetDatabase.LoadAssetAtPath<ConceptHaus.Fighting.Data.CharacterData>(characterPath);
        }
    }
}
