using ConceptHaus.Fighting.Sim;
using UnityEngine;

namespace ConceptHaus.Fighting.View
{
    /// <summary>
    /// Presentation-only contact between a striking limb and the victim's body.
    /// Too short: on a hit or a block the fist or foot is moved onto the body by at most <see cref="MaxCorrection"/>, first with
    /// two-bone IK on the limb and, when a straight limb cannot reach, by pressing the hips forward over planted feet.
    /// Too deep: on every frame of the strike the limb stops at the body, by bending the elbow or knee, and an
    /// attacker standing closer than the strike has room for is drawn a little further back (<see cref="StepBack"/>).
    /// Everything is worked out from the two sim states and the poses on screen, so rollbacks and replays draw the
    /// same thing.
    /// </summary>
    public static class ContactCorrection
    {
        /// <summary>Furthest the limb is moved towards the victim from where the clip puts it, in metres.</summary>
        public const float MaxCorrection = 0.18f;
        /// <summary>The same for an airborne attacker, whose whole body moves: there are no feet on the floor to give it away.</summary>
        public const float MaxAirCorrection = 0.32f;
        /// <summary>A jump attack comes down through the front of the jacket, so it stops a little earlier on a body.</summary>
        const float AirSkin = 0.07f;
        /// <summary>Furthest a standing attacker's limb is lowered onto somebody it would pass over.</summary>
        const float MaxLower = 0.6f;
        /// <summary>How deep the attacker leans into the victim, in metres. The same all through the hit pause: nothing moves in it.</summary>
        public const float Creep = 0.03f;
        /// <summary>Frames after hitstop the correction fades out over.</summary>
        public const int ReleaseFrames = 6;
        /// <summary>
        /// How far short of the middle of the body a limb stops, so it sinks about 10 cm in: the toes run on
        /// past the middle of the foot, and a head is narrower than a chest.
        /// </summary>
        const float FootDepth = 0.31f, HeadDepth = 0.1f;
        /// <summary>
        /// Distance between the fighters, in metres, that a strike is drawn from at the least: with less room than
        /// this the elbow or knee would have to fold up to stop at the body.
        /// </summary>
        public const float PunchRoom = 0.95f, KickRoom = 1.05f;
        /// <summary>A limb pulled back to the body keeps at least this share of its full length.</summary>
        const float MinReach = 0.7f;
        /// <summary>Furthest the hips move back when a folded limb is still too deep, in metres.</summary>
        const float MaxLeanBack = 0.26f;
        /// <summary>Height above the victim's face over which the depth limit lets go, in metres.</summary>
        const float OverHead = 0.15f;
        const float HeadRadius = 0.12f;
        /// <summary>How far short of the middle of a thigh or shin a foot and a fist stop: a leg is thinner than a chest.</summary>
        const float FootAtLeg = 0.295f, FistAtLeg = 0.03f;
        /// <summary>The same up at the hip, where the leg is as thick as the body; and what a belly and a chest add for a fist.</summary>
        const float FootAtHip = 0.44f, FistAtBelly = 0.36f, FistAtChest = 0.095f;
        /// <summary>The same for a guarding forearm, which the limb meets rather than sinks into.</summary>
        const float FootAtGuard = 0.218f, FistAtGuard = 0.107f;
        /// <summary>A fist coming down on a guard is set this far below the guard's top knuckles, so the two meet, in metres.</summary>
        const float FistOnGuard = 0.09f;
        /// <summary>A limb this far above the knuckles or below the elbows still meets the guard, in metres.</summary>
        const float GuardAbove = 0.15f, GuardBelow = 0.15f;
        /// <summary>Height above the knuckles at which the guard starts to let go of a limb passing over it.</summary>
        const float OverGuard = 0.06f;
        /// <summary>
        /// A head bowed towards the attacker leads with its crown: how far that is beyond the face, how far short of it a
        /// fist stops (less for one that points up, or a head that ducks), and the lean (sine of the angle from upright) over which this comes in.
        /// </summary>
        const float CrownAbove = 0.13f, FistAtCrown = 0.11f, DuckedAtCrown = 0.06f, BowFrom = 0.4f, BowFull = 0.55f;
        /// <summary>Hair stands this far above the crown, and the chin this far below the face; under it the limit lets go over the last length.</summary>
        const float HairAbove = 0.1f, ChinBelow = 0.12f, UnderChin = 0.05f;
        /// <summary>
        /// Points of a victim's body line: hips, chest, neck, face; the leading leg's knee and ankle; then both
        /// forearms, elbow and knuckles.
        /// </summary>
        public const int BodyPoints = 10;
        const int Knee = 4, Ankle = 5, Forearms = 6;

        public static bool IsKick(FighterAnimationSet.ContactLimb limb) =>
            limb == FighterAnimationSet.ContactLimb.RightFoot || limb == FighterAnimationSet.ContactLimb.LeftFoot;

        static bool IsLeft(FighterAnimationSet.ContactLimb limb) =>
            limb == FighterAnimationSet.ContactLimb.LeftFoot || limb == FighterAnimationSet.ContactLimb.LeftHand;

        /// <summary>Room a strike with this limb needs when its entry does not say.</summary>
        public static float DefaultRoom(FighterAnimationSet.ContactLimb limb) => IsKick(limb) ? KickRoom : PunchRoom;

        /// <summary>A fighter knocked about by a hit: every reaction except a throw's.</summary>
        static bool IsStruck(ActionId id) => id.IsHitstun() || id == ActionId.KO || id == ActionId.Knockdown || id.IsJuggleable();

        /// <summary>
        /// Strength of the correction and forward creep in metres for this pair of states. False when the attacker's
        /// move has not landed, or the victim is not in the reaction it caused.
        /// </summary>
        public static bool Weights(in FighterState attacker, CharacterTable table, in FighterState victim,
                                   out float weight, out float creep)
        {
            weight = creep = 0f;
            if (!attacker.InMove || !table.IsMove(attacker.Action) || attacker.HitsLanded == 0) return false;
            var id = victim.ActionId;
            bool blocked = (attacker.Move & MoveFlags.Hit) == 0;
            if (blocked ? (attacker.Move & MoveFlags.Blocked) == 0 || !id.IsBlockstun() : !IsStruck(id)) return false;

            if (victim.Hitstop > 0)
            {
                // on the body from the first frame of the pause, and still until its last
                weight = 1f;
                creep = blocked ? 0f : Creep; // a guard holds the limb where it met it
                return true;
            }
            float left = 1f - Mathf.Clamp01(victim.ActionFrame / (float)ReleaseFrames);
            weight = left * left * (3f - 2f * left);
            creep = blocked ? 0f : Creep * weight;
            return weight > 0f;
        }

        /// <summary>
        /// How far back the attacker is drawn from its sim position, in metres. Eases in over the startup, holds
        /// through the active frames and the freeze, and eases out over the recovery. The distance is the one the hit
        /// landed at: the victim's slide away afterwards is taken out, so the attacker does not slide after them.
        /// </summary>
        public static float StepBack(in FighterState attacker, CharacterTable table, in FighterState victim,
                                     FighterAnimationSet.ContactLimb limb, float room = 0f)
        {
            if (limb == FighterAnimationSet.ContactLimb.None || !attacker.InMove || !table.IsMove(attacker.Action)) return 0f;
            if ((victim.X - attacker.X) * attacker.Facing <= 0) return 0f;
            var move = table.MoveFor(attacker.Action);
            if (room <= 0f) room = DefaultRoom(limb);
            // a head launched by a fist snaps away from it: the attacker drives in after it instead of keeping the distance
            if (!IsKick(limb) && attacker.HitsLanded != 0 && victim.ActionId == ActionId.AirHit && victim.HitZone == HitZone.Head)
                room -= LaunchDrive;
            float from = StruckFrom(attacker, move, victim);
            bool rising = !IsKick(limb) && room >= RisingRoom && move.ArmorHits == 0; // a Drive Impact goes straight ahead
            float extra = 0f;
            if (rising && attacker.HitsLanded != 0 && victim.ActionId.IsBlockstun())
            {
                // raised forearms stand ahead of the body: without the extra room the arm folds double behind them
                bool low = victim.ActionId == ActionId.CrouchBlockstun;
                extra = (low && move.Hits.Length > 1 ? LowGuardExtraRoom : GuardExtraRoom)
                      * (move.Hits.Length > 1 ? 1f - Mathf.Clamp01((from - room) / 0.1f) : 1f); // an arm at full stretch is not folded
            }
            // the victim gives part of the room, once hit (see Knock); the rest is the attacker's
            float back = Mathf.Max(0f, room + extra - from - KnockFor(move, from));
            // a rising fist that catches somebody at its very end drives in after them
            if (rising && move.Hits.Length > 1 && attacker.HitsLanded != 0 && from > room + DriveFrom && Weights(attacker, table, victim, out float caught, out _))
                back -= Mathf.Min(MaxDrive, from - room - DriveFrom + (victim.ActionId == ActionId.CrouchBlockstun ? LowGuardDrive : 0f)) * caught;

            int intoRecovery = attacker.ActionFrame - (move.Startup + move.Active - 1);
            float ease = intoRecovery > 0
                ? 1f - Mathf.Clamp01(intoRecovery / (float)Mathf.Max(1, move.Recovery))
                : Mathf.Clamp01(attacker.ActionFrame / (float)Mathf.Max(1, (int)move.Startup));
            // someone jumping over leaves room again; someone this strike has launched is still being hit
            float grounded = attacker.HitsLanded != 0 && IsStruck(victim.ActionId) ? 1f : 1f - Mathf.Clamp01(SimSpace.ToMeters(victim.Y) / 0.5f);
            return back * Smooth(ease) * grounded;
        }

        /// <summary>Room from which a punch counts as a rising one; what a guard adds to it, in metres.</summary>
        const float RisingRoom = 1.25f, GuardExtraRoom = 0.14f, LowGuardExtraRoom = 0.24f;
        /// <summary>How far past its room a rising punch has to land before it is drawn closer, and by how much at most, in metres.</summary>
        const float DriveFrom = 0.02f, MaxDrive = 0.3f, LowGuardDrive = 0.08f;

        /// <summary>How much closer a punch that launches is drawn once it has landed, in metres.</summary>
        const float LaunchDrive = 0.24f;

        /// <summary>Share of its coming slide a victim struck at close range is already drawn into on contact.</summary>
        const float KnockShare = 0.45f;
        /// <summary>Distance in metres under which that happens.</summary>
        const float KnockRoom = 1f;
        /// <summary>The same for a guard, which stands further out and needs the limb stopped earlier.</summary>
        const float GuardKnockShare = 1f, GuardKnockRoom = 1.35f;

        /// <summary>
        /// How far a struck or blocking fighter is drawn away from the attacker ahead of the sim, in metres. The blow
        /// moves them on the contact frame, and as the sim's own slide uses up the pushback this gives it back, so they
        /// only ever move away.
        /// </summary>
        public static float Knock(in FighterState victim, in FighterState attacker)
        {
            var id = victim.ActionId;
            if (victim.Pushback <= 0 || victim.Airborne || !(id == ActionId.Hitstun || id == ActionId.CrouchHitstun || id.IsBlockstun())) return 0f;
            float apart = Mathf.Abs(SimSpace.ToMeters(victim.X - attacker.X));
            bool guard = id.IsBlockstun();
            return Mathf.Min((guard ? GuardKnockShare : KnockShare) * SimSpace.ToMeters(victim.Pushback),
                Mathf.Max(0f, (guard ? GuardKnockRoom : KnockRoom) - apart));
        }

        /// <summary>Metres between two fighters that keep the head of one who falls on the face off the other's feet, and the most that is made up.</summary>
        const float SlumpRoom = 1.35f, MaxSlump = 0.45f;
        /// <summary>Frames of the knockdown over which the fall goes backwards that far, and over which getting up gives it back.</summary>
        const int SlumpFrames = 14, SlumpBackFrom = 38, SlumpBackTo = 64;

        /// <summary>
        /// How far away from the opponent somebody is drawn who drops from the knees on to the face, in metres. The sim keeps
        /// them where they were hit, which is too close to lie down in front of somebody.
        /// </summary>
        public static float Slump(in FighterState f, in FighterState other)
        {
            bool stays = f.ActionId == ActionId.KO;
            if (!stays && f.ActionId != ActionId.Knockdown || f.HitZone != HitZone.Slumped || (other.X - f.X) * f.Facing <= 0) return 0f;
            float missing = Mathf.Clamp(SlumpRoom - Mathf.Abs(SimSpace.ToMeters(f.X - other.X)), 0f, MaxSlump);
            return missing * Smooth(Mathf.Clamp01(f.ActionFrame / (float)SlumpFrames)) * (stays ? 1f : 1f - Smooth(Mathf.Clamp01((f.ActionFrame - SlumpBackFrom) / (float)(SlumpBackTo - SlumpBackFrom))));
        }

        /// <summary>The knock this move's first hit will give from here, so the attacker's step can count on it.</summary>
        static float KnockFor(MoveDef move, float from)
        {
            if (move.Hits.Length == 0 || move.Hits[0].Reaction != HitReaction.Stun) return 0f;
            return Mathf.Min(KnockShare * SimSpace.ToMeters(move.Hits[0].Pushback), Mathf.Max(0f, KnockRoom - from));
        }

        /// <summary>Metres between the two when the strike landed, or now when it has not.</summary>
        static float StruckFrom(in FighterState attacker, MoveDef move, in FighterState victim)
        {
            int apart = (victim.X - attacker.X) * attacker.Facing;
            bool blocked = victim.ActionId.IsBlockstun();
            if (attacker.HitsLanded != 0 && (victim.ActionId == ActionId.AirHit || victim.ActionId == ActionId.KO))
                apart -= victim.VelX * attacker.Facing * Mathf.Max(0, victim.ActionFrame - 1); // flying off
            else if (attacker.HitsLanded != 0 && (blocked || victim.ActionId.IsHitstun()))
            {
                int slide = 0;
                for (int i = 0; i < move.Hits.Length; i++)
                    if ((attacker.HitsLanded & (1 << i)) != 0) slide = blocked ? move.Hits[i].BlockPushback : move.Hits[i].Pushback;
                apart -= Mathf.Max(0, slide - victim.Pushback);
            }
            return SimSpace.ToMeters(Mathf.Max(0, apart));
        }

        /// <summary>
        /// Furthest the limb may reach ahead of the attacker's sim position after a hit, in metres, so a limb bent by a
        /// close opponent does not spring straight on the frame they leave. A head snaps away and the fist follows
        /// through a little more each frame; a body folds over the limb, which draws back from where it landed.
        /// No limit before the hit and during the freeze.
        /// </summary>
        public static float FollowThrough(in FighterState attacker, CharacterTable table, in FighterState victim, bool kick)
        {
            if (!table.IsMove(attacker.Action) || attacker.HitsLanded == 0 || victim.Hitstop > 0 ||
                !(IsStruck(victim.ActionId) || victim.ActionId.IsBlockstun())) return float.MaxValue;
            float from = StruckFrom(attacker, table.MoveFor(attacker.Action), victim);
            return victim.ActionId.IsBlockstun() || victim.HitZone == HitZone.Head
                ? from + FollowSpeed * victim.ActionFrame
                : from - (kick ? FootShort : FistShort) - DrawBackSpeed * Mathf.Min(victim.ActionFrame, ReleaseFrames)
                       + LetGoSpeed * Mathf.Max(0, victim.ActionFrame - ReleaseFrames);
        }

        /// <summary>
        /// Metres per frame after the freeze: a fist following a head, a limb drawing back from a body, and that limb
        /// going back to the clip once the release is over.
        /// </summary>
        const float FollowSpeed = 0.05f, DrawBackSpeed = 0.02f, LetGoSpeed = 0.03f;
        /// <summary>How far ahead of the victim's sim position a fist or foot ends up in a body hit, in metres.</summary>
        const float FistShort = 0.06f, FootShort = 0.11f;

        /// <summary>What is left of a step back when the strike is cut short, by a cancel or by being hit.</summary>
        public static float StepBackAfter(float shown, int actionFrame) =>
            shown * (1f - Smooth(Mathf.Clamp01(actionFrame / (float)StepReleaseFrames)));

        /// <summary>Metres between the fighters a kneeling landing needs, so that the lowered head stays clear of the other one's body.</summary>
        public const float KneelRoom = 0.98f;

        /// <summary>How much of that was missing where the fighter touched down.</summary>
        public static float KneelRoomShort(in FighterState f) => Mathf.Max(0f, KneelRoom - SimSpace.ToMeters(f.LandGap));

        /// <summary>
        /// How far back a kneeling landing is drawn: from what the strike left to <paramref name="back"/> while the feet are
        /// still arriving, then still, and given up as the fighter rises.
        /// </summary>
        public static float KneelStep(float from, float back, int offset, int frames)
        {
            float rise = frames * 0.6f;
            return Mathf.Lerp(from, back, (offset + 1) / 3f) * (1f - Smooth(Mathf.Clamp01((offset - rise) / Mathf.Max(1f, frames - rise))));
        }

        /// <summary>Frames of the next action that a cut-short step back is given up over.</summary>
        public const int StepReleaseFrames = 8;

        static float Smooth(float t) => t * t * (3f - 2f * t);

        /// <summary>The victim's body line (see <see cref="BodyPoints"/>) in <paramref name="space"/>'s local coordinates.</summary>
        public static void BodyLine(Animator victim, Transform space, Vector3 shake, Vector3[] line)
        {
            Vector3 head = victim.GetBoneTransform(HumanBodyBones.Head).position;
            var chest = victim.GetBoneTransform(HumanBodyBones.UpperChest);
            if (chest == null) chest = victim.GetBoneTransform(HumanBodyBones.Chest);
            Vector3 neck = victim.GetBoneTransform(HumanBodyBones.Neck).position;
            line[0] = space.InverseTransformPoint(victim.GetBoneTransform(HumanBodyBones.Hips).position - shake);
            line[1] = space.InverseTransformPoint(chest.position - shake);
            line[2] = space.InverseTransformPoint(neck - shake);
            line[3] = space.InverseTransformPoint(head + (head - neck).normalized * 0.08f - shake);
            // the leg nearer the attacker
            Vector3 left = space.InverseTransformPoint(victim.GetBoneTransform(HumanBodyBones.LeftFoot).position - shake);
            Vector3 right = space.InverseTransformPoint(victim.GetBoneTransform(HumanBodyBones.RightFoot).position - shake);
            bool lead = left.z <= right.z;
            line[Knee] = space.InverseTransformPoint(victim.GetBoneTransform(lead ? HumanBodyBones.LeftLowerLeg : HumanBodyBones.RightLowerLeg).position - shake);
            line[Ankle] = lead ? left : right;
            for (int i = 0; i < 2; i++)
            {
                var hand = victim.GetBoneTransform(i == 0 ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand);
                var elbow = victim.GetBoneTransform(i == 0 ? HumanBodyBones.LeftLowerArm : HumanBodyBones.RightLowerArm).position;
                line[Forearms + 2 * i] = space.InverseTransformPoint(elbow - shake);
                line[Forearms + 2 * i + 1] = space.InverseTransformPoint(hand.position + (hand.position - elbow).normalized * 0.07f - shake);
            }
        }

        /// <summary>
        /// Where a limb at <paramref name="tip"/> should end up: on the body line, close to its own height; on the
        /// forearms when the victim guards, or the leading leg when that is what covers a low kick.
        /// </summary>
        public static Vector3 Target(Vector3 tip, Vector3[] line, HitZone zone, bool kick, bool guard = false, float atCrown = FistAtCrown)
        {
            float low = Mathf.Min(line[0].y, line[3].y), high = Mathf.Max(line[0].y, line[3].y);
            // a string that began at the legs and is above them by now meets the arms or the body
            if (!kick && zone == HitZone.Leg && tip.y > line[1].y) zone = HitZone.Body;
            if (guard && zone != HitZone.Leg && tip.y < Mathf.Min(line[Forearms].y, line[Forearms + 2].y) - GuardBelow)
            {
                guard = false; // under the arms
                if (tip.y < line[0].y) zone = HitZone.Leg;
            }
            // the thighs of a crouch lie flat: a foot above them meets the belly instead of dropping into the lap
            if (kick && !guard && zone == HitZone.Leg && Crouches(line) && tip.y > Mathf.Max(line[0].y, line[Knee].y) + OverThigh) zone = HitZone.Body;
            if (guard && zone != HitZone.Leg)
            {
                low = Mathf.Min(line[Forearms].y, line[Forearms + 2].y);
                high = Mathf.Max(line[Forearms + 1].y, line[Forearms + 3].y) - (kick ? 0f : FistOnGuard);
            }
            else if (zone == HitZone.Leg) { high = Mathf.Max(low, line[0].y) - (guard && kick && Crouches(line) ? UnderHand : 0f); low = line[Ankle].y; }
            else if (zone == HitZone.Head) low = Mathf.Max(low, Mathf.Lerp(line[2].y, line[3].y, 0.6f));
            float y = Mathf.Clamp(tip.y, low, high);
            float stop = float.MaxValue;
            if (guard) stop = Mathf.Min(GuardStop(line, y, kick), LegStop(line, y, kick));
            else if (zone == HitZone.Leg) stop = LegStop(line, y, kick);
            if (stop < float.MaxValue) return new Vector3(tip.x, y, stop);

            float z = line[3].z;
            for (int i = 0; i < 3; i++)
            {
                if (!Along(line[i], line[i + 1], y, out float at)) continue;
                z = at;
                break;
            }
            z -= kick ? KickDepth(line) : zone == HitZone.Head ? HeadDepth : Belly(line, y);
            if (!kick) z = Mathf.Min(z, CrownStop(line, tip.y, atCrown));
            return new Vector3(tip.x, y, z);
        }

        static Vector3 Crown(Vector3[] line) => line[3] + (line[3] - line[2]).normalized * CrownAbove;

        /// <summary>Where a fist stops at a head bowed towards it at this height, or MaxValue for a head held up.</summary>
        static float CrownStop(Vector3[] line, float y, float atCrown = FistAtCrown)
        {
            float bow = Mathf.InverseLerp(BowFrom, BowFull, -(line[3] - line[2]).normalized.z);
            Vector3 crown = Crown(line);
            float low = Mathf.Min(line[3].y, crown.y), high = Mathf.Max(line[3].y, crown.y);
            if (bow <= 0f || y < low - ChinBelow - UnderChin || y > high + HairAbove + OverHead) return float.MaxValue;
            Along(line[3], crown, Mathf.Clamp(y, low, high), out float z);
            return z - atCrown * bow + CrownAbove * (1f - bow) + MaxCorrection * Mathf.Clamp01((low - ChinBelow - y) / UnderChin);
        }

        /// <summary>Middle of a foot to the skin of a bowed head it meets, and how far under the elbows a guard still stops a falling kick, in metres.</summary>
        const float FootAtHead = 0.2f, GuardBelowAfter = 0.35f;

        /// <summary>Where a foot stops at a head that comes down in front of the body, or MaxValue for a head held up.</summary>
        static float FootAtHeadStop(Vector3[] line, float y)
        {
            float bow = Mathf.InverseLerp(BowFrom, BowFull, -(line[3] - line[2]).normalized.z);
            Vector3 crown = Crown(line);
            float low = Mathf.Min(line[3].y, crown.y) - ChinBelow, high = Mathf.Max(line[3].y, crown.y) + HairAbove;
            float off = Mathf.Max(low - y, y - high) / OverHead;
            if (bow <= 0f || off >= 1f) return float.MaxValue;
            return Mathf.Min(line[3].z, crown.z) - FootAtHead * bow + MaxCorrection * (Mathf.Clamp01(off) + 1f - bow);
        }

        /// <summary>How far ahead a segment is at a height; false when it does not reach that height.</summary>
        static bool Along(Vector3 a, Vector3 b, float y, out float z)
        {
            z = 0f;
            if (y < Mathf.Min(a.y, b.y) || y > Mathf.Max(a.y, b.y)) return false;
            z = Mathf.Lerp(a.z, b.z, Mathf.Abs(b.y - a.y) < 1e-4f ? 0f : (y - a.y) / (b.y - a.y));
            return true;
        }

        /// <summary>Hips lower than this, in metres, are a crouch: the thighs stick out ahead and the back is rounded.</summary>
        const float CrouchHips = 0.7f, CrouchSkin = 0.05f, ThighAbove = 0.14f;

        /// <summary>A foot this far above the bone of a crouching thigh clears the leg, in metres.</summary>
        const float OverThigh = 0.1f;
        /// <summary>A low guard holds one hand out over the shin: a blocked foot passes this far under the hips, below it.</summary>
        const float UnderHand = 0.18f;
        /// <summary>How much earlier a foot stops at a crouching belly, and how much further it may be stretched to one.</summary>
        const float CrouchKickSkin = 0.02f, CrouchKickReach = 0.05f;

        static float KickDepth(Vector3[] line) => FootDepth + (Crouches(line) ? CrouchKickSkin : 0f);

        static bool Crouches(Vector3[] line) => line[0].y < CrouchHips && line[2].y > line[0].y;

        /// <summary>What the belly stands out ahead of the line from the hips to the chest.</summary>
        static float Belly(Vector3[] line, float y) =>
            (Crouches(line) ? CrouchSkin : 0f) + Mathf.Lerp(FistAtBelly, FistAtChest, (y - line[0].y) / Mathf.Max(0.1f, line[1].y - line[0].y)) * (1f - Mathf.InverseLerp(line[2].y - 0.05f, line[2].y + 0.05f, y));

        /// <summary>Where a limb stops at the leading leg at this height, or MaxValue above it.</summary>
        static float LegStop(Vector3[] line, float y, bool kick)
        {
            float stop = float.MaxValue, inset = kick ? FootAtLeg : FistAtLeg;
            y = Mathf.Max(y, line[Ankle].y);
            float thigh = Mathf.Max(line[0].y, line[Knee].y);
            if (Crouches(line) && y > thigh && y < thigh + ThighAbove) y = thigh;
            if (Along(line[0], line[Knee], y, out float z))
                stop = Mathf.Min(stop, z - (kick ? Mathf.Lerp(FootAtLeg, FootAtHip, Mathf.InverseLerp(line[Knee].y, line[0].y, y)) : inset));
            if (Along(line[Knee], line[Ankle], y, out z)) stop = Mathf.Min(stop, z - inset);
            return stop;
        }

        /// <summary>Where a limb stops at the guarding forearms at this height, or MaxValue clear of them.</summary>
        static float GuardStop(Vector3[] line, float y, bool kick, float below = GuardBelow)
        {
            float stop = float.MaxValue, inset = kick ? FootAtGuard : FistAtGuard;
            for (int i = Forearms; i < Forearms + 4; i += 2)
            {
                float bottom = Mathf.Min(line[i].y, line[i + 1].y), top = Mathf.Max(line[i].y, line[i + 1].y);
                if (y < bottom - below || y > top + GuardAbove) continue;
                if (Along(line[i], line[i + 1], Mathf.Clamp(y, bottom, top), out float z)) stop = Mathf.Min(stop, z - inset);
            }
            return stop;
        }

        /// <summary>
        /// Applies the correction to the posed model under <paramref name="root"/> (which must not be mirrored) and
        /// returns the limb's end in root space. The limb goes no further ahead than <paramref name="furthest"/>.
        /// An airborne attacker has no planted feet to keep.
        /// </summary>
        public static Vector3 Solve(Animator model, Transform root, FighterAnimationSet.ContactLimb limb, HitZone zone,
                                    Vector3[] line, float weight, float creep,
                                    float furthest = float.MaxValue, bool guard = false, bool airborne = false)
        {
            const float NoLimit = 1e6f; // FollowThrough only sets one once the freeze is over
            bool kick = IsKick(limb), left = IsLeft(limb);
            var hips = model.GetBoneTransform(HumanBodyBones.Hips);
            Limb(model, kick, left, out var upper, out var lower, out var end);

            Vector3 tip = root.InverseTransformPoint(Tip(model, end, kick, left));
            float skin = airborne && !guard && zone == HitZone.Body && !Crouches(line) ? AirSkin : 0f;
            // the front of a rising fist points up, so it stops a little earlier at a rounded back and at a guard
            bool rising = !kick && (Tip(model, end, false, left) - end.position).normalized.y > 0.5f;
            if (rising && limb != FighterAnimationSet.ContactLimb.BothHands && Crouches(line)) skin = guard ? RisingGuardSkin - OverHands * Mathf.Clamp01((tip.y - Mathf.Max(line[Forearms + 1].y, line[Forearms + 3].y)) / OverGuard) : RisingSkin;
            if (kick && !airborne && zone == HitZone.Leg) skin = SweepSkin * FlatOnFloor(model, root, end, left, tip);
            Vector3 delta = Target(tip, line, zone, kick, guard, rising || Crouches(line) ? DuckedAtCrown : FistAtCrown) - Vector3.forward * skin - tip;
            // an uppercut meets a crouching opponent on the way up: the arm may be drawn lower by much more
            float down = airborne ? 0f : Mathf.Max(0f, Mathf.Min(MaxLower, -delta.y) - MaxCorrection);
            delta.y += down;
            float wanted = Mathf.Clamp(delta.y, -MaxAirCorrection, MaxAirCorrection);
            delta = Vector3.ClampMagnitude(delta, airborne ? MaxAirCorrection : MaxCorrection + (kick && !guard && Crouches(line) ? CrouchKickReach : 0f));
            // a fist coming down right on top of a guard is deep behind it: backing out must not use up what lowers it onto the arms
            if (airborne && guard && !kick && !rising) delta.y = Mathf.Lerp(delta.y, wanted, 0.65f);
            delta.y -= down;
            delta *= weight;
            float over = Mathf.Max(Overshoot(tip + delta + Vector3.forward * skin, line, zone, kick, guard, furthest < NoLimit, rising || Crouches(line) ? DuckedAtCrown : FistAtCrown), tip.z + delta.z - furthest);
            if (weight <= 0f && over <= 0f) return tip;
            delta.z -= over;
            Vector3 shift = root.TransformVector(delta + Vector3.forward * creep);
            Vector3 goal = end.position + shift;

            bool both = limb == FighterAnimationSet.ContactLimb.BothHands;
            Transform upper2 = null, lower2 = null, end2 = null;
            Vector3 goal2 = default;
            Quaternion turn2 = default;
            if (both)
            {
                Limb(model, false, true, out upper2, out lower2, out end2);
                goal2 = end2.position + shift;
                turn2 = end2.rotation;
            }

            var endRotation = end.rotation;
            var endLocal = end.localRotation;
            float least = MinReach * (Vector3.Distance(upper.position, lower.position) + Vector3.Distance(lower.position, end.position));
            float tight = over > 0f ? Mathf.Clamp(least - Vector3.Distance(upper.position, goal), 0f, MaxLeanBack) : 0f;
            if (tight > 0.001f) PressForward(model, hips, root.forward * -tight, kick, left, airborne);
            TwoBone(upper, lower, end, goal);
            Vector3 missing = root.InverseTransformVector(goal - end.position);
            Vector3 push = airborne ? new Vector3(0f, missing.y, Mathf.Max(0f, missing.z))
                                    : Vector3.forward * Mathf.Clamp(missing.z, 0f, MaxCorrection + Creep);
            if (push.sqrMagnitude > 1e-6f)
            {
                PressForward(model, hips, root.TransformVector(push), kick, left, airborne);
                TwoBone(upper, lower, end, goal);
            }
            end.rotation = endRotation;
            if (!kick && !both) StraightWrist(model, upper, lower, end, left, endLocal, endRotation, guard ? FistAhead : 0f);
            if (both)
            {
                TwoBone(upper2, lower2, end2, goal2);
                end2.rotation = turn2;
            }
            return root.InverseTransformPoint(Tip(model, end, kick, left));
        }

        /// <summary>Where a striking limb starts and where it ends, as posed.</summary>
        public static void Ends(Animator model, FighterAnimationSet.ContactLimb limb, out Vector3 joint, out Vector3 tip) => Ends(model, limb, out joint, out _, out tip);

        /// <summary>The same with the elbow or knee between them.</summary>
        public static void Ends(Animator model, FighterAnimationSet.ContactLimb limb, out Vector3 joint, out Vector3 middle, out Vector3 tip)
        {
            bool kick = IsKick(limb), left = IsLeft(limb);
            Limb(model, kick, left, out var upper, out var lower, out var end);
            joint = upper.position;
            middle = lower.position;
            tip = Tip(model, end, kick, left);
        }

        /// <summary>How much earlier a rising fist stops at a crouching body, and at a crouching guard, in metres.</summary>
        const float RisingSkin = 0.025f, RisingGuardSkin = 0.055f;
        /// <summary>How much of that a fist above the hands does not need, in metres: it comes down on them instead of up between the arms.</summary>
        const float OverHands = 0.06f;

        /// <summary>Furthest a guard is lifted to meet a limb coming in over it, in metres.</summary>
        const float MaxGuardLift = 0.4f;

        /// <summary>Lifts a guarding fighter's forearms to a limb coming in above them.</summary>
        public static void LiftGuard(Animator victim, Animator attacker, FighterAnimationSet.ContactLimb limb, float weight)
        {
            bool kick = IsKick(limb), side = IsLeft(limb);
            Limb(attacker, kick, side, out _, out _, out var end);
            float tip = Tip(attacker, end, kick, side).y;
            float top = Mathf.Max(victim.GetBoneTransform(HumanBodyBones.LeftHand).position.y, victim.GetBoneTransform(HumanBodyBones.RightHand).position.y);
            float lift = Mathf.Clamp(tip - top, 0f, MaxGuardLift) * weight;
            if (lift < 0.001f) return;
            for (int i = 0; i < 2; i++)
            {
                Limb(victim, false, i == 0, out var upper, out var lower, out var hand);
                Quaternion turn = hand.rotation, local = hand.localRotation;
                TwoBone(upper, lower, hand, hand.position + Vector3.up * lift);
                hand.localRotation = local;
                hand.rotation = Quaternion.RotateTowards(hand.rotation, turn, WristGive);
            }
        }

        /// <summary>Furthest a wrist bends to keep the fist facing the way the clip has it when the arm is moved, in degrees.</summary>
        const float WristGive = 8f;
        /// <summary>How far a closed fist stands out ahead of the knuckle joints, in metres.</summary>
        const float FistAhead = 0.05f;

        /// <summary>
        /// A rising punch folded hard by a close opponent can leave the forearm pointing away from where the fist should
        /// face. The elbow then goes round under the fist, with the wrist and the shoulder where they are.
        /// </summary>
        static void SwingElbow(Transform upper, Transform lower, Transform end, Vector3 facing)
        {
            float share = Mathf.InverseLerp(SwingFrom, SwingFull, Vector3.Angle(end.position - lower.position, facing))
                        * Mathf.InverseLerp(0.5f, 0.8f, facing.y);
            Vector3 axis = (end.position - upper.position).normalized;
            Vector3 elbow = Vector3.ProjectOnPlane(lower.position - upper.position, axis), behind = -Vector3.ProjectOnPlane(facing, axis);
            if (share <= 0f || elbow.sqrMagnitude < 1e-6f || behind.sqrMagnitude < 1e-3f) return;
            upper.rotation = Quaternion.AngleAxis(Vector3.SignedAngle(elbow, behind, axis) * Smooth(share), axis) * upper.rotation;
        }

        /// <summary>Angles in degrees between forearm and fist over which the elbow comes round.</summary>
        const float SwingFrom = 30f, SwingFull = 75f;

        /// <summary>
        /// After the arm has been moved: the fist turns with the forearm instead of kinking at the wrist, and the arm is
        /// set again so that the knuckles, or on a guard the front of the fist, stay where they were put.
        /// </summary>
        static void StraightWrist(Animator model, Transform upper, Transform lower, Transform end, bool left, Quaternion local, Quaternion turn, float ahead)
        {
            Vector3 Front()
            {
                Vector3 tip = Tip(model, end, false, left);
                return tip + (tip - end.position).normalized * ahead;
            }
            Vector3 front = Front();
            SwingElbow(upper, lower, end, (Tip(model, end, false, left) - end.position).normalized);
            // with next to no room the arm cannot fold any further: the closest of the tries stays
            float least = float.MaxValue;
            Quaternion bestUpper = upper.rotation, bestLower = lower.rotation, bestEnd = end.rotation;
            for (int i = 0; i < 6; i++)
            {
                end.localRotation = local;
                end.rotation = Quaternion.RotateTowards(end.rotation, turn, WristGive);
                Vector3 off = front - Front();
                if (off.sqrMagnitude < least)
                {
                    least = off.sqrMagnitude;
                    bestUpper = upper.rotation; bestLower = lower.rotation; bestEnd = end.rotation;
                }
                if (i == 5 || least < 1e-7f) break;
                TwoBone(upper, lower, end, end.position + off);
            }
            upper.rotation = bestUpper;
            lower.rotation = bestLower;
            end.rotation = bestEnd;
        }

        static void Limb(Animator model, bool kick, bool left, out Transform upper, out Transform lower, out Transform end)
        {
            upper = model.GetBoneTransform(kick ? left ? HumanBodyBones.LeftUpperLeg : HumanBodyBones.RightUpperLeg
                                                : left ? HumanBodyBones.LeftUpperArm : HumanBodyBones.RightUpperArm);
            lower = model.GetBoneTransform(kick ? left ? HumanBodyBones.LeftLowerLeg : HumanBodyBones.RightLowerLeg
                                                : left ? HumanBodyBones.LeftLowerArm : HumanBodyBones.RightLowerArm);
            end = model.GetBoneTransform(kick ? left ? HumanBodyBones.LeftFoot : HumanBodyBones.RightFoot
                                              : left ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand);
        }

        /// <summary>
        /// How far a limb at <paramref name="tip"/> is past where it should stop in the body, in metres. Once the freeze is
        /// over (<paramref name="after"/>) a body folds down onto a leg that is still out, and a falling kick drops under the guard.
        /// </summary>
        public static float Overshoot(Vector3 tip, Vector3[] line, HitZone zone, bool kick, bool guard = false, bool after = false, float atCrown = FistAtCrown)
        {
            float top = Mathf.Max(line[0].y, line[3].y);
            // the front-most part of the body at this height: a victim folding over brings the head down onto the limb
            float y = Mathf.Clamp(tip.y, Mathf.Min(line[0].y, line[3].y), top), front = float.MaxValue;
            for (int i = 0; i < 3; i++)
                if (Along(line[i], line[i + 1], y, out float at)) front = Mathf.Min(front, at);
            float off = Mathf.Abs(tip.y - line[3].y);
            if (off < HeadRadius) front = Mathf.Min(front, line[3].z + HeadRadius - Mathf.Sqrt(HeadRadius * HeadRadius - off * off));
            float over = tip.z - front + (kick ? KickDepth(line) : 0f);
            if (!kick) over += Belly(line, tip.y);
            // a head is narrower than a chest, whether or not a hit has named the zone yet
            if (!kick) over += HeadDepth * (zone == HitZone.Head ? 1f : Mathf.InverseLerp(line[2].y - 0.05f, line[2].y + 0.05f, tip.y));
            if (tip.y < Mathf.Min(line[0].y, line[3].y)) over = 0f; // under the hips there are only legs
            float leg = LegStop(line, tip.y, kick);
            if (leg < float.MaxValue) over = Mathf.Max(over, tip.z - leg);
            over *= 1f - Mathf.Clamp01((tip.y - top) / OverHead);
            if (kick && after) over = Mathf.Max(over, tip.z - FootAtHeadStop(line, tip.y));
            if (!kick)
            {
                float crown = CrownStop(line, tip.y, atCrown);
                if (crown < float.MaxValue) over = Mathf.Max(over, (tip.z - crown) * (1f - Mathf.Clamp01((tip.y - Crown(line).y - HairAbove) / OverHead)));
            }
            if (guard)
            {
                float arm = GuardStop(line, tip.y, kick, kick && after ? GuardBelowAfter : GuardBelow);
                // raised forearms stand higher than the face, so they let go by their own height
                float hands = Mathf.Max(line[Forearms + 1].y, line[Forearms + 3].y);
                if (arm < float.MaxValue) over = Mathf.Max(over, (tip.z - arm) * (1f - Mathf.InverseLerp(OverGuard, GuardAbove, tip.y - hands)));
            }
            return Mathf.Max(0f, over);
        }

        /// <summary>A sweeping foot lies flat and leads with its toes, so its middle stops this much earlier, in metres.</summary>
        const float SweepSkin = 0.12f;

        /// <summary>1 for a foot that slides over the floor toes first, 0 for one that leads with the heel or the sole.</summary>
        static float FlatOnFloor(Animator model, Transform root, Transform foot, bool left, Vector3 tip)
        {
            var toes = model.GetBoneTransform(left ? HumanBodyBones.LeftToes : HumanBodyBones.RightToes);
            if (toes == null) return 0f;
            float ahead = root.InverseTransformVector(toes.position - foot.position).normalized.z;
            return Mathf.InverseLerp(0.5f, 0.8f, ahead) * Mathf.InverseLerp(0.16f, 0.12f, tip.y);
        }

        /// <summary>Knuckles of the fist, or the middle of the foot.</summary>
        static Vector3 Tip(Animator model, Transform end, bool kick, bool left)
        {
            var next = model.GetBoneTransform(kick ? left ? HumanBodyBones.LeftToes : HumanBodyBones.RightToes
                                                  : left ? HumanBodyBones.LeftMiddleProximal : HumanBodyBones.RightMiddleProximal);
            if (next != null) return kick ? (end.position + next.position) * 0.5f : next.position;
            return end.position + (end.position - end.parent.position).normalized * 0.09f;
        }

        /// <summary>Moves the hips while the standing feet stay where they are; in the air the whole body moves.</summary>
        static void PressForward(Animator model, Transform hips, Vector3 offset, bool kick, bool kicksLeft, bool airborne)
        {
            var left = model.GetBoneTransform(HumanBodyBones.LeftFoot);
            var right = model.GetBoneTransform(HumanBodyBones.RightFoot);
            Vector3 leftAt = left.position, rightAt = right.position;
            Quaternion leftTurn = left.rotation, rightTurn = right.rotation;
            hips.position += offset;
            if (airborne) return;
            if (!kick || !kicksLeft)
            {
                TwoBone(model.GetBoneTransform(HumanBodyBones.LeftUpperLeg), model.GetBoneTransform(HumanBodyBones.LeftLowerLeg), left, leftAt);
                left.rotation = leftTurn;
            }
            if (kick && !kicksLeft) return;
            TwoBone(model.GetBoneTransform(HumanBodyBones.RightUpperLeg), model.GetBoneTransform(HumanBodyBones.RightLowerLeg), right, rightAt);
            right.rotation = rightTurn;
        }

        /// <summary>Two-bone IK that keeps the joint bending the way the pose has it.</summary>
        public static void TwoBone(Transform upper, Transform lower, Transform end, Vector3 target)
        {
            Vector3 a = upper.position, b = lower.position, c = end.position;
            float ab = Vector3.Distance(a, b), bc = Vector3.Distance(b, c);
            float reach = Mathf.Clamp(Vector3.Distance(a, target), Mathf.Abs(ab - bc) + 0.001f, ab + bc - 0.001f);
            Vector3 along = (c - a).normalized;
            Vector3 bend = Vector3.ProjectOnPlane(b - a, along);
            if (bend.sqrMagnitude < 1e-8f) bend = Vector3.ProjectOnPlane(Vector3.down, along);
            bend.Normalize();

            // The joint for this reach, in the plane the limb already bends in; then swing the limb to the target.
            float x = (ab * ab - bc * bc + reach * reach) / (2f * reach);
            float y = Mathf.Sqrt(Mathf.Max(0f, ab * ab - x * x));
            Vector3 joint = a + along * x + bend * y;
            upper.rotation = Quaternion.FromToRotation(b - a, joint - a) * upper.rotation;
            lower.rotation = Quaternion.FromToRotation(end.position - lower.position, a + along * reach - lower.position) * lower.rotation;
            upper.rotation = Quaternion.FromToRotation(end.position - a, target - a) * upper.rotation;
        }
    }
}
