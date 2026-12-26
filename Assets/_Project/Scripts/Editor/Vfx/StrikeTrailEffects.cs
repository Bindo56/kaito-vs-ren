using ConceptHaus.Fighting.View;
using ConceptHaus.Fighting.View.Vfx;
using UnityEngine;
using static ConceptHaus.Fighting.Editor.Vfx.FireEffects;

namespace ConceptHaus.Fighting.Editor.Vfx
{
    /// <summary>
    /// What a special draws with the fist or foot that strikes: fire for Ren, ki for Kaito. The meshes (fire.py and ki.py, parts
    /// rise, swirl, limb and foot) are bent along the way the limb takes in the match by <see cref="VfxTrail"/>, so the paint
    /// goes round the way the animation does. Timed in 60 fps frames, with the contact at EventPlayer.TrailContactFrame.
    /// </summary>
    static class StrikeTrailEffects
    {
        const float Contact = EventPlayer.TrailContactFrame;

        /// <summary>One strike: when the limb starts and stops drawing, when the paint is gone, and how the trail lies.</summary>
        struct Strike
        {
            public string Id, Way;
            public float From, To, Gone, Reach, InFront, Tilt, Lead, Broad, KeepBehind;
            /// <summary>Ring: degrees that a round kick leaves round the hip. Line: metres that a straight one reaches back along the leg and out behind the back.</summary>
            public float Ring, Line;
            /// <summary>Kick: at the height of the raised leg. Straight: one that goes straight ahead, not round.</summary>
            public bool Kick, Straight, TakeOff, Ki;
        }

        public static GameObject KaitoRisingFist() => Build(new Strike { Id = VfxIds.KaitoRisingFist, Way = "KI_Rise", Ki = true, From = Contact - 4f, To = Contact + 9f, Gone = Contact + 21f, Reach = 1.35f, Lead = 0.35f, Broad = 0.68f, TakeOff = true });
        public static GameObject KaitoCycloneKick() => Build(new Strike { Id = VfxIds.KaitoCycloneKick, Way = "KI_Swirl", Ki = true, From = Contact - 6f, To = Contact + 7f, Gone = Contact + 14f, Reach = 2f, Kick = true, Ring = 290f, Tilt = 0.3f, Broad = 1.35f });
        public static GameObject KaitoSpearKick() => Build(new Strike { Id = VfxIds.KaitoSpearKick, Way = "KI_Swirl", Ki = true, From = Contact - 9f, To = Contact + 6f, Gone = Contact + 18f, Reach = 2f, Kick = true, Straight = true, Line = 1.9f, Broad = 1.9f });
        public static GameObject RenRisingFlame() => Build(new Strike { Id = VfxIds.RenRisingFlame, Way = "FI_Rise", From = Contact - 4f, To = Contact + 9f, Gone = Contact + 21f, Reach = 1.7f, Lead = 0.35f, Broad = 1f, TakeOff = true });
        public static GameObject RenCycloneKick() => Build(new Strike { Id = VfxIds.RenCycloneKick, Way = "FI_Swirl", From = Contact - 6f, To = Contact + 7f, Gone = Contact + 14f, Reach = 2f, Kick = true, Ring = 290f, Tilt = 0.3f, Broad = 1.35f });
        public static GameObject RenThunderStep() => Build(new Strike { Id = VfxIds.RenDragonHeel, Way = "FI_Swirl", From = Contact - 9f, To = Contact + 6f, Gone = Contact + 20f, Reach = 2f, Kick = true, Straight = true, Line = 1.9f, Broad = 1.9f });

        // the supers: a rising fist that strikes four times without leaving the floor, and a run of kicks
        public static GameObject KaitoHeavenlyFist() => Build(new Strike { Id = VfxIds.KaitoHeavenlyFist, Way = "KI_Rise", Ki = true, From = Contact - 5f, To = Contact + 17f, Gone = Contact + 27f, Reach = 1.5f, Lead = 0.3f, Broad = 1.3f, TakeOff = true });
        public static GameObject RenInfernoDragon() => Build(new Strike { Id = VfxIds.RenInfernoDragon, Way = "FI_Rise", From = Contact - 6f, To = Contact + 20f, Gone = Contact + 34f, Reach = 0.85f, Lead = 0.1f, Broad = 0.8f, KeepBehind = 0.34f, TakeOff = true });
        public static GameObject RenBlazingHeel() => Build(new Strike { Id = VfxIds.RenBlazingHeel, Way = "FI_Swirl", From = Contact - 6f, To = Contact + 16f, Gone = Contact + 32f, Reach = 2f, Kick = true, Straight = true, Line = 1.9f, Broad = 1.9f });

        static GameObject Build(in Strike s)
        {
            var root = DriveImpactEffects.New(s.Id, 60f, loop: true, linger: 0.7f);
            var trail = root.AddComponent<VfxTrail>();
            trail.reach = s.Reach;
            trail.upright = trail.level = s.Kick;
            trail.straight = s.Straight;
            trail.inFront = s.InFront;
            trail.ring = s.Ring;
            trail.line = s.Line;
            if (s.Ring > 0f || s.Line > 0f) trail.step = s.Reach / (VfxTrail.Points - 1);
            trail.tilt = s.Tilt;
            trail.lead = s.Lead;
            trail.keepBehind = s.KeepBehind;
            trail.upOnly = trail.fitted = !s.Kick; // drawn out over its way, it ends in a point wherever that begins
            trail.broad = s.Broad;
            trail.from = s.From;
            trail.to = s.To;
            trail.rise = s.Ki ? 0.15f : 0.8f;
            trail.waver = s.Ki ? 0.03f : 0.07f;

            var way = Loop(root, s.Way, Bent(s.Ki ? KiEffects.Body : Flames, "Way"), Vector3.zero, 1f, hold: 2, from: s.From, to: s.Gone);
            // let go, it burns up from its far end
            way.head = VfxKit.Curve((s.To, 1f), (s.Gone, 0.45f));
            way.erode = VfxKit.Curve((s.To, 0f), (s.Gone, 1f));
            trail.onPath = new[] { way };

            var limb = Loop(root, s.Ki ? "KI_Limb" : "FI_Limb", Bent(s.Ki ? KiEffects.Ribbons : Licks, "Limb"), Vector3.zero, 1f, hold: 2, first: 3, from: Contact - 4f, to: s.To + 3f);
            limb.head = VfxKit.Curve((Contact - 4f, 0.3f), (Contact - 1f, 1f));
            limb.erode = VfxKit.Curve((s.To - 3f, 0f), (s.To + 3f, 1f)); // off the limb before it is pulled back
            trail.onLimb = new[] { limb };

            var head = VfxKit.Child(root, "Head", new Vector3(0f, 1f, 0.1f));
            trail.head = head.transform;
            if (s.Ki)
            {
                trail.shed = new[] { Shed(KiEffects.Drops(head, Vector3.zero, 0.9f), 40f) };
                KiEffects.Glow(head, Vector3.zero, 3.2f, 1.6f, s.TakeOff ? 0.25f : 0.07f, delay: s.From / 60f);
            }
            else
            {
                trail.shed = new[] { Shed(Embers(head, Vector3.zero), 70f), Shed(Flakes(head, new Vector3(0f, 0f, 0.1f), 0.9f), 16f) };
                Firelight(head, Vector3.zero, 3.4f, 1.8f, s.TakeOff ? 0.25f : 0.07f, delay: s.From / 60f);
            }

            if (s.TakeOff)
            {
                float at = Contact + 1f; // after the freeze of the hit, which is the fist's
                var foot = Moments(root, s.Ki ? "KI_Foot" : "FI_Foot", s.Ki ? KiEffects.Body : Flames, new Vector3(-0.05f, 0.02f, 0.4f), Vector3.one * 0.95f, at + 11f, at + 22f, at, at + 2f, at + 5f, at + 9f, at + 14f);
                foot.hold = 1;
            }
            return root;
        }

        static ParticleSystem Shed(ParticleSystem ps, float rate)
        {
            ps.Looping(rate);
            ps.ShapeSphere(0.12f);
            ps.Speed(0.3f, 1.8f);
            return ps;
        }

        /// <summary>The same paint, on a mesh that is bent along a way.</summary>
        internal static Material Bent(Material like, string part) => VfxKit.SaveMaterial($"{like.name}{part}", like.shader, m =>
        {
            m.CopyPropertiesFromMaterial(like);
            m.SetFloat("_AlongPath", 1f);
            m.SetFloat("_OutlineCull", 0f);
            m.EnableKeyword("_ALONG_PATH");
        });
    }
}
