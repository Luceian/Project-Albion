using System;
using System.IO;
using System.Reflection;
using System.Runtime.CompilerServices;
using BepInEx.Logging;
using HarmonyLib;
using SeaPower;

namespace ProjectAlbion
{
    // Only changes native automatic-engagement permissions. Target detection,
    // hostility, range, arcs, ammunition, sensors and firing remain native.
    public static class Engagement
    {
        private sealed class Owner { public ObjectBase Unit; }
        private static readonly ConditionalWeakTable<TacticalDoctrineToggleViewModel, Owner> owners =
            new ConditionalWeakTable<TacticalDoctrineToggleViewModel, Owner>();
        private static Harmony harmony;

        public static bool IsAlbion(string filename)
        {
            string id = Path.GetFileNameWithoutExtension(filename ?? "");
            return id == "acv_corvette" || id == "ald_destroyer" ||
                id == "act_helicopter_carrier" || id == "afc_fleet_carrier" ||
                id == "alb_cg_conqueror" || id == "alb_wyvern_has1" || id == "alb_wyvern_ah2";
        }
        private static bool IsFree(ObjectBase unit)
        {
            return unit != null && !unit.IsDestroyed && IsAlbion(unit.getObjectIniName())
                && unit._weaponStatus == ObjectBase.WeaponStatus.Free;
        }
        public static void Install(ManualLogSource log)
        {
            if (harmony != null) return;
            var candidate = new Harmony("projectalbion.weaponsfree");
            try
            {
                MethodInfo doctrine = AccessTools.PropertyGetter(typeof(ObjectBase), "TacticalDoctrine");
                MethodInfo resolved = AccessTools.PropertyGetter(typeof(TacticalDoctrineToggleViewModel), "ResolvedValue");
                MethodInfo ammo = AccessTools.Method(typeof(AI), "AmmoForTarget", new Type[] { typeof(ObjectBase), typeof(bool) });
                if (doctrine == null || resolved == null || ammo == null)
                    throw new MissingMethodException("Native engagement/doctrine API unavailable");
                candidate.Patch(doctrine, postfix: new HarmonyMethod(typeof(Engagement), "TagDoctrine"));
                candidate.Patch(resolved, postfix: new HarmonyMethod(typeof(Engagement), "ResolveDefault"));
                candidate.Patch(ammo, prefix: new HarmonyMethod(typeof(Engagement), "IncludeSecondary"));
                harmony = candidate;
                log.LogInfo("Albion Weapons Free 1.1.0 ready: native combat launchers and scoped surface engagement defaults.");
            }
            catch (Exception e)
            {
                candidate.UnpatchSelf();
                log.LogError("Albion Weapons Free permissions unavailable; native doctrine retained: " + e.Message);
            }
        }
        internal static void Uninstall()
        {
            if (harmony != null) harmony.UnpatchSelf();
            harmony = null;
        }
        private static void TagDoctrine(ObjectBase __instance, TacticalDoctrine __result)
        {
            if (__instance == null || __result == null || !IsAlbion(__instance.getObjectIniName())) return;
            Tag(__result.AutoAttackSurface, __instance);
            Tag(__result.ShipsAutoUseSAMsAgainstSurfaceTargets, __instance);
            Tag(__result.ShipsAutoUseAntiShipMissilesAgainstSurfaceTargets, __instance);
        }
        private static void Tag(TacticalDoctrineToggleViewModel setting, ObjectBase unit)
        {
            if (setting == null) return;
            Owner existing;
            if (owners.TryGetValue(setting, out existing)) return;
            owners.GetValue(setting, delegate { return new Owner { Unit = unit }; });
        }
        private static void ResolveDefault(TacticalDoctrineToggleViewModel __instance, ref bool __result)
        {
            Owner owner;
            // Explicit per-unit restrictions remain under player/mission control.
            // Never write global options or save a transient Weapons Free override.
            if (!__result && !__instance.IsSet && owners.TryGetValue(__instance, out owner) && IsFree(owner.Unit))
                __result = true;
        }
        private static void IncludeSecondary(ObjectBase ____baseObject, ref bool __1)
        {
            if (IsFree(____baseObject)) __1 = true;
        }
    }
}
