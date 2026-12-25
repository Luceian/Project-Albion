using System;
using AnchorChain;
using HarmonyLib;
using BepInEx.Logging;
using SeaPower;
using UnityEngine;

namespace AlbionFleetDamage
{
    [ACPlugin("projectalbion.fleet.damage", "Project Albion Fleet Damage", "1.0.0")]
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
                installed = true;
                Log.LogInfo("Fleet damage ready for seven Albion classes.");
            }
            catch (Exception error) { hooks.UnpatchSelf(); Log.LogError(error); }
        }
        private static void Bind<T,U>(Vessel v, Action<T,Vessel> rooms, Action<U,Vessel> wreck)
            where T : MonoBehaviour where U : MonoBehaviour
        {
            if (v.GetComponent<T>() == null) rooms(v.gameObject.AddComponent<T>(), v);
            if (v.GetComponent<U>() == null) wreck(v.gameObject.AddComponent<U>(), v);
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
}
