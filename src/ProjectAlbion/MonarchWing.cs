using System;
using System.Collections;
using System.Reflection;
using BepInEx.Logging;
using HarmonyLib;
using SeaPower;

namespace ProjectAlbion
{
    // Keep the primary INI valid even without Keel or the optional aircraft.
    internal static class MonarchWing
    {
        internal const string Lightning = "usmc_f-35b";
        internal const string Harrier = "rn_frs1";
        internal const string Alternate = "AlbionMonarchF35B";
        private static ManualLogSource log;
        private static bool warned;
        private static PropertyInfo editorList;
        internal static bool Registered()
        {
            try { return Utils.GetSOP("aircraft", Lightning) != null; }
            catch (Exception) { return false; }
        }

        internal static void Install(Harmony harmony, ManualLogSource logger)
        {
            log = logger;
            var signature = new Type[] {typeof(IniHandler), typeof(string)};
            try
            {
                var live = AccessTools.Method(typeof(FlightDeck), "LoadAirgroupFromIni", signature);
                harmony.Patch(live, prefix: new HarmonyMethod(typeof(MonarchWing), "BeforeDefault"));
                var editor = AccessTools.TypeByName("SeapowerUI.ViewModels.FlightDeckEditorViewModel");
                if (editor == null) throw new MissingMemberException("Flight deck editor");
                editorList = AccessTools.Property(editor, "VehiclesOnBoard");
                if (editorList == null) throw new MissingMemberException("Editor aircraft list");
                harmony.Patch(AccessTools.Method(editor, "LoadAirgroupFromIni", signature),
                    prefix: new HarmonyMethod(typeof(MonarchWing), "BeforeDefault"));
            }
            catch (Exception error) { logger.LogWarning("Monarch optional air group hook unavailable: " + error.Message); }
        }

        internal static void BeforeDefault(object __instance, IniHandler __0, ref string __1)
        {
            if (__0 == null || __1 != "AirGroup") return;
            try
            {
                // Unique opt-in on the carrier file. Ignore custom mission sections and edited defaults.
                if (!__0.doesSectionExist(Alternate) || !__0.doesKeyExist(Alternate, Lightning)
                    || !__0.doesKeyExist("AirGroup", Harrier)) return;
                var defaults = __0.GetSectionKeyValues("AirGroup");
                if (defaults == null || defaults.Count != 3
                    || __0.readValue("AirGroup", Harrier, "", true) != "Squadron5,24"
                    || __0.readValue("AirGroup", "alb_wyvern_has1", "", true) != "Default,4"
                    || __0.readValue("AirGroup", "alb_wyvern_ah2", "", true) != "Default,4") return;
                var deck = __instance as FlightDeck;
                var supported = deck != null ? (IEnumerable)deck._vehiclesOnBoard :
                    (IEnumerable)editorList.GetValue(__instance, null);
                bool accepted = false;
                if (supported != null && Registered())
                    foreach (var entry in supported)
                    {
                        var aircraft = entry as VehicleTypeOnBoard;
                        if (aircraft != null && string.Equals(aircraft._fileName, Lightning, StringComparison.OrdinalIgnoreCase))
                        { accepted = true; break; }
                    }
                if (accepted) __1 = Alternate;
                log.LogInfo("Monarch default air group " + (accepted ? Lightning : Harrier));
            }
            catch (Exception ex)
            {
                if (!warned) { warned = true; log.LogWarning("Monarch air group check: " + ex.Message); }
            }
        }
    }
}
