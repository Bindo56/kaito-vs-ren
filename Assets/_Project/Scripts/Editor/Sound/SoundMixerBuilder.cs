using System;
using System.IO;
using System.Linq;
using System.Reflection;
using ConceptHaus.Fighting.View.Sound;
using UnityEditor;
using UnityEngine.Audio;

namespace ConceptHaus.Fighting.Editor.Sound
{
    /// <summary>
    /// Makes the mixer once, with a group for every area under Music, Street, Menu and Fight. Unity has no public way to create a mixer,
    /// so this uses the calls its own window makes. After that the mixer is an ordinary asset: set it up in the Audio Mixer window.
    /// </summary>
    public static class SoundMixerBuilder
    {
        const string Path = SoundBankBuilder.Banks + "/GameMixer.mixer";

        [MenuItem("Concept Haus/Sound/Create Mixer")]
        public static void Create()
        {
            if (AssetDatabase.LoadAssetAtPath<AudioMixer>(Path) != null) return;
            Directory.CreateDirectory(SoundBankBuilder.Banks);
            const BindingFlags any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance;
            var type = typeof(UnityEditor.Editor).Assembly.GetType("UnityEditor.Audio.AudioMixerController", true);
            var mixer = (AudioMixer)type.GetMethod("CreateMixerControllerAtPath", any).Invoke(null, new object[] { Path });
            var master = type.GetProperty("masterGroup", any).GetValue(mixer);
            var make = type.GetMethod("CreateNewGroup", any);
            var put = type.GetMethod("AddChildToParent", any);
            object Group(string name, object parent)
            {
                var g = make.Invoke(mixer, new object[] { name, false });
                put.Invoke(mixer, new[] { g, parent });
                return g;
            }
            foreach (var name in new[] { SoundArea.Music, SoundArea.Street, SoundArea.Menu }) Group(name.ToString(), master);
            var fight = Group("Fight", master);
            foreach (SoundArea area in Enum.GetValues(typeof(SoundArea)))
                if (GameSound.OfTheFight(area)) Group(area.ToString(), fight);
            EditorUtility.SetDirty(mixer);
            AssetDatabase.SaveAssets();
            AssetDatabase.ImportAsset(Path);
            var missing = Enum.GetNames(typeof(SoundArea)).Where(n => mixer.FindMatchingGroups(n).Length == 0).ToArray();
            if (missing.Length > 0) throw new InvalidOperationException("The mixer has no group " + string.Join(", ", missing));
        }

        /// <summary>For the command line: -executeMethod ConceptHaus.Fighting.Editor.Sound.SoundMixerBuilder.BuildEverything</summary>
        public static void BuildEverything()
        {
            Create();
            SoundBankBuilder.BuildAll();
        }
    }
}
