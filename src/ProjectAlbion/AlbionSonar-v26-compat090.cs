// Original game audio for two explicitly named Albion sonar resources only.
// Native ship/torpedo code retains seeker state, pause, position and mixer control.
using System;
using System.Collections.Generic;
using System.IO;
using BepInEx.Logging;
using HarmonyLib;
using SeaPower;
using UnityEngine;

namespace ConquerorVisuals
{
    internal static class AlbionSonar
    {
        internal const string ResourceName = "audio/project_albion/Albion-Cavall-Sonar";
        internal const string TorpedoResourceName = "audio/project_albion/Albion-Avalon-Sonar";
        internal const string FallbackName = "audio/environment/Sonar-MF";
        private static ManualLogSource log;
        private static readonly Dictionary<string, AudioClip> clips =
            new Dictionary<string, AudioClip>(StringComparer.OrdinalIgnoreCase);
        private static readonly HashSet<string> reportedFailures = new HashSet<string>();

        internal static void Install(Harmony harmony, ManualLogSource logger)
        {
            log = logger;
            harmony.Patch(AccessTools.Method(typeof(ResourceLoader), "getAudioClipResource"),
                prefix: new HarmonyMethod(typeof(AlbionSonar), "BeforeLoad"));
            harmony.Patch(AccessTools.Method(typeof(ResourceLoader), "getAudioClipResourceAsync"),
                prefix: new HarmonyMethod(typeof(AlbionSonar), "BeforeLoadAsync"));
            log.LogInfo("Albion custom sonar loader ready; native active-sonar sound controls retained.");
        }

        private static bool Matches(string resourceName)
        {
            return string.Equals(resourceName, ResourceName, StringComparison.Ordinal) ||
                string.Equals(resourceName, TorpedoResourceName, StringComparison.Ordinal);
        }

        private static bool BeforeLoad(ref string resourceName, ref AudioClip __result)
        {
            if (!Matches(resourceName)) return true;
            AudioClip custom = LoadClip(resourceName);
            if (custom == null) { resourceName = FallbackName; return true; }
            __result = custom;
            return false;
        }

        private static bool BeforeLoadAsync(ref string resourceName, Action<AudioClip> result,
            ref ResourceRequest __result)
        {
            if (!Matches(resourceName)) return true;
            AudioClip custom = LoadClip(resourceName);
            if (custom == null) { resourceName = FallbackName; return true; }
            // Native cached loads already invoke the callback immediately and
            // return null; ResourceBatch.Add accepts this exact fast path.
            result(custom);
            __result = null;
            return false;
        }

        private static AudioClip LoadClip(string resourceName)
        {
            string path = resourceName + ".wav";
            try
            {
                path = FileManager.Instance.GetFile(path, LayerKind.All);
                if (string.IsNullOrEmpty(path)) throw new FileNotFoundException("Enabled mod has no sonar WAV.");
                AudioClip cached;
                if (clips.TryGetValue(path, out cached) && cached != null) return cached;
                var info = new FileInfo(path);
                if (!info.Exists || info.Length > AlbionSonarWave.MaximumBytes)
                    throw new InvalidDataException("Missing or oversized sonar WAV.");
                int sampleRate;
                float[] samples = AlbionSonarWave.Decode(File.ReadAllBytes(path), out sampleRate);
                AudioClip next = AudioClip.Create(resourceName, samples.Length, 1, sampleRate, false);
                if (!next.SetData(samples, 0))
                {
                    UnityEngine.Object.Destroy(next);
                    throw new InvalidDataException("Unity rejected sonar audio samples.");
                }
                // Mod changes take effect on restart. Keep earlier clips alive
                // if any existing vessel still references them in this session.
                clips[path] = next;
                log.LogInfo(resourceName + " loaded: " + samples.Length + " mono samples at " + sampleRate + " Hz.");
                return next;
            }
            catch (Exception ex)
            {
                string key = path ?? resourceName;
                if (reportedFailures.Add(key))
                    log.LogWarning("Albion custom sonar unavailable; using stock Sonar-MF: " + ex.Message);
                return null;
            }
        }
    }
}

