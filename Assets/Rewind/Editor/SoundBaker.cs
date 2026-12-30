using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Rewind.EditorTools
{
    /// <summary>Writes the composed sounds as audio files. Files that exist are kept, so they can be replaced by hand.</summary>
    public static class SoundBaker
    {
        const string Folder = "Assets/Rewind/Audio";

        [MenuItem("Rewind/Recompose All Sounds (overwrites)")]
        static void Overwrite()
        {
            foreach (var pair in SoundSynth.All()) Write(pair.Key, pair.Value);
            AssetDatabase.Refresh();
        }

        /// <summary>Returns each clip with the AudioManager field it belongs to.</summary>
        public static List<(string field, AudioClip clip)> Bake()
        {
            Directory.CreateDirectory(Folder);
            foreach (var pair in SoundSynth.All())
                if (!File.Exists(PathOf(pair.Key))) Write(pair.Key, pair.Value);
            AssetDatabase.Refresh();

            var clips = new List<(string, AudioClip)>();
            foreach (string name in SoundSynth.All().Keys)
            {
                var importer = (AudioImporter)AssetImporter.GetAtPath(PathOf(name));
                AudioImporterSampleSettings settings = importer.defaultSampleSettings;
                // Playing backwards needs the whole clip decompressed in memory.
                settings.loadType = AudioClipLoadType.DecompressOnLoad;
                settings.compressionFormat = name.StartsWith("Music") ? AudioCompressionFormat.Vorbis : AudioCompressionFormat.ADPCM;
                settings.quality = 0.7f;
                settings.preloadAudioData = true;
                importer.defaultSampleSettings = settings;
                importer.SaveAndReimport();
                string field = "_" + char.ToLowerInvariant(name[0]) + name.Substring(1);
                clips.Add((field, AssetDatabase.LoadAssetAtPath<AudioClip>(PathOf(name))));
            }
            return clips;
        }

        static string PathOf(string name) => $"{Folder}/{name}.wav";
        static void Write(string name, System.Func<SoundSynth.Sound> make) => File.WriteAllBytes(PathOf(name), SoundSynth.ToWav(make()));
    }
}
