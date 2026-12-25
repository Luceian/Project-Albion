using System;
using System.Reflection;
using System.Runtime.CompilerServices;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using SeaPower;
using UnityEngine;

namespace AlbionMissileFlight
{
    [BepInPlugin("local.albion.missileflight", "Project Albion Missile Flight", "1.1.0")]
    public sealed class Plugin : BaseUnityPlugin
    {
        private static ManualLogSource log;
        private static ConfigEntry<bool> weaveEnabled;
        private static bool failed;
        private Harmony harmony;
        private sealed class Permission { public bool Allowed; }
        private static ConditionalWeakTable<Missile, Permission> permissions = new ConditionalWeakTable<Missile, Permission>();

        private void Awake()
        {
            log = Logger;
            weaveEnabled = Config.Bind("Flight", "EnableGentleWeave", true, "Gentle Clarent/Gawain weave for opted-in Albion ships. Fades out before impact. Does not alter native speed, damage, datalink or targeting.");
            try
            {
                MethodInfo method = AccessTools.Method(typeof(WeaponBase), "setCourseTowardsPosition", new Type[] { typeof(Vector3), typeof(bool), typeof(bool) });
                if (method == null) throw new MissingMethodException("Sea Power course-setting method was not found.");
                harmony = new Harmony("local.albion.missileflight");
                harmony.Patch(method, prefix: new HarmonyMethod(typeof(Plugin), "BeforeSetCourse"));
                OptionalDatalink.Install(harmony, log);
                log.LogInfo("Albion missile flight 1.1.0 ready: gentle weave and optional post-launch datalink.");
            }
            catch (Exception e)
            {
                failed = true;
                if (harmony != null) harmony.UnpatchSelf();
                log.LogError("Albion weave unavailable; native flight retained: " + e.Message);
            }
        }

        private static Permission ReadPermission(Missile missile)
        {
            Vessel launcher = missile._launchPlatform as Vessel;
            bool allowed = launcher != null && launcher.VP != null && launcher.VP._objectsDictionary != null
                && launcher.VP._objectsDictionary.ContainsKey("CQ_Weapons_v17");
            return new Permission { Allowed = allowed };
        }

        private static void BeforeSetCourse(WeaponBase __instance, ref Vector3 __0, bool __2)
        {
            if (failed || weaveEnabled == null || !weaveEnabled.Value || __2) return;
            Missile missile = __instance as Missile;
            if (missile == null || missile.IsDestroyed || !WeaveRules.IsWeapon(missile.getObjectIniName())) return;
            if (!WeaveRules.IsStage((int)missile._flightStage)) return;
            try
            {
                // Cache eligibility on the missile, not the ship's lifetime.
                // Weak keys do not retain finished missiles across missions.
                if (!permissions.GetValue(missile, ReadPermission).Allowed) return;
                Vector3 origin = missile.transform.position;
                Vector3 delta = __0 - origin;
                double metres = Math.Sqrt(delta.x * delta.x + delta.z * delta.z) / 0.01488094;
                double age = GameTime.missionElapsedTime - missile._launchTime;
                double angle = WeaveRules.Angle(age, missile.UniqueID, metres);
                if (Math.Abs(angle) < 0.000001) return;
                double x, z;
                WeaveRules.RotateHorizontal(delta.x, delta.z, angle, out x, out z);
                // Preserve the original elevation target and horizontal distance.
                // Native turn limits, movement, hit checks and guidance still run.
                __0 = new Vector3(origin.x + (float)x, __0.y, origin.z + (float)z);
            }
            catch (Exception e)
            {
                failed = true;
                log.LogError("Albion weave disabled after error; native flight retained: " + e.Message);
            }
        }

        private void OnDestroy()
        {
            if (harmony != null) harmony.UnpatchSelf();
            permissions = new ConditionalWeakTable<Missile, Permission>();
        }
    }
}
