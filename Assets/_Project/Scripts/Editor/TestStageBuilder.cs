using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using ConceptHaus.Fighting.Data;
using ConceptHaus.Fighting.Game;
using ConceptHaus.Fighting.Sim;
using ConceptHaus.Fighting.View;

namespace ConceptHaus.Fighting.Editor
{
    /// <summary>
    /// Builds (or rebuilds) the greybox test stage: floor sized to the sim stage, side-view camera,
    /// lighting, two capsule fighters drawn from the sim, and the MatchRunner that ticks it all.
    /// Menu: Concept Haus > Build Test Stage. The same stage with the menu flow is the game's Main scene
    /// (Concept Haus > Build Main Scene); there the fighters come from the character roster at runtime.
    /// </summary>
    public static class TestStageBuilder
    {
        public const string ScenePath = "Assets/_Project/Scenes/TestStage.unity";
        const string ControlsPath = "Assets/_Project/Input/FighterControls.inputactions";
        const string MaterialsDir = "Assets/_Project/Art/Materials";
        public const string GameRulesPath = "Assets/_Project/ScriptableObjects/GameRules.asset";

        [MenuItem("Concept Haus/Build Test Stage")]
        public static void Build()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            BuildScene();
        }

        /// <summary>
        /// Non-interactive entry point (used from the CLI). <paramref name="includeModels"/> false builds the
        /// greybox-only stage, which needs no imported character art.
        /// </summary>
        public static string BuildScene(bool includeModels = true) => BuildStage(includeModels, ScenePath, Flow.None);

        public const string MainScenePath = "Assets/_Project/Scenes/Main.unity";
        public const string RosterPath = "Assets/_Project/ScriptableObjects/Characters/Roster.asset";

        [MenuItem("Concept Haus/Build Main Scene")]
        public static void BuildMain()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            BuildMainScene();
        }

        /// <summary>
        /// The game's first scene: the stage with title, menus, character select and results. Fighter models
        /// are not in the scene; the roster supplies them (<paramref name="includeModels"/> false leaves the
        /// roster's model slots empty, which shows the greybox).
        /// </summary>
        public static string BuildMainScene(bool includeModels = true)
        {
            GetOrCreateRoster(includeModels);
            return BuildStage(false, MainScenePath, Flow.Menus);
        }

        public const string PracticeScenePath = "Assets/_Project/Scenes/Practice.unity";

        [MenuItem("Concept Haus/Build Practice Scene")]
        public static void BuildPractice()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            BuildPracticeScene();
        }

        /// <summary>The stage with the F5 practice menu: P1 is played, P2 is the training dummy.</summary>
        public static string BuildPracticeScene() => BuildStage(false, PracticeScenePath, Flow.Practice);

        /// <summary>What starts the fight: nothing but the runner itself, the menus, or the practice room.</summary>
        enum Flow { None, Menus, Practice }

        /// <summary>Kaito and Ren with their data, clips and (when imported) models.</summary>
        public static CharacterRoster GetOrCreateRoster(bool includeModels = true)
        {
            var roster = AssetDatabase.LoadAssetAtPath<CharacterRoster>(RosterPath);
            if (roster == null)
            {
                roster = ScriptableObject.CreateInstance<CharacterRoster>();
                AssetDatabase.CreateAsset(roster, RosterPath);
            }
            var kaito = AssetDatabase.LoadAssetAtPath<CharacterData>(MoveSets.MoveSetGenerator.KaitoCharacterPath) ?? MoveSets.MoveSetGenerator.GenerateKaito();
            var ren = AssetDatabase.LoadAssetAtPath<CharacterData>(MoveSets.MoveSetGenerator.RenCharacterPath) ?? MoveSets.MoveSetGenerator.GenerateRen();
            roster.entries.Clear();
            roster.entries.Add(new CharacterRoster.Entry
            {
                displayName = "Kaito",
                tagline = "The storm in a closed fist",
                profile = "Height  178 cm      Weight  76 kg\nStyle  Storm-fist karate\nLikes  Mountain training at dawn\nDislikes  Shortcuts",
                character = kaito,
                model = includeModels ? AssetDatabase.LoadAssetAtPath<GameObject>(KaitoModel) : null,
                animations = AnimationSetGenerator.GetOrCreate(kaito),
                greyboxColor = new Color(0.2f, 0.45f, 0.95f),
                alternateTint = new Color(0.65f, 0.65f, 0.7f),
            });
            roster.entries.Add(new CharacterRoster.Entry
            {
                displayName = "Ren",
                tagline = "Fire that answers every challenge",
                profile = "Height  180 cm      Weight  79 kg\nStyle  Flame-heel karate\nLikes  A loud crowd\nDislikes  Losing to Kaito",
                character = ren,
                model = includeModels ? AssetDatabase.LoadAssetAtPath<GameObject>(RenModel) : null,
                animations = AnimationSetGenerator.GetOrCreate(ren),
                greyboxColor = new Color(0.9f, 0.22f, 0.2f),
                alternateTint = new Color(0.5f, 0.7f, 1f),
            });
            EditorUtility.SetDirty(roster);
            AssetDatabase.SaveAssets();
            return roster;
        }

        static string BuildStage(bool includeModels, string scenePath, Flow flow)
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var rules = GetOrCreateGameRules();
            float stageHalfWidth = SimSpace.ToMeters(rules.Bake().Config.StageHalfWidth);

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
            // 5 m past the walls: beyond anything the corner view, a super or a win shot in the corner can show
            float width = stageHalfWidth * 2f + 10f;
            var stage = new GameObject("Stage");
            var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            floor.name = "Floor";
            floor.transform.SetParent(stage.transform);
            floor.transform.localPosition = new Vector3(0f, -0.5f, 0f);
            floor.transform.localScale = new Vector3(width, 1f, 6f);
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
            backdrop.transform.localScale = new Vector3(width, 10f, 1f);
            backdrop.GetComponent<Renderer>().sharedMaterial = backdropMat;
            Object.DestroyImmediate(backdrop.GetComponent<Collider>());

            CreateWallMarker(stage.transform, "WallMarker_Left", -stageHalfWidth, lineMat);
            CreateWallMarker(stage.transform, "WallMarker_Right", stageHalfWidth, lineMat);

            // --- Fighters (positions come from the sim on the first frame) ---
            var controls = AssetDatabase.LoadAssetAtPath<InputActionAsset>(ControlsPath);
            var kaito = AssetDatabase.LoadAssetAtPath<CharacterData>(MoveSets.MoveSetGenerator.KaitoCharacterPath)
                        ?? MoveSets.MoveSetGenerator.GenerateKaito();
            var ren = AssetDatabase.LoadAssetAtPath<CharacterData>(MoveSets.MoveSetGenerator.RenCharacterPath)
                      ?? MoveSets.MoveSetGenerator.GenerateRen();
            var p1 = CreateFighter("Fighter_P1", new Vector3(-1.25f, 0f, 0f), p1Mat, includeModels ? KaitoModel : null, AnimationSetGenerator.GetOrCreate(kaito));
            var p2 = CreateFighter("Fighter_P2", new Vector3(1.25f, 0f, 0f), p2Mat, includeModels ? RenModel : null, AnimationSetGenerator.GetOrCreate(ren));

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
            fightCam.SetStageLimits(-stageHalfWidth, stageHalfWidth);

            // --- Match ---
            var match = new GameObject("Match");
            var runner = match.AddComponent<MatchRunner>();
            var so = new SerializedObject(runner);
            so.FindProperty("rules").objectReferenceValue = rules;
            so.FindProperty("p1Character").objectReferenceValue = kaito;
            so.FindProperty("p2Character").objectReferenceValue = ren;
            so.FindProperty("controls").objectReferenceValue = controls;
            so.FindProperty("p1View").objectReferenceValue = p1.GetComponent<FighterView>();
            so.FindProperty("p2View").objectReferenceValue = p2.GetComponent<FighterView>();
            so.FindProperty("fightCamera").objectReferenceValue = fightCam;
            so.ApplyModifiedPropertiesWithoutUndo();

            var debugView = match.AddComponent<BoxDebugView>();
            debugView.SetProvider(runner);
            var hud = match.AddComponent<FightHud>();
            hud.Bind(runner);
            hud.SetNames("KAITO", "REN");
            if (flow != Flow.None)
            {
                so = new SerializedObject(runner);
                so.FindProperty("roster").objectReferenceValue = AssetDatabase.LoadAssetAtPath<CharacterRoster>(RosterPath);
                so.FindProperty("autoStart").boolValue = false;
                so.ApplyModifiedPropertiesWithoutUndo();
                if (flow == Flow.Menus) new GameObject("Game Flow").AddComponent<GameFlow>().Bind(runner, hud);
                else new GameObject("Practice Room").AddComponent<PracticeRoom>().Bind(runner, hud, debugView, controls);
            }
            var effects = new GameObject("Effects").AddComponent<EventPlayer>();
            effects.Bind(runner, fightCam, GetOrCreateSparkMaterial(), p1.transform, p2.transform);
            var projectiles = new GameObject("Projectiles").AddComponent<ProjectileView>();
            projectiles.SetProvider(runner);

            // The effect library, when built, replaces the placeholder sparks and projectile spheres.
            var library = AssetDatabase.LoadAssetAtPath<ConceptHaus.Fighting.View.Vfx.VfxLibrary>(VfxLibraryPath);
            if (library != null)
            {
                var spawner = new GameObject("VFX").AddComponent<ConceptHaus.Fighting.View.Vfx.VfxSpawner>();
                spawner.Library = library;
                effects.SetVfx(spawner);
                projectiles.enabled = false;
            }

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, scenePath);
            AddToBuildSettings(scenePath);
            return scenePath;
        }

        public const string VfxLibraryPath = "Assets/_Project/Art/VFX/VfxLibrary.asset";

        public const string KaitoModelPath = "Assets/_Project/Art/Characters/Kaito/Kaito.fbx";
        /// <summary>The modular Kaito (bare body + clothing pieces), built by Concept Haus > Modular > Build Kaito.</summary>
        public const string KaitoModularPrefab = "Assets/_Project/Prefabs/Characters/Kaito_Modular.prefab";
        /// <summary>Kaito's model: the modular prefab once it is built, else the original single-mesh FBX.</summary>
        public static string KaitoModel => System.IO.File.Exists(KaitoModularPrefab) ? KaitoModularPrefab : KaitoModelPath;
        public const string RenModelPath = "Assets/_Project/Art/Characters/Ren/Ren.fbx";
        public const string RenModularPrefab = "Assets/_Project/Prefabs/Characters/Ren_Modular.prefab";
        /// <summary>The modular Ren prefab once it is built, else the old Ren.fbx.</summary>
        public static string RenModel => System.IO.File.Exists(RenModularPrefab) ? RenModularPrefab : RenModelPath;

        /// <summary>
        /// A fighter root at its feet with a FighterView, a greybox capsule child, and the character's model
        /// when it has been imported. The model is posed by its animation set once clips are assigned.
        /// </summary>
        static GameObject CreateFighter(string name, Vector3 feet, Material mat, string modelPath, FighterAnimationSet animations)
        {
            var root = new GameObject(name);
            root.transform.position = feet;
            var view = root.AddComponent<FighterView>();

            var capsule = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            capsule.name = "Greybox";
            capsule.transform.SetParent(root.transform, false);
            capsule.transform.localPosition = new Vector3(0f, 1f, 0f);
            capsule.GetComponent<Renderer>().sharedMaterial = mat;
            // Gameplay collision is done by the sim's pushboxes, not PhysX.
            Object.DestroyImmediate(capsule.GetComponent<Collider>());

            // Nose marker shows facing direction.
            var nose = GameObject.CreatePrimitive(PrimitiveType.Cube);
            nose.name = "FacingMarker";
            nose.transform.SetParent(capsule.transform, false);
            nose.transform.localPosition = new Vector3(0f, 0.5f, 0.5f);
            nose.transform.localScale = new Vector3(0.2f, 0.2f, 0.3f);
            Object.DestroyImmediate(nose.GetComponent<Collider>());

            Animator animator = null;
            var modelAsset = string.IsNullOrEmpty(modelPath) ? null : AssetDatabase.LoadAssetAtPath<GameObject>(modelPath);
            if (modelAsset != null)
            {
                var model = (GameObject)PrefabUtility.InstantiatePrefab(modelAsset, root.transform);
                model.name = "Model";
                model.transform.localPosition = Vector3.zero;
                model.transform.localRotation = Quaternion.identity;
                animator = model.GetComponent<Animator>() ?? model.AddComponent<Animator>();
                animator.applyRootMotion = false;
                animator.runtimeAnimatorController = null;
            }
            view.SetModel(animator, animations, capsule.GetComponent<Renderer>());
            return root;
        }

        static void CreateWallMarker(Transform parent, string name, float x, Material mat)
        {
            var marker = GameObject.CreatePrimitive(PrimitiveType.Cube);
            marker.name = name;
            marker.transform.SetParent(parent);
            marker.transform.localPosition = new Vector3(x, 0.005f, 0f);
            marker.transform.localScale = new Vector3(0.05f, 0.01f, 6f);
            marker.GetComponent<Renderer>().sharedMaterial = mat;
            Object.DestroyImmediate(marker.GetComponent<Collider>());
        }

        /// <summary>Loads the GameRules asset, creating it with default values the first time.</summary>
        public static GameRules GetOrCreateGameRules()
        {
            var rules = AssetDatabase.LoadAssetAtPath<GameRules>(GameRulesPath);
            if (rules != null) return rules;
            rules = ScriptableObject.CreateInstance<GameRules>();
            AssetDatabase.CreateAsset(rules, GameRulesPath);
            AssetDatabase.SaveAssets();
            return rules;
        }

        /// <summary>Additive, unlit particle material for hit sparks.</summary>
        static Material GetOrCreateSparkMaterial()
        {
            string path = $"{MaterialsDir}/M_HitSpark.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                var shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, path);
            }
            mat.SetFloat("_Surface", 1f);
            mat.SetFloat("_Blend", 2f);
            mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            mat.SetFloat("_DstBlend", (float)BlendMode.One);
            mat.SetFloat("_ZWrite", 0f);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.renderQueue = (int)RenderQueue.Transparent;
            mat.SetColor("_BaseColor", Color.white);
            EditorUtility.SetDirty(mat);
            return mat;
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
            // The game starts in its first scene, so only the menus may go in front.
            scenes.Insert(path == MainScenePath ? 0 : scenes.Count, new EditorBuildSettingsScene(path, true));
            EditorBuildSettings.scenes = scenes.ToArray();
        }
    }
}
