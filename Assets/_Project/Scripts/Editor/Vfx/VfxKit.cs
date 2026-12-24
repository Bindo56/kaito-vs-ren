using System.Collections.Generic;
using System.IO;
using ConceptHaus.Fighting.View.Vfx;
using UnityEditor;
using UnityEngine;

namespace ConceptHaus.Fighting.Editor.Vfx
{
    /// <summary>
    /// Small authoring kit used by <see cref="VfxLibraryBuilder"/>: materials and particle-system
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
            foreach (var f in new[] { MaterialFolder, MeshFolder, PrefabFolder, VfxTextures.Folder }) Directory.CreateDirectory(f);
            AssetDatabase.Refresh();
        }

        // ------------------------------------------------------------------ colours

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

        /// <summary>Fighter body overlay used by FighterTint; its look is set per fighter at runtime.</summary>
        public static Material BodyTintMaterial(string name)
        {
            return SaveMaterial(name, Shader.Find("ConceptHaus/VFX/BodyTint"), m =>
            {
                m.SetTexture("_PaintTex", VfxTextures.Load(FireEffects.Paint_));
                m.renderQueue = 2990;
            });
        }

        /// <summary>Full-screen overlay material for ScreenFx.</summary>
        public static Material ScreenMaterial(string name, string shader, string texture)
        {
            return SaveMaterial(name, Shader.Find(shader), m => m.mainTexture = VfxTextures.Load(texture));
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
            r.renderMode = ParticleSystemRenderMode.Mesh;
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
    }
}
