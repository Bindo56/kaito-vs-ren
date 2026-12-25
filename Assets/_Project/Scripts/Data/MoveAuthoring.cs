using System;
using ConceptHaus.Fighting.Sim;
using UnityEngine;
using Motion = ConceptHaus.Fighting.Sim.Motion;

namespace ConceptHaus.Fighting.Data
{
    /// <summary>Rectangle in centimetres, relative to the fighter's feet, facing right.</summary>
    [Serializable]
    public struct RectCm
    {
        public float left, right, bottom, top;

        public RectCm(float left, float right, float bottom, float top)
        {
            this.left = left; this.right = right; this.bottom = bottom; this.top = top;
        }

        public Box ToBox() => new Box(Bake.Cm(left), Bake.Cm(right), Bake.Cm(bottom), Bake.Cm(top));
    }

    [Serializable]
    public struct HitData
    {
        [Tooltip("First and last frame this hitbox is out (1-based move frames).")]
        public int from, to;
        public RectCm box;
        public int damage;
        public HitHeight height;
        public HitReaction reaction;
        [Tooltip("0 = derive from the move's On Hit advantage.")] public int hitstun;
        [Tooltip("0 = derive from the move's On Block advantage.")] public int blockstun;
        [Tooltip("Frames the game stops on contact. 0 = by strength, from Hit Pause in the game rules.")] public int hitstop;
        public float pushbackCm, blockPushbackCm;
        [Tooltip("Launch / air-hit velocity, cm per frame.")] public float launchVelXCm, launchVelYCm;
        public int juggleStart, juggleLimit, juggleIncrease;
        public int starterScaling, immediateScaling;
        [Tooltip("Defender's Drive loss on block. 0 = the rules' share of damage.")] public int driveDamage;
        [Tooltip("Guaranteed share of base damage however scaled (supers), percent.")] public int minDamagePercent;
        public HitEffects effects;

        public HitDef ToDef() => new HitDef
        {
            From = (short)from,
            To = (short)to,
            Box = box.ToBox(),
            Damage = damage,
            Height = height,
            Reaction = reaction,
            Hitstun = (short)hitstun,
            Blockstun = (short)blockstun,
            Hitstop = (byte)Mathf.Clamp(hitstop, 0, 255),
            Pushback = Bake.Cm(pushbackCm),
            BlockPushback = Bake.Cm(blockPushbackCm),
            LaunchVelX = Bake.Cm(launchVelXCm),
            LaunchVelY = Bake.Cm(launchVelYCm),
            JuggleStart = (byte)juggleStart,
            JuggleLimit = (byte)juggleLimit,
            JuggleIncrease = (byte)juggleIncrease,
            StarterScaling = (byte)starterScaling,
            ImmediateScaling = (byte)immediateScaling,
            DriveDamage = driveDamage,
            MinDamagePercent = (byte)Mathf.Clamp(minDamagePercent, 0, 100),
            Effects = effects,
        };
    }

    [Serializable]
    public struct BoxKeyData
    {
        public int from, to;
        public RectCm box;
    }

    [Serializable]
    public struct CancelData
    {
        public int from, to;
        public CancelKinds kinds;
    }

    [Serializable]
    public struct InvulnData
    {
        public int from, to;
        public Invulnerability kinds;
    }

    [Serializable]
    public struct MotionKeyData
    {
        public int from, to;
        [Tooltip("Forward speed, cm per frame.")] public float velXCm;
        [Tooltip("Upward take-off speed on the first frame, cm per frame. 0 stays grounded.")] public float takeOffVelYCm;
    }

    [Serializable]
    public sealed class ProjectileData
    {
        public bool enabled;
        public float offsetXCm = 60f, offsetYCm = 110f;
        [Tooltip("cm per frame")] public float speedCm = 5f;
        public int lifetime = 120;
        public RectCm box = new RectCm(-25f, 25f, -20f, 20f);
        public HitData hit;
        public int hits = 1;
        public int hitInterval = 8;
        [Tooltip("What the last of several hits does; the ones before it use the hit's own reaction.")] public HitReaction lastReaction;
    }

    [Serializable]
    public sealed class ThrowData
    {
        public bool enabled;
        public RectCm range = new RectCm(0f, 80f, 0f, 150f);
        public bool back;
        public int damage = 1200;
        public int holdFrames = 30;
    }

    [Serializable]
    public struct CommandData
    {
        public Motion motion;
        public InputBits buttons;
        [Range(1, 2)] public int buttonCount;
        public Posture posture;
        public int driveCost;
        [Tooltip("Super bars spent.")] public int superCost;
        [Tooltip("Only usable at or below the Critical Art health.")] public bool criticalArt;
        public bool requireBack;
        public int priority;
    }

    internal static class Bake
    {
        public static int Cm(float centimetres) => Mathf.RoundToInt(centimetres * Units.PerCentimeter);
    }
}
