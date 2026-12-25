using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using SeaPower;
using UnityEngine;

namespace AlbionCarrierTest
{
    internal struct TowKey
    {
        internal Vector3 Position, Scale;
        internal Quaternion Rotation;
        internal TowKey(Vector3 p, Vector3 r, Vector3 s) { Position=p; Rotation=Quaternion.Euler(r); Scale=s; }
    }
    internal sealed class TowTrack
    {
        internal string Name; internal int Arm, Body, Line; internal TowKey[] Keys;
        internal TowTrack(string n,int a,int b,int l,TowKey[] k) { Name=n;Arm=a;Body=b;Line=l;Keys=k; }
        internal void Apply(Transform t,float percent)
        {
            float f=Mathf.Clamp(percent/5f,0,40); int a=Mathf.FloorToInt(f),b=Math.Min(a+1,40);f-=a;
            t.localPosition=Vector3.Lerp(Keys[a].Position,Keys[b].Position,f);
            t.localRotation=Quaternion.Slerp(Keys[a].Rotation,Keys[b].Rotation,f);
            t.localScale=Vector3.Lerp(Keys[a].Scale,Keys[b].Scale,f);
        }
    }
    internal static class TowIntegration
    {
        private static bool failed;
        internal static void Install(Harmony h)
        {
            h.Patch(AccessTools.Method(typeof(TowedSystem),"OnFixedUpdate"),prefix:new HarmonyMethod(typeof(TowIntegration),"BeforeUpdate"));
            h.Patch(AccessTools.Method(typeof(TowedSystem),"deploySystem"),prefix:new HarmonyMethod(typeof(TowIntegration),"BeforeDeploy"));
        }
        private static SharedTowRig Find(TowedSystem system)
        {
            ObjectBase owner=system._baseObject;
            if(owner==null || owner.IsDestroyed || !ShipScope.IsAlbion(owner.getObjectIniName()))return null;
            SharedTowRig rig=owner.GetComponent<SharedTowRig>();
            if(rig==null)rig=owner.gameObject.AddComponent<SharedTowRig>();
            if(!rig.Initialized)rig.Bind(owner);
            rig.Attach(system);return rig;
        }
        private static void BeforeUpdate(TowedSystem __instance)
        {
            try { Find(__instance); }
            catch(Exception e){if(!failed){failed=true;Runtime.Log.LogError("Shared towing rig initialization: "+e);}}
        }
        private static bool BeforeDeploy(TowedSystem __instance,ref bool __result)
        {
            if(__instance._baseObject==null || !ShipScope.IsAlbion(__instance._baseObject.getObjectIniName()))return true;
            try
            {
                SharedTowRig rig=Find(__instance);
                if(rig!=null && rig.Ready(__instance))return true;
                __result=false;return false;
            }
            catch(Exception e)
            {
                if(!failed){failed=true;Runtime.Log.LogError("Shared towing launch held: "+e);}
                __result=false;return false;
            }
        }
    }
    public sealed class SharedTowRig : MonoBehaviour
    {
        private sealed class Slot
        {
            internal TowedSystem Native; internal bool Released,HandedOver; internal double Request=-1000,ReleaseTime=-1000;
            internal bool Requested { get { return Native!=null && GameTime.missionElapsedTime-Request<1.5; } }
            internal bool IsHome { get { return Native!=null && (bool)Stowed.GetValue(Native); } }
        }
        private static readonly FieldInfo Stowed=AccessTools.Field(typeof(TowedSystem),"_attachedObjectStowed");
        private readonly Slot[] slots={new Slot(),new Slot()};
        private readonly Dictionary<string,Transform> nodes=new Dictionary<string,Transform>();
        private readonly Dictionary<Transform,Renderer[]> renderers=new Dictionary<Transform,Renderer[]>();
        private ObjectBase owner;
        private int active=-1,last=0;
        private bool recovering,initialized;
        internal bool Initialized { get { return initialized; } }
        private float phase;
        private double previous=-1;
        internal void Bind(ObjectBase unit)
        {
            owner=unit;
            foreach(var pair in unit._obp._objectsDictionary) if(pair.Value!=null)nodes[pair.Key]=pair.Value.transform;
            foreach(TowTrack track in TowRigData.Tracks)
                if(!nodes.ContainsKey(track.Name))throw new InvalidOperationException("Missing tow node "+track.Name);
            if(Stowed==null)throw new MissingFieldException("Native tow stow state");
            initialized=true;
            Runtime.Log.LogInfo("Endeavour shared tow rig bound: abeam arm, above-water handoff, two native cables.");
        }
        internal void Attach(TowedSystem native)
        {
            int i=native._isDecoySystem?0:1;Slot slot=slots[i];
            if(slot.Native==native)return;
            slot.Native=native;
            // Native saves retain cable deployment. Restore hardware around it.
            if(native._cable!=null && native._cable.getCableDeployed())
            {slot.Released=true;slot.HandedOver=!slot.IsHome;slot.ReleaseTime=GameTime.missionElapsedTime;}
        }
        internal bool Ready(TowedSystem native)
        {
            Slot slot=slots[native._isDecoySystem?0:1];slot.Request=GameTime.missionElapsedTime;
            return initialized && slot.Released && !(recovering && active==(native._isDecoySystem?0:1));
        }
        private void Begin(int i,bool reverse)
        {
            active=i;last=i;recovering=reverse;phase=reverse?100:0;
            Runtime.Log.LogInfo((reverse?"Recovering ":"Launching ")+(i==0?"towed decoy":"towed sonar")+" on shared gantry.");
        }
        private void LateUpdate()
        {
            if(!initialized || owner==null || owner.IsDestroyed)return;
            double now=GameTime.missionElapsedTime;
            float dt=previous<0?0:Mathf.Clamp((float)(now-previous),0,1);previous=now;
            // Permission to pay out and actual departure are separate states.
            // Hold the handling model at the fairlead until native physics takes it.
            for(int i=0;i<2;i++)if(slots[i].Released && !slots[i].IsHome)slots[i].HandedOver=true;
            if(active<0)
            {
                // Recover returned payloads before accepting another launch.
                for(int i=1;i>=0;i--)if(slots[i].Released && !slots[i].Requested && slots[i].IsHome && now-slots[i].ReleaseTime>2){Begin(i,true);break;}
                if(active<0)for(int i=0;i<2;i++)if(slots[i].Requested && !slots[i].Released){Begin(i,false);break;}
            }
            if(active>=0)
            {
                Slot slot=slots[active];
                // A cancelled launch reverses before handing over to cable physics.
                if(!recovering && !slot.Requested && !slot.HandedOver)recovering=true;
                phase=Mathf.Clamp(phase+(recovering?-1:1)*dt*2.5f,0,100);
                if(!recovering && phase>=60 && !slot.Released){slot.Released=true;slot.ReleaseTime=now;}
                if(!recovering && slot.Released && !slot.HandedOver)phase=Math.Min(phase,60);
                if(recovering && phase<=60){slot.Released=false;slot.HandedOver=false;}
                if((recovering && phase<=0)||(!recovering && phase>=100)){last=active;active=-1;}
            }
            bool out0=slots[0].Released,out1=slots[1].Released;
            float pose=active>=0?(active==1?100:0)+phase:(last==1?200:100);
            if(active<0 && !out0 && !out1)pose=0;
            foreach(TowTrack track in TowRigData.Tracks)
            {
                Transform t=nodes[track.Name];float p=pose;
                if(track.Body!=0)
                {
                    int i=track.Body-1;
                    p=active==i?pose:(i==0?(out0?100:0):(out1?200:100));
                }
                else if(track.Arm!=0)
                {
                    bool otherOut=active==0?out1:active==1?out0:(out0||out1);
                    p=otherOut?100:active>=0?phase:(out0||out1?100:0);
                }
                track.Apply(t,p);
                if(track.Body!=0)Show(t,!slots[track.Body-1].HandedOver || slots[track.Body-1].IsHome);
                if(track.Line!=0)
                {
                    // Along-arm feeds remain; only the game renders the payout cable.
                    bool visible=track.Line==3 && (out0||out1||active>=0&&phase>=35);
                    Show(t,visible);
                }
            }
            for(int i=0;i<2;i++)
            {
                GameObject body=slots[i].Native==null?null:slots[i].Native._attachedObject;
                if(body!=null)Show(body.transform,slots[i].Released && !slots[i].IsHome);
            }
        }
        private void Show(Transform t,bool visible)
        {
            Renderer[] rs;
            if(!renderers.TryGetValue(t,out rs)){rs=t.GetComponentsInChildren<Renderer>(true);renderers[t]=rs;}
            foreach(Renderer r in rs)if(r!=null)r.enabled=visible;
        }
    }
}
