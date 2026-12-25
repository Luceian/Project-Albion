using System;
using System.Reflection;
using HarmonyLib;
using SeaPower;
using UnityEngine;
namespace AlbionCorvette
{
    internal static class TowIntegration
    {
        private static bool failed;
        internal static void Install(Harmony patch)
        {
            patch.Patch(AccessTools.Method(typeof(TowedSystem),"OnFixedUpdate"),prefix:new HarmonyMethod(typeof(TowIntegration),"BeforeUpdate"));
            patch.Patch(AccessTools.Method(typeof(TowedSystem),"deploySystem"),prefix:new HarmonyMethod(typeof(TowIntegration),"BeforeDeploy"));
        }
        private static RampRig Find(TowedSystem system)
        {
            ObjectBase owner=system._baseObject;
            if(owner==null || owner.IsDestroyed || !ShipScope.IsAlbion(owner.getObjectIniName()))return null;
            RampRig rig=owner.GetComponent<RampRig>();
            if(rig==null){rig=owner.gameObject.AddComponent<RampRig>();rig.Bind(owner);}
            rig.Attach(system);return rig;
        }
        private static void BeforeUpdate(TowedSystem __instance)
        {
            try{Find(__instance);}catch(Exception e){if(!failed){failed=true;Runtime.Log.LogError("Corvette tow ramp initialization: "+e);}}
        }
        private static bool BeforeDeploy(TowedSystem __instance,ref bool __result)
        {
            if(__instance._baseObject==null || !ShipScope.IsAlbion(__instance._baseObject.getObjectIniName()))return true;
            try{RampRig rig=Find(__instance);if(rig!=null && rig.Ready(__instance))return true;}
            catch(Exception e){if(!failed){failed=true;Runtime.Log.LogError("Corvette tow deployment held: "+e);}}
            __result=false;return false;
        }
    }
    public sealed class RampRig:MonoBehaviour
    {
        const float S=.01488094f;
        static readonly FieldInfo Stowed=AccessTools.Field(typeof(TowedSystem),"_attachedObjectStowed");
        sealed class Slot
        {
            internal TowedSystem Native;internal Transform Body;internal Renderer[] BodyRenderers,StowedLine,NativeRenderers;
            internal Vector3 Home,Exit,Reel,Fairlead;internal Quaternion Rotation;
            internal LineRenderer Payout;internal float Phase;internal double Request=-1000,ReleasedAt=-1000;internal bool Released,HandedOver,Returning;
            internal bool IsHome{get{return Native!=null && (bool)Stowed.GetValue(Native);}}
        }
        readonly Slot[] slots={new Slot(),new Slot()};ObjectBase owner;Transform root;Material cableMaterial;double previous=-1;bool bound;
        Transform Node(string name){GameObject g;return owner._obp._objectsDictionary.TryGetValue(name,out g)&&g!=null?g.transform:null;}
        internal void Bind(ObjectBase unit)
        {
            if(Stowed==null)throw new MissingFieldException("Native towing stow state");owner=unit;root=unit._obp._objectResourcesRoot.transform;
            Shader shader=Shader.Find("Unlit/Color");if(shader==null)shader=Shader.Find("Standard");
            cableMaterial=new Material(shader);cableMaterial.color=new Color(.045f,.055f,.06f);
            for(int i=0;i<2;i++)
            {
                string kind=i==0?"Decoy":"Sonar";Slot slot=slots[i];slot.Body=Node("ACV_Tow_"+kind);
                if(slot.Body==null)throw new InvalidOperationException("Missing "+kind+" ramp body");
                slot.Home=slot.Body.localPosition;slot.Rotation=slot.Body.localRotation;
                // Follow the existing 18-degree inclined bed all the way beyond the transom.
                float distance=48.8f+slot.Home.z/S;slot.Exit=slot.Home+new Vector3(0,-Mathf.Tan(18*Mathf.Deg2Rad)*distance*S,-distance*S);
                slot.Reel=slot.Home+new Vector3(0,.32f*S,.85f*S);slot.Fairlead=new Vector3(slot.Home.x,3.55f*S,-47.6f*S);
                slot.BodyRenderers=slot.Body.GetComponentsInChildren<Renderer>(true);
                Transform line=Node("ACV_Tow_"+kind+"_StowedLine0");slot.StowedLine=line==null?new Renderer[0]:line.GetComponentsInChildren<Renderer>(true);
                GameObject g=new GameObject("Corvette "+kind+" payout line");g.layer=root.gameObject.layer;g.transform.SetParent(root,false);
                slot.Payout=g.AddComponent<LineRenderer>();slot.Payout.useWorldSpace=false;slot.Payout.positionCount=2;slot.Payout.startWidth=slot.Payout.endWidth=.014f*S;slot.Payout.sharedMaterial=cableMaterial;slot.Payout.enabled=false;
            }
            bound=true;Runtime.Log.LogInfo("Corvette independent sonar/decoy ramps bound; nose-origin cable attachments.");
        }
        internal void Attach(TowedSystem native)
        {
            Slot slot=slots[native._isDecoySystem?0:1];if(slot.Native==native)return;slot.Native=native;
            slot.NativeRenderers=native._attachedObject==null?new Renderer[0]:native._attachedObject.GetComponentsInChildren<Renderer>(true);
            if(native._cable!=null && native._cable.getCableDeployed())
            {slot.Phase=1;slot.Released=true;slot.HandedOver=!slot.IsHome;slot.ReleasedAt=GameTime.missionElapsedTime;}
        }
        internal bool Ready(TowedSystem native)
        {
            Slot slot=slots[native._isDecoySystem?0:1];slot.Request=GameTime.missionElapsedTime;
            return bound && slot.Released && !slot.Returning;
        }
        static void Show(Renderer[] renderers,bool show){foreach(Renderer r in renderers)if(r!=null)r.enabled=show;}
        private void LateUpdate()
        {
            if(!bound || owner==null)return;double now=GameTime.missionElapsedTime;float dt=previous<0?0:Mathf.Clamp((float)(now-previous),0,1);previous=now;
            foreach(Slot slot in slots)
            {
                if(slot.Native==null)continue;bool requested=now-slot.Request<1.5;
                if(slot.Released && !slot.IsHome)slot.HandedOver=true;
                if(slot.Released && slot.IsHome && !requested && now-slot.ReleasedAt>2)slot.Returning=true;
                if(slot.Returning || !slot.Released && !requested)slot.Phase=Mathf.Max(0,slot.Phase-dt/8);
                else if(!slot.Released && requested && !owner.IsDestroyed)slot.Phase=Mathf.Min(1,slot.Phase+dt/8);
                if(slot.Phase>=1 && requested && !slot.Released){slot.Released=true;slot.ReleasedAt=now;}
                if(slot.Returning && slot.Phase<=0){slot.Returning=false;slot.Released=false;slot.HandedOver=false;}
                slot.Body.localPosition=Vector3.Lerp(slot.Home,slot.Exit,slot.Phase);slot.Body.localRotation=slot.Rotation;
                bool nativeVisible=slot.HandedOver && !slot.IsHome;Show(slot.BodyRenderers,!nativeVisible);Show(slot.StowedLine,slot.Phase<=0);
                Show(slot.NativeRenderers,nativeVisible);
                slot.Payout.enabled=slot.Phase>0;slot.Payout.SetPosition(0,slot.Reel);slot.Payout.SetPosition(1,nativeVisible?slot.Fairlead:slot.Body.localPosition);
            }
        }
        private void OnDestroy(){foreach(Slot slot in slots)if(slot.Payout!=null)Destroy(slot.Payout.gameObject);if(cableMaterial!=null)Destroy(cableMaterial);}
    }
}
