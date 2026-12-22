using System;
using System.Collections.Generic;
using ConceptHaus.Fighting.Sim;

namespace ConceptHaus.Fighting.View
{
    /// <summary>
    /// A scripted run of fighter states, one per sim frame, for judging transitions in the animation viewer:
    /// a long walk (breathing), neutral changes, a chained jab, long normals, a three-hit combo and a blocked
    /// string with hitstop (re-hit flinches). Uses the fighter's own
    /// frame data, so each strike is held for exactly the frames its hitbox is live.
    /// </summary>
    public static class BlendDemo
    {
        const int Hitstop = 12;

        public static List<FighterState> Build(CharacterTable t)
        {
            var frames = new List<FighterState>();
            Hold(frames, ActionId.Stand, 40);
            Hold(frames, ActionId.WalkForward, 71); // breathing over the walk; stops mid-stride
            Hold(frames, ActionId.Stand, 25);
            Hold(frames, ActionId.Crouch, 30);
            Hold(frames, ActionId.Stand, 25);
            Hold(frames, ActionId.Blockstun, 18);
            Hold(frames, ActionId.Stand, 25);

            int jab = t.IndexOf("5LP");
            if (jab >= 0) Move(frames, t, "5LP", t.Moves[jab].Startup + t.Moves[jab].Active); // chained out of the extended fist
            Move(frames, t, "5LP");
            Hold(frames, ActionId.Stand, 25);
            Move(frames, t, "5MK");
            Hold(frames, ActionId.Stand, 25);
            Move(frames, t, "5HK");
            Hold(frames, ActionId.Stand, 25);

            // A three-hit combo: each later hit lands part way through the stun and flinches the other way.
            Hit(frames, 24, 12, 1);
            Hit(frames, 24, 12, 2);
            Hit(frames, 24, 24, 3);
            Hold(frames, ActionId.Stand, 25);
            Block(frames, 18, 10);
            Block(frames, 18, 18);
            Hold(frames, ActionId.Stand, 40);
            return frames;
        }

        static void Hold(List<FighterState> frames, ActionId action, int length)
        {
            for (int i = 1; i <= length; i++)
                frames.Add(new FighterState { Action = (short)action, ActionFrame = (short)i, Stun = (short)(length - i + 1), Facing = 1 });
        }

        static void Move(List<FighterState> frames, CharacterTable t, string id, int length = int.MaxValue)
        {
            int index = t.IndexOf(id);
            if (index < 0) return;
            length = Math.Min(length, t.Moves[index].Total);
            for (int i = 1; i <= length; i++)
                frames.Add(new FighterState { Action = CharacterTable.ActionFor(index), ActionFrame = (short)i, Facing = 1 });
        }

        /// <summary>One hit: frozen on frame 1 for the hitstop, then the first <paramref name="length"/> frames of the stun.</summary>
        static void Hit(List<FighterState> frames, int stun, int length, int comboHits) =>
            Stun(frames, ActionId.Hitstun, stun, length, comboHits);

        static void Block(List<FighterState> frames, int stun, int length) => Stun(frames, ActionId.Blockstun, stun, length, 0);

        static void Stun(List<FighterState> frames, ActionId action, int stun, int length, int comboHits)
        {
            for (int h = Hitstop; h > 0; h--)
                frames.Add(new FighterState { Action = (short)action, ActionFrame = 1, Stun = (short)stun, Hitstop = (byte)h, ComboHits = (byte)comboHits, Facing = 1 });
            for (int i = 1; i <= length; i++)
                frames.Add(new FighterState { Action = (short)action, ActionFrame = (short)i, Stun = (short)(stun - i + 1), ComboHits = (byte)comboHits, Facing = 1 });
        }
    }
}
