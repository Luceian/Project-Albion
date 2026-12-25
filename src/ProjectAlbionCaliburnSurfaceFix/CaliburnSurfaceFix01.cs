using System;
using System.IO;
using System.Reflection;
using AnchorChain;
using BepInEx.Logging;
using HarmonyLib;
using SeaPower;

[assembly: AssemblyTitle("Project Albion Caliburn Surface Approach Fix")]
[assembly: AssemblyVersion("1.0.0.0")]
[assembly: AssemblyFileVersion("1.0.0.0")]

namespace ProjectAlbion.CaliburnSurfaceFix
{
    [ACPlugin("projectalbion.caliburnsurface", "Project Albion Caliburn Surface Approach", "1.0.0")]
    public sealed class Entry : IAnchorChainMod
    {
        public void TriggerEntryPoint() { SurfaceApproach.Install(); }
    }

    public static class SurfaceApproach
    {
        private static readonly MethodInfo Clone = typeof(object).GetMethod("MemberwiseClone", BindingFlags.NonPublic | BindingFlags.Instance);
        private static Harmony harmony;
        private static ManualLogSource log;
        private static bool failed;

        public static void Install()
        {
            if (harmony != null) return;
            log = BepInEx.Logging.Logger.CreateLogSource("Albion Caliburn Surface Approach");
            var candidate = new Harmony("projectalbion.caliburnsurface");
            try
            {
                var target = AccessTools.Method(typeof(Missile), "CreateWaypointConfigs", new Type[] { typeof(Missile.WaypointCreationContext) });
                if (target == null || Clone == null) throw new MissingMethodException("Native missile route builder is unavailable");
                candidate.Patch(target, prefix: new HarmonyMethod(typeof(SurfaceApproach), "BeforeWaypoints"));
                harmony = candidate;
                log.LogInfo("Caliburn surface approach 1.0.0 ready: ship-target terminal descent; air-target routes unchanged.");
            }
            catch (Exception e)
            {
                candidate.UnpatchSelf();
                log.LogError("Caliburn surface approach unavailable; native behavior retained: " + e.Message);
            }
        }

        // Pure route-input adjustment, also covering previews and rebuilt routes.
        // Do not mutate the live missile, seeker, shared magazine parameters or
        // caller's context. The native builder retains steering, lead and impact logic.
        public static Missile.WaypointCreationContext Prepare(Missile.WaypointCreationContext context)
        {
            if (context == null || context.Ap == null || context.IsAirTarget) return context;
            var original = context.Ap;
            string id = Path.GetFileNameWithoutExtension((original._ammunitionFileName ?? "").Replace('\\', '/'));
            if (!String.Equals(id, "alb_af1l", StringComparison.OrdinalIgnoreCase)
                && !String.Equals(id, "alb_af1m", StringComparison.OrdinalIgnoreCase)
                && !String.Equals(id, "alb_af1s", StringComparison.OrdinalIgnoreCase)) return context;
            if (original._targetType != Ammunition.Target.AAW
                || original._secondaryTargetType != Ammunition.Target.ASuW
                || !original._terminalLoft) return context;

            var adjusted = (Missile.WaypointCreationContext)Clone.Invoke(context, null);
            adjusted.Ap = (AmmunitionParameters)Clone.Invoke(original, null);
            // TerminalLoft + legacy kinematics omits the impact/descent route and
            // leaves its endpoint at half MaxLoftAlt. Turn off only that option
            // for non-air Caliburn routes. A zero target-relative terminal offset
            // keeps the endpoint at the game's own target aim point.
            adjusted.Ap._terminalLoft = false;
            adjusted.Ap._terminalAltUnity = 0f;
            return adjusted;
        }

        private static void BeforeWaypoints(ref Missile.WaypointCreationContext __0)
        {
            if (failed) return;
            try { __0 = Prepare(__0); }
            catch (Exception e)
            {
                failed = true;
                if (log != null) log.LogError("Caliburn route adjustment disabled; native behavior retained: " + e.Message);
            }
        }
    }
}
