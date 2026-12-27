using System;
using AnchorChain;
using HarmonyLib;
using SeaPower;
using UnityEngine;

[assembly:System.Reflection.AssemblyVersion("0.1.1.0")]
namespace Albion.MortarTrial {
 [ACPlugin("projectalbion.avalon.trial","Albion TM-01","0.1.1")]
 public sealed class Entry:IAnchorChainMod {
  static Harmony hooks;
  public void TriggerEntryPoint(){
   if(hooks!=null)return;

   hooks=new Harmony("projectalbion.avalon.trial");
   try {
    hooks.Patch(AccessTools.Method(typeof(Vessel),"OnUpdateEveryFrame"),postfix:new HarmonyMethod(typeof(Entry),"Observe"));
    hooks.Patch(AccessTools.Method(typeof(WeaponContainer),"LaunchFromMagazine"),prefix:new HarmonyMethod(typeof(Entry),"SelectCell"));
    hooks.Patch(AccessTools.Method(typeof(Torpedo),"Container_Launch"),prefix:new HarmonyMethod(typeof(Entry),"Leave"));
    hooks.Patch(AccessTools.Method(typeof(WeaponSystemLauncher),"openHatches",new Type[]{typeof(int)}),prefix:new HarmonyMethod(typeof(Entry),"WaitForPose"));
   } catch(Exception e){ hooks.UnpatchSelf();UnityEngine.Debug.LogError("[Project Albion] " + e); }
  }
  static bool warned;
  internal static void Error(Exception e){if(!warned){warned=true;UnityEngine.Debug.LogError("[Project Albion] " + e);}}
  static Rig Find(Vessel v){
   if(v==null||v.VP==null||v.VP._objectsDictionary==null)return null;
   GameObject root;
   if(!v.VP._objectsDictionary.TryGetValue("TM01_Base",out root)||root==null)return null;
   var r=v.GetComponent<Rig>();
   if(!r)r=v.gameObject.AddComponent<Rig>();
   if(r.Owner!=v||r.Root!=root||!r.Ready)r.Bind(v,root);
   return r.Ready?r:null;
  }
  static void Observe(Vessel __instance){
   try {Find(__instance);}catch(Exception e){Error(e);}
  }
  static Rig Match(WeaponSystem w){
   if(w==null||!(w._baseObject is Vessel)||(w._sectionName!="WeaponSystem12"&&w._sectionName!="WeaponSystem18"))return null;
   var r=Find(w._baseObject as Vessel);
   return r!=null&&r.W==w?r:null;
  }
  static void SelectCell(WeaponContainer __instance,string __0,ref float __5,bool __6){
   try{
    if(__6)return;
    var w=__instance._weaponSystem;
    var r=Match(w);
    if(r==null)return;
    int i=w._containers.IndexOf(__instance);
    if(i<0||i>1)return;
    r.Selected=i;
    // The native cell timer owns availability. Include the short physical transfer after recovery.
    __5=304f;
   }catch(Exception e){Error(e);}
  }
  // Native OnUpdate retries openHatches before it consumes a shot or increments the salvo.
  static bool WaitForPose(WeaponSystemLauncher __instance,int __0,ref bool __result){
   try{
    var r=Match(__instance);
    if(r==null||__0<0||__0>1||r.Prepared(__0))return true;
    __result=false;
    return false;
   }catch(Exception e){Error(e);return true;}
  }
  static void Leave(Torpedo __instance,ObjectBase __0,Vector3 __1,WeaponSystem __3){
   try{
    var r=Match(__3);
    if(r!=null&&__instance!=null)r.Fire(__instance,__0,__1);
   }catch(Exception e){Error(e);}
  }
 }
 public sealed class Rig:MonoBehaviour {
  const float S=.01488094f;
  public Vessel Owner; public GameObject Root; public WeaponSystemLauncher W;
  public bool Ready; public int Selected=-1;
  Transform yaw,pitch;
  bool swift;
  double last,locked;
  float bearing,rate,elevation;
  int requested=-1,beam=1;
  double seen=-100;
  bool servicing;
  int next;
  sealed class Tube {
   public Transform Lid,Gate,Rear,Load;
   public Torpedo Shot;
   public double When=-1000,End=-1000;
   public bool Transfer;
   public Air Burst;
   public Vector3 LaunchOrigin,Forward;
   public float Cover;
  }
  Tube[] tubes=new Tube[2];
  Transform Part(string name){
   GameObject obj;
   return Owner.VP._objectsDictionary.TryGetValue("TM01_"+name,out obj)&&obj!=null?obj.transform:null;
  }
  public void Bind(Vessel v,GameObject root){
   Owner=v;Root=root;Ready=false;
   swift=v.getObjectIniName()=="acv_corvette";
   if(!swift&&v.getObjectIniName()!="ald_destroyer")return;
   var ws=v.VP._weaponSystems;
   if(ws==null)return;
   W=null;
   foreach(var w in ws)if(w!=null&&w._sectionName==(swift?"WeaponSystem12":"WeaponSystem18"))W=w as WeaponSystemLauncher;
   yaw=Part("Yaw");pitch=Part("Pitch");
   if(W==null||!yaw||!pitch||W._containers==null||W._containers.Count!=2){return;}
   for(int i=0;i<2;i++){
    var side=i==0?"A":"B";
    var t=new Tube{Lid=Part("Lid"+side),Gate=Part("Gate"+side),Rear=Part("Rear"+side),Load=Part("Load"+side)};
    if(!t.Lid||!t.Rear||!t.Gate||!t.Load){return;}
    tubes[i]=t;
   }
   Ready=true;last=GameTime.missionElapsedTime;locked=-1;Selected=-1;next=0;
   bearing=swift?0:90;rate=0;beam=1;requested=-1;seen=-100;servicing=false;
   Pose(bearing,Motion.ReadyAngle);
   for(int i=0;i<2;i++){Move(i,0,0,0);tubes[i].Load.gameObject.SetActive(false);}
  }
  float Direction(ObjectBase target,Vector3 pos){
   Vector3 world=target!=null?target.transform.position:pos;
   var local=Root.transform.InverseTransformDirection(world-Root.transform.position);
   float a=Mathf.Atan2(local.x,local.z)*Mathf.Rad2Deg;
   if(swift)return Mathf.Clamp(a,-32f,32f);
   if(Mathf.Abs(local.x)>.035f*Mathf.Abs(local.z))beam=local.x<0?-1:1;
   return beam*Mathf.Clamp(Mathf.Abs(a),75f,105f);
  }
  void Pose(float a,float elevation){
   this.elevation=elevation;
   yaw.localRotation=Quaternion.Euler(0,a,0);
   pitch.localRotation=Quaternion.Euler(-elevation,0,0);
  }
  public bool Prepared(int i){
   if(!isActiveAndEnabled||!Owner||!Root||!pitch||!yaw||W.IsDestroyed)return true;
   double now=GameTime.missionElapsedTime;
   requested=i;seen=now;
   float goal=Direction(W._targetObject,W._targetPosition);
   return !servicing&&now>=locked&&Math.Abs(bearing-goal)<1.4f&&Math.Abs(rate)<8
    &&tubes[i].Cover>=.999f&&Math.Abs(elevation-Motion.ReadyAngle)<.1f;
  }
  void Move(int i,float front,float back,float gate){
   var t=tubes[i];float sign=i==0?1:-1;
   t.Lid.localRotation=Quaternion.Euler(0,119*sign*front,0);
   t.Rear.localPosition=Vector3.right*(S*.642f*sign*back);
   t.Gate.localPosition=new Vector3(.648f*sign*gate,0,-.07f*gate)*S;
  }
  double End(int i){
   var c=W._containers[i];
   return c._cellReloadEnd!=null&&c._cellReloadEnd.Count>0?c._cellReloadEnd[0]:0;
  }
  public void Fire(Torpedo shot,ObjectBase target,Vector3 pos){
   double now=GameTime.missionElapsedTime;
   int i=Selected;
   if(i<0||i>1)i=End(next)>now?1-next:next;
   next=1-i;
   Selected=-1;requested=-1;seen=-100;
   var t=tubes[i];
   // Use the settled transform. No last-frame heading change on release.
   rate=0;
   var origin=pitch.TransformPoint(new Vector3(i==0?.366f:-.366f,0,-.82f)*S);
   shot.transform.SetPositionAndRotation(origin,pitch.rotation);
   t.Shot=shot;t.LaunchOrigin=origin;t.Forward=pitch.forward;
   t.When=now;t.End=now+304;locked=now+.85;
   t.Transfer=W.getMagazineAmmoCount("alb_torpedo_t1")>2;
  }
  void LateUpdate(){
   if(!Ready||!Owner||!Root||!pitch||!yaw)return;
   try{Tick();}catch(Exception e){Ready=false;Entry.Error(e);}
  }
  void Tick(){
   bool visible=!Owner.IsDestroyed&&!Owner._destroyedInSave;
   if(Root.activeSelf!=visible)Root.SetActive(visible);
   if(!visible||W.IsDestroyed)return;
   double now=GameTime.missionElapsedTime;
   float dt=(float)Math.Max(0,now-last);last=now;
   bool reloading=false;float lower=0;
   for(int i=0;i<2;i++){
    var t=tubes[i];double end=End(i);
    if(end>now&&Math.Abs(t.End-end)>.05){
     t.End=end;t.Transfer=W.getMagazineAmmoCount("alb_torpedo_t1")>0;
    }
    if(t.Transfer&&now>=t.End-9&&now<t.End){
     reloading=true;
     lower=Mathf.Max(lower,Motion.Lower((float)(now-t.End+4)));
    }
   }
   servicing=reloading;
   bool pending=requested>=0&&(now-seen<.4||W._executingEngageTask);
   if(!pending)requested=-1;
   bool active=W._executingEngageTask||pending;
   if(now>locked){
    float a=reloading?0:active?Direction(W._targetObject,W._targetPosition):swift?0:beam*90;
    Motion.Turn(ref bearing,ref rate,a,dt);
    if(swift&&Math.Abs(bearing)>32){bearing=Mathf.Sign(bearing)*32;rate=0;}
    Pose(bearing,Mathf.Lerp(Motion.ReadyAngle,Motion.LoadAngle,lower));
   }
   for(int i=0;i<2;i++){
    var t=tubes[i];float age=(float)(now-t.When);
    if(t.Shot!=null&&age>=0){
     if(Vector3.Dot(t.Shot.transform.position-t.LaunchOrigin,t.Forward)>2.7f*S){
      if(age<1.2){
       if(t.Burst==null)t.Burst=new Air(pitch,i);
       t.Burst.Start(now);
      }
      t.Shot=null;
     }else if(age>1.2)t.Shot=null;
    }
    if(t.Burst!=null)t.Burst.Step(now);
    float x=(float)(now-t.End+4);
    bool load=t.Transfer&&x>=0&&x<4;
    if(t.Transfer&&x>=4){t.Transfer=false;}
    float opened=load?Motion.Gate(x):0;
    bool show=load&&x>.86f&&x<2.5f;
    if(t.Load.gameObject.activeSelf!=show)t.Load.gameObject.SetActive(show);
    if(show){
     float d=Mathf.Lerp(-4.38f,-.865f,Motion.Travel(x));
     t.Load.localPosition=S*(Vector3.up*1.402f+Quaternion.Euler(-15,0,0)*new Vector3(i==0?.366f:-.366f,0,d));
    }
    bool want=age>=0&&age<.72f||(!reloading&&pending&&requested==i);
    t.Cover=Mathf.MoveTowards(t.Cover,want?1:0,dt/(want?.98f:1.08f));
    Move(i,Motion.Ease(t.Cover),opened,opened);
   }
  }
 }
}
