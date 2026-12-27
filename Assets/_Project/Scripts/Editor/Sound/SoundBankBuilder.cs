using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using ConceptHaus.Fighting.View.Sound;
using UnityEditor;
using UnityEngine;

namespace ConceptHaus.Fighting.Editor.Sound
{
    /// <summary>
    /// Builds one bank per area from the files in Audio/[area] and the area's sheet. "Punch_Heavy_1.wav" and "Punch_Heavy_2.wav" are two
    /// takes of the id "Punch_Heavy"; a file without a number is the only take of its id.
    /// </summary>
    public static class SoundBankBuilder
    {
        public const string Clips = "Assets/_Project/Audio", Banks = "Assets/_Project/Resources/Sound";

        public static SoundRow[] Sheet(SoundArea area) => area switch
        {
            SoundArea.Music => MusicSheet.Rows,
            SoundArea.Street => StreetSheet.Rows,
            SoundArea.Menu => MenuSheet.Rows,
            SoundArea.Moves => MovesSheet.Rows,
            SoundArea.Effects => EffectsSheet.Rows,
            SoundArea.Intros => IntrosSheet.Rows,
            SoundArea.Finishers => FinishersSheet.Rows,
            _ => throw new ArgumentOutOfRangeException(nameof(area)),
        };

        [MenuItem("Concept Haus/Sound/Build Banks")]
        public static void BuildAll()
        {
            AssetDatabase.Refresh();
            foreach (SoundArea area in Enum.GetValues(typeof(SoundArea))) Build(area);
            AssetDatabase.SaveAssets();
        }

        /// <summary>The id of a file: its name without the number of the take.</summary>
        public static string IdOf(string file) => Regex.Replace(Path.GetFileNameWithoutExtension(file), @"_\d+$", "");

        static void Build(SoundArea area)
        {
            string path = $"{Banks}/{area}.asset", folder = $"{Clips}/{area}";
            Directory.CreateDirectory(Banks);
            var bank = AssetDatabase.LoadAssetAtPath<SoundBank>(path);
            if (bank == null)
            {
                bank = ScriptableObject.CreateInstance<SoundBank>();
                AssetDatabase.CreateAsset(bank, path);
            }
            bank.area = area;
            bank.entries = new List<SoundBank.Entry>();
            var rows = Sheet(area).ToDictionary(r => r.Id);
            var files = !Directory.Exists(folder) ? Array.Empty<string>() : AssetDatabase.FindAssets("t:AudioClip", new[] { folder }).Select(AssetDatabase.GUIDToAssetPath).OrderBy(f => f, StringComparer.Ordinal).ToArray();
            foreach (var takes in files.GroupBy(IdOf).OrderBy(g => g.Key, StringComparer.Ordinal))
            {
                var r = rows.TryGetValue(takes.Key, out var row) ? row : new SoundRow(takes.Key);
                bank.entries.Add(new SoundBank.Entry
                {
                    id = r.Id, clips = takes.Select(AssetDatabase.LoadAssetAtPath<AudioClip>).ToArray(), volume = r.Volume, pitch = r.Pitch, spread = r.Spread, voices = r.Voices,
                    gap = r.Gap, loop = r.Loop, slows = r.Slows && GameSound.OfTheFight(area), push = r.Push, duck = r.Duck, duckSeconds = r.DuckSeconds,
                });
                rows.Remove(takes.Key);
            }
            foreach (var missing in rows.Keys) Debug.LogWarning($"Sound sheet of {area}: no clip for '{missing}'.");
            EditorUtility.SetDirty(bank);
            Debug.Log($"Sound bank {area}: {bank.entries.Count} sounds, {files.Length} clips.");
        }
    }

    /// <summary>Import settings: music and loops stay packed in memory, everything else is ready to be played at once.</summary>
    sealed class SoundPostprocessor : AssetPostprocessor
    {
        const long Long = 1_500_000; // bytes, some 8 seconds of stereo

        void OnPreprocessAudio()
        {
            if (!assetPath.StartsWith(SoundBankBuilder.Clips + "/")) return;
            var a = (AudioImporter)assetImporter;
            bool big = new FileInfo(assetPath).Length > Long || assetPath.StartsWith(SoundBankBuilder.Clips + "/" + SoundArea.Music + "/"); // music can be a small, packed file
            var s = a.defaultSampleSettings;
            s.loadType = big ? AudioClipLoadType.CompressedInMemory : AudioClipLoadType.DecompressOnLoad;
            s.compressionFormat = AudioCompressionFormat.Vorbis;
            s.quality = big ? 0.7f : 0.85f;
            s.sampleRateSetting = AudioSampleRateSetting.PreserveSampleRate;
            s.preloadAudioData = true;
            a.defaultSampleSettings = s;
            a.forceToMono = false;
            a.loadInBackground = false;
        }
    }
}
