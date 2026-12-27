using System;
using System.Collections.Generic;
using UnityEngine;

namespace ConceptHaus.Fighting.View.Sound
{
    /// <summary>What a sound belongs to. Each area has its own folder of clips, tuning sheet, bank and mixer group.</summary>
    public enum SoundArea { Music, Street, Menu, Moves, Effects, Intros, Finishers }

    /// <summary>
    /// The sounds of one area by id. Built from the files in Audio/[area] and the area's sheet by the menu
    /// Concept Haus > Sound > Build Banks; do not edit it by hand.
    /// </summary>
    public sealed class SoundBank : ScriptableObject
    {
        [Serializable]
        public sealed class Entry
        {
            public string id;
            [Tooltip("Takes of the same sound; never the same one twice in a row.")]
            public AudioClip[] clips;
            [Range(0f, 1f)] public float volume = 0.8f;
            public float pitch = 1f;
            [Tooltip("Each time it is played its pitch differs by up to this share.")]
            public float spread = 0.03f;
            [Tooltip("At most this many at once; the oldest one makes room.")]
            public int voices = 3;
            [Tooltip("Seconds in which it is not started again.")]
            public float gap = 0.03f;
            public bool loop;
            [Tooltip("Gets lower while the fight is in slow motion.")]
            public bool slows = true;
            [Tooltip("How much it stirs the music up, 0 to 1.")]
            public float push;
            [Tooltip("How far the music steps back for it, 0 to 1, and for how many seconds.")]
            public float duck, duckSeconds;
        }

        public SoundArea area;
        public List<Entry> entries = new List<Entry>();

        Dictionary<string, Entry> _byId;

        public Entry Get(string id)
        {
            if (_byId == null)
            {
                _byId = new Dictionary<string, Entry>(StringComparer.Ordinal);
                foreach (var e in entries) _byId[e.id] = e;
            }
            return id != null && _byId.TryGetValue(id, out var found) ? found : null;
        }

        void OnValidate() => _byId = null;
    }
}
