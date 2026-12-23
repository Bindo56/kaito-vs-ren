using System.Text;
using ConceptHaus.Fighting.AI;
using ConceptHaus.Fighting.Sim;

namespace ConceptHaus.Fighting.Game
{
    /// <summary>Writes commands the way the player presses them: arrows for directions, key or pad names for buttons.</summary>
    public static class InputText
    {
        const string Arrows = "?↙↓↘←•→↖↑↗"; // by numpad digit
        static readonly string[] Keys = { "U", "I", "O", "J", "K", "L" };
        static readonly string[] Pad = { "X", "Y", "RB", "A", "B", "RT" };

        /// <summary>A direction as seen on screen by a fighter with this facing.</summary>
        public static char Arrow(int numpad, int facing)
        {
            if (facing < 0) numpad += (numpad % 3) switch { 1 => 2, 0 => -2, _ => 0 };
            return Arrows[numpad];
        }

        public static string Buttons(InputBits bits, bool pad)
        {
            var sb = new StringBuilder();
            for (int i = 0; i < 6; i++)
            {
                if (((int)bits & ((int)InputBits.LP << i)) == 0) continue;
                if (sb.Length > 0) sb.Append('+');
                sb.Append((pad ? Pad : Keys)[i]);
            }
            return sb.ToString();
        }

        public static string Command(MoveDef move, int facing, bool pad)
        {
            var c = move.Command;
            if (move.Id == "DI") return pad ? "LT" : ";";
            var sb = new StringBuilder();
            string digits = InputScript.MotionDigits(c.Motion);
            foreach (char d in digits) sb.Append(Arrow(d - '0', facing));
            if (digits.Length == 0)
            {
                if (move.Posture == Posture.Airborne) sb.Append("jump");
                else if (c.Posture == Posture.Crouching) sb.Append(Arrow(2, facing));
                else if (c.RequireBack) sb.Append(Arrow(4, facing));
            }
            if (sb.Length > 0) sb.Append(' ');
            return sb.Append(Buttons(InputScript.ButtonsOf(c), pad)).ToString();
        }

        public static string DriveRush(int facing) => $"{Arrow(6, facing)}{Arrow(6, facing)}";
    }
}
