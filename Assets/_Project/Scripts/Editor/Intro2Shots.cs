using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using ConceptHaus.Fighting.Game;
using ConceptHaus.Fighting.View;
using ConceptHaus.Fighting.View.Outfit;
using ConceptHaus.Fighting.View.Vfx;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

namespace ConceptHaus.Fighting.Editor
{
    /// <summary>
    /// Stills for the second match entrance, on the game's own stage: takes the key poses of ArtSource/Blender/anim/clips_entrance2.py
    /// and the list of shots beside it (entrance2_shots.txt, which explains its words) and renders one picture per shot.
    /// Batch mode: -executeMethod ConceptHaus.Fighting.Editor.Intro2Shots.Batch, with CH_OUT the folder to write to and
    ///   CH_MODE   shots (as listed), or poses (every pose from the front, the side and behind, to check them)
    ///   CH_ONLY   names of shots, with commas; empty for all of them
    ///   CH_SCALE  size of the pictures, times 1920 x 1080
    /// </summary>
    public static class Intro2Shots
    {
        public const string ShotList = "ArtSource/Blender/anim/entrance2_shots.txt";
        const string Clip = "Intro2", Meshes = "Assets/_Project/Art/VFX/Meshes/", Materials = "Assets/_Project/Art/VFX/Materials/";
        const int Step = 60;
        static readonly CultureInfo C = CultureInfo.InvariantCulture;
        static readonly Dictionary<string, string[]> Order = new Dictionary<string, string[]>
        {
            { "Kaito", new[] { "kneel", "wake", "rise", "breath", "face", "kick", "slide", "versus" } },
            { "Ren", new[] { "walk", "neck", "toes", "highkick", "grin", "face", "kick", "slide", "versus" } },
        };

        static string Env(string key) => Environment.GetEnvironmentVariable(key) ?? "";
        static float F(string s) => float.Parse(s, C);
        static Vector3 V(string s) { var p = s.Split(',').Select(F).ToArray(); return new Vector3(p[0], p[1], p[2]); }
        static Color Rgb(string s) { var v = V(s); return new Color(v.x, v.y, v.z); }

        // ---------------------------------------------------------------- a fighter holding a key pose
        sealed class Fighter
        {
            public readonly string Name;
            public readonly FighterView View;
            readonly SpringBoneChain _ropes;
            readonly SkinnedMeshRenderer[] _skins;
            readonly EntranceFace _face;

            public Fighter(string name)
            {
                Name = name;
                var entry = AssetDatabase.LoadAssetAtPath<CharacterRoster>(TestStageBuilder.RosterPath).entries.First(e => e.displayName == name);
                var clip = AssetDatabase.LoadAllAssetsAtPath($"{FighterAnimationPostprocessor.AnimationsRoot}{name}/{Clip}.fbx").OfType<AnimationClip>().First(c => !c.name.StartsWith("__"));
                // the poses take the place of the entrance in a copy of the fighter's set, which holds its feet to the floor
                var set = Object.Instantiate(entry.animations);
                int at = set.entries.FindIndex(e => e.key == FighterAnimationSet.Keys.Intro);
                var own = set.entries[at];
                own.clip = clip;
                set.entries[at] = own;
                View = new GameObject(name).AddComponent<FighterView>();
                View.SetCharacter(entry.model != null ? entry.model : AssetDatabase.LoadAssetAtPath<GameObject>(name == "Ren" ? TestStageBuilder.RenModel : TestStageBuilder.KaitoModel), set, Color.white, Color.white);
                View.Model.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                var outfit = View.Model.GetComponent<ModularOutfit>();
                outfit.Refresh(); // Awake does not run in edit mode
                _face = new EntranceFace(outfit.body, View.Model);
                _skins = View.GetComponentsInChildren<SkinnedMeshRenderer>();
                foreach (var s in _skins) { s.forceMatrixRecalculationPerRender = true; s.updateWhenOffscreen = true; }
                _ropes = View.GetComponentInChildren<SpringBoneChain>();
                _ropes.Build();
            }

            public Transform Bone(HumanBodyBones b) => View.Model.GetBoneTransform(b);

            /// <summary>Holds a pose, stood on the floor by its lowest point, with the tails and cords come to rest.</summary>
            public void Hold(string pose, Vector3 feet, float yaw, bool mirrored, float lids, float smile, float wind)
            {
                float seconds = Array.IndexOf(Order[Name], pose) * Step / 60f;
                if (seconds < 0f) throw new Exception($"{Name} has no pose '{pose}'");
                View.gameObject.SetActive(true);
                _face.Set(lids, smile);
                void Pose() => View.RenderStaged(feet, yaw, FighterAnimationSet.Keys.Intro, null, seconds, mirrored);
                Pose();
                feet.y -= Lowest();
                Pose();
                _ropes.gravity = new Vector3(0f, -9.81f, 0f) + View.transform.right * wind;
                _ropes.ResetRopes();
                for (int i = 0; i < 60; i++) _ropes.Advance(1f / 30f);
            }

            /// <summary>Height of the lowest point of each foot, to see that a standing one is on the floor.</summary>
            public string Feet()
            {
                var body = _skins.First(s => s.name == "Body");
                var mesh = new Mesh();
                body.BakeMesh(mesh, true);
                var weights = body.sharedMesh.boneWeights;
                var points = mesh.vertices;
                string text = "";
                foreach (var (foot, toes) in new[] { (HumanBodyBones.LeftFoot, HumanBodyBones.LeftToes), (HumanBodyBones.RightFoot, HumanBodyBones.RightToes) })
                {
                    int a = Array.IndexOf(body.bones, Bone(foot)), b = Array.IndexOf(body.bones, Bone(toes));
                    float low = 9f;
                    for (int i = 0; i < points.Length; i++)
                        if (weights[i].boneIndex0 == a || weights[i].boneIndex0 == b) low = Mathf.Min(low, body.transform.TransformPoint(points[i]).y);
                    text += string.Format(C, " {0:F3}", low);
                }
                Object.DestroyImmediate(mesh);
                return text;
            }

            float Lowest()
            {
                float low = 9f;
                var mesh = new Mesh();
                foreach (var s in _skins.Where(s => s.name == "Body" || s.name.StartsWith("Trousers") || s.name.StartsWith("Wraps")))
                {
                    s.BakeMesh(mesh, true);
                    foreach (var p in mesh.vertices) low = Mathf.Min(low, s.transform.TransformPoint(p).y);
                }
                Object.DestroyImmediate(mesh);
                return low;
            }

            /// <summary>The middle of the shin that kicks: Kaito's left, Ren's right.</summary>
            public Vector3 Shin => Name == "Kaito" ? (Bone(HumanBodyBones.LeftLowerLeg).position + Bone(HumanBodyBones.LeftFoot).position) * 0.5f
                : (Bone(HumanBodyBones.RightLowerLeg).position + Bone(HumanBodyBones.RightFoot).position) * 0.5f;
        }

        // ---------------------------------------------------------------- paint, bent out of the meshes the moves draw with
        /// <summary>A trail mesh (its head at x = 0, the rest behind it) laid along a line through the world, head first.</summary>
        static GameObject Paint(string mesh, string material, IReadOnlyList<Vector3> way, Func<float, Vector3> up, float breadth, float flat, float erode = 0f, bool ink = false)
        {
            var src = AssetDatabase.LoadAllAssetsAtPath(Meshes + mesh + ".fbx").OfType<Mesh>().First();
            var far = new float[way.Count];
            for (int i = 1; i < way.Count; i++) far[i] = far[i - 1] + Vector3.Distance(way[i], way[i - 1]);
            float total = far[way.Count - 1];
            Vector3[] ps = src.vertices, ns = src.normals;
            float length = Mathf.Max(0.01f, -src.bounds.min.x);
            for (int v = 0; v < ps.Length; v++)
            {
                float s = -ps[v].x / length * total;
                int i = 0;
                while (i < way.Count - 2 && far[i + 1] < s) i++;
                float k = (s - far[i]) / Mathf.Max(1e-4f, far[i + 1] - far[i]);
                Vector3 a = way[Mathf.Max(0, i - 1)], b = way[i], c = way[i + 1], d = way[Mathf.Min(way.Count - 1, i + 2)];
                Vector3 back = Vector3.Lerp(c - a, d - b, Mathf.Clamp01(k)).normalized;
                Vector3 y = Vector3.ProjectOnPlane(up(s / total), back).normalized, z = Vector3.Cross(-back, y);
                ps[v] = b + (c - b) * k + (y * ps[v].y + z * ps[v].z * flat) * breadth;
                ns[v] = (-back * ns[v].x + y * ns[v].y + z * ns[v].z / Mathf.Max(0.2f, flat)).normalized;
            }
            var bent = Object.Instantiate(src);
            bent.vertices = ps;
            bent.normals = ns;
            bent.RecalculateBounds();
            return Shown(mesh, bent, material, erode, ink);
        }

        static GameObject Shown(string name, Mesh mesh, string material, float erode = 0f, bool ink = false)
        {
            var go = new GameObject(name);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = new Material(AssetDatabase.LoadAssetAtPath<Material>($"{Materials}{material}.mat"));
            r.sharedMaterial.SetFloat("_OutlineCull", 1f);
            r.sharedMaterial.SetFloat("_Erode", erode);
            r.sharedMaterial.SetFloat("_InkOnly", ink ? 1f : 0f);
            return go;
        }

        static List<Vector3> Line(int n, Func<float, Vector3> at) => Enumerable.Range(0, n).Select(i => at(i / (n - 1f))).ToList();

        /// <summary>A thin ring of paint water on the floor: three strokes that run into each other, and drops.</summary>
        static IEnumerable<GameObject> Ring(Vector3 centre, float radius, float breadth)
        {
            Vector3 On(float turn, float r) => centre + new Vector3(Mathf.Cos(turn) * r, 0.014f, Mathf.Sin(turn) * r);
            for (int i = 0; i < 3; i++)
            {
                float from = i * 2.09f + 0.5f;
                yield return Paint("Ki/VFX_KI_Swirl" + (2 + i * 2), "M_Ki", Line(48, u => On(from - u * 2.75f, radius * (1f - 0.05f * u + 0.02f * Mathf.Sin(u * 9f + i)))), u => On(from - u * 2.75f, 1f) - On(from - u * 2.75f, 0f), breadth, 0.10f);
            }
            var rng = new System.Random(4);
            for (int i = 0; i < 16; i++)
            {
                var drop = Shown("Drop", AssetDatabase.LoadAllAssetsAtPath($"{Meshes}Ki/VFX_KI_Drop{1 + i % 2}.fbx").OfType<Mesh>().First(), "M_Ki");
                drop.transform.position = On((float)rng.NextDouble() * 6.28f, radius * (1.08f + 0.22f * (float)rng.NextDouble()));
                drop.transform.rotation = Quaternion.Euler(90f, (float)rng.NextDouble() * 360f, 0f);
                drop.transform.localScale = new Vector3(1f, 1f, 0.3f) * (0.35f + 0.5f * (float)rng.NextDouble());
                yield return drop;
            }
        }

        /// <summary>Water that has left the ring and climbs round the fighter in ribbons.</summary>
        static IEnumerable<GameObject> Lift(Vector3 centre, float radius, float height, float breadth, int count)
        {
            for (int i = 0; i < count; i++)
            {
                float from = i * 6.283f / count + 0.35f, tall = height * (0.62f + 0.38f * Mathf.Abs(Mathf.Sin(i * 2.3f + 1f)));
                Vector3 At(float u)
                {
                    float turn = from - u * 1.75f, rise = Mathf.Pow(1f - u, 1.7f);
                    return centre + new Vector3(Mathf.Cos(turn), 0f, Mathf.Sin(turn)) * radius * (1f - 0.12f * rise) + Vector3.up * (0.02f + tall * rise);
                }
                yield return Paint("Ki/VFX_KI_Rise" + (1 + i * 3 % 8), "M_Ki", Line(40, At), u => At(u) - centre - Vector3.up * At(u).y * 0.5f + Vector3.up * 0.3f, breadth, 0.8f);
            }
        }

        /// <summary>The fire a round kick leaves behind it: from the foot back along the way it came, down to the floor.</summary>
        static IEnumerable<GameObject> Arc(Fighter who, float turn, float low, float breadth)
        {
            Vector3 hip = who.Bone(HumanBodyBones.RightUpperLeg).position, foot = Vector3.Lerp(who.Bone(HumanBodyBones.RightFoot).position, who.Bone(HumanBodyBones.RightToes).position, 0.6f);
            Vector3 out0 = foot - hip;
            float tall0 = Mathf.Asin(out0.normalized.y) * Mathf.Rad2Deg, long0 = out0.magnitude;
            Vector3 flat = Vector3.ProjectOnPlane(out0, Vector3.up).normalized;
            Vector3 At(float u)
            {
                float tall = Mathf.Lerp(tall0, low, Mathf.SmoothStep(0f, 1f, u));
                Vector3 level = Quaternion.AngleAxis(turn * u, Vector3.up) * flat;
                return hip + (level * Mathf.Cos(tall * Mathf.Deg2Rad) + Vector3.up * Mathf.Sin(tall * Mathf.Deg2Rad)) * long0 * (1f + 0.08f * Mathf.Sin(u * Mathf.PI));
            }
            yield return Paint("Fire/VFX_FI_Swirl3", "M_Fire", Line(60, At), u => At(u) - hip, breadth, 0.8f);
            yield return Paint("Fire/VFX_FI_Swirl6", "M_Fire", Line(60, u => At(Mathf.Min(1f, 0.05f + u * 0.8f)) + (At(u) - hip).normalized * 0.10f), u => At(u) - hip, breadth * 0.55f, 0.6f);
        }

        /// <summary>What the arc has left on the floor: a burnt track with the last of the fire in it.</summary>
        static IEnumerable<GameObject> Scorch(Vector3 centre, float radius, float from, float sweep, float breadth)
        {
            Vector3 On(float deg, float r, float y) => centre + Quaternion.Euler(0f, deg, 0f) * Vector3.forward * r + Vector3.up * y;
            Vector3 Out(float u) => On(from + sweep * u, 1f, 0f) - centre;
            yield return Paint("Fire/VFX_FI_Swirl2", "M_Fire", Line(60, u => On(from + sweep * u, radius, 0.008f)), Out, breadth * 1.5f, 0.02f, 0f, true);
            yield return Paint("Fire/VFX_FI_Swirl5", "M_Fire", Line(60, u => On(from + sweep * (0.02f + u * 0.9f), radius, 0.03f)), Out, breadth * 0.75f, 0.12f, 0.12f);
        }

        /// <summary>An effect of the game as it looks some frames after it starts.</summary>
        static GameObject Effect(string id, Vector3 at, float size, float frame, bool turned, bool faceLeft, float yaw)
        {
            var library = AssetDatabase.LoadAssetAtPath<VfxLibrary>(TestStageBuilder.VfxLibraryPath);
            var fx = Object.Instantiate(library.Get(id));
            fx.SetFacing(faceLeft);
            fx.transform.position = at;
            fx.transform.rotation = Quaternion.Euler(0f, yaw, 0f) * fx.transform.rotation;
            fx.transform.localScale = Vector3.Scale(fx.transform.localScale, new Vector3(size, turned ? -size : size, size));
            fx.EvaluateAt(frame / 60f);
            return fx.gameObject;
        }

        // ---------------------------------------------------------------- the stage
        sealed class Stage
        {
            public readonly Camera Eye;
            public readonly Fighter Kaito, Ren;
            readonly Transform _floor, _wall, _line;
            readonly Vector3 _floorSize;
            readonly Light _sun;
            readonly Quaternion _sunTurn;
            readonly float _sunStrength, _reflection;
            readonly Color _sunColour, _sky, _equator, _ground, _back;
            readonly List<Object> _made = new List<Object>();
            public readonly List<string> Lines = new List<string>();

            public Stage()
            {
                EditorSceneManager.OpenScene(TestStageBuilder.MainScenePath);
                foreach (var v in Object.FindObjectsByType<FighterView>(FindObjectsSortMode.None)) v.gameObject.SetActive(false);
                foreach (var c in Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None)) c.enabled = false;
                Eye = Camera.main;
                var root = GameObject.Find("Stage").transform;
                _floor = root.Find("Floor"); _wall = root.Find("Backdrop"); _line = root.Find("CentreLine");
                _floorSize = _floor.localScale;
                _sun = Object.FindObjectsByType<Light>(FindObjectsSortMode.None).First(l => l.type == LightType.Directional);
                _sunTurn = _sun.transform.rotation; _sunStrength = _sun.intensity; _sunColour = _sun.color;
                _sky = RenderSettings.ambientSkyColor; _equator = RenderSettings.ambientEquatorColor; _ground = RenderSettings.ambientGroundColor;
                _reflection = RenderSettings.reflectionIntensity;
                _back = Eye.backgroundColor;
                Kaito = new Fighter("Kaito");
                Ren = new Fighter("Ren");
            }

            public void Clear()
            {
                foreach (var o in _made) if (o != null) Object.DestroyImmediate(o);
                _made.Clear();
                Kaito.View.gameObject.SetActive(false);
                Ren.View.gameObject.SetActive(false);
                _floor.localScale = _floorSize; _floor.localPosition = new Vector3(0f, -0.5f, 0f);
                _floor.gameObject.SetActive(true); _wall.gameObject.SetActive(true); _line.gameObject.SetActive(true);
                _sun.transform.rotation = _sunTurn; _sun.intensity = _sunStrength; _sun.color = _sunColour;
                Dim(1f);
                Eye.backgroundColor = _back;
                Eye.GetUniversalAdditionalCameraData().renderPostProcessing = false;
                Eye.nearClipPlane = 0.03f;
            }

            public void Dim(float share)
            {
                RenderSettings.ambientSkyColor = _sky * share; RenderSettings.ambientEquatorColor = _equator * share; RenderSettings.ambientGroundColor = _ground * share;
                RenderSettings.reflectionIntensity = _reflection * share;
            }

            Fighter Who(string s) => s[0] == 'K' ? Kaito : Ren;

            /// <summary>"1,2,3", or "K.Head+0,0,1" for a place measured from a joint of Kaito or Ren.</summary>
            public Vector3 At(string s)
            {
                int plus = s.IndexOf('+');
                if (plus < 0) return V(s);
                string a = s.Substring(0, plus);
                Vector3 from = a == "X" ? (Kaito.Shin + Ren.Shin) * 0.5f : Who(a).Bone((HumanBodyBones)Enum.Parse(typeof(HumanBodyBones), a.Substring(2))).position;
                return from + V(s.Substring(plus + 1));
            }

            public void Set(string word, string value)
            {
                var p = value.Split('/');
                switch (word)
                {
                    case "K": case "R":
                    {
                        // pose / x,y,z / yaw / words: mirrored, lids:0..1, smile:0..1, wind:m/s2
                        float Extra(string name) => p.Skip(3).Where(x => x.StartsWith(name + ":")).Select(x => F(x.Substring(name.Length + 1))).FirstOrDefault();
                        Who(word).Hold(p[0], V(p[1]), F(p[2]), p.Contains("mirrored"), Extra("lids"), Extra("smile"), Extra("wind"));
                        break;
                    }
                    case "meet": // brings Ren to where the two shins cross; the value is how far apart they lie, in depth
                    {
                        Vector3 off = Kaito.Shin - Ren.Shin;
                        off.y = 0f;
                        off.z += F(p[0]);
                        Ren.View.transform.position += off;
                        Lines.Add($"shins {Kaito.Shin.y:F3} {Ren.Shin.y:F3}, apart {Vector3.Distance(Kaito.View.transform.position, Ren.View.transform.position):F3}");
                        break;
                    }
                    case "dim": Dim(F(value)); break;
                    case "sun": // strength / pitch,yaw,0 / colour
                        _sun.intensity = F(p[0]);
                        if (p.Length > 1) { Vector3 t = V(p[1]); _sun.transform.rotation = Quaternion.Euler(t.x, t.y, 0f); }
                        if (p.Length > 2) _sun.color = Rgb(p[2]);
                        break;
                    case "back": Eye.backgroundColor = Rgb(value); break;
                    case "open": // the floor goes on into the dark and the wall is away; "wall" keeps it, "none" takes the floor away too
                        _floor.localScale = new Vector3(60f, 1f, 60f);
                        _floor.gameObject.SetActive(value != "none");
                        _wall.gameObject.SetActive(value == "wall");
                        _line.gameObject.SetActive(false);
                        break;
                    case "line": _line.gameObject.SetActive(value != "0"); break;
                    case "spot": case "lamp": // from / at (a spot only) / colour / strength / range / angle (a spot only) / shadow
                    {
                        var l = new GameObject("Lamp").AddComponent<Light>();
                        bool spot = word == "spot";
                        int k = spot ? 2 : 1;
                        l.type = spot ? LightType.Spot : LightType.Point;
                        l.transform.position = At(p[0]);
                        if (spot) l.transform.rotation = Quaternion.LookRotation(At(p[1]) - At(p[0]));
                        l.color = Rgb(p[k]); l.intensity = F(p[k + 1]); l.range = F(p[k + 2]);
                        if (spot) { l.spotAngle = F(p[k + 3]); l.innerSpotAngle = l.spotAngle * 0.55f; }
                        if (p.Contains("shadow")) { l.shadows = LightShadows.Soft; l.shadowStrength = 1f; l.shadowBias = 0.03f; l.shadowNormalBias = 0.3f; }
                        _made.Add(l.gameObject);
                        break;
                    }
                    case "glow": // a soft round light on nothing, to stand before: place / colour / size
                        _made.Add(Glow(At(p[0]), Rgb(p[1]), F(p[2]), Eye));
                        break;
                    case "ring": _made.AddRange(Ring(At(p[0]), F(p[1]), F(p[2]))); break;
                    case "lift": _made.AddRange(Lift(At(p[0]), F(p[1]), F(p[2]), F(p[3]), int.Parse(p[4]))); break;
                    case "arc": _made.AddRange(Arc(Who(p[0]), F(p[1]), F(p[2]), F(p[3]))); break;
                    case "scorch": _made.AddRange(Scorch(At(p[0]), F(p[1]), F(p[2]), F(p[3]), F(p[4]))); break;
                    case "fx": // id / place / size / frame / words: turned, left, yaw:degrees
                        _made.Add(Effect(p[0], At(p[1]), F(p[2]), F(p[3]), p.Contains("turned"), p.Contains("left"), p.Where(x => x.StartsWith("yaw:")).Select(x => F(x.Substring(4))).FirstOrDefault()));
                        break;
                    case "blur": // sharp at (metres or a place) / focal length / aperture
                    {
                        Eye.GetUniversalAdditionalCameraData().renderPostProcessing = true;
                        var vol = new GameObject("Blur").AddComponent<Volume>();
                        vol.isGlobal = true; vol.priority = 100f;
                        vol.sharedProfile = ScriptableObject.CreateInstance<VolumeProfile>();
                        var d = vol.sharedProfile.Add<DepthOfField>(true);
                        d.mode.Override(DepthOfFieldMode.Bokeh);
                        d.focusDistance.Override(p[0].Contains('+') ? Vector3.Dot(At(p[0]) - Eye.transform.position, Eye.transform.forward) : F(p[0]));
                        d.focalLength.Override(F(p[1])); d.aperture.Override(F(p[2]));
                        _made.Add(vol.gameObject);
                        break;
                    }
                    case "cam": // from / at / lens / tilt
                        Vector3 a = At(p[0]), b = At(p[1]);
                        Eye.fieldOfView = F(p[2]);
                        Eye.transform.SetPositionAndRotation(a, Quaternion.LookRotation(b - a) * Quaternion.Euler(0f, 0f, p.Length > 3 ? F(p[3]) : 0f));
                        Lines.Add(string.Format(C, "camera ({0:F2}, {1:F2}, {2:F2}) looks at ({3:F2}, {4:F2}, {5:F2}), lens {6} degrees, tilt {7}", a.x, a.y, a.z, b.x, b.y, b.z, p[2], p.Length > 3 ? p[3] : "0"));
                        break;
                    default: throw new Exception($"Unknown word '{word}'");
                }
            }
        }

        static GameObject Glow(Vector3 at, Color colour, float size, Camera eye)
        {
            const int n = 256;
            var tex = new Texture2D(n, n, TextureFormat.RGBAFloat, false, true) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < n; y++) for (int x = 0; x < n; x++)
            {
                float r = Mathf.Clamp01(new Vector2(x - n / 2f + 0.5f, y - n / 2f + 0.5f).magnitude / (n / 2f));
                float k = Mathf.Pow(1f - Mathf.SmoothStep(0f, 1f, r), 1.6f);
                tex.SetPixel(x, y, new Color(colour.r * k, colour.g * k, colour.b * k, k));
            }
            tex.Apply();
            var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.position = at;
            go.transform.rotation = Quaternion.LookRotation(at - eye.transform.position);
            go.transform.localScale = Vector3.one * size;
            var m = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
            m.SetTexture("_BaseMap", tex);
            m.SetFloat("_Surface", 1f); m.SetFloat("_ZWrite", 0f);
            m.SetFloat("_SrcBlend", (float)BlendMode.One); m.SetFloat("_DstBlend", (float)BlendMode.One);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.SetOverrideTag("RenderType", "Transparent");
            m.renderQueue = (int)RenderQueue.Transparent - 200;
            go.GetComponent<Renderer>().sharedMaterial = m;
            return go;
        }

        // ---------------------------------------------------------------- pictures
        static void Shoot(Camera eye, int w, int h, string path)
        {
            var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32) { antiAliasing = 8 };
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            eye.targetTexture = rt;
            eye.Render();
            RenderTexture.active = rt;
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            RenderTexture.active = null;
            eye.targetTexture = null;
            File.WriteAllBytes(path, path.EndsWith(".png") ? tex.EncodeToPNG() : tex.EncodeToJPG(90));
            Object.DestroyImmediate(tex);
            Object.DestroyImmediate(rt);
        }

        public static void Batch()
        {
            bool async = EditorSettings.asyncShaderCompilation;
            EditorSettings.asyncShaderCompilation = false;
            try { Run(Env("CH_OUT"), Env("CH_MODE"), Env("CH_ONLY"), Env("CH_SCALE") == "2" ? 2 : 1); }
            finally { EditorSettings.asyncShaderCompilation = async; }
        }

        public static void Run(string dir, string mode, string only, int scale)
        {
            Directory.CreateDirectory(dir);
            var stage = new Stage();
            stage.Clear();
            stage.Kaito.Hold("face", Vector3.left, 180f, false, 0f, 0f, 0f);
            stage.Ren.Hold("face", Vector3.right, 180f, false, 0f, 0f, 0f);
            Shoot(stage.Eye, 320, 180, Path.Combine(dir, "warm.jpg")); // the first picture still lacks some shaders
            if (mode == "poses")
            {
                using var feet = new StreamWriter(Path.Combine(dir, "feet.txt"));
                foreach (var who in new[] { stage.Kaito, stage.Ren })
                    foreach (var pose in Order[who.Name])
                    {
                        if (only != "" && !only.Split(',').Contains(pose)) continue;
                        stage.Clear();
                        stage.Set("open", "");
                        stage.Eye.backgroundColor = new Color(0.30f, 0.32f, 0.36f);
                        who.Hold(pose, Vector3.zero, 180f, false, 0f, 0f, 0f);
                        feet.WriteLine($"{who.Name} {pose}: left, right foot over the floor{who.Feet()}");
                        foreach (var (name, turn) in new[] { ("front", 25f), ("left", -90f), ("right", 90f), ("back", 200f) })
                        {
                            var q = Quaternion.Euler(6f, turn, 0f);
                            stage.Eye.fieldOfView = 26f;
                            stage.Eye.transform.SetPositionAndRotation(new Vector3(0f, 0.95f, 0f) + q * Vector3.back * 5.4f, q);
                            Shoot(stage.Eye, 640, 720, Path.Combine(dir, $"{who.Name}_{Array.IndexOf(Order[who.Name], pose)}_{pose}_{name}.jpg"));
                        }
                    }
                return;
            }
            using var log = new StreamWriter(Path.Combine(dir, "shots.txt"));
            string file = Env("CH_SHOTS") != "" ? Env("CH_SHOTS") : ShotList;
            foreach (var line in File.ReadAllLines(file))
            {
                if (line.Trim() == "" || line[0] == '#') continue;
                var part = line.Split('|');
                string name = part[0].Trim();
                if (only != "" && !only.Split(',').Contains(name)) continue;
                stage.Clear();
                stage.Lines.Clear();
                foreach (var word in part[2].Split(';').Select(x => x.Trim()).Where(x => x != ""))
                    stage.Set(word.Substring(0, word.IndexOf('=')), word.Substring(word.IndexOf('=') + 1));
                Shoot(stage.Eye, 1920 * scale, 1080 * scale, Path.Combine(dir, name + ".png"));
                log.WriteLine($"{name}|{part[1].Trim()}|{string.Join("; ", stage.Lines)}|{string.Join(", ", part[2].Split(';').Select(x => x.Trim()).Where(x => x.StartsWith("K=") || x.StartsWith("R=")).Select(x => (x[0] == 'K' ? "Kaito " : "Ren ") + x.Substring(2).Split('/')[0]))}");
            }
        }
    }
}
