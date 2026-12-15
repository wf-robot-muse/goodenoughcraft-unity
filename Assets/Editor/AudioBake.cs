using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace GoodEnoughCraft.Editor
{
    /// <summary>
    /// Bakes AudioSynth's procedural samples to WAV assets under
    /// Assets/Resources/Audio. Why: Unity 6000.3 WebGL only
    /// partially supports AudioClip.Create/SetData (SetData only
    /// on compressed clips, Decompress on Load) — runtime-created
    /// clips were silent in the browser (Loop 5 gate failure,
    /// Wade 2026-12-15) while Editor/Linux played fine. Imported
    /// WAVs take the browser decodeAudioData path on WebGL and
    /// the normal FMOD path elsewhere. Samples are identical to
    /// the synth output (deterministic seeds).
    /// Run: Unity -batchmode -executeMethod
    ///   GoodEnoughCraft.Editor.AudioBake.BakeAll
    /// </summary>
    public static class AudioBake
    {
        public const string Dir = "Assets/Resources/Audio";

        public static void BakeAll()
        {
            Directory.CreateDirectory(Dir);
            int count = 0;
            foreach (string kind in new[]
                     { "hit", "break", "place", "step" })
            foreach (string family in AudioSynth.Families)
            {
                WriteWav(kind + "_" + family,
                         AudioSynth.SfxSamples(kind, family));
                count++;
            }
            foreach (string kind in new[] { "splash", "ui_click", "pop" })
            {
                WriteWav(kind + "_earth",
                         AudioSynth.SfxSamples(kind, "earth"));
                count++;
            }
            foreach (string style in AudioSynth.MusicStyles)
            {
                WriteWav("music_" + style,
                         AudioSynth.MusicSamples(style));
                count++;
            }
            AssetDatabase.Refresh();
            Debug.Log("AudioBake: wrote " + count + " WAV clips to " +
                      Dir);
        }

        private static void WriteWav(string name, float[] samples)
        {
            string path = Path.Combine(Dir, name + ".wav");
            using (var fs = new FileStream(path, FileMode.Create))
            using (var w = new BinaryWriter(fs))
            {
                int rate = AudioSynth.SampleRate;
                int dataBytes = samples.Length * 2;
                w.Write(new[] { 'R', 'I', 'F', 'F' });
                w.Write(36 + dataBytes);
                w.Write(new[] { 'W', 'A', 'V', 'E' });
                w.Write(new[] { 'f', 'm', 't', ' ' });
                w.Write(16);          // fmt chunk size
                w.Write((short)1);    // PCM
                w.Write((short)1);    // mono
                w.Write(rate);
                w.Write(rate * 2);    // byte rate
                w.Write((short)2);    // block align
                w.Write((short)16);   // bits per sample
                w.Write(new[] { 'd', 'a', 't', 'a' });
                w.Write(dataBytes);
                foreach (float s in samples)
                {
                    short v = (short)Mathf.RoundToInt(
                        Mathf.Clamp(s, -1f, 1f) * 32767f);
                    w.Write(v);
                }
            }
        }
    }

    /// <summary>
    /// Import settings for baked clips: decompress on load +
    /// preload so WebGL decodeAudioData has data ready and
    /// GetData/RMS checks work; mono (already mono source).
    /// </summary>
    public sealed class AudioImportSettings : AssetPostprocessor
    {
        private void OnPreprocessAudio()
        {
            if (!assetPath.StartsWith(AudioBake.Dir + "/")) return;
            var importer = (AudioImporter)assetImporter;
            importer.forceToMono = true;
            AudioImporterSampleSettings settings =
                importer.defaultSampleSettings;
            settings.preloadAudioData = true;
            settings.loadType = AudioClipLoadType.DecompressOnLoad;
            settings.compressionFormat =
                AudioCompressionFormat.Vorbis;
            settings.quality = 0.85f;
            importer.defaultSampleSettings = settings;
        }
    }
}
