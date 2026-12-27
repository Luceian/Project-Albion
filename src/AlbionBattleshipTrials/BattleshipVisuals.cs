using System;
using System.Collections.Generic;
using AnchorChain;
using HarmonyLib;
using SeaPower;
using UnityEngine;

namespace AlbionBattleshipTrials {
 [ACPlugin("albion.battleship.trials.visuals", "Project Albion Pendragon", "0.4.1")]
 public sealed class Entry : IAnchorChainMod {
  static bool installed;
  public void TriggerEntryPoint() {
   if(installed)return;
   var h=new Harmony("albion.battleship.trials.visuals");
   try {
    h.Patch(AccessTools.Method(typeof(Vessel),"OnUpdateEveryFrame"),postfix:new HarmonyMethod(typeof(Runtime),"AfterVesselUpdate"));
    h.Patch(AccessTools.Method(typeof(GunBarrel),"LaunchProjectile"),prefix:new HarmonyMethod(typeof(Runtime),"BeforeShot"),postfix:new HarmonyMethod(typeof(Runtime),"AfterShot"));
    h.Patch(AccessTools.Method(typeof(GunBarrel),"update"),postfix:new HarmonyMethod(typeof(Runtime),"AfterGunUpdate"));
    installed=true;
   } catch(Exception e) {h.UnpatchSelf();UnityEngine.Debug.LogError("[Project Albion] " + e);}
  }
 }
 internal static class Runtime {
  internal static readonly Dictionary<int,Recoil> Guns=new Dictionary<int,Recoil>();
  static bool reported;
  static void AfterVesselUpdate(Vessel __instance) {
   if(__instance==null||__instance.getObjectIniName()!="abb_battleship_trials"||__instance.VP==null||__instance.VP._objectsDictionary==null)return;
   try {
    var v=__instance.GetComponent<Visuals>();
    if(v==null){v=__instance.gameObject.AddComponent<Visuals>();v.Bind(__instance);}
    v.Tick();
   } catch(Exception e) {if(!reported){reported=true;UnityEngine.Debug.LogError("[Project Albion] Pendragon visuals: "+e);}}
  }
  static Recoil Find(GunBarrel b) {
   var go=b.getGunObject();Recoil r;
   return go!=null&&Guns.TryGetValue(go.GetInstanceID(),out r)&&r.Part!=null?r:null;
  }
  static void BeforeShot(GunBarrel __instance,ref Vector3 __1){var r=Find(__instance);if(r!=null&&r.Muzzle!=null){__1=r.Muzzle.position;}}
  static void AfterShot(GunBarrel __instance){var r=Find(__instance);if(r!=null){r.Elapsed=0;r.Active=true;}}
  static void AfterGunUpdate(GunBarrel __instance){var r=Find(__instance);if(r!=null)r.Apply();}
 }
 internal sealed class Recoil {
  internal Transform Part,Muzzle;internal Vector3 Rest;internal float Stroke,Duration,Elapsed;internal bool Active;
  // Exact position as a function of elapsed simulation time, never accumulated translation.
  internal static float Fraction(float t) {
   if(t<=0||t>=1)return 0;
   float x=t<.2f?t/.2f:(t-.2f)/.8f;float s=x*x*(3-2*x);
   return t<.2f?s:1-s;
  }
  internal void Apply(){if(Part!=null)Part.localPosition=Rest-Vector3.forward*(Active?Stroke*Fraction(Elapsed/Duration):0);}
  internal void Tick(float dt){if(Active){Elapsed+=dt;if(Elapsed>=Duration)Active=false;}Apply();}
 }
 public sealed class Visuals : MonoBehaviour {
  const float S=.01488094f;
  Vessel owner;bool bound,failed;int lastFrame=-1;float nextBind;int attempts;
  readonly List<int> gunIds=new List<int>();readonly List<Recoil> recoil=new List<Recoil>();
  readonly List<GameObject> bows=new List<GameObject>();readonly List<Transform> sockets=new List<Transform>();
  readonly List<ParticleSystem[]> targets=new List<ParticleSystem[]>();ParticleSystem native;ParticleSystem[] sources;
  internal void Bind(Vessel v){owner=v;}
  GameObject Find(string key){GameObject go;return owner.VP._objectsDictionary.TryGetValue(key,out go)&&go!=null?go:null;}
  void BindGuns() {
   // Require the full assembly before registering anything; a partial load can retry safely.
   var names=new List<string>();
   for(int m=1;m<=3;m++)for(int b=1;b<=3;b++)names.Add("ABB_Main_"+m+"_Barrel_"+b);
   for(int m=1;m<=4;m++)for(int b=1;b<=2;b++)names.Add("ABB_Secondary_"+m+"_Barrel_"+b);
   foreach(var name in names)if(Find(name)==null||Find(name+"_Muzzle")==null)return;
   foreach(var name in names){var go=Find(name);bool main=name.StartsWith("ABB_Main_");var r=new Recoil{Part=go.transform,Muzzle=Find(name+"_Muzzle").transform,Rest=go.transform.localPosition,Stroke=(main?.80f:.45f)*S,Duration=main?.75f:.55f};int id=go.GetInstanceID();Runtime.Guns.Add(id,r);gunIds.Add(id);recoil.Add(r);}
   bound=true;
  }
  void ClearBows(){foreach(var go in bows)if(go!=null)UnityEngine.Object.Destroy(go);bows.Clear();sockets.Clear();targets.Clear();sources=null;native=null;}
  void BindBows() {
   var template=owner.VP._bowWave;if(template==null)return;
   var a=Find("ABB_OuterBow1");var b=Find("ABB_OuterBow2");if(a==null||b==null)return;
   ClearBows();native=template;sources=native.GetComponentsInChildren<ParticleSystem>(true);
   foreach(var socket in new[]{a.transform,b.transform}) {
    var go=UnityEngine.Object.Instantiate(native.gameObject);bows.Add(go);sockets.Add(socket);go.name="Albion outer bow wave";go.transform.SetParent(socket,false);go.transform.localPosition=Vector3.zero;go.transform.localRotation=Quaternion.identity;go.transform.localScale=native.transform.localScale*.56f;
    ParticleUtils.SetAutoDestroyAndCustomWorldSpace(go,false,null);
    var ps=go.GetComponentsInChildren<ParticleSystem>(true);targets.Add(ps);
    foreach(var p in ps){p.Stop(false,ParticleSystemStopBehavior.StopEmittingAndClear);var m=p.main;m.playOnAwake=false;p.Play(false);p.Pause(false);}
   }
  }
  internal void Tick() {
   if(failed||owner==null||lastFrame==Time.frameCount)return;lastFrame=Time.frameCount;
   try {
    if((!bound||native!=owner.VP._bowWave||bows.Count!=2)&&Time.unscaledTime>=nextBind&&attempts<30){nextBind=Time.unscaledTime+2;attempts++;if(!bound)BindGuns();if(native!=owner.VP._bowWave||bows.Count!=2)BindBows();}
    if(GameTime.IsPaused())return;
    float dt=Math.Max(0,GameTime.deltaTime);
    foreach(var r in recoil)r.Tick(dt);
    if(native==null||sources==null)return;
    for(int i=0;i<bows.Count;i++){
     if(bows[i]==null||sockets[i]==null)continue;var p=sockets[i].position;p.y=native.transform.position.y;bows[i].transform.position=p;
     for(int j=0;j<Math.Min(sources.Length,targets[i].Length);j++){
      var src=sources[j];var dst=targets[i][j];if(src==null||dst==null)continue;
      var em=dst.emission;var se=src.emission;em.enabled=se.enabled&&src.isPlaying&&!owner.IsDestroyed;em.rateOverTime=se.rateOverTime;em.rateOverDistance=se.rateOverDistance;var dm=dst.main;var sm=src.main;dm.startColor=sm.startColor;dm.startSpeed=sm.startSpeed;dst.Simulate(dt,false,false,false);
     }
    }
   }catch(Exception e){failed=true;Cleanup();UnityEngine.Debug.LogError("[Project Albion] Pendragon visual controller disabled safely: "+e);}
  }
  void Cleanup(){foreach(int id in gunIds)Runtime.Guns.Remove(id);gunIds.Clear();foreach(var r in recoil){r.Active=false;r.Apply();}recoil.Clear();ClearBows();}
  void OnDestroy(){Cleanup();}
 }
}
