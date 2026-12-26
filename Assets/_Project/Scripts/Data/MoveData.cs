using ConceptHaus.Fighting.Sim;
using UnityEngine;

namespace ConceptHaus.Fighting.Data
{
    /// <summary>
    /// One move as authored: official frame data, hitboxes, cancels and its command. Distances in cm,
    /// timings in frames at 60 Hz. <see cref="Bake"/> turns it into the sim's read-only <see cref="MoveDef"/>;
    /// stun is derived from On Hit / On Block (tech design 5.3) and the data is validated there.
    /// </summary>
    [CreateAssetMenu(menuName = "Concept Haus/Move", fileName = "Move")]
    public sealed class MoveData : ScriptableObject
    {
        [Tooltip("Notation id, e.g. 5MP, 2HK, 236P_L.")] public string id;
        public string displayName;
        public MoveKind kind;
        public Posture posture;
        [Tooltip("Light normals are what chain cancels go into.")] public bool isLight;

        [Header("Frame data")]
        [Min(1)] public int startup = 1;
        [Min(1)] public int active = 1;
        [Min(0)] public int recovery;
        public int onHit, onBlock;

        [Header("Boxes and windows")]
        public HitData[] hits = new HitData[0];
        [Tooltip("The hits are one attack: once one lands cleanly, all of them do, in order.")]
        public bool hitsInSequence;
        public BoxKeyData[] hurtboxes = new BoxKeyData[0];
        public CancelData[] cancels = new CancelData[0];
        public InvulnData[] invulnerable = new InvulnData[0];
        public MotionKeyData[] motion = new MotionKeyData[0];
        public ProjectileData projectile = new ProjectileData();
        public ThrowData throwData = new ThrowData();

        [Header("Armor")]
        [Tooltip("Strikes landing on these frames are absorbed, up to Armor Hits.")]
        public int armorFrom;
        public int armorTo;
        public int armorHits;

        [Header("Input")]
        public CommandData command = new CommandData { buttonCount = 1 };

        public int TotalFrames => startup + active - 1 + recovery;

        /// <summary>Which hit pause of the rules a hit of this move gets.</summary>
        HitStrength Strength(bool last)
        {
            if (kind == MoveKind.Super) return last ? HitStrength.SuperLast : HitStrength.SuperHit;
            if (armorHits > 0) return HitStrength.DriveImpact;
            bool light = command.buttonCount < 2 && (command.buttons & (InputBits.LP | InputBits.LK)) != 0;
            bool medium = command.buttonCount < 2 && (command.buttons & (InputBits.MP | InputBits.MK)) != 0;
            if (kind == MoveKind.Special) return light ? HitStrength.SpecialLight : medium ? HitStrength.SpecialMedium : HitStrength.SpecialHeavy;
            return light ? HitStrength.Light : medium ? HitStrength.Medium : HitStrength.Heavy;
        }

        public MoveDef Bake()
        {
            var m = new MoveDef
            {
                Id = string.IsNullOrEmpty(id) ? name : id,
                Kind = kind,
                Posture = posture,
                IsLight = isLight,
                Startup = (short)startup,
                Active = (short)active,
                Recovery = (short)recovery,
                OnHit = (short)onHit,
                OnBlock = (short)onBlock,
                Hits = new HitDef[hits.Length],
                HitsInSequence = hitsInSequence,
                Hurtboxes = new BoxKey[hurtboxes.Length],
                Cancels = new CancelWindow[cancels.Length],
                Invulnerable = new InvulnWindow[invulnerable.Length],
                Motion = new MotionKey[motion.Length],
                ArmorFrom = (short)armorFrom,
                ArmorTo = (short)armorTo,
                ArmorHits = (byte)Mathf.Clamp(armorHits, 0, 255),
                Command = new CommandDef
                {
                    Motion = command.motion,
                    Buttons = command.buttons,
                    ButtonCount = (byte)Mathf.Clamp(command.buttonCount, 1, 2),
                    Posture = command.posture,
                    DriveCost = command.driveCost,
                    SuperCost = (byte)Mathf.Clamp(command.superCost, 0, 255),
                    CriticalArt = command.criticalArt,
                    RequireBack = command.requireBack,
                    Priority = (byte)Mathf.Clamp(command.priority, 0, 255),
                },
            };
            for (int i = 0; i < hits.Length; i++) 
            {
                m.Hits[i] = hits[i].ToDef();
                m.Hits[i].Strength = Strength(last: i == hits.Length - 1);
            }
            for (int i = 0; i < hurtboxes.Length; i++)
                m.Hurtboxes[i] = new BoxKey { From = (short)hurtboxes[i].from, To = (short)hurtboxes[i].to, Box = hurtboxes[i].box.ToBox() };
            for (int i = 0; i < cancels.Length; i++)
                m.Cancels[i] = new CancelWindow { From = (short)cancels[i].from, To = (short)cancels[i].to, Kinds = cancels[i].kinds };
            for (int i = 0; i < invulnerable.Length; i++)
                m.Invulnerable[i] = new InvulnWindow { From = (short)invulnerable[i].from, To = (short)invulnerable[i].to, Kinds = invulnerable[i].kinds };
            for (int i = 0; i < motion.Length; i++)
                m.Motion[i] = new MotionKey
                {
                    From = (short)motion[i].from, To = (short)motion[i].to,
                    VelX = Data.Bake.Cm(motion[i].velXCm), TakeOffVelY = Data.Bake.Cm(motion[i].takeOffVelYCm),
                };
            if (projectile != null && projectile.enabled)
            {
                m.Projectile = new ProjectileDef
                {
                    SpawnFrame = (short)startup,
                    OffsetX = Data.Bake.Cm(projectile.offsetXCm),
                    OffsetY = Data.Bake.Cm(projectile.offsetYCm),
                    Speed = Data.Bake.Cm(projectile.speedCm),
                    Lifetime = (short)projectile.lifetime,
                    Box = projectile.box.ToBox(),
                    Hit = projectile.hit.ToDef(),
                    Hits = (byte)Mathf.Clamp(projectile.hits, 1, 255),
                    HitInterval = (byte)Mathf.Clamp(projectile.hitInterval, 1, 255),
                    LastReaction = projectile.lastReaction,
                };
                m.Projectile.Hit.Strength = Strength(last: projectile.hits <= 1);
            }
            if (throwData != null && throwData.enabled)
            {
                m.Throw = new ThrowDef
                {
                    Range = throwData.range.ToBox(),
                    Back = throwData.back,
                    Damage = throwData.damage,
                    HoldFrames = (short)throwData.holdFrames,
                };
            }
            return m;
        }
    }
}
