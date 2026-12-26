using System;
using System.Runtime.CompilerServices;
using BepInEx.Logging;
using HarmonyLib;
using SeaPower;
using UnityEngine;

namespace ProjectAlbion.Workshop
{
    internal static class ConquerorSteering
    {
        const string Id = "projectalbion.conqueror.steering";
        static ManualLogSource log;
        static Harmony active;
        static bool warned;
        static ConditionalWeakTable<Compartments, Bank> states =
            new ConditionalWeakTable<Compartments, Bank>();

        internal static void Uninstall()
        {
            if (active == null) return;
            active.UnpatchSelf();
            active = null;
            states = new ConditionalWeakTable<Compartments, Bank>();
        }

        internal static void Install(ManualLogSource logger)
        {
            if (active != null) return;
            log = logger;
            var h = new Harmony(Id);
            try
            {
                if (Harmony.HasAnyPatches("projectalbion.conqueror.rolltest08") || Harmony.HasAnyPatches(Id))
                {
                    log.LogWarning("Conqueror steering already loaded. Disable any separate roll test.");
                    return;
                }
                var type = typeof(Compartments);
                var steer = AccessTools.DeclaredMethod(type, "setTiltAndPitch",
                    new[] { typeof(float), typeof(float), typeof(float) });
                var points = AccessTools.DeclaredMethod(type, "UpdateCompartmentWorldPoints", Type.EmptyTypes);
                if (steer == null || points == null) throw new MissingMethodException("Vessel bank hooks");
                foreach (string field in new[] { "_portWorldPoints", "_starboardWorldPoints" })
                    if (AccessTools.Field(type, field)?.FieldType != typeof(Vector3[]))
                        throw new MissingFieldException(type.Name, field);
                h.Patch(points, postfix: new HarmonyMethod(typeof(ConquerorSteering), nameof(Sample)));
                h.Patch(steer, prefix: new HarmonyMethod(typeof(ConquerorSteering), nameof(Steer)));
                active = h;
                log.LogInfo("Conqueror steering active. Turn bank limited to +/-8 degrees. Natural list unrestricted.");
            }
            catch (Exception e) { h.UnpatchSelf(); log.LogError(e); }
        }

        static bool Terminal(Vessel ship, Compartments c)
        {
            return ship == null || ship.IsDestroyed || ship._destroyedInSave || c._capSized || c._isSinking;
        }

        static void Error(Exception e)
        {
            if (!warned) { warned = true; log.LogError(e); }
        }

        // The first argument is the signed turn input. Pitch and lift pass through
        // unchanged. Only the increment from the previous steering pose is added.
        static void Steer(Compartments __instance, ref float __0)
        {
            try
            {
                var c = __instance;
                var ship = c._baseObject as Vessel;
                if (ship == null || ship.getObjectIniName() != "alb_cg_conqueror") return;
                if (Terminal(ship,c) || GameTime.TimeCompression > 100f)
                {
                    // Native sinking inherits the current pose. Accelerated mode resets its own pose.
                    states.Remove(c);
                    return;
                }
                if (!ship._canUpdate || ship.Disabled) return;
                var state = states.GetOrCreateValue(c);
                float dt = GameTime.fixedDeltaTime;
                if (!(dt > 0f) || float.IsNaN(__0) || float.IsInfinity(__0)) { __0 = 0; return; }
                float old = state.Angle;
                float next = Bank.Step(old, __0, dt);
                var t = ship.transform;
                if (old != next)
                    t.rotation = t.rotation * Quaternion.AngleAxis(next - old, Vector3.forward);
                state.Angle = next;
                // Avoid applying the original one-sided buoyancy drive as well.
                __0 = 0f;
            }
            catch (Exception e) { Error(e); }
        }

        // Sea Power regenerates these temporary points from the hull each call.
        // Undo ONLY the added local bank in these samples so native buoyancy
        // continues to act on the underlying wave motion and changing damage list.
        // Never rotate the actual compartments, colliders or meshes independently.
        static void Sample(Compartments __instance, Vector3[] ____portWorldPoints,
                           Vector3[] ____starboardWorldPoints)
        {
            try
            {
                Bank state;
                if (!states.TryGetValue(__instance, out state) || state.Angle == 0f) return;
                var ship = __instance._baseObject as Vessel;
                if (Terminal(ship, __instance)) return;
                var t = ship.transform;
                var undo = Quaternion.AngleAxis(-state.Angle, t.rotation * Vector3.forward);
                Bank.Unbank(____portWorldPoints, t.position, undo);
                Bank.Unbank(____starboardWorldPoints, t.position, undo);
            }
            catch (Exception e) { Error(e); }
        }
    }

    internal sealed class Bank
    {
        public Bank() {}
        internal float Angle;
        internal const float Max = 8f;
        // Conqueror uses TiltFactor 2.0. Its incoming tilt is -0.2 at
        // +1 degree/s. Ease toward a bounded target using simulation time.
        internal static float Step(float current, float input, float dt)
        {
            float target = Mathf.Clamp(-40f * input, -Max, Max);
            float value = target + (current - target) * (float)Math.Exp(-dt / 1.6);
            if (Mathf.Abs(value - target) < .0005f) value = target;
            return Mathf.Clamp(value, -Max, Max);
        }

        internal static void Unbank(Vector3[] points, Vector3 pivot, Quaternion undo)
        {
            for (int i=0; i<points.Length; i++) points[i] = pivot + undo * (points[i] - pivot);
        }
    }
}
