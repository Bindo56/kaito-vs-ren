using System.Collections.Generic;
using ConceptHaus.Fighting.View;
using ConceptHaus.Fighting.View.Vfx;
using UnityEditor;
using UnityEngine;
using static ConceptHaus.Fighting.Editor.Vfx.DriveImpactEffects;
using static ConceptHaus.Fighting.Editor.Vfx.VfxKit;

namespace ConceptHaus.Fighting.Editor.Vfx
{
    /// <summary>
    /// The paint of the second match entrance (KicksIntro): still water round Kaito that rises with him, the fire Ren's foot draws,
    /// the burnt track it leaves, the light behind the two dark shapes and the brush line down the split picture. The same meshes
    /// and materials as in the fight, bent along ways laid out here (<see cref="VfxOnWay"/>).
    /// </summary>
    static class IntroEffects
    {
        const float RingRadius = 0.95f;

        static Vector3 On(float turn, float radius, float up = 0f) => new Vector3(Mathf.Cos(turn) * radius, up, Mathf.Sin(turn) * radius);

        /// <summary>A looping stroke bent along a way, head first.</summary>
        static VfxPaintPart Bent(GameObject root, string shape, Material like, float breadth, VfxOnWay.Stand stand, int first, int hold, System.Func<float, Vector3> at, int points = 48)
        {
            var part = FireEffects.Loop(root, shape, StrikeTrailEffects.Bent(like, "Way"), Vector3.zero, 1f, hold: hold, first: first);
            var on = part.gameObject.AddComponent<VfxOnWay>();
            on.way = new Vector3[points];
            for (int i = 0; i < points; i++) on.way[i] = at(i / (points - 1f));
            on.breadth = breadth;
            on.stand = stand;
            on.length = -Shape(shape + "1").bounds.min.x;
            return part;
        }

        /// <summary>A thin ring of water on the floor: three strokes that run into each other, and drops.</summary>
        public static GameObject Ring()
        {
            var root = New(VfxIds.IntroRing, 60f, loop: true, linger: 0.2f);
            for (int i = 0; i < 3; i++)
            {
                float from = i * 2.09f + 0.5f, wave = i;
                Bent(root, "KI_Swirl", KiEffects.Body, 0.42f, VfxOnWay.Stand.Lying, i * 3, 7,
                    u => On(from - u * 2.75f, RingRadius * (1f - 0.05f * u + 0.02f * Mathf.Sin(u * 9f + wave)), 0.014f)).name = "Stroke";
            }
            var chance = new System.Random(4);
            float Next() => (float)chance.NextDouble();
            for (int i = 0; i < 16; i++)
            {
                var drop = Part(root, "KI_Drop" + (1 + i % 2), KiEffects.Body, On(Next() * 6.28f, RingRadius * (1.08f + 0.22f * Next()), 0.014f), 0f, 1e6f);
                drop.transform.localRotation = Quaternion.Euler(90f, Next() * 360f, 0f);
                drop.transform.localScale = new Vector3(1f, 1f, 0.3f) * (0.35f + 0.5f * Next());
                drop.CaptureBase();
                drop.boil = 9;
            }
            return root;
        }

        /// <summary>It leaves the ring and climbs in ribbons, at his sides and behind him: none crosses the front of his body.</summary>
        public static GameObject Water()
        {
            var root = New(VfxIds.IntroWater, 60f, loop: true, linger: 0.2f);
            // where each ends its climb and where it starts from, in degrees round him (0 to his side, 90 behind him), its height and its first frame
            foreach (var (top, foot, tall, start) in new[] { (42f, 104f, 1.05f, 8f), (168f, 96f, 1.25f, 14f), (22f, 66f, 0.45f, 2f), (188f, 130f, 0.70f, 5f), (118f, 40f, 1.60f, 20f) })
            {
                var ribbon = Bent(root, "KI_Rise", KiEffects.Body, 0.42f, VfxOnWay.Stand.Up, (int)start, 4, u =>
                {
                    float rise = Mathf.Pow(1f - u, 1.6f);
                    return On(Mathf.Lerp(top, foot, u) * Mathf.Deg2Rad, 1.02f + 0.12f * rise, 0.02f + tall * rise);
                });
                ribbon.name = "Ribbon";
                var on = ribbon.GetComponent<VfxOnWay>();
                on.sway = 0.09f * tall;
                on.swayFrom = top / 360f;
                ribbon.tail = Curve((start, 1f), (start + 12f, 0.45f), (start + 30f, 0f));
                ribbon.size = Curve((start, 0.5f), (start + 30f, 1f));
            }
            var drops = KiEffects.Drops(root, new Vector3(0f, 0.05f, 0.55f), 0.7f, 0.4f, 0.8f, 0.5f);
            drops.Stream(20f, 0.9f, 0.15f);
            drops.ShapeConeUp(24f, 0.8f);
            drops.Speed(1.6f, 3.4f);
            KiEffects.Glow(root, new Vector3(0f, 0.7f, 0f), 3.6f, 2.6f, 0.4f, sustain: 1.2f, delay: 0.1f);
            return root;
        }

        /// <summary>Frames of the shot in which the foot draws: from the floor to its highest point.</summary>
        const int KickFrom = 13, KickTo = 31;

        /// <summary>The fire that flies after Ren's foot in his loose kick. The way is taken from the clip: build this again when the clip changes.</summary>
        public static GameObject FireKick()
        {
            var root = New(VfxIds.IntroFireKick, 66f, loop: false, linger: 0.2f);
            var foot = FootOfTheKick();
            for (int i = 0; i < 2; i++)
            {
                bool inner = i == 1;
                var flame = Bent(root, "FI_Swirl", FireEffects.Flames, inner ? 0.62f : 1.1f, VfxOnWay.Stand.Facing, 2 + i * 3, 3, _ => Vector3.zero);
                flame.name = inner ? "Heart" : "Arc";
                flame.from = KickFrom + 2f + i;
                flame.to = 60f;
                flame.erode = Curve((KickTo + 5f - i * 2f, 0f), (KickTo + 12f, 0.35f), (KickTo + 24f, 1f));
                var on = flame.GetComponent<VfxOnWay>();
                on.way = foot.ToArray();
                on.moving = true;
                on.start = KickFrom + i - 2.5f; // the point of the flame is thin: it runs a little ahead to touch the foot
                on.reach = inner ? 1.9f : 2.7f;
            }
            var embers = FireEffects.Embers(root, foot[foot.Count - 1] + Vector3.down * 0.3f, 0.8f);
            embers.AddBurst(16, (KickTo - 5f) / 60f);
            embers.ShapeSphere(0.3f);
            embers.Speed(0.5f, 2f);
            FireEffects.Firelight(root, foot[foot.Count / 2], 3.2f, 2.2f, 0.4f, sustain: 0.35f, delay: KickFrom / 60f);
            return root;
        }

        static List<Vector3> FootOfTheKick()
        {
            var go = new GameObject("Ren");
            var view = go.AddComponent<FighterView>();
            view.SetCharacter(AssetDatabase.LoadAssetAtPath<GameObject>(TestStageBuilder.RenModel), AssetDatabase.LoadAssetAtPath<FighterAnimationSet>(AnimationSetGenerator.PathFor("Ren")), Color.white, Color.white);
            view.Model.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            var way = new List<Vector3>();
            for (int f = KickFrom; f <= KickTo; f++)
            {
                MatchIntro.Second.Fighter(KicksIntro.FireKickTime + (f + 0.01f) / 60f, 2, out var p);
                view.RenderStaged(p);
                way.Add(Vector3.Lerp(view.Model.GetBoneTransform(HumanBodyBones.RightFoot).position, view.Model.GetBoneTransform(HumanBodyBones.RightToes).position, 0.6f));
            }
            Object.DestroyImmediate(go);
            return way;
        }

        /// <summary>What the kick has left on the floor: a burnt track with the last of the fire in it.</summary>
        public static GameObject Scorch()
        {
            const float From = 200f, Sweep = 250f, Radius = 0.85f;
            var root = New(VfxIds.IntroScorch, 60f, loop: true, linger: 0.2f);
            Vector3 At(float degrees, float up) => On((90f - degrees) * Mathf.Deg2Rad, Radius, up);
            var burnt = Bent(root, "FI_Swirl", FireEffects.Flames, 1.35f, VfxOnWay.Stand.Lying, 1, 1000, u => At(From + Sweep * u, 0.006f));
            burnt.name = "Burnt";
            burnt.ink = 1f;
            var fire = Bent(root, "FI_Swirl", FireEffects.Flames, 0.68f, VfxOnWay.Stand.Lying, 4, 5, u => At(From + Sweep * (0.02f + 0.9f * u), 0.04f));
            fire.name = "Fire";
            fire.erode = Curve((0f, 0.05f), (60f, 0.22f));
            return root;
        }

        /// <summary>The light the two dark shapes stand before.</summary>
        public static GameObject Glow()
        {
            var root = New(VfxIds.IntroGlow, 60f, loop: true, linger: 0.1f);
            var light = GameObject.CreatePrimitive(PrimitiveType.Quad);
            light.name = "Light";
            Object.DestroyImmediate(light.GetComponent<Collider>());
            light.transform.SetParent(root.transform, false);
            light.transform.localScale = Vector3.one * 8.5f;
            var look = light.GetComponent<MeshRenderer>();
            look.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            look.sharedMaterial = SaveMaterial("M_IntroGlow", Shader.Find("ConceptHaus/VFX/IntroGlow"), m => m.SetColor("_Color", new Color(0.55f, 0.68f, 0.85f)));
            return root;
        }

        /// <summary>Half the way the slanted line of the split picture leans over, from the middle to the top, in picture heights.</summary>
        const float Lean = 0.12f;

        /// <summary>The split picture: a panel for one half, and the line painted down its edge. In picture heights; IntroSplit hangs it before the camera.</summary>
        public static GameObject Split()
        {
            var root = New(VfxIds.IntroSplit, 60f, loop: true, linger: 0.1f);
            const string path = VfxKit.MeshFolder + "/IntroSplit.asset";
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (mesh == null) AssetDatabase.CreateAsset(mesh = new Mesh { name = "IntroSplit" }, path);
            mesh.Clear();
            mesh.vertices = new[] { new Vector3(-Lean * 1.1f, -0.55f, 0f), new Vector3(Lean * 1.1f, 0.55f, 0f), new Vector3(2f, 0.55f, 0f), new Vector3(2f, -0.55f, 0f) };
            mesh.triangles = new[] { 0, 1, 2, 0, 2, 3 };
            mesh.RecalculateBounds();
            EditorUtility.SetDirty(mesh);
            var picture = Child(root, "Picture", Vector3.zero);
            picture.AddComponent<MeshFilter>().sharedMesh = mesh;
            var look = picture.AddComponent<MeshRenderer>();
            look.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            look.sharedMaterial = SaveMaterial("M_IntroSplit", Shader.Find("ConceptHaus/VFX/IntroSplit"), _ => { });

            Material Thin(Material like) => SaveMaterial(like.name + "Thin", like.shader, m => { m.CopyPropertiesFromMaterial(like); m.SetFloat("_Outline", 0.0009f); });
            float slant = Mathf.Atan2(1f, 2f * Lean) * Mathf.Rad2Deg;
            void Stroke(string shape, Material mat, float side, float breadth, float deep, bool down, float ink, float start)
            {
                var part = FireEffects.Loop(root, shape, Thin(mat), Vector3.zero, 1f, hold: 5, first: down ? 3 : 0);
                var room = Shape(shape + "1").bounds;
                float along = 1.3f / room.size.x;
                part.transform.localRotation = Quaternion.Euler(0f, 0f, slant + (down ? 180f : 0f));
                part.transform.localScale = new Vector3(along, breadth / room.size.y, 0.02f / room.size.z);
                part.transform.localPosition = part.transform.localRotation * new Vector3(0.65f, 0f, 0f) + new Vector3(side, 0f, -deep);
                part.CaptureBase();
                part.ink = ink;
                part.head = AnimationCurve.Constant(0f, 1f, 1f);
                part.tail = Curve((start, 1f), (start + 9f, 0f));
            }
            Stroke("KI_Swirl", KiEffects.Body, -0.004f, 0.13f, 0.02f, false, 1f, 0f);
            Stroke("FI_Swirl", FireEffects.Flames, 0.004f, 0.13f, 0.02f, true, 1f, 0f);
            Stroke("KI_Swirl", KiEffects.Body, -0.014f, 0.075f, 0.05f, false, 0f, 1f);
            Stroke("FI_Swirl", FireEffects.Flames, 0.014f, 0.075f, 0.05f, true, 0f, 3f);
            return root;
        }
    }
}
