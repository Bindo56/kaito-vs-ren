using System.Collections.Generic;
using ConceptHaus.Fighting.Data;
using ConceptHaus.Fighting.View;
using UnityEngine;

namespace ConceptHaus.Fighting.Game
{
    /// <summary>The selectable fighters: data, model, clips and colours for each.</summary>
    [CreateAssetMenu(menuName = "Concept Haus/Character Roster", fileName = "Roster")]
    public sealed class CharacterRoster : ScriptableObject
    {
        [System.Serializable]
        public sealed class Entry
        {
            public string displayName;
            [Tooltip("Shown under the name in the round 1 intro.")]
            public string tagline;
            [Tooltip("Profile lines on the walk-in card: height, weight, style and so on.")]
            [TextArea(2, 6)] public string profile;
            public CharacterData character;
            [Tooltip("Humanoid model; empty shows the greybox capsule.")]
            public GameObject model;
            public FighterAnimationSet animations;
            public Color greyboxColor = Color.gray;
            [Tooltip("Multiplied into the model's materials for the second player in a mirror match.")]
            public Color alternateTint = new Color(0.55f, 0.75f, 1f);
        }

        public List<Entry> entries = new List<Entry>();

        public int Count => entries.Count;
        public Entry Get(int index) => entries.Count == 0 ? null : entries[Mathf.Clamp(index, 0, entries.Count - 1)];
    }
}
