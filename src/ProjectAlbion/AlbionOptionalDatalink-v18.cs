using System;
using System.IO;
using System.Reflection;
using System.Runtime.CompilerServices;
using BepInEx.Logging;
using HarmonyLib;
using SeaPower;
using UnityEngine;

namespace AlbionMissileFlight
{
    // Launchers retain native fire-and-forget parameters. Only a launched
    // missile receives its own optional-link parameters; magazines are untouched.
    public static class OptionalDatalink
    {
        private sealed class OptIn { public OptIn() {} public bool Enabled; }
        private sealed class LinkState { public LinkState() {} public double NextAttempt; public bool Failed; }
        private static readonly ConditionalWeakTable<AmmunitionParameters,OptIn> options = new ConditionalWeakTable<AmmunitionParameters,OptIn>();
        private static readonly ConditionalWeakTable<Missile,LinkState> flights = new ConditionalWeakTable<Missile,LinkState>();
        private static readonly MethodInfo clone = AccessTools.Method(typeof(object), "MemberwiseClone");
        private static MethodInfo activate;
        private static ManualLogSource log;

        public static void Install(Harmony harmony, ManualLogSource logger)
        {
            log=logger;
            activate=AccessTools.Method(typeof(WeaponBase),"SetGuidanceSystem",new Type[]{typeof(ObjectBase),typeof(bool)});
            if(activate==null || clone==null) throw new MissingMethodException("Optional datalink attachment API unavailable");
            Patch(harmony,typeof(AmmunitionParameters),"loadWeaponParameters","ReadOption",false,new Type[]{typeof(IniHandler)});
            Patch(harmony,typeof(Missile),"Container_Launch","AfterLaunch",false,new Type[]{typeof(ObjectBase),typeof(Vector3),typeof(Vector3),typeof(WeaponSystem)});
            Patch(harmony,typeof(Missile),"OnUpdateEveryFrame","BeforeUpdate",true,Type.EmptyTypes);
            Patch(harmony,typeof(AmmunitionParameters),"CanFinishOnOwnSeeker","CanFinish",false,new Type[]{typeof(AmmunitionParameters.GuidanceType)});
        }
        private static void Patch(Harmony h,Type type,string name,string handler,bool prefix,Type[] args)
        {
            MethodInfo m=AccessTools.Method(type,name,args);
            if(m==null) throw new MissingMethodException(type.FullName,name);
            HarmonyMethod p=new HarmonyMethod(typeof(OptionalDatalink),handler);
            h.Patch(m,prefix:prefix?p:null,postfix:prefix?null:p);
        }
        public static bool IsWeapon(string filename)
        {
            string id=Path.GetFileNameWithoutExtension(filename??"");
            return id=="alb_af1l" || id=="alb_af1m" || id=="alb_af1s" || WeaveRules.IsWeapon(id);
        }
        private static bool Opted(AmmunitionParameters ap)
        { OptIn flag;return ap!=null && options.TryGetValue(ap,out flag) && flag.Enabled; }
        private static void ReadOption(AmmunitionParameters __instance,IniHandler __0)
        {
            // A custom helper key, not an invented native engine option.
            bool yes=IsWeapon(__instance._ammunitionFileName) && (int)__instance._guidanceType==3
                && __0.readValue("Guidance","AlbionOptionalDatalink",false,false);
            options.GetOrCreateValue(__instance).Enabled=yes;
        }
        private static void CanFinish(AmmunitionParameters __instance,AmmunitionParameters.GuidanceType __0,ref bool __result)
        { if(Opted(__instance) && (int)__0==3) __result=true; }
        private static void AfterLaunch(Missile __instance)
        {
            if(!Opted(__instance._ap) || __instance.IsDestroyed) return;
            try
            {
                AmmunitionParameters independent=(AmmunitionParameters)clone.Invoke(__instance._ap,null);
                independent._midCourseCorrection=AmmunitionParameters.MidCourseCorrection.Datalink;
                independent._sharedSensorLink=true;
                // Launch requirements must never leak back to the shared ammo.
                independent._requiresGuidance=false;
                options.GetOrCreateValue(independent).Enabled=true;
                __instance._ap=independent;
                if(__instance._seeker!=null) __instance._seeker._ap=independent;
                __instance.ConnectionLost.Value=true;
                __instance._requiresExternalGuidance=false;
                flights.GetOrCreateValue(__instance);
                TryAttach(__instance);
            }
            catch(Exception e){ log.LogError("Optional datalink setup failed; native autonomous launch retained: "+e.Message); }
        }
        private static void BeforeUpdate(Missile __instance)
        {
            LinkState s;
            if(__instance.IsDestroyed || !flights.TryGetValue(__instance,out s) || s.Failed) return;
            double now=GameTime.missionElapsedTime;
            if(now<s.NextAttempt) return;
            s.NextAttempt=now+1.0;
            try{TryAttach(__instance);}
            catch(Exception e){s.Failed=true;log.LogError("Optional datalink retry disabled for missile: "+e.Message);}
        }
        private static void TryAttach(Missile missile)
        {
            if(missile._guidingRadarSystem!=null) return; // Native link monitoring/recovery takes over.
            if(missile._launchPlatform==null || missile._launchPlatform.IsDestroyed || missile._weaponSystem==null
                || missile._weaponSystem._vwp==null || missile._weaponSystem._vwp._associatedSensors==null) return;
            ObjectBase target=missile.CurrentIntendedTargetObject;
            if(target==null || target.IsDestroyed) return;
            foreach(SensorSystem sensor in missile._weaponSystem._vwp._associatedSensors)
            {
                SensorSystemRadar radar=sensor as SensorSystemRadar;
                if(radar==null || radar.IsDestroyed || !radar.IsOn.Value || !radar.CanGuideAmmo(missile._ap)
                    || !radar.HasFreeWeaponChannels() || !radar.HasFreeTargetChannels(target)) continue;
                // Native code allocates channels, attaches the seeker and checks LOS.
                // No forced radar activation, unlimited channels or forced link flag.
                activate.Invoke(missile,new object[]{target,true});
                if(missile._guidingRadarSystem==null) missile._requiresExternalGuidance=false;
                return;
            }
        }
    }
}
