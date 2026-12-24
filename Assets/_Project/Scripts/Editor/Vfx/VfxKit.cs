using System.Collections.Generic;
using System.IO;
using ConceptHaus.Fighting.View.Vfx;
using UnityEditor;
using UnityEngine;

namespace ConceptHaus.Fighting.Editor.Vfx
{
    /// <summary>
    /// Small authoring kit used by <see cref="VfxLibraryBuilder"/>: materials, meshes and particle-system
    /// helpers with fight-VFX defaults (local space, no auto play, hierarchy scaling, no shadows).
    /// </summary>
    public static class VfxKit
    {
        public const string Root = "Assets/_Project/Art/VFX";
        public const string MaterialFolder = Root + "/Materials";
        public const string MeshFolder = Root + "/Meshes";
        public const string PrefabFolder = Root + "/Prefabs";

        static readonly Dictionary<string, Material> Materials = new Dictionary<string, Material>();

        public static void Reset() => Materials.Clear();

        public static void EnsureFolders()
        {
            foreach (var f in new[] { MaterialFolder, MeshFolder, PrefabFolder, VfxTextureGen.Folder }) Directory.CreateDirectory(f);
            AssetDatabase.Refresh();
        }

        // ------------------------------------------------------------------ colours

        public static Color Hdr(Color c, float intensity) => new Color(c.r * intensity, c.g * intensity, c.b * intensity, c.a);

        public static Gradient Grad(params (Color c, float t)[] keys) => Grad(keys, new[] { (1f, 0f), (1f, 1f) });

        public static Gradient Grad((Color c, float t)[] colors, (float a, float t)[] alphas)
        {
            var g = new Gradient();
            var ck = new GradientColorKey[colors.Length];
            for (int i = 0; i < colors.Length; i++) ck[i] = new GradientColorKey(colors[i].c, colors[i].t);
            var ak = new GradientAlphaKey[alphas.Length];
            for (int i = 0; i < alphas.Length; i++) ak[i] = new GradientAlphaKey(alphas[i].a, alphas[i].t);
            g.SetKeys(ck, ak);
            return g;
        }

        /// <summary>White over life with the given alpha keys (colour comes from start colour).</summary>
        public static Gradient Fade(params (float a, float t)[] alphas) => Grad(new[] { (Color.white, 0f), (Color.white, 1f) }, alphas);

        public static AnimationCurve Curve(params (float t, float v)[] keys)
        {
            var c = new AnimationCurve();
            foreach (var k in keys) c.AddKey(new Keyframe(k.t, k.v));
            for (int i = 0; i < c.length; i++) c.SmoothTangents(i, 0f);
            return c;
        }

        // ------------------------------------------------------------------ materials

        internal static Material SaveMaterial(string name, Shader shader, System.Action<Material> setup)
        {
            if (Materials.TryGetValue(name, out var cached)) return cached;
            string path = $"{MaterialFolder}/{name}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, path);
            }
            mat.shader = shader;
            setup(mat);
            EditorUtility.SetDirty(mat);
            Materials[name] = mat;
            return mat;
        }

        /// <summary>Additive particle material.</summary>
        public static Material Add(string name, string texture, Color tint, float erode = 0f, float noise = 0f, Vector4? noiseScroll = null)
        {
            return SaveMaterial(name, Shader.Find("ConceptHaus/VFX/Particle"), m =>
            {
                m.SetTexture("_MainTex", VfxTextureGen.Load(texture));
                m.SetColor("_Color", tint);
                m.SetTexture("_NoiseTex", VfxTextureGen.Load("T_Noise"));
                m.SetVector("_NoiseScroll", noiseScroll ?? new Vector4(0f, -0.6f, 1f, 1f));
                m.SetFloat("_NoiseStrength", noise);
                m.SetFloat("_Erode", erode);
                m.SetFloat("_Softness", 0.25f);
                m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
                m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.One);
                m.renderQueue = 3100;
            });
        }

        /// <summary>Alpha-blended particle material (smoke, dust, paint).</summary>
        public static Material Blend(string name, string texture, Color tint, float erode = 0f, float noise = 0f)
        {
            return SaveMaterial(name, Shader.Find("ConceptHaus/VFX/Particle"), m =>
            {
                m.SetTexture("_MainTex", VfxTextureGen.Load(texture));
                m.SetColor("_Color", tint);
                m.SetTexture("_NoiseTex", VfxTextureGen.Load("T_Noise"));
                m.SetVector("_NoiseScroll", new Vector4(0.05f, 0.1f, 1f, 1f));
                m.SetFloat("_NoiseStrength", noise);
                m.SetFloat("_Erode", erode);
                m.SetFloat("_Softness", 0.2f);
                m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
                m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                m.renderQueue = 3000;
            });
        }

        public static Material Slash(string name, Color body, Color edge, Vector4? noiseScroll = null)
        {
            return SaveMaterial(name, Shader.Find("ConceptHaus/VFX/Slash"), m =>
            {
                m.SetTexture("_MainTex", VfxTextureGen.Load("T_SlashProfile"));
                m.SetTexture("_NoiseTex", VfxTextureGen.Load("T_Noise"));
                m.SetColor("_Color", body);
                m.SetColor("_EdgeColor", edge);
                m.SetVector("_NoiseScroll", noiseScroll ?? new Vector4(-2f, 0f, 3f, 1f));
                m.renderQueue = 3100;
            });
        }

        public static Material Shell(string name, Color color)
        {
            return SaveMaterial(name, Shader.Find("ConceptHaus/VFX/Shell"), m =>
            {
                m.SetColor("_Color", color);
                m.SetTexture("_HexTex", VfxTextureGen.Load("T_Hex"));
                m.renderQueue = 3100;
            });
        }

        /// <summary>Fighter body overlay used by FighterTint; its look is set per fighter at runtime.</summary>
        public static Material BodyTintMaterial(string name)
        {
            return SaveMaterial(name, Shader.Find("ConceptHaus/VFX/BodyTint"), m =>
            {
                m.SetTexture("_PaintTex", VfxTextureGen.Load(FireEffects.Paint_));
                m.renderQueue = 2990;
            });
        }

        /// <summary>Full-screen overlay material for ScreenFx.</summary>
        public static Material ScreenMaterial(string name, string shader, string texture)
        {
            return SaveMaterial(name, Shader.Find(shader), m => m.mainTexture = VfxTextureGen.Load(texture));
        }

        // ------------------------------------------------------------------ meshes

        /// <summary>Flat arc ribbon. uv.x runs from a0 to a1 (degrees, 0 = +X, CCW), uv.y inner to outer.</summary>
        public static Mesh Arc(string name, float a0, float a1, float rIn, float rOut, bool horizontal, int segments = 48)
        {
            string path = $"{MeshFolder}/{name}.asset";
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            bool create = mesh == null;
            if (create) mesh = new Mesh { name = name };
            mesh.Clear();

            var v = new List<Vector3>();
            var uv = new List<Vector2>();
            var tri = new List<int>();
            for (int i = 0; i <= segments; i++)
            {
                float f = i / (float)segments;
                float a = Mathf.Deg2Rad * Mathf.Lerp(a0, a1, f);
                float c = Mathf.Cos(a), s = Mathf.Sin(a);
                // taper the ends so the swing starts and finishes thin
                float taper = Mathf.Sin(Mathf.Clamp01(f) * Mathf.PI) * 0.6f + 0.4f;
                float rI = Mathf.Lerp(rOut, rIn, taper);
                Vector3 inner = horizontal ? new Vector3(c * rI, 0f, s * rI) : new Vector3(c * rI, s * rI, 0f);
                Vector3 outer = horizontal ? new Vector3(c * rOut, 0f, s * rOut) : new Vector3(c * rOut, s * rOut, 0f);
                v.Add(inner); uv.Add(new Vector2(f, 0f));
                v.Add(outer); uv.Add(new Vector2(f, 1f));
                if (i < segments)
                {
                    int b = i * 2;
                    tri.AddRange(new[] { b, b + 1, b + 2, b + 1, b + 3, b + 2 });
                }
            }
            mesh.SetVertices(v);
            mesh.SetUVs(0, uv);
            mesh.SetTriangles(tri, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            if (create) AssetDatabase.CreateAsset(mesh, path);
            EditorUtility.SetDirty(mesh);
            return mesh;
        }

        static Mesh _sphere;

        public static Mesh Sphere()
        {
            if (_sphere != null) return _sphere;
            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            _sphere = go.GetComponent<MeshFilter>().sharedMesh;
            Object.DestroyImmediate(go);
            return _sphere;
        }

        // ------------------------------------------------------------------ effect roots

        public static GameObject Begin(string id, float duration, bool loop = false, float linger = 0.6f, Vector3 preview = default)
        {
            var root = new GameObject(id);
            var fx = root.AddComponent<VfxEffect>();
            fx.Configure(duration, loop, linger, preview);
            return root;
        }

        public static GameObject Child(GameObject parent, string name, Vector3 localPos)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent.transform, false);
            go.transform.localPosition = localPos;
            return go;
        }

        public static void LightFlash(GameObject root, Vector3 pos, Color color, float range, float peak, float decay,
            float delay = 0f, float sustain = 0f, float flicker = 0f)
        {
            var go = Child(root, "Light", pos);
            var light = go.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = color;
            light.range = range;
            light.intensity = 0f;
            light.shadows = LightShadows.None;
            var flash = go.AddComponent<VfxLightFlash>();
            flash.peak = peak;
            flash.decay = decay;
            flash.delay = delay;
            flash.sustain = sustain;
            flash.flicker = flicker;
        }

        public static VfxArcSweep ArcMesh(GameObject root, string name, Mesh mesh, Material mat, Vector3 pos, Vector3 euler,
            float delay, float sweep, float tail, float fade, float spin = 0f, bool repeat = false, float scale = 1f)
        {
            var go = Child(root, name, pos);
            go.transform.localEulerAngles = euler;
            go.transform.localScale = Vector3.one * scale;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            var sweepPart = go.AddComponent<VfxArcSweep>();
            sweepPart.delay = delay;
            sweepPart.sweepSeconds = sweep;
            sweepPart.tailLength = tail;
            sweepPart.fadeSeconds = fade;
            sweepPart.spin = spin;
            sweepPart.repeat = repeat;
            sweepPart.CaptureBaseRotation();
            return sweepPart;
        }

        public static VfxLightning Lightning(GameObject root, string name, Vector3 pos, Material mat, Gradient color,
            VfxLightning.Shape shape, int bolts, float radius, float minH, float maxH, float width, float length = 2f,
            float lifetime = 0f, float delay = 0f, float showChance = 0.8f, float jitter = 0.12f)
        {
            var go = Child(root, name, pos);
            var l = go.AddComponent<VfxLightning>();
            l.material = mat;
            l.color = color;
            l.shape = shape;
            l.bolts = bolts;
            l.radius = radius;
            l.minHeight = minH;
            l.maxHeight = maxH;
            l.width = width;
            l.length = length;
            l.lifetime = lifetime;
            l.delay = delay;
            l.showChance = showChance;
            l.jitter = jitter;
            return l;
        }

        // ------------------------------------------------------------------ particle systems

        public static ParticleSystem Sys(GameObject root, string name, Material mat, Vector3 pos = default)
        {
            var go = Child(root, name, pos);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.playOnAwake = false;
            main.loop = false;
            main.duration = 1f;
            main.startLifetime = 0.3f;
            main.startSpeed = 0f;
            main.startSize = 1f;
            main.startColor = Color.white;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            main.maxParticles = 300;
            var emission = ps.emission;
            emission.rateOverTime = 0f;
            var shape = ps.shape;
            shape.enabled = false;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = mat;
            r.renderMode = ParticleSystemRenderMode.Billboard;
            r.maxParticleSize = 4f;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            return ps;
        }

        public static void Life(this ParticleSystem ps, float min, float max)
        {
            var m = ps.main;
            m.startLifetime = new ParticleSystem.MinMaxCurve(min, max);
        }

        public static void Speed(this ParticleSystem ps, float min, float max)
        {
            var m = ps.main;
            m.startSpeed = new ParticleSystem.MinMaxCurve(min, max);
        }

        public static void Size(this ParticleSystem ps, float min, float max)
        {
            var m = ps.main;
            m.startSize = new ParticleSystem.MinMaxCurve(min, max);
        }

        public static void Size3D(this ParticleSystem ps, Vector3 size)
        {
            var m = ps.main;
            m.startSize3D = true;
            m.startSizeX = size.x;
            m.startSizeY = size.y;
            m.startSizeZ = size.z;
        }

        public static void Tint(this ParticleSystem ps, Color c)
        {
            var m = ps.main;
            m.startColor = c;
        }

        public static void ColorRandom(this ParticleSystem ps, Gradient g)
        {
            var m = ps.main;
            m.startColor = new ParticleSystem.MinMaxGradient(g) { mode = ParticleSystemGradientMode.RandomColor };
        }

        public static void ColorBetween(this ParticleSystem ps, Color a, Color b)
        {
            var m = ps.main;
            m.startColor = new ParticleSystem.MinMaxGradient(a, b);
        }

        public static void Rotation(this ParticleSystem ps, float minDeg = 0f, float maxDeg = 360f)
        {
            var m = ps.main;
            m.startRotation = new ParticleSystem.MinMaxCurve(minDeg * Mathf.Deg2Rad, maxDeg * Mathf.Deg2Rad);
        }

        public static void Spin(this ParticleSystem ps, float minDeg, float maxDeg)
        {
            var rol = ps.rotationOverLifetime;
            rol.enabled = true;
            rol.z = new ParticleSystem.MinMaxCurve(minDeg * Mathf.Deg2Rad, maxDeg * Mathf.Deg2Rad);
        }

        public static void Gravity(this ParticleSystem ps, float g)
        {
            var m = ps.main;
            m.gravityModifier = g;
        }

        public static void World(this ParticleSystem ps)
        {
            var m = ps.main;
            m.simulationSpace = ParticleSystemSimulationSpace.World;
        }

        public static void Looping(this ParticleSystem ps, float rate, float duration = 1f)
        {
            var m = ps.main;
            m.loop = true;
            m.duration = duration;
            var e = ps.emission;
            e.rateOverTime = rate;
        }

        /// <summary>Emits at a rate for a limited time (one-shot effects with a stream).</summary>
        public static void Stream(this ParticleSystem ps, float rate, float duration, float delay = 0f)
        {
            var m = ps.main;
            m.loop = false;
            m.duration = duration;
            m.startDelay = delay;
            var e = ps.emission;
            e.rateOverTime = rate;
        }

        public static void AddBurst(this ParticleSystem ps, int count, float time = 0f)
        {
            var e = ps.emission;
            int n = e.burstCount;
            var bursts = new ParticleSystem.Burst[n + 1];
            e.GetBursts(bursts);
            bursts[n] = new ParticleSystem.Burst(time, (short)count);
            e.SetBursts(bursts);
        }

        public static void Delay(this ParticleSystem ps, float seconds)
        {
            var m = ps.main;
            m.startDelay = seconds;
        }

        public static void OverLife(this ParticleSystem ps, Gradient g)
        {
            var col = ps.colorOverLifetime;
            col.enabled = true;
            col.color = new ParticleSystem.MinMaxGradient(g);
        }

        public static void SizeOverLife(this ParticleSystem ps, params (float t, float v)[] keys)
        {
            var sol = ps.sizeOverLifetime;
            sol.enabled = true;
            sol.size = new ParticleSystem.MinMaxCurve(1f, Curve(keys));
        }

        public static void ShapeSphere(this ParticleSystem ps, float radius, float thickness = 1f)
        {
            var s = ps.shape;
            s.enabled = true;
            s.shapeType = ParticleSystemShapeType.Sphere;
            s.radius = radius;
            s.radiusThickness = thickness;
        }

        /// <summary>Cone pointing along local +X (or -X with backwards).</summary>
        public static void ShapeConeX(this ParticleSystem ps, float angle, float radius = 0.05f, bool backwards = false)
        {
            var s = ps.shape;
            s.enabled = true;
            s.shapeType = ParticleSystemShapeType.Cone;
            s.angle = angle;
            s.radius = radius;
            s.rotation = new Vector3(0f, backwards ? -90f : 90f, 0f);
        }

        public static void ShapeConeUp(this ParticleSystem ps, float angle, float radius = 0.05f)
        {
            var s = ps.shape;
            s.enabled = true;
            s.shapeType = ParticleSystemShapeType.Cone;
            s.angle = angle;
            s.radius = radius;
            s.rotation = new Vector3(-90f, 0f, 0f);
        }

        public static void ShapeBox(this ParticleSystem ps, Vector3 size, Vector3 center = default)
        {
            var s = ps.shape;
            s.enabled = true;
            s.shapeType = ParticleSystemShapeType.Box;
            s.scale = size;
            s.position = center;
        }

        /// <summary>Flat circle on the ground (XZ), emitting outward along the ground.</summary>
        public static void ShapeGroundCircle(this ParticleSystem ps, float radius, float thickness = 0f)
        {
            var s = ps.shape;
            s.enabled = true;
            s.shapeType = ParticleSystemShapeType.Circle;
            s.radius = radius;
            s.radiusThickness = thickness;
            s.rotation = new Vector3(90f, 0f, 0f);
        }

        public static void Velocity(this ParticleSystem ps, Vector3 linear, float orbitalY = 0f, float radial = 0f)
        {
            var v = ps.velocityOverLifetime;
            v.enabled = true;
            v.space = ParticleSystemSimulationSpace.Local;
            v.x = linear.x;
            v.y = linear.y;
            v.z = linear.z;
            v.orbitalX = 0f;
            v.orbitalY = orbitalY;
            v.orbitalZ = 0f;
            v.radial = radial;
        }

        public static void Drag(this ParticleSystem ps, float dampen)
        {
            var l = ps.limitVelocityOverLifetime;
            l.enabled = true;
            l.limit = 0f;
            l.dampen = dampen;
            l.drag = 0f;
        }

        public static void Noise(this ParticleSystem ps, float strength, float frequency = 1.5f)
        {
            var n = ps.noise;
            n.enabled = true;
            n.strength = strength;
            n.frequency = frequency;
            n.scrollSpeed = 0.6f;
            n.quality = ParticleSystemNoiseQuality.Medium;
        }

        public static void Stretch(this ParticleSystem ps, float lengthScale, float velocityScale)
        {
            var r = ps.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Stretch;
            r.lengthScale = lengthScale;
            r.velocityScale = velocityScale;
        }

        public static void Horizontal(this ParticleSystem ps)
        {
            ps.GetComponent<ParticleSystemRenderer>().renderMode = ParticleSystemRenderMode.HorizontalBillboard;
        }

        public static void Order(this ParticleSystem ps, int fudge)
        {
            ps.GetComponent<ParticleSystemRenderer>().sortingFudge = fudge;
        }

        /// <summary>Random static frame from a cells x cells sheet.</summary>
        public static void SheetRandom(this ParticleSystem ps, int cells)
        {
            var t = ps.textureSheetAnimation;
            t.enabled = true;
            t.numTilesX = cells;
            t.numTilesY = cells;
            t.animation = ParticleSystemAnimationType.WholeSheet;
            t.frameOverTime = new ParticleSystem.MinMaxCurve(0f, 0.999f);
        }

        /// <summary>Play the whole sheet once over each particle's life.</summary>
        public static void SheetAnimate(this ParticleSystem ps, int cells, bool randomStart = false)
        {
            var t = ps.textureSheetAnimation;
            t.enabled = true;
            t.numTilesX = cells;
            t.numTilesY = cells;
            t.animation = ParticleSystemAnimationType.WholeSheet;
            t.frameOverTime = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0f, 1f, 1f));
            t.cycleCount = 1;
            if (randomStart) t.startFrame = new ParticleSystem.MinMaxCurve(0f, cells * cells - 1);
        }
    }
}
