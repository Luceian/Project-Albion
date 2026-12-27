using System;
using AnchorChain;
using BepInEx;
using BepInEx.Bootstrap;
using UnityEngine;

[assembly: System.Reflection.AssemblyTitle("Project Albion Workshop Runtime")]
[assembly: System.Reflection.AssemblyVersion("1.3.0.0")]
[assembly: System.Reflection.AssemblyFileVersion("1.3.0.0")]

namespace ProjectAlbion.Workshop
{
    // AnchorChain constructs this plain entry object with Activator.CreateInstance.
    // Unity components must instead be attached to a persistent GameObject.
    [ACPlugin("projectalbion.workshop", "Project Albion Workshop Runtime", "1.3.0")]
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
        private HarmonyLib.Harmony preload;
        private void LateUpdate() { Pennants.Tick(); }
        private void OnDestroy()
        {
            Pennants.Shutdown();
            FleetPlume.Cleanup();
            ConquerorSteering.Uninstall();
            if (preload != null) preload.UnpatchSelf();
            ProjectAlbion.Engagement.Uninstall();
        }
        // Start runs after the synchronous BepInEx loading pass. This lets us
        // recognize older manually installed helpers before attaching a duplicate.
        private void Start()
        {

            ConquerorSteering.Install();
            ProjectAlbion.Engagement.Install();
            preload = new HarmonyLib.Harmony("projectalbion.aircraft.preload");
            Pennants.Install();
            FleetPlume.Install(preload);
            ConquerorVisuals.WyvernPreload.Install(preload);
            ProjectAlbion.MonarchWing.Install(preload);
            Ensure<ConquerorVisuals.Plugin>("local.conqueror.visuals");
            Ensure<AlbionMissileFlight.Plugin>("local.albion.missileflight");
        }

        private void Ensure<T>(string guid) where T : BaseUnityPlugin
        {
            if (Chainloader.PluginInfos.ContainsKey(guid))
            {
                UnityEngine.Debug.LogError("[Project Albion] Using an already loaded helper: " + guid +
                    ". Remove the old manual Albion DLL before the next restart so Workshop updates can take effect.");
                return;
            }
            try
            {
                if (GetComponent<T>() == null) gameObject.AddComponent<T>();
            }
            catch (Exception e)
            {
                UnityEngine.Debug.LogError("[Project Albion] Could not attach " + guid + ": " + e);
            }
        }
    }
}
