using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using ConceptHaus.Fighting.View.Stage;

namespace ConceptHaus.Fighting.Editor.Stage
{
    /// <summary>
    /// Puts the ink street together from what ArtSource/Blender/stage/export.py has written: one material for each texture and
    /// kind of motion, the sky, and the prefab. Menu: Concept Haus > Stage.
    /// </summary>
    public static class InkStreetBuilder
    {
        public const string Folder = "Assets/_Project/Art/Stages/InkStreet";
        public const string PrefabPath = "Assets/_Project/Prefabs/Stage/InkStreet.prefab";
        public const string ShaderName = "ConceptHaus/Stage/Ink";
        static string Meshes => Folder + "/Meshes";
        static string Textures => Folder + "/Textures";
        static string Materials => Folder + "/Materials";

        /// <summary>The kinds of motion the shader knows (its property _Kind).</summary>
        enum Kind { Street, Crowd, Flyers, Sky }

        static readonly (string part, Kind kind, bool shadow)[] Parts =
        {
            ("Ground", Kind.Street, false), ("Front", Kind.Street, true), ("Street", Kind.Street, false), ("Back", Kind.Street, false),
            ("Far", Kind.Street, false), ("Crowd", Kind.Crowd, false), ("Flyers", Kind.Flyers, false), ("Tram", Kind.Street, true),
        };

        /// <summary>How much brighter than drawn: the road is dotted in the sun and hatched where a shadow falls.</summary>
        static readonly Dictionary<string, float> Lift = new Dictionary<string, float> { ["Road"] = 1.45f };

        [MenuItem("Concept Haus/Stage/Build Ink Street")]
        public static GameObject Build()
        {
            Directory.CreateDirectory(Materials);
            Directory.CreateDirectory(Path.GetDirectoryName(PrefabPath));
            AssetDatabase.Refresh();
            var root = new GameObject("InkStreet");
            try
            {
                var street = root.AddComponent<InkStreet>();
                var parts = new GameObject("Parts").transform;
                parts.SetParent(root.transform, false);
                var wanderers = new List<Renderer>();
                Transform tram = null;
                foreach (var (part, kind, shadow) in Parts)
                {
                    var r = AddPart(parts, part, kind, shadow);
                    if (part == "Tram") tram = r.transform;
                    if (kind == Kind.Crowd || kind == Kind.Flyers) wanderers.Add(r);
                }
                AddSky(parts);

                var so = new SerializedObject(street);
                so.FindProperty("parts").objectReferenceValue = parts.gameObject;
                so.FindProperty("tram").objectReferenceValue = tram;
                var list = so.FindProperty("wanderers");
                list.arraySize = wanderers.Count;
                for (int i = 0; i < wanderers.Count; i++) list.GetArrayElementAtIndex(i).objectReferenceValue = wanderers[i];
                so.FindProperty("splatMesh").objectReferenceValue = SaveMesh("InkSplat", Square());
                so.FindProperty("splatMaterial").objectReferenceValue = SplatMaterial();
                so.ApplyModifiedPropertiesWithoutUndo();
                var prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
                AssetDatabase.SaveAssets();
                return prefab;
            }
            finally { Object.DestroyImmediate(root); }
        }

        static readonly string[] Scenes = { "Assets/_Project/Scenes/Main.unity", "Assets/_Project/Scenes/Practice.unity" };

        [MenuItem("Concept Haus/Stage/Put Ink Street into the Scenes")]
        public static void PutIntoScenes()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            string open = EditorSceneManager.GetActiveScene().path;
            foreach (string path in Scenes)
            {
                var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                Place(GameObject.Find("Stage"));
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
            }
            if (!string.IsNullOrEmpty(open)) EditorSceneManager.OpenScene(open, OpenSceneMode.Single);
        }

        /// <summary>Replaces whatever stands under a stage with the street.</summary>
        public static void Place(GameObject stage)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            if (prefab == null) prefab = Build();
            for (int i = stage.transform.childCount - 1; i >= 0; i--) Object.DestroyImmediate(stage.transform.GetChild(i).gameObject);
            PrefabUtility.InstantiatePrefab(prefab, stage.transform);
        }

        static MeshRenderer AddPart(Transform parent, string part, Kind kind, bool shadow)
        {
            string path = $"{Meshes}/Ink_{part}.fbx";
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (model == null) throw new FileNotFoundException("Run ArtSource/Blender/stage/export.py first", path);
            var from = model.GetComponentInChildren<MeshRenderer>();
            var names = from.sharedMaterials; // the model's own materials only say which picture belongs to which faces
            var materials = new Material[names.Length];
            for (int i = 0; i < names.Length; i++) materials[i] = InkMaterial(names[i].name, kind);
            return Add(parent, part, from.GetComponent<MeshFilter>().sharedMesh, materials, shadow);
        }

        static MeshRenderer Add(Transform parent, string name, Mesh mesh, Material[] materials, bool shadow)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterials = materials;
            r.shadowCastingMode = shadow ? ShadowCastingMode.TwoSided : ShadowCastingMode.Off;
            r.lightProbeUsage = LightProbeUsage.Off;
            r.reflectionProbeUsage = ReflectionProbeUsage.Off;
            r.motionVectorGenerationMode = MotionVectorGenerationMode.Camera;
            return r;
        }

        static Material InkMaterial(string picture, Kind kind)
        {
            string path = $"{Materials}/M_Ink_{(kind == Kind.Street ? "" : kind + "_")}{picture}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(Shader.Find(ShaderName));
                AssetDatabase.CreateAsset(m, path);
            }
            m.SetTexture("_Art", Texture(picture));
            m.SetTexture("_Paper", Texture("Paper"));
            m.SetFloat("_Kind", (float)kind);
            m.SetFloat("_Lift", Lift.TryGetValue(picture, out float lift) ? lift : 1f);
            EditorUtility.SetDirty(m);
            return m;
        }

        static Texture2D Texture(string name)
        {
            string path = $"{Textures}/T_Ink_{name}.png";
            var t = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (t == null) throw new FileNotFoundException("Run ArtSource/Blender/stage/export.py first", path);
            return t;
        }

        static Material SplatMaterial()
        {
            string path = $"{Materials}/M_Ink_FloorPaint.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(Shader.Find("ConceptHaus/Stage/Floor Paint"));
                AssetDatabase.CreateAsset(m, path);
            }
            m.SetTexture("_Splats", Texture("Splats"));
            EditorUtility.SetDirty(m);
            return m;
        }

        static void AddSky(Transform parent)
        {
            string path = $"{Materials}/M_Ink_Sky.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(Shader.Find(ShaderName));
                AssetDatabase.CreateAsset(m, path);
            }
            m.SetTexture("_Paper", Texture("Paper"));
            m.SetFloat("_Kind", (float)Kind.Sky);
            EditorUtility.SetDirty(m);
            Add(parent, "Sky", SaveMesh("InkSky", Dome()), new[] { m }, false);
        }

        static Mesh SaveMesh(string name, Mesh mesh)
        {
            string path = $"{Meshes}/{name}.asset";
            mesh.name = name;
            var old = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (old == null) { AssetDatabase.CreateAsset(mesh, path); return mesh; }
            EditorUtility.CopySerialized(mesh, old);
            Object.DestroyImmediate(mesh);
            return old;
        }

        /// <summary>One metre of floor, face up.</summary>
        static Mesh Square()
        {
            var m = new Mesh
            {
                vertices = new[] { new Vector3(-0.5f, 0f, -0.5f), new Vector3(-0.5f, 0f, 0.5f), new Vector3(0.5f, 0f, 0.5f), new Vector3(0.5f, 0f, -0.5f) },
                uv = new[] { new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(1f, 0f) },
                triangles = new[] { 0, 1, 2, 0, 2, 3 },
            };
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }

        /// <summary>The paper sky: a dome that begins a little under the horizon. Its number in the vertex colour is one that no material has.</summary>
        static Mesh Dome()
        {
            const int Around = 48, Up = 12;
            const float Radius = 260f, Lowest = -0.12f;
            var p = new List<Vector3>();
            var uv = new List<Vector2>();
            var c = new List<Color>();
            var n = new List<Vector3>();
            var tri = new List<int>();
            for (int y = 0; y <= Up; y++)
                for (int x = 0; x <= Around; x++)
                {
                    float a = x * 2f * Mathf.PI / Around, e = Mathf.Lerp(Lowest, Mathf.PI * 0.5f, y / (float)Up);
                    var d = new Vector3(Mathf.Sin(a) * Mathf.Cos(e), Mathf.Sin(e), Mathf.Cos(a) * Mathf.Cos(e));
                    p.Add(d * Radius);
                    n.Add(-d);
                    uv.Add(new Vector2(x / (float)Around, y / (float)Up));
                    c.Add(new Color(0f, 0f, 0f, 1f));
                    if (x == Around || y == Up) continue;
                    int i = y * (Around + 1) + x, j = i + Around + 1;
                    tri.AddRange(new[] { i, i + 1, j, j, i + 1, j + 1 });
                }
            var m = new Mesh();
            m.SetVertices(p);
            m.SetNormals(n);
            m.SetUVs(0, uv);
            m.SetColors(c);
            m.SetTriangles(tri, 0);
            m.RecalculateBounds();
            return m;
        }
    }

    /// <summary>Import settings of the street: plain meshes with colours and three UV sets, and pictures whose values are used as they were drawn.</summary>
    sealed class InkStreetPostprocessor : AssetPostprocessor
    {
        public override uint GetVersion() => 2;

        void OnPreprocessModel()
        {
            if (!assetPath.StartsWith(InkStreetBuilder.Folder)) return;
            var m = (ModelImporter)assetImporter;
            m.bakeAxisConversion = false; // the files are Y-up already and turned the right way round by export.py
            m.globalScale = 1f;
            m.materialImportMode = ModelImporterMaterialImportMode.ImportStandard; // for their names only
            m.materialLocation = ModelImporterMaterialLocation.InPrefab;
            m.animationType = ModelImporterAnimationType.None;
            m.importAnimation = m.importCameras = m.importLights = m.importBlendShapes = m.importVisibility = false;
            m.importNormals = ModelImporterNormals.Import;
            m.importTangents = ModelImporterTangents.None;
            m.meshCompression = ModelImporterMeshCompression.Off;
            m.isReadable = false;
        }

        void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith(InkStreetBuilder.Folder)) return;
            var t = (TextureImporter)assetImporter;
            t.sRGBTexture = false; // tone is worked out in the values of the picture
            t.wrapMode = assetPath.Contains("_Page") || assetPath.EndsWith("_Splats.png") ? TextureWrapMode.Clamp : TextureWrapMode.Repeat;
            t.mipmapEnabled = true;
            t.mipmapFilter = TextureImporterMipFilter.KaiserFilter;
            t.filterMode = FilterMode.Trilinear;
            t.anisoLevel = 8;
            t.maxTextureSize = 1024;
            t.textureCompression = TextureImporterCompression.CompressedHQ;
        }
    }
}
