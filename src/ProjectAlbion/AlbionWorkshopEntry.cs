using System;
using AnchorChain;
using BepInEx;
using BepInEx.Bootstrap;
using BepInEx.Logging;
using UnityEngine;

[assembly: System.Reflection.AssemblyTitle("Project Albion Workshop Runtime")]
[assembly: System.Reflection.AssemblyVersion("1.2.1.0")]
[assembly: System.Reflection.AssemblyFileVersion("1.2.1.0")]

namespace ProjectAlbion.Workshop
{
    // AnchorChain constructs this plain entry object with Activator.CreateInstance.
    // Unity components must instead be attached to a persistent GameObject.
    [ACPlugin("projectalbion.workshop", "Project Albion Workshop Runtime", "1.2.1")]
    public sealed class Entry : IAnchorChainMod
    {
        internal const string HostName = "Project Albion Workshop Runtime";
        public void TriggerEntryPoint()
        {
            if (GameObject.Find(HostName) != null) return;
            GameObject host = new GameObject(HostName);
            UnityEngine.Object.DontDestroyOnLoad(host);
            host.AddComponent<RuntimeHost>();
        }
    }

    public sealed class RuntimeHost : MonoBehaviour
    {
        private static ManualLogSource log;
        private HarmonyLib.Harmony preload;
        private void OnDestroy()
        {
            ConquerorSteering.Uninstall();
            if (preload != null) preload.UnpatchSelf();
            ProjectAlbion.Engagement.Uninstall();
        }
        // Start runs after the synchronous BepInEx loading pass. This lets us
        // recognize older manually installed helpers before attaching a duplicate.
        private void Start()
        {
            log = BepInEx.Logging.Logger.CreateLogSource("Project Albion Workshop");
            ConquerorSteering.Install(log);
            ProjectAlbion.Engagement.Install(log);
            preload = new HarmonyLib.Harmony("projectalbion.aircraft.preload");
            ConquerorVisuals.WyvernPreload.Install(preload, log);
            ProjectAlbion.MonarchWing.Install(preload, log);
            Ensure<ConquerorVisuals.Plugin>("local.conqueror.visuals");
            Ensure<AlbionMissileFlight.Plugin>("local.albion.missileflight");
        }

        private void Ensure<T>(string guid) where T : BaseUnityPlugin
        {
            if (Chainloader.PluginInfos.ContainsKey(guid))
            {
                log.LogWarning("Using an already loaded helper: " + guid +
                    ". Remove the old manual Albion DLL before the next restart so Workshop updates can take effect.");
                return;
            }
            try
            {
                if (GetComponent<T>() == null) gameObject.AddComponent<T>();
                log.LogInfo("Workshop helper attached: " + guid);
            }
            catch (Exception e)
            {
                log.LogError("Could not attach " + guid + ": " + e);
            }
        }
    }
}
