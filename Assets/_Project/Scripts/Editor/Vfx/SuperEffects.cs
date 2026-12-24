using ConceptHaus.Fighting.View.Vfx;
using UnityEngine;
using static ConceptHaus.Fighting.Editor.Vfx.DriveImpactEffects;
using static ConceptHaus.Fighting.Editor.Vfx.FireEffects;
using static ConceptHaus.Fighting.Editor.Vfx.VfxKit;

namespace ConceptHaus.Fighting.Editor.Vfx
{
    /// <summary>
    /// What a super shows besides its strikes: while the match holds its breath, a whirl of ki or a wall of fire stands up
    /// behind the fighter; through the move itself a few flames or waves come off the limbs. Both keep behind the body, so the
    /// pose can be read. Meshes: parts storm and wisp of fire.py and ki.py. Timed in 60 fps frames.
    /// </summary>
    static class SuperEffects
    {
        /// <summary>Metres that the storm stands behind the lane, clear of the widest pose.</summary>
        const float Behind = 0.78f;

        static VfxPaintPart Storm(GameObject root, string shape, Material mat)
        {
            var storm = Loop(root, shape, mat, new Vector3(0f, 0f, Behind), 1f, hold: 3);
            storm.head = Curve((0f, 0.16f), (3f, 0.45f), (9f, 1f)); // it shoots up from the floor
            storm.size = Curve((0f, 0.8f), (6f, 1.08f), (12f, 1f));
            storm.breakUp = 14f;
            Pin(storm, new Vector2(0f, 0f));
            return storm;
        }

        public static GameObject KaitoStorm()
        {
            var root = New(VfxIds.KaitoStormFocus, 60f, loop: true, linger: 0.8f);
            Storm(root, "KI_Storm", KiEffects.Body);
            var drops = KiEffects.Drops(root, new Vector3(0f, 0.3f, Behind), 1.1f, 0.4f, 0.8f, 1.1f);
            drops.Looping(26f);
            drops.ShapeConeUp(28f, 0.6f);
            drops.Speed(3f, 6.5f);
            KiEffects.Glow(root, new Vector3(0f, 1f, 0f), 4.5f, 3.4f, 0.12f, sustain: 0.8f);
            return root;
        }

        public static GameObject RenStorm()
        {
            var root = New(VfxIds.RenGroundFire, 60f, loop: true, linger: 0.9f);
            Storm(root, "FI_Storm", Flames);
            var embers = Embers(root, new Vector3(0f, 0.4f, Behind), 0.5f, 1.1f, 1.2f);
            embers.Looping(60f);
            embers.ShapeBox(new Vector3(1.4f, 0.8f, 0.2f));
            embers.Speed(0.5f, 2f);
            var flakes = Flakes(root, new Vector3(0f, 1f, Behind + 0.05f), 1.1f);
            flakes.Looping(14f);
            flakes.ShapeBox(new Vector3(1.2f, 1.2f, 0.2f));
            flakes.Speed(0.3f, 1.4f);
            Firelight(root, new Vector3(0f, 0.9f, 0f), 4.8f, 3.6f, 0.12f, sustain: 0.8f);
            return root;
        }

        /// <summary>One flame or wave on the body: the bones it hangs between, where between them, size per metre of limb, metres
        /// behind it and limbs to the side.</summary>
        struct Spot
        {
            public HumanBodyBones A, B;
            public float Along, Size, Depth, Side;
            public Spot(HumanBodyBones a, HumanBodyBones b, float along, float size, float depth, float side) { A = a; B = b; Along = along; Size = size; Depth = depth; Side = side; }
        }

        // few and at the outline: the back, the shoulders, the forearms and the shins. The face, the hands and the chest stay free.
        static readonly Spot[] Spots =
        {
            new Spot(HumanBodyBones.LeftFoot, HumanBodyBones.LeftLowerLeg, 0.35f, 1.3f, 0.14f, 0.12f),
            new Spot(HumanBodyBones.RightFoot, HumanBodyBones.RightLowerLeg, 0.35f, 1.3f, 0.14f, 0.12f),
            new Spot(HumanBodyBones.Hips, HumanBodyBones.Chest, 0.2f, 3.6f, 0.24f, 0.75f),
            new Spot(HumanBodyBones.Chest, HumanBodyBones.Neck, 0.4f, 3.7f, 0.26f, 0.6f),
            new Spot(HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, 0.2f, 1.8f, 0.2f, 0.2f),
            new Spot(HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, 0.2f, 1.8f, 0.2f, 0.2f),
            new Spot(HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand, 0.25f, 1.35f, 0.16f, 0.1f),
            new Spot(HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand, 0.25f, 1.35f, 0.16f, 0.1f),
        };

        static void OnTheBody(GameObject root, Material mat, System.Func<int, string> shape, float size)
        {
            var bones = root.AddComponent<VfxBoneFire>();
            bones.flames = new VfxBoneFire.Flame[Spots.Length];
            for (int i = 0; i < Spots.Length; i++)
            {
                var s = Spots[i];
                var holder = Child(root, $"{s.B}{i}", new Vector3(0f, 1f, 0f));
                var p = Loop(holder, shape(i), mat, Vector3.zero, 1f, hold: 3, first: i * 3, from: 2f + i);
                p.size = Curve((2f + i, 0.35f), (5f + i, 1.12f), (9f + i, 1f));
                p.breakUp = 12f + i % 4 * 2f;
                bones.flames[i] = new VfxBoneFire.Flame { holder = holder.transform, from = s.A, to = s.B, along = s.Along, size = s.Size * size, depth = s.Depth, side = s.Side };
            }
        }

        public static GameObject KaitoAura()
        {
            var root = New(VfxIds.KaitoSuperAura, 60f, loop: true, linger: 0.7f);
            OnTheBody(root, KiEffects.Ribbons, i => "KI_Wisp", 1.05f);
            var drops = KiEffects.Drops(root, new Vector3(0f, 1f, 0.2f), 0.8f);
            drops.Looping(16f);
            drops.ShapeBox(new Vector3(0.6f, 1.4f, 0.2f));
            drops.Speed(0.4f, 1.6f);
            KiEffects.Glow(root, new Vector3(0f, 1f, 0f), 3.4f, 1.8f, 0.1f, sustain: 0.8f);
            return root;
        }

        public static GameObject RenAura()
        {
            var root = New(VfxIds.RenSuperAura, 60f, loop: true, linger: 0.8f);
            OnTheBody(root, Licks, i => i % 2 == 0 ? "FI_Wisp" : "FI_Lick", 1f);
            var embers = Embers(root, new Vector3(0f, 1f, 0.2f), 0.4f, 0.9f);
            embers.Looping(32f);
            embers.ShapeBox(new Vector3(0.6f, 1.5f, 0.2f));
            embers.Speed(0f, 0.8f);
            Firelight(root, new Vector3(0f, 1f, 0f), 3.4f, 1.9f, 0.1f, sustain: 0.8f);
            return root;
        }
    }
}
