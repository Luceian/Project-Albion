// Add carried Wyverns to Sea Power's existing, frame-budgeted mission preloader.
// No live unit is created and no global cache or gameplay setting is changed.
using System;
using System.Collections.Generic;
using System.Reflection;
using BepInEx.Logging;
using HarmonyLib;

namespace ConquerorVisuals
{
    internal static class WyvernPreload
    {
        private static ManualLogSource log;
        private static bool reportedFailure;

        internal static void Install(Harmony harmony, ManualLogSource logger)
        {
            log = logger;
            try
            {
                Type preloader = AccessTools.TypeByName("SeaPower.UnitAssetPreloader");
                MethodInfo collect = preloader == null ? null : AccessTools.Method(preloader, "CollectMissionUnits");
                if (collect == null || collect.ReturnType != typeof(List<ValueTuple<string, string, string>>))
                {
                    log.LogWarning("Wyvern preload extension unavailable on this game build; native loading is unchanged.");
                    return;
                }
                harmony.Patch(collect, postfix: new HarmonyMethod(typeof(WyvernPreload), "AfterCollect"));
                log.LogInfo("Wyvern preload extension ready: carried HAS.1 and AH.2 assets join mission loading.");
            }
            catch (Exception ex)
            {
                log.LogWarning("Wyvern preload extension could not start; native loading is unchanged: " + ex.Message);
            }
        }

        private static void AfterCollect(List<ValueTuple<string, string, string>> __result)
        {
            try
            {
                int added = AddMissingCarriedWyverns(__result);
                if (added > 0)
                    log.LogInfo("Wyvern preload: added " + added + " carried aircraft type(s) to the native mission asset queue.");
            }
            catch (Exception ex)
            {
                if (!reportedFailure)
                {
                    reportedFailure = true;
                    log.LogWarning("Wyvern preload extension skipped: " + ex.Message);
                }
            }
        }

        // Pure selection logic, independently checked without starting Unity.
        internal static int AddMissingCarriedWyverns(List<ValueTuple<string, string, string>> units)
        {
            if (units == null) return 0;
            bool wyverns = false, jets = false;
            var aircraft = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var unit in units)
            {
                if (string.Equals(unit.Item1, "vessels", StringComparison.OrdinalIgnoreCase))
                {
                    if (string.Equals(unit.Item2, "abb_battleship_trials", StringComparison.OrdinalIgnoreCase))
                        wyverns = true;
                    if (string.Equals(unit.Item2, "afc_fleet_carrier", StringComparison.OrdinalIgnoreCase))
                        jets = true;
                    else if (string.Equals(unit.Item2, "alb_cg_conqueror", StringComparison.OrdinalIgnoreCase) ||
                             string.Equals(unit.Item2, "ald_destroyer", StringComparison.OrdinalIgnoreCase))
                        wyverns = true;
                }
                if (string.Equals(unit.Item1, "aircraft", StringComparison.OrdinalIgnoreCase)) aircraft.Add(unit.Item2);
            }
            if (!jets && !wyverns) return 0;
            int added = 0;
            string[] required = jets
                ? new[] { ProjectAlbion.MonarchWing.Registered() ? ProjectAlbion.MonarchWing.Lightning : ProjectAlbion.MonarchWing.Harrier, "alb_wyvern_has1", "alb_wyvern_ah2" }
                : new[] { "alb_wyvern_has1", "alb_wyvern_ah2" };
            foreach (string name in required)
            {
                if (!aircraft.Add(name)) continue;
                units.Add(new ValueTuple<string, string, string>("aircraft", name, ""));
                added++;
            }
            return added;
        }
    }
}
