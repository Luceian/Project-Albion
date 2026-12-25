using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using AnchorChain;
using BepInEx.Logging;
using HarmonyLib;
using SeaPower;
using UnityEngine;

[assembly: AssemblyTitle("Project Albion Caliburn Target Discipline")]
[assembly: AssemblyVersion("1.1.0.0")]
[assembly: AssemblyFileVersion("1.1.0.0")]

namespace ProjectAlbion.CaliburnGuidance
{
    [ACPlugin("projectalbion.caliburnguidance", "Project Albion Caliburn Target Discipline", "1.1.0")]
    public sealed class Entry : IAnchorChainMod
    {
        public void TriggerEntryPoint() { TargetDiscipline.Install(); }
    }

    public static class TargetDiscipline
    {
        public const string Id = "projectalbion.caliburnguidance";
        private const float UnityPerNauticalMile = 27.559496f;
        private static Harmony harmony;
        private static ManualLogSource log;
        private sealed class PendingActivation { public double LaunchTime; }
        private static readonly ConditionalWeakTable<SeekerBase, PendingActivation> pending = new ConditionalWeakTable<SeekerBase, PendingActivation>();

        public static bool IsCaliburn(AmmunitionParameters ap)
        {
            if (ap == null || (int)ap._guidanceType != 3) return false;
            string name = Path.GetFileNameWithoutExtension((ap._ammunitionFileName ?? "").Replace('\\', '/'));
            return String.Equals(name, "alb_af1l", StringComparison.OrdinalIgnoreCase)
                || String.Equals(name, "alb_af1m", StringComparison.OrdinalIgnoreCase)
                || String.Equals(name, "alb_af1s", StringComparison.OrdinalIgnoreCase);
        }

        public static void Install()
        {
            if (harmony != null) return;
            log = BepInEx.Logging.Logger.CreateLogSource("Albion Caliburn Guidance");
            var candidate = new Harmony(Id);
            try
            {
                MethodInfo attach = AccessTools.Method(typeof(WeaponBase), "ActivateNonLaserGuidanceSystem");
                MethodInfo contacts = AccessTools.Method(typeof(ActiveRadarSeeker), "createListOfPotentialContacts");
                MethodInfo assign = AccessTools.PropertySetter(typeof(WeaponBase), "CurrentIntendedTargetObject");
                MethodInfo update = AccessTools.Method(typeof(SeekerBase), "update");
                MethodInfo activate = AccessTools.Method(typeof(SeekerBase), "setActive");
                MethodInfo tick = AccessTools.Method(typeof(Missile), "OnFixedUpdate");
                MethodInfo init = AccessTools.Method(typeof(SeekerBase), "init");
                if (attach == null || contacts == null || assign == null || update == null || activate == null || tick == null || init == null) throw new MissingMethodException("Caliburn guidance hooks unavailable");
                candidate.Patch(attach, transpiler: new HarmonyMethod(typeof(TargetDiscipline), "GuardFallback"));
                candidate.Patch(contacts, postfix: new HarmonyMethod(typeof(TargetDiscipline), "FilterContacts"));
                candidate.Patch(assign, prefix: new HarmonyMethod(typeof(TargetDiscipline), "AllowTargetAssignment"));
                candidate.Patch(update, prefix: new HarmonyMethod(typeof(TargetDiscipline), "BeforeSeekerUpdate") { priority = Priority.First },
                    postfix: new HarmonyMethod(typeof(TargetDiscipline), "CheckSelectedContact") { priority = Priority.Last });
                candidate.Patch(activate, prefix: new HarmonyMethod(typeof(TargetDiscipline), "BeforeActivation") { priority = Priority.First });
                candidate.Patch(tick, prefix: new HarmonyMethod(typeof(TargetDiscipline), "ResumeActivation") { priority = Priority.First });
                candidate.Patch(init, prefix: new HarmonyMethod(typeof(TargetDiscipline), "ResetActivation"));
                harmony = candidate;
                log.LogInfo("Caliburn guidance 1.1.0 ready: assigned target plus radar countermeasures only; bounded seeker range; TerminalDelay enforced before activation. Native detection, reliability and ECM checks retained.");
            }
            catch (Exception e)
            {
                candidate.UnpatchSelf();
                log.LogError("Caliburn guidance patch unavailable; native behavior retained: " + e);
            }
        }

        public static bool ActivationReady(WeaponBase weapon)
        {
            // TerminalDelay is a native INI setting. Native early-acquisition
            // paths can precede it; enforce the same minimum age for those paths.
            double delay = Math.Max(0, weapon._ap._terminalDelay);
            return GameTime.missionElapsedTime - weapon._launchTime >= delay;
        }

        public static void ResetActivation(SeekerBase __instance) { pending.Remove(__instance); }

        public static bool BeforeActivation(SeekerBase __instance, bool __0)
        {
            var active = __instance as ActiveRadarSeeker;
            if (active == null || !IsCaliburn(active._ap)) return true;
            var weapon = active.Host as WeaponBase;
            if (!__0 || weapon == null || ActivationReady(weapon))
            {
                pending.Remove(active);
                return true;
            }
            pending.Remove(active);
            pending.Add(active, new PendingActivation { LaunchTime = weapon._launchTime });
            return false;
        }

        public static void ResumeActivation(Missile __instance)
        {
            var seeker = __instance._seeker;
            PendingActivation state;
            if (seeker == null || !pending.TryGetValue(seeker, out state)) return;
            if (!__instance.isLaunched() || state.LaunchTime != __instance._launchTime || !IsCaliburn(__instance._ap))
            { pending.Remove(seeker); return; }
            if (!ActivationReady(__instance)) return;
            pending.Remove(seeker);
            // Replay only a request actually made by the game, through the native
            // activation function so its reliability/failure checks still run.
            seeker.setActive(true);
        }

        public static bool BeforeSeekerUpdate(SeekerBase __instance)
        {
            var active = __instance as ActiveRadarSeeker;
            var weapon = active == null ? null : active.Host as WeaponBase;
            return weapon == null || !IsCaliburn(active._ap) || ActivationReady(weapon);
        }

        // Called only after the native first pass has failed to attach a radar
        // to this shot's assigned target. Do not enter the native fallback that
        // substitutes an arbitrary compatible target already on that radar.
        public static bool StopTargetSubstitution(WeaponBase weapon)
        {
            if (!IsCaliburn(weapon._ap) || weapon.CurrentIntendedTargetObject == null) return false;
            weapon.ConnectionLost.Value = true;
            weapon._requiresExternalGuidance = false;
            // Do not set ConnectionLostForever: the optional link may retry.
            // No channel allocation, forced radar activation or invented track.
            return true;
        }

        public static IEnumerable<CodeInstruction> GuardFallback(IEnumerable<CodeInstruction> source, ILGenerator generator)
        {
            var code = new List<CodeInstruction>(source);
            FieldInfo system = AccessTools.Field(typeof(WeaponBase), "_weaponSystem");
            FieldInfo parameters = AccessTools.Field(typeof(WeaponSystem), "_vwp");
            FieldInfo sensors = AccessTools.Field(typeof(WeaponParameters), "_associatedSensors");
            MethodInfo count = AccessTools.PropertyGetter(typeof(List<SensorSystem>), "Count");
            var starts = new List<int>();
            for (int i = 0; i + 6 < code.Count; i++)
                if (code[i].opcode == OpCodes.Ldarg_0 && code[i+1].LoadsField(system)
                    && code[i+2].LoadsField(parameters) && code[i+3].LoadsField(sensors)
                    && code[i+4].Calls(count) && code[i+5].opcode == OpCodes.Ldc_I4_1
                    && code[i+6].opcode == OpCodes.Sub) starts.Add(i);
            // Installed native build has two reverse scans: one with an assigned
            // target and one for unassigned radio-command fire. Patch only the former.
            if (starts.Count != 2) throw new InvalidOperationException("Native guidance fallback layout changed: expected two scans, found " + starts.Count);
            int index = starts[0];
            if (code[index].blocks.Count != 0) throw new InvalidOperationException("Unexpected exception boundary at guidance fallback");
            Label resume = generator.DefineLabel();
            var first = new CodeInstruction(OpCodes.Ldarg_0);
            first.labels.AddRange(code[index].labels);
            code[index].labels.Clear();
            code[index].labels.Add(resume);
            code.InsertRange(index, new [] {
                first,
                new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(TargetDiscipline), "StopTargetSubstitution")),
                new CodeInstruction(OpCodes.Brfalse, resume),
                new CodeInstruction(OpCodes.Ret)
            });
            return code;
        }

        // A conservative flight envelope, not a promise of intercept.
        public static float ReacquisitionLimit(float rangeNm, float maxSpeedKnots, bool timeLimited, float flightTime, double elapsed)
        {
            if (Single.IsNaN(rangeNm) || Single.IsInfinity(rangeNm) || rangeNm <= 0) return 0;
            double limit = rangeNm;
            if (timeLimited && flightTime > 0 && maxSpeedKnots > 0)
                limit = Math.Min(limit, maxSpeedKnots * Math.Max(0, flightTime - Math.Max(0, elapsed)) / 3600.0);
            return (float)(limit * UnityPerNauticalMile);
        }

        public static void FilterContacts(ActiveRadarSeeker __instance)
        {
            AmmunitionParameters ap = __instance._ap;
            if (!IsCaliburn(ap)) return;
            WeaponBase weapon = __instance.Host as WeaponBase;
            if (weapon == null) return;
            var contacts = __instance._potentialContacts;
            if (contacts == null) return;
            for (int i = contacts.Count - 1; i >= 0; i--)
            {
                ObjectBase target = contacts[i];
                if (!AllowedContact(weapon, target))
                    contacts.RemoveAt(i);
            }
        }

        public static bool AllowTargetAssignment(WeaponBase __instance, ObjectBase __0)
        {
            // Retain the original mission target, including while outside seeker
            // range during midcourse flight. Do not turn a larger return into a
            // new intended target. Countermeasures still pass native spoof tests.
            if (!IsCaliburn(__instance._ap) || __0 == null || System.Object.ReferenceEquals(__instance._initialSetTargetObject, null)
                || __0 == __instance._initialSetTargetObject) return true;
            return IsRadarCountermeasure(__0) && WithinReach(__instance, __0);
        }

        private static bool IsRadarCountermeasure(ObjectBase target)
        {
            return target is ChaffCloud || target._type == ObjectBase.ObjectType.Chaff || target._type == ObjectBase.ObjectType.Decoy;
        }

        public static bool AllowedContact(WeaponBase weapon, ObjectBase target)
        {
            if (target == null || !ActivationReady(weapon)) return false;
            // ReferenceEquals keeps a destroyed original from being treated as
            // an unassigned launch, which would reopen unrestricted acquisition.
            if (!System.Object.ReferenceEquals(weapon._initialSetTargetObject, null)
                && target != weapon._initialSetTargetObject && !IsRadarCountermeasure(target)) return false;
            return WithinReach(weapon, target);
        }

        private static bool WithinReach(WeaponBase weapon, ObjectBase target)
        {
            var ap = weapon._ap;
            float limit = ReacquisitionLimit(ap._maxLaunchRangeInMiles, ap._maxVelocityInKnots,
                ap._timeLimited, ap._maxFlightTime, GameTime.missionElapsedTime - weapon._launchTime);
            // Native AP seeker ranges are already converted to Unity units.
            float sensorLimit = Math.Max(ap._seekerActiveRange,
                (int)ap._secondaryPassiveRadarGuidanceType != 0 ? ap._seekerPassiveRange : 0);
            if (Single.IsNaN(sensorLimit) || Single.IsInfinity(sensorLimit) || sensorLimit <= 0) return false;
            limit = Math.Min(limit, sensorLimit);
            return (target.getUnityPosition() - weapon.getUnityPosition()).sqrMagnitude <= limit * limit;
        }

        public static void CheckSelectedContact(SeekerBase __instance)
        {
            var active = __instance as ActiveRadarSeeker;
            if (active == null || !IsCaliburn(active._ap)) return;
            WeaponBase weapon = active.Host as WeaponBase;
            if (weapon == null) return;
            // This postfix also runs if a guidance extension replaces update().
            // Validate both native and extension-selected echoes, including an
            // original target outside the local seeker's envelope. Never create a lock.
            var echo = active._strongestSensorEcho;
            if (echo != null && !AllowedContact(weapon, echo._objectBase)) active._strongestSensorEcho = null;
            if (active._lockedOnTarget != null && !AllowedContact(weapon, active._lockedOnTarget)) active._lockedOnTarget = null;
            if (active._firstLockedOnTarget != null && !AllowedContact(weapon, active._firstLockedOnTarget)) active._firstLockedOnTarget = null;
            if (active._lockedOnCountermeasure != null && !AllowedContact(weapon, active._lockedOnCountermeasure)) active._lockedOnCountermeasure = null;
        }
    }
}
