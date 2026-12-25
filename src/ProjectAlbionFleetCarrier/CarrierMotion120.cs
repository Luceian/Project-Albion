using System;
using System.Collections.Generic;
using HarmonyLib;
using SeaPower;
using UnityEngine;
namespace AlbionFleetCarrier
{
 internal static class CarrierIntegration
 {
  static bool failed;
  internal static void Install(Harmony h){h.Patch(AccessTools.Method(typeof(FlightDeck),"OnUpdate"),postfix:new HarmonyMethod(typeof(CarrierIntegration),"AfterDeck"));}
  static void AfterDeck(FlightDeck __instance)
  {
   try {
    var v=__instance._baseObject as Vessel;if(v==null || !ShipScope.IsAlbion(v.getObjectIniName()) || v.VP==null || v.VP._objectResourcesRoot==null)return;
    var c=v.GetComponent<CarrierMotion>();if(c==null){c=v.gameObject.AddComponent<CarrierMotion>();c.Initialize(v,__instance);}
    c.Tick(__instance);
   }catch(Exception e){if(!failed){failed=true;Runtime.Log.LogError("Carrier motion helper stopped; native flight operations retained: "+e);}}
  }
 }
 public sealed class CarrierMotion:MonoBehaviour
 {
  const float S=.01488094f;Vessel vessel;int frame=-1;CarrierWater water;
  readonly Transform[] shuttles=new Transform[3];readonly Vector3[] shuttleRest=new Vector3[3];
  readonly Transform[] nozzles=new Transform[4],commands=new Transform[4],carriages=new Transform[4],levels=new Transform[4],lifts=new Transform[4];
  readonly Vector3[] carriageRest=new Vector3[4],levelRest=new Vector3[4];
  readonly LiftExtensionState[] extensions=new LiftExtensionState[4];
  readonly float[] launchAdvance=new float[3];readonly bool[] launching=new bool[3];
  int neededExtensions;Transform carrierRoot;
  readonly List<Link> links=new List<Link>();
  class Link {public Transform body,end;public float length;public Vector3 scale;}
  Transform Find(string n){GameObject o;if(!vessel.VP._objectsDictionary.TryGetValue(n,out o)||o==null)throw new InvalidOperationException(n);return o.transform;}
  internal void Initialize(Vessel v,FlightDeck deck)
  {
   vessel=v;carrierRoot=v.VP._objectResourcesRoot.transform;water=new CarrierWater(v);for(int i=0;i<3;i++){shuttles[i]=Find("AFC_Shuttle"+(i+1));shuttleRest[i]=shuttles[i].localPosition;}
   for(int i=0;i<4;i++) {
    int j=i+1;nozzles[i]=Find("AFC_Jet"+j);commands[i]=Find("AFC_JetControl"+j);lifts[i]=Find("AFC_Elevator"+j);carriages[i]=Find("AFC_Extension"+j);levels[i]=Find("AFC_Level"+j);
    // INI now spawns stowed even before the first update (including paused starts).
    // The motion controller retains a deployed reference for its two-stage slide.
    carriageRest[i]=carriages[i].localPosition;carriageRest[i].x+=(i%2==0?-1:1)*4.525f*S;
    levelRest[i]=levels[i].localPosition;levelRest[i].y+=.39f*S;
    foreach(string side in new[]{"Port","Starboard"}) {var l=new Link();l.body=Find("AFC_Jet"+j+"_"+side+"_Actuator");l.end=Find("AFC_Jet"+j+"_"+side+"_End");l.length=Vector3.Distance(l.body.position,l.end.position);l.scale=l.body.localScale;links.Add(l);}
   }
   RefreshDeckState(deck);
   for(int i=0;i<4;i++){extensions[i]=new LiftExtensionState((neededExtensions&(1<<i))!=0);ApplyExtension(i);}
   Runtime.Log.LogInfo("Fleet carrier 0.3.0: empty extensions start stowed; aircraft reservations and physical clearance control deployment.");
  }
  void MarkNearbyLifts(ObjectBase a)
  {
   if(a==null||a.IsDestroyed)return;
   Vector3 p=carrierRoot.InverseTransformPoint(a.transform.position)/S;
   neededExtensions|=CarrierDeck.NearLiftMask(p.x,p.y,p.z);
  }
  void RefreshDeckState(FlightDeck deck)
  {
   neededExtensions=0;
   for(int i=0;i<3;i++){launching[i]=false;launchAdvance[i]=0;}
   int liftsCount=Math.Min(4,deck._elevators.Count);
   int launchCount=Math.Min(3,deck._launchPoints.Count);
   for(int i=0;i<liftsCount;i++){
    var e=deck._elevators[i];
    if(e.IsOccupied&&e.OccupyingObject!=null&&!e.OccupyingObject.IsDestroyed)neededExtensions|=1<<i;
    foreach(var a in e._incomingObjects)if(a!=null&&!a.IsDestroyed){neededExtensions|=1<<i;break;}
   }
   // Scan the task list once for both catapults and lift protection. Physical
   // proximity remains protective even for a cancelled task, as before.
   foreach(var t in deck.FlightDeckTasks){
    MarkNearbyLifts(t.Vehicle);
    for(int i=0;i<launchCount;i++)if(t._launchPoint==deck._launchPoints[i]&&t.Vehicle!=null&&t.Vehicle._flightDeckState=="PlaneTakeOff"){
     launching[i]=true;launchAdvance[i]=Mathf.Clamp(carrierRoot.InverseTransformPoint(t.Vehicle.transform.position).z-deck._launchPoints[i]._position.z,0,(i==1?136:84)*S);
    }
    if(t._isCancelled)continue;
    if(t.Vehicle!=null&&(t.Vehicle.IsDestroyed||(t.Vehicle._flightDeckState??"").IndexOf("Elevator",StringComparison.Ordinal)<0))continue;
    for(int i=0;i<liftsCount;i++)if(t._elevator==deck._elevators[i])neededExtensions|=1<<i;
   }
   foreach(var t in deck._flightDeckTasksToAdd)if(!t._isCancelled){
    for(int i=0;i<liftsCount;i++)if(t._elevator==deck._elevators[i])neededExtensions|=1<<i;
   }
   var tf=vessel._taskforce;
   if(tf!=null){foreach(var a in tf._taskforceAircraft)MarkNearbyLifts(a);foreach(var a in tf._taskforceHelicopters)MarkNearbyLifts(a);}
   neededExtensions&=(1<<liftsCount)-1;
  }
  void ApplyExtension(int i)
  {
   Vector3 c=carriageRest[i];c.x-=(i%2==0?-1:1)*4.525f*S*(1-extensions[i].Slide);carriages[i].localPosition=c;
   Vector3 l=levelRest[i];l.y-=.39f*S*(1-extensions[i].Rise);levels[i].localPosition=l;
  }
  void OnDestroy(){if(water!=null)water.Dispose();}
  internal void Tick(FlightDeck deck)
  {
   if(frame==Time.frameCount||GameTime.IsPaused())return;frame=Time.frameCount;float dt=Mathf.Max(0,(float)GameTime.deltaTime);if(water!=null){try{water.Tick(Mathf.Min(dt,.25f));}catch(Exception ex){water.Dispose();water=null;Runtime.Log.LogWarning("Carrier water visuals unavailable: "+ex);}}
   RefreshDeckState(deck);
   for(int i=0;i<3;i++){Vector3 p=shuttles[i].localPosition;p.z=launching[i]?shuttleRest[i].z+launchAdvance[i]:Mathf.MoveTowards(p.z,shuttleRest[i].z,dt*12*S);shuttles[i].localPosition=p;}
   for(int i=0;i<4;i++) {
    float angle=Mathf.Clamp(Mathf.DeltaAngle(0,commands[i].localEulerAngles.y),-15,15);nozzles[i].localRotation=Quaternion.Euler(0,angle,0);
   }
   foreach(var l in links) {
    Vector3 d=l.end.position-l.body.position;if(d.sqrMagnitude<1e-10f||l.length<1e-5f)continue;
    // Authoring rods run along Blender Z, which exports as native local Y.
    l.body.rotation=Quaternion.FromToRotation(l.body.up,d.normalized)*l.body.rotation;
    l.body.localScale=new Vector3(l.scale.x,l.scale.y*d.magnitude/l.length,l.scale.z);
   }
   if(vessel.IsDestroyed)return;
   for(int i=0;i<Math.Min(4,deck._elevators.Count);i++) {
    extensions[i].Tick((neededExtensions&(1<<i))!=0,dt,false);ApplyExtension(i);
   }
  }
 }
}
