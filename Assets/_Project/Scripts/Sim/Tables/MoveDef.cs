using System;

namespace ConceptHaus.Fighting.Sim
{
    public enum MoveKind : byte { Normal, Special, Super, Throw }

    public enum Posture : byte { Standing, Crouching, Airborne }

    /// <summary>Where a hit must be blocked: mid either way, low crouching, high and overhead standing.</summary>
    public enum HitHeight : byte { Mid, High, Low, Overhead }

    /// <summary>What a clean hit does to the victim.</summary>
    public enum HitReaction : byte
    {
        Stun,       // hitstun on the ground (air hits still juggle)
        Launch,     // knocked into the air; knockdown on landing
        Knockdown,  // straight to the floor (sweeps)
    }

    [Flags]
    public enum CancelKinds : byte
    {
        None = 0,
        Chain = 1 << 0,     // light normal into light normal
        Special = 1 << 1,
        Super = 1 << 2,
    }

    [Flags]
    public enum Invulnerability : byte
    {
        None = 0,
        Strike = 1 << 0,
        Throw = 1 << 1,
        Projectile = 1 << 2,
        AirAttacks = 1 << 3,    // strikes from an airborne attacker (anti-air invincibility)
    }

    /// <summary>Drive Impact style extras a hit can carry.</summary>
    [Flags]
    public enum HitEffects : byte
    {
        None = 0,
        /// <summary>A hit that drives the victim into a nearby wall pins them there.</summary>
        WallSplat = 1 << 0,
        /// <summary>On Punish Counter, or after the attacker armored through a hit, the victim crumples.</summary>
        Crumple = 1 << 1,
        /// <summary>Blocked by a Burnout defender near a wall: the defender is stunned.</summary>
        BurnoutStun = 1 << 2,
    }

    /// <summary>One hit of a move: active frames, hitbox (local, facing right) and what it does.</summary>
    public struct HitDef
    {
        public short From, To;
        public Box Box;
        public int Damage;
        public HitHeight Height;
        public HitReaction Reaction;

        /// <summary>Victim stun frames. 0 at authoring means "derive from the move's advantage".</summary>
        public short Hitstun, Blockstun;
        /// <summary>Which pause of the rules this hit gets; <see cref="Hitstop"/> above 0 replaces it, clean or blocked.</summary>
        public HitStrength Strength;
        public byte Hitstop;
        public int Pushback, BlockPushback;

        /// <summary>Launch velocity (sim units per frame) for Launch hits and hits on airborne victims.</summary>
        public int LaunchVelX, LaunchVelY;
        public byte JuggleStart, JuggleLimit, JuggleIncrease;
        public byte StarterScaling, ImmediateScaling;

        /// <summary>Defender's Drive loss when blocked; 0 uses the rules' percentage of damage.</summary>
        public int DriveDamage;
        /// <summary>Guaranteed share of base damage however scaled (supers), as a percentage.</summary>
        public byte MinDamagePercent;
        public HitEffects Effects;
    }

    /// <summary>A box that exists on a range of the move's frames (local space, facing right).</summary>
    public struct BoxKey
    {
        public short From, To;
        public Box Box;
    }

    public struct CancelWindow
    {
        public short From, To;
        public CancelKinds Kinds;
    }

    public struct InvulnWindow
    {
        public short From, To;
        public Invulnerability Kinds;
    }

    /// <summary>
    /// Scripted movement over a frame range: forward velocity, and an optional take-off (vertical velocity
    /// applied on the first frame of the key) for moves like the rising uppercut.
    /// </summary>
    public struct MotionKey
    {
        public short From, To;
        public int VelX;
        public int TakeOffVelY;
    }

    public sealed class ProjectileDef
    {
        public short SpawnFrame;
        public int OffsetX, OffsetY;
        public int Speed;
        public short Lifetime;
        public Box Box;
        public HitDef Hit;
        public byte Hits = 1;
        public byte HitInterval = 8;
        /// <summary>What the last of several hits does. The ones before it only hold the victim, or the rest would miss.</summary>
        public HitReaction LastReaction;

        /// <summary>The hit this projectile deals with this many hits left in it.</summary>
        public HitDef HitWith(int hitsLeft)
        {
            var h = Hit;
            if (Hits > 1 && hitsLeft <= 1)
            {
                h.Reaction = LastReaction;
                if (h.Strength == HitStrength.SuperHit) h.Strength = HitStrength.SuperLast;
            }
            return h;
        }
    }

    public sealed class ThrowDef
    {
        /// <summary>Grab range (local, facing right), checked against the victim's pushbox.</summary>
        public Box Range;
        public bool Back;
        public int Damage;
        /// <summary>How long the victim is held before damage and knockdown; also the tech window's end.</summary>
        public short HoldFrames;
    }

    /// <summary>How a move is input.</summary>
    public struct CommandDef
    {
        public Motion Motion;
        /// <summary>Any of these buttons (one button), or two of them for Overdrive and throws.</summary>
        public InputBits Buttons;
        public byte ButtonCount;
        public Posture Posture;
        public int DriveCost;
        /// <summary>Super bars spent; the move cannot be used without them.</summary>
        public byte SuperCost;
        /// <summary>Only at or below the rules' Critical Art health.</summary>
        public bool CriticalArt;
        public bool RequireBack;
        /// <summary>Higher wins when several commands match on the same frame.</summary>
        public byte Priority;
    }

    /// <summary>
    /// One baked move: frame data, boxes, cancels and its command. Read-only during a match; built by the
    /// Data assembly's baker from MoveData assets, or directly in tests.
    /// </summary>
    public sealed class MoveDef
    {
        public string Id = "";
        public MoveKind Kind;
        public Posture Posture;
        /// <summary>Light normals are what chain cancels go into.</summary>
        public bool IsLight;
        /// <summary>Done with the hands: a punch button and no kick.</summary>
        public bool IsPunch => (Command.Buttons & InputBits.Punches) != 0 && (Command.Buttons & InputBits.Kicks) == 0;

        public short Startup, Active, Recovery;
        public short OnHit, OnBlock;

        public HitDef[] Hits = Array.Empty<HitDef>();
        /// <summary>
        /// The hits are one attack: whichever is out when it first lands cleanly counts as the first, and the rest
        /// follow in order, each on its own frame or, when that has passed, straight after the one before.
        /// </summary>
        public bool HitsInSequence;
        public BoxKey[] Hurtboxes = Array.Empty<BoxKey>();
        public CancelWindow[] Cancels = Array.Empty<CancelWindow>();
        public InvulnWindow[] Invulnerable = Array.Empty<InvulnWindow>();
        public MotionKey[] Motion = Array.Empty<MotionKey>();
        public ProjectileDef Projectile;
        public ThrowDef Throw;
        public CommandDef Command;

        /// <summary>Super armor: strikes landing on these frames are absorbed, up to <see cref="ArmorHits"/>.</summary>
        public short ArmorFrom, ArmorTo;
        public byte ArmorHits;

        public bool ArmoredAt(int frame, int used) => used < ArmorHits && frame >= ArmorFrom && frame <= ArmorTo;

        /// <summary>Total frames: startup + active - 1 + recovery.</summary>
        public int Total => Startup + Active - 1 + Recovery;

        /// <summary>Last frame a hit in sequence can still land on: every earlier one was late.</summary>
        public int LastSequenceFrame => Startup + Active - 1 + Hits.Length - 1;

        public bool InStartupOrActive(int frame) => frame < Startup + Active;

        public CancelKinds CancelsAt(int frame)
        {
            var kinds = CancelKinds.None;
            for (int i = 0; i < Cancels.Length; i++)
                if (frame >= Cancels[i].From && frame <= Cancels[i].To) kinds |= Cancels[i].Kinds;
            return kinds;
        }

        public Invulnerability InvulnerableAt(int frame)
        {
            var kinds = Invulnerability.None;
            for (int i = 0; i < Invulnerable.Length; i++)
                if (frame >= Invulnerable[i].From && frame <= Invulnerable[i].To) kinds |= Invulnerable[i].Kinds;
            return kinds;
        }

        public override string ToString() => Id;
    }
}
