using ConceptHaus.Fighting.AI;
using UnityEngine;
using UnityEngine.InputSystem;

namespace ConceptHaus.Fighting.Game
{
    /// <summary>
    /// F3 shows what the CPU is thinking: the situation it sees, the card it plays, whose turn it believes it is, how
    /// nervous it is and what it has noticed about the player.
    /// </summary>
    [RequireComponent(typeof(MatchRunner))]
    public sealed class CpuOverlay : MonoBehaviour
    {
        const float Width = 330f, Height = 150f;
        static readonly (Habit habit, string text)[] HabitNames =
        {
            (Habit.JumpsIn, "jumps in"), (Habit.Shoots, "projectiles"), (Habit.Throws, "throws"),
            (Habit.Guards, "blocks"), (Habit.WakesUpSwinging, "wake-up attacks"), (Habit.Impacts, "Drive Impact"),
        };

        MatchRunner _runner;
        GUIStyle _style;

        public bool Visible { get; set; }

        void Awake() => _runner = GetComponent<MatchRunner>();

        void Update()
        {
            var keyboard = Keyboard.current;
            if (keyboard != null && keyboard.f3Key.wasPressedThisFrame) Visible = !Visible;
        }

        void OnGUI()
        {
            if (!Visible) return;
            var brain = _runner.P2Cpu;
            if (brain == null) return;
            _style ??= new GUIStyle(GUI.skin.label) { fontSize = 13, richText = true, normal = { textColor = Color.white } };

            var box = new Rect(Screen.width - Width - 20f, 150f, Width, Height);
            GUI.color = new Color(0f, 0f, 0f, 0.6f);
            GUI.DrawTexture(box, Texture2D.whiteTexture);
            GUI.color = Color.white;

            var p = brain.Profile;
            string turn = p.Edge == EdgeSense.None ? "does not count frames" : brain.Edge > 0 ? $"ahead {brain.Edge}" : brain.Edge < 0 ? $"behind {-brain.Edge}" : "even";
            string habits = "";
            if (p.ReadsHabits)
                foreach (var (habit, text) in HabitNames)
                    if (brain.Habits.Lean(habit) > 115) habits += (habits.Length > 0 ? ", " : "") + text;
            GUI.Label(new Rect(box.x + 10f, box.y + 6f, Width - 20f, Height - 12f),
                $"<b>CPU level {p.Level}</b>   sees {p.ReactionFrames} frames late\n" +
                $"Situation: {brain.Situation}\n" +
                $"Doing: <b>{brain.Doing}</b>\n" +
                $"Turn: {turn}\n" +
                $"Nerves: {brain.Pressure}%\n" +
                (p.ReadsHabits ? $"Noticed: {(habits.Length > 0 ? habits : "nothing yet")}" : "Does not read habits"), _style);
        }
    }
}
