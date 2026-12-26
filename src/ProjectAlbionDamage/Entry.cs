using System;
using AnchorChain;
using HarmonyLib;
using BepInEx.Logging;
using SeaPower;
using UnityEngine;

namespace AlbionFleetDamage
{
    [ACPlugin("projectalbion.fleet.damage", "Project Albion Fleet Damage", "1.0.1")]
    public sealed class Entry : IAnchorChainMod
    {
        internal static ManualLogSource Log;
        private static bool installed, reported;
        [System.Diagnostics.Conditional("ALBION_TRACE")]
        internal static void Trace(string message) { Log.LogInfo(message); }
        public void TriggerEntryPoint()
        {
            if (installed) return;
            Log = BepInEx.Logging.Logger.CreateLogSource("Albion Fleet Damage");
            var hooks = new Harmony("projectalbion.fleet.damage");
            try
            {
                hooks.Patch(AccessTools.Method(typeof(Vessel), "OnUpdateEveryFrame"), postfix: new HarmonyMethod(typeof(Entry),"Surface"));
                hooks.Patch(AccessTools.Method(typeof(Submarine), "OnUpdateEveryFrame"), postfix: new HarmonyMethod(typeof(Entry),"Submerged"));
                // The first-frame hooks also cover views that bypass normal spawning.
                try
                {
                    var spawn = AccessTools.Method(typeof(ObjectsManager), "SetFinalSettings", new Type[] { typeof(ObjectBase), typeof(bool) });
                    if (spawn == null) throw new MissingMethodException("ObjectsManager.SetFinalSettings");
                    hooks.Patch(spawn, postfix: new HarmonyMethod(typeof(Entry), "Spawn"));
                }
                catch (Exception e) { Log.LogWarning("Using first-frame spawn checks: " + e.Message); }
                installed = true;
                Log.LogInfo("Fleet damage ready for seven Albion classes. Intact spawn 1.0.1.");
            }
            catch (Exception error) { hooks.UnpatchSelf(); Log.LogError(error); }
        }
        private static void Bind<T,U>(Vessel v, Action<T,Vessel> rooms, Action<U,Vessel> wreck)
            where T : MonoBehaviour where U : MonoBehaviour
        {
            if (v.GetComponent<T>() == null) rooms(v.gameObject.AddComponent<T>(), v);
            if (v.GetComponent<U>() == null) wreck(v.gameObject.AddComponent<U>(), v);
        }
        private static void Spawn(ObjectBase __0)
        {
            if (__0 is Submarine) Submerged((Submarine)__0);
            else if (__0 is Vessel) Surface((Vessel)__0);
        }
        private static void Surface(Vessel __instance)
        {
            var v = __instance;
            if (v == null || v.VP == null || v.VP._objectsDictionary == null) return;
            try
            {
                switch (v.getObjectIniName())
                {
                case "acv_corvette": Bind<Swift.Controller, Swift.WreckController>(v, (a,b) => a.Bind(b), (a,b) => a.Bind(b)); break;
                case "ald_destroyer": Bind<Tempest.Controller, Tempest.WreckController>(v, (a,b) => a.Bind(b), (a,b) => a.Bind(b)); break;
                case "alb_cg_conqueror": Bind<Conqueror.Controller, Conqueror.WreckController>(v, (a,b) => a.Bind(b), (a,b) => a.Bind(b)); break;
                case "act_helicopter_carrier": Bind<Endeavour.Controller, Endeavour.WreckController>(v, (a,b) => a.Bind(b), (a,b) => a.Bind(b)); break;
                case "afc_fleet_carrier": Bind<Monarch.Controller, Monarch.WreckController>(v, (a,b) => a.Bind(b), (a,b) => a.Bind(b)); break;
                case "abb_battleship_trials": Bind<Pendragon.Controller, Pendragon.WreckController>(v, (a,b) => a.Bind(b), (a,b) => a.Bind(b)); break;
                }
            }
            catch (Exception error) { if (!reported) { reported = true; Log.LogError(error); } }
        }
        private static void Submerged(Submarine __instance)
        {
            var v = __instance;
            if (v == null || v.getObjectIniName() != "ara_ssn_trials" || v.SP == null || v.SP._objectsDictionary == null) return;
            try
            {
                if (v.GetComponent<Arawn.Controller>() == null) v.gameObject.AddComponent<Arawn.Controller>().Bind(v);
                if (v.GetComponent<Arawn.WreckController>() == null) v.gameObject.AddComponent<Arawn.WreckController>().Bind(v);
            }
            catch (Exception error) { if (!reported) { reported = true; Log.LogError(error); } }
        }
    }

    // Non-intact mesh renderers start disabled in the vessel INIs, including
    // views without simulation callbacks. SetActive alone cannot show them.
    internal static class RoomVisibility
    {
        internal static void Enable(GameObject part)
        {
            if (part == null) return;
            foreach (var renderer in part.GetComponentsInChildren<MeshRenderer>(true))
                if (renderer != null) renderer.enabled = true;
            foreach (var renderer in part.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                if (renderer != null) renderer.enabled = true;
        }
    }

    // Per-instance only. Wait for readable native data, then check again after
    // initialisation. Never write integrity, destruction status or save data.
    internal sealed class SpawnAudit
    {
        int pass;
        float next;
        internal bool Due()
        {
            if (pass >= 2 || (pass != 0 && Time.unscaledTime < next)) return false;
            next = Time.unscaledTime + 2f;
            pass++;
            return true;
        }
        internal void CheckRoom(string ship, string key, int stage, GameObject[] groups,
            System.Collections.Generic.List<GameObject>[] children, bool destroyed)
        {
            if (!Due() || destroyed) return;
            int changed = 0;
            for (int i=0; i<4; i++)
            {
                bool show = i == stage;
                var group = groups[i];
                if (group != null && group.activeSelf != show) { group.SetActive(show); changed++; }
                if (children != null)
                    foreach (var part in children[i])
                    {
                        if (part == null) continue;
                        if (part.activeSelf != show) { part.SetActive(show); changed++; }
                        if (show && (group == null || !part.transform.IsChildOf(group.transform)))
                            changed += RestorePart(part);
                    }
                if (show && group != null) changed += RestorePart(group);
            }
            if (changed>0 && pass==2)
                Entry.Log.LogWarning("Spawn recheck " + ship + " room " + key + " restored stage " + stage + " (" + changed + " changes)");
        }
        static int RestorePart(GameObject part)
        {
            int changed=0;
            foreach (var r in part.GetComponentsInChildren<Renderer>(true))
            {
                if (!(r is MeshRenderer) && !(r is SkinnedMeshRenderer)) continue;
                if (!r.enabled) { r.enabled=true; changed++; }
            }
            return changed;
        }
        internal static int Difference(System.Collections.Generic.List<Renderer> parts, bool expected)
        {
            int count=0;
            foreach(var r in parts)
                if(r!=null && (r.enabled && !r.forceRenderingOff)!=expected) count++;
            return count;
        }
    }
}
