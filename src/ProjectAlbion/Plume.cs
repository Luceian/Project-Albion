using System;
using System.Collections.Generic;
using UnityEngine;
using SeaPower;
using HarmonyLib;
namespace ProjectAlbion.Workshop {
 internal sealed class FleetPlume : MonoBehaviour {
  internal class Spec {
   internal readonly Vector3 anchor; internal readonly float length, radius;
   internal Spec(float x,float y,float z,float l,float r){anchor=new Vector3(x,y,z);length=l*.01488094f;radius=r*.01488094f;}
  }
  static readonly Dictionary<string,Spec> data = new Dictionary<string,Spec>(StringComparer.OrdinalIgnoreCase) {
   {"alb_dart_d1|Launch",new Spec(0.000000000f,0.000000000f,0.000000000f,0.554400000f,0.059840000f)},
   {"alb_dart_d1|Flight",new Spec(0.000000000f,0.000000000f,0.000000000f,0.369600000f,0.059840000f)},
   {"alb_tidebreaker_as1|Launch",new Spec(0.000000000f,0.000000000f,0.000000000f,1.905500000f,0.175100000f)},
   {"alb_tidebreaker_as1|Flight",new Spec(0.000000000f,0.000000000f,0.000000000f,0.679800000f,0.175100000f)},
   {"alb_harpoon_hp01|Launch",new Spec(0.000000000f,0.000000000f,0.000000000f,1.221000000f,0.112200000f)},
   {"alb_harpoon_hp01|Flight",new Spec(0.000000000f,0.000000000f,0.006398800f,0.387500000f,0.097580000f)},
   {"alb_deepguard_asw1|Launch",new Spec(0.000000000f,0.000000000f,0.000000000f,0.756000000f,0.081600000f)},
   {"alb_deepguard_asw1|Flight",new Spec(0.000000000f,0.000000000f,0.000000000f,0.436800000f,0.081600000f)},
   {"alb_af1l|Launch",new Spec(0.000000000f,0.000000000f,0.000000000f,2.349500000f,0.215900000f)},
   {"alb_af1l|Flight",new Spec(0.000000000f,0.000000000f,0.005952380f,1.725500000f,0.202300000f)},
   {"alb_af1m|Launch",new Spec(0.000000000f,0.000000000f,0.000000000f,1.609500000f,0.147900000f)},
   {"alb_af1m|Flight",new Spec(0.000000000f,0.000000000f,0.000000000f,1.283200000f,0.147900000f)},
   {"alb_af1s|Launch",new Spec(0.000000000f,0.000000000f,0.000000000f,1.073000000f,0.098600000f)},
   {"alb_af1s|Flight",new Spec(0.000000000f,0.000000000f,0.000000000f,0.826500000f,0.098600000f)},
   {"act_arbalest_hm1|Launch",new Spec(0.000000000f,0.000000000f,0.000000000f,3.663000000f,0.310000000f)},
   {"act_arbalest_hm1|Flight",new Spec(0.000000000f,0.000000000f,0.041517820f,1.663700000f,0.241740000f)},
   {"alb_elfshot_air|Flight",new Spec(0.000000000f,0.000000000f,-0.003154760f,0.100100000f,0.014416000f)},
   {"alb_mordred|Flight",new Spec(0.000000000f,-0.000303570f,-0.013043140f,0.447000000f,0.059602000f)},
   {"ara_bors|Launch",new Spec(0.000000000f,0.000000000f,-0.047470200f,2.364300000f,0.217260000f)},
   {"ara_bors|Flight",new Spec(0.000000000f,0.000000000f,-0.047470200f,0.817900000f,0.217260000f)},
   {"ara_uther|Launch",new Spec(0.000000000f,0.000000000f,-0.050446390f,2.512300000f,0.230860000f)},
   {"ara_uther|Flight",new Spec(0.000000000f,0.000000000f,-0.050446390f,0.875900000f,0.230860000f)},
  };
  static Mesh shell;
  static Material[] mats;
  static bool failed;
  WeaponBase owner;
  CaliburnTrail trail;
  LineRenderer tail;
  Transform[] flames;
  Transform stage;
  string key;
  float phase;
  static void Patch(Harmony h,Type t){
   h.Patch(AccessTools.Method(t,"OnUpdateEveryFrame"),postfix:new HarmonyMethod(typeof(FleetPlume),"Tick"));
  }
  internal static void Install(Harmony h){

   try{Patch(h,typeof(Missile));Patch(h,typeof(ASROC));}
   catch(Exception e){UnityEngine.Debug.LogError("[Project Albion] Plume binding skipped "+e);}
  }
  static void Tick(WeaponBase __instance){
   try {
    if(failed||__instance==null||__instance.IsDestroyed||!__instance.isLaunched()||__instance._weaponInstance==null)return;
    var p=__instance.GetComponent<FleetPlume>();
    if(p!=null&&p.owner!=null)return;
    string id=System.IO.Path.GetFileNameWithoutExtension(__instance.getObjectIniName());
    if(string.IsNullOrEmpty(id)||!data.ContainsKey(id+"|Flight"))return;
    id=id.ToLowerInvariant();
    if((__instance is ASROC)!=(id=="alb_deepguard_asw1"))return;
    if(p==null)p=__instance.gameObject.AddComponent<FleetPlume>();
    p.owner=__instance;p.key=id;p.phase=Time.unscaledTime;
    p.trail=new CaliburnTrail(__instance);
   }catch(Exception e){failed=true;UnityEngine.Debug.LogError("[Project Albion] Plume binding stopped "+e);}
  }
  static void Prepare(){
   var shader=Shader.Find("Legacy Shaders/Particles/Additive");
   if(shader==null||!shader.isSupported)shader=Shader.Find("Legacy Shaders/Particles/Alpha Blended");
   if(shader==null||!shader.isSupported)shader=Shader.Find("Unlit/Transparent");
   if(shader==null||!shader.isSupported)throw new Exception("No compatible transparent shader");
   var mesh=new Mesh();mesh.name="Albion | axial plume";
   var vv=new List<Vector3>();var tt=new List<int>();var uv=new List<Vector2>();var col=new List<Color>();
   float[] radii={.58f,.88f,1,.85f,.57f,.43f,.22f,.001f};
   float[] z={0,.035f,.12f,.24f,.44f,.56f,.79f,1};
   for(int i=0;i<z.Length;i++)for(int j=0;j<16;j++){
    float a=j*Mathf.PI/8;
    vv.Add(new Vector3(radii[i]*Mathf.Cos(a),radii[i]*Mathf.Sin(a),-z[i]));
    uv.Add(new Vector2(.5f,z[i]));col.Add(Color.white);
    if(i>0){
     int x=i*16+j,y=i*16+(j+1)%16;
     tt.AddRange(new int[]{x-16,x,y,y,y-16,x-16});
    }
   }
   mesh.SetVertices(vv);mesh.SetUVs(0,uv);mesh.SetColors(col);mesh.SetTriangles(tt,0);mesh.RecalculateBounds();shell=mesh;
   Color[] shades={new Color(.57f,.22f,1,.18f),new Color(.03f,.93f,1,.53f),new Color(.9f,1,1,.98f)};
   mats=new Material[3];
   for(int i=0;i<3;i++){
    var tex=new Texture2D(1,64,TextureFormat.RGBA32,false);tex.wrapMode=TextureWrapMode.Clamp;
    for(int j=0;j<64;j++){var c=shades[i];float t=j/63f;c.a*=(1-t)*(.88f+.12f*Mathf.Cos(32*t));tex.SetPixel(0,j,c);}
    tex.Apply(false,true);var mat=new Material(shader);mat.mainTexture=tex;
    if(mat.HasProperty("_TintColor"))mat.SetColor("_TintColor",new Color(.5f,.5f,.5f,.5f));
    mats[i]=mat;
   }
  }
  // A smoke-only motor or a round without a booster has no hot emitter to tint.
  // Keep its short luminous tail in nozzle space through pauses and origin shifts.
  void ShowTail(Spec spec,int layer,string pose){
   if(tail==null){
    var g=new GameObject("Albion motor trail");
    g.transform.SetParent(transform,false);
    tail=g.AddComponent<LineRenderer>();
    tail.useWorldSpace=false;tail.positionCount=9;
    tail.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
    tail.receiveShadows=false;tail.textureMode=LineTextureMode.Stretch;
    tail.sharedMaterial=CaliburnTrail.Neutral(true);
    tail.colorGradient=TrailLease.TailGradient();
    tail.widthCurve=AnimationCurve.Linear(0,1,1,.06f);
   }
   if(!tail.enabled||tail.gameObject.layer!=layer||tailPose!=pose){
    tailPose=pose;tail.gameObject.layer=layer;tail.enabled=true;
    tail.widthMultiplier=spec.radius*2.4f;
    for(int i=0;i<9;i++)tail.SetPosition(i,spec.anchor-Vector3.forward*(spec.length*(.25f+i*.55f)));
   }
  }
  string tailPose;
  void HideFlames(){if(flames!=null)foreach(var f in flames)if(f!=null&&f.gameObject.activeSelf)f.gameObject.SetActive(false);}
  void Hide(){HideFlames();if(tail!=null)tail.enabled=false;}
  void OnDisable(){Hide();if(trail!=null)trail.Release();owner=null;stage=null;trail=null;tailPose=null;}
  void OnDestroy(){if(trail!=null)trail.Release();if(tail!=null)Destroy(tail.gameObject);if(flames!=null)foreach(var f in flames)if(f!=null)Destroy(f.gameObject);}
  internal static void Cleanup(){
   CaliburnTrail.Cleanup();
   if(shell!=null)Destroy(shell);
   if(mats!=null)foreach(var m in mats)if(m!=null){Destroy(m.mainTexture);Destroy(m);}
   mats=null;shell=null;
  }
  internal static bool MotorStage(bool asroc,WeaponBase.FlightStage stage){
   if(asroc)return stage==WeaponBase.FlightStage.Launch||stage==WeaponBase.FlightStage.ASROCFlight;
   return stage!=WeaponBase.FlightStage.Debris&&stage!=WeaponBase.FlightStage.Terminated&&
          stage!=WeaponBase.FlightStage.SelfDestruct&&stage!=WeaponBase.FlightStage.DropFromAircraft;
  }
  internal static bool MotorPower(string key,double age,bool nativePower){
   if(age<0)return false;
   // Neither Wyvern missile has a native booster. Use the configured burn windows.
   if(key=="alb_mordred")return age<9.5;
   if(key=="alb_elfshot_air")return age<6;
   return nativePower;
  }
  void LateUpdate(){
   try{
    if(failed||owner==null||owner.IsDestroyed||!owner.isLaunched()||owner._weaponInstance==null||owner.transform.position.y<0){Hide();if(trail!=null)trail.Release();return;}
    var w=owner._weaponInstance;
    if((w._mainMeshCanister!=null&&w._mainMeshCanister.activeInHierarchy)||
       !MotorStage(owner is ASROC,owner.getFlightStage())){
     Hide();trail.Release();return;
    }
    trail.Refresh();
    var launch=w._mainMeshForLaunch;
    bool initial=launch!=null&&launch.activeInHierarchy;
    GameObject go=initial?launch:w._mainMesh;
    bool ar=key=="act_arbalest_hm1";
    if(ar && stage==null)foreach(var f in owner.GetComponentsInChildren<MeshFilter>(true)){
     if(f.sharedMesh!=null&&f.sharedMesh.name.StartsWith("act_arbalest_stage2")){stage=f.transform;break;}
    }
    bool second=ar&&stage!=null&&stage.localScale.x>.1f&&stage.gameObject.activeInHierarchy;
    if(second)go=stage.gameObject;
    var missile=owner as Missile;
    double age=GameTime.missionElapsedTime-owner._launchTime;
    bool powered=MotorPower(key,age,missile==null||missile.IsMotorBurning);
    if(go==null||!go.activeInHierarchy||!powered||(ar&&initial&&!second)){Hide();return;}
    var render=go.GetComponentInChildren<MeshRenderer>();
    if(render==null||!render.enabled||render.forceRenderingOff){Hide();return;}
    string pose=key+((ar?!second:initial)?"|Launch":"|Flight");Spec spec;
    if(!data.TryGetValue(pose,out spec))spec=data[key+"|Flight"];
    if(trail.HasMotor){if(tail!=null)tail.enabled=false;}
    else ShowTail(spec,go.layer,pose);
    var cam=Camera.main;
    if(cam!=null&&(cam.transform.position-transform.position).sqrMagnitude>1600f){HideFlames();return;}
    if(shell==null)Prepare();
    if(flames==null)flames=new Transform[3];
    float t=(float)(GameTime.missionElapsedTime-owner._launchTime)+phase;
    for(int i=0;i<3;i++){
     if(flames[i]==null){
      var g=new GameObject("Albion plume "+i);g.layer=go.layer;g.transform.SetParent(transform,false);
      g.AddComponent<MeshFilter>().sharedMesh=shell;var r=g.AddComponent<MeshRenderer>();r.sharedMaterial=mats[i];r.receiveShadows=false;r.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
      flames[i]=g.transform;
     }
     float a=t*29+i*1.9f;float rr=spec.radius*(i==0?1.35f:i==1?.93f:.54f)*(1+.036f*Mathf.Sin(a));
     var tr=flames[i];tr.localPosition=spec.anchor;tr.localRotation=Quaternion.Euler(.68f*Mathf.Sin(a),.47f*Mathf.Cos(a*1.27f),0);
     tr.localScale=new Vector3(rr,rr,spec.length*(i==0?1:i==1?.85f:.61f)*(1+.06f*Mathf.Sin(a)+.035f*Mathf.Sin(2.2f*a)));
     if(!tr.gameObject.activeSelf)tr.gameObject.SetActive(true);
    }
   }catch(Exception e){Hide();enabled=false;UnityEngine.Debug.LogError("[Project Albion] Plume skipped "+e);}
  }
 }
}
