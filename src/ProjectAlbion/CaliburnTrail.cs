using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using SeaPower;
using UnityEngine;

namespace ProjectAlbion.Workshop {
 // Keep the game's emitter movement, timing, smoke and sound. Only recolour
 // live motor effects selected by the Albion nozzle table. Never edit a prefab.
 internal sealed class CaliburnTrail {
  internal static bool Fire(string label, bool warm, bool additive) {
   string n=label.ToLowerInvariant();
   if(n.Contains("smoke")||n.Contains("vapour")||n.Contains("vapor")||
      n.Contains("condens")||n.Contains("steam")||n.Contains("dust")||
      n.Contains("shockwave")||n.Contains("distort")||n.Contains("haze"))return false;
   return warm||additive||n.Contains("flame")||n.Contains("fire")||n.Contains("hot")||
      n.Contains("spark")||n.Contains("glow")||n.Contains("flare")||n.Contains("burn")||n.Contains("plume");
  }
  static FieldInfo effects,instance;
  static Material soft,strip;
  readonly WeaponBase owner;
  readonly List<TrailLease> bound=new List<TrailLease>(3);
  Array slots;
  bool failed;
  internal CaliburnTrail(WeaponBase m){owner=m;}
  internal bool HasMotor {
   get {foreach(var lease in bound)if(lease!=null&&lease.Emitting)return true;return false;}
  }
  void Bind(GameObject go){
   if(go==null||!go.activeInHierarchy||!go.transform.IsChildOf(owner.transform))return;
   foreach(var active in bound)if(active!=null&&active.gameObject==go)return;
   var lease=go.GetComponent<TrailLease>();
   if(lease==null)lease=go.AddComponent<TrailLease>();
   lease.Restore();lease.owner=this;bound.Add(lease);
   lease.Apply();
  }
  internal void Refresh(){
   if(failed)return;
   try{
    if(owner==null||owner.IsDestroyed||!owner.isLaunched()){Release();return;}
    for(int i=bound.Count-1;i>=0;i--){
     var lease=bound[i];
     if(lease==null)bound.RemoveAt(i);
     else if(!lease.transform.IsChildOf(owner.transform))lease.Restore();
    }
    // ASROC has no Missile._flightEffects. Never bind its splash or water trail.
    if(owner is ASROC){
     Bind(owner._boosterEffect);Bind(owner._inFlightEffect);return;
    }
    if(effects==null){
     effects=AccessTools.Field(typeof(Missile),"_flightEffects");
     instance=AccessTools.Field(effects.FieldType.GetElementType(),"instance");
    }
    slots=effects.GetValue(owner) as Array;
    if(slots==null)return;
    for(int i=0;i<slots.Length;i++){
     var slot=slots.GetValue(i);
     if(slot==null)continue;
     Bind(instance.GetValue(slot) as GameObject);
    }
   }catch(Exception e){failed=true;Release();UnityEngine.Debug.LogError("[Project Albion] Albion trail left native. "+e);}
  }
  internal void Forget(TrailLease lease){bound.Remove(lease);}
  internal void Release(){
   while(bound.Count>0){
    int i=bound.Count-1;var b=bound[i];bound.RemoveAt(i);
    if(b!=null && b.owner==this)b.Restore();
   }
   slots=null;
  }
  internal static Material Neutral(bool ribbon){
   Material result=ribbon?strip:soft;
   if(result!=null)return result;
   var shader=Shader.Find("Legacy Shaders/Particles/Additive");
   if(shader==null||!shader.isSupported)throw new InvalidOperationException("No additive material for motor trail");
   // Hot sprites can contain orange in the texture itself. Supply a neutral
   // white falloff for the additive pass so the new vertex colours survive.
   const int n=64;
   var tex=new Texture2D(n,n,TextureFormat.RGBA32,false);
   tex.wrapMode=TextureWrapMode.Clamp;
   for(int y=0;y<n;y++)for(int x=0;x<n;x++){
    float u=(x+.5f)*2/n-1,v=(y+.5f)*2/n-1;
    float a=Mathf.Clamp01(1-v*v-(ribbon?0:u*u));
    tex.SetPixel(x,y,new Color(1,1,1,a*a));
   }
   tex.Apply(false,true);
   result=new Material(shader);result.name="Albion Caliburn "+(ribbon?"ribbon":"motor");
   result.mainTexture=tex;
   result.SetColor("_TintColor",new Color(.45f,.5f,.5f,ribbon?.40f:.30f));
   if(ribbon)strip=result;else soft=result;
   return result;
  }
  internal static void Cleanup(){
   foreach(var m in new[]{strip,soft})if(m!=null){UnityEngine.Object.Destroy(m.mainTexture);UnityEngine.Object.Destroy(m);}
   strip=null;soft=null;
  }
 }

 // Native effects are pooled. Undo per-instance edits before reuse, including
 // when an emitter is retired before the missile itself is destroyed.
 internal sealed class TrailLease : MonoBehaviour {
  internal CaliburnTrail owner;
  readonly List<Action> undo=new List<Action>();
  readonly List<ParticleSystem> motors=new List<ParticleSystem>();
  readonly List<TrailRenderer> ribbons=new List<TrailRenderer>();
  internal bool Emitting {
   get {
    foreach(var ps in motors)if(ps!=null&&ps.gameObject.activeInHierarchy&&ps.isEmitting)return true;
    foreach(var r in ribbons)if(r!=null&&r.enabled&&r.gameObject.activeInHierarchy&&r.emitting)return true;
    return false;
   }
  }
  internal static Gradient TailGradient(){return Ramp(default(ParticleSystem.MinMaxGradient),false);}
  static bool Warm(Color c){return c.r>.18f && c.r>c.b*1.35f && c.r>c.g*1.04f;}
  static bool Warm(ParticleSystem.MinMaxGradient g){
   for(int j=0;j<=4;j++)if(Warm(g.Evaluate(j*.25f,.5f)))return true;
   return false;
  }
  static Gradient Ramp(ParticleSystem.MinMaxGradient source,bool hasCurve){
   var a=new GradientAlphaKey[8];
   for(int i=0;i<a.Length;i++){
    float t=i/7f;
    float alpha=hasCurve?source.Evaluate(t,.5f).a:1;
    a[i]=new GradientAlphaKey(alpha*(1-t*t),t);
   }
   var g=new Gradient();
   g.SetKeys(new[]{
     new GradientColorKey(new Color(.68f,1f,1f),0),
     new GradientColorKey(new Color(.025f,.86f,1f),.18f),
     new GradientColorKey(new Color(.09f,.53f,1f),.5f),
     new GradientColorKey(new Color(.48f,.21f,.96f),.84f),
     new GradientColorKey(new Color(.41f,.18f,.73f),1)
   },a);
   return g;
  }
  static void RestoreParticle(ParticleSystem ps,ParticleSystem.MinMaxGradient start,
    bool active,ParticleSystem.MinMaxGradient curve,bool speedEnabled){
   if(ps==null)return;
   var main=ps.main;main.startColor=start;
   var life=ps.colorOverLifetime;life.color=curve;life.enabled=active;
   var speed=ps.colorBySpeed;speed.enabled=speedEnabled;
  }
  internal void Apply(){
   foreach(var r in GetComponentsInChildren<Renderer>(true)){
    var mat=r.sharedMaterial;if(mat==null)continue;
    var ribbon=r as TrailRenderer;
    var ps=r as ParticleSystemRenderer;
    if(ribbon==null && ps==null)continue;
    string name=r.name+" "+mat.name;
    bool add=(mat.shader!=null&&mat.shader.name.ToLowerInvariant().Contains("additive"))||
        (mat.HasProperty("_DstBlend")&&Mathf.RoundToInt(mat.GetFloat("_DstBlend"))==1);
    bool warm=(mat.HasProperty("_Color")&&Warm(mat.GetColor("_Color")))||
        (mat.HasProperty("_TintColor")&&Warm(mat.GetColor("_TintColor")));
    if(ps!=null){
     ParticleSystem system=ps.GetComponent<ParticleSystem>();if(system==null)continue;
     var main=system.main;var start=main.startColor;var life=system.colorOverLifetime;
     var original=life.color;bool enabledBefore=life.enabled;
     var speed=system.colorBySpeed;bool speedBefore=speed.enabled;
     warm=warm||Warm(start)||(enabledBefore&&Warm(original))||(speedBefore&&Warm(speed.color));
     if(!CaliburnTrail.Fire(name,warm,add)){continue;}
     var neutral=CaliburnTrail.Neutral(false);
     motors.Add(system);
     undo.Add(()=>{if(r!=null)r.sharedMaterial=mat;RestoreParticle(system,start,enabledBefore,original,speedBefore);});
     main.startColor=new Color(1,1,1,start.Evaluate(0,.5f).a);
     speed.enabled=false;life.enabled=true;life.color=Ramp(original,enabledBefore);
     r.sharedMaterial=neutral;
     var trails=system.trails;
     if(trails.enabled&&ps.trailMaterial!=null){
      var previous=ps.trailMaterial;
      var age=trails.colorOverLifetime;
      var along=trails.colorOverTrail;
      bool inherit=trails.inheritParticleColor;
      undo.Add(()=>{
       if(ps!=null)ps.trailMaterial=previous;
       if(system==null)return;
       var saved=system.trails;
       saved.colorOverLifetime=age;saved.colorOverTrail=along;saved.inheritParticleColor=inherit;
      });
      ps.trailMaterial=CaliburnTrail.Neutral(true);
      trails.inheritParticleColor=false;
      trails.colorOverLifetime=Color.white;
      trails.colorOverTrail=Ramp(along,true);
     }
    }else{
     if(!CaliburnTrail.Fire(name,true,add)){continue;}
     var gradient=ribbon.colorGradient;
     ribbons.Add(ribbon);
     undo.Add(()=>{if(ribbon!=null){ribbon.sharedMaterial=mat;ribbon.colorGradient=gradient;}});
     ribbon.sharedMaterial=CaliburnTrail.Neutral(true);
     ribbon.colorGradient=Ramp(new ParticleSystem.MinMaxGradient(gradient),true);
    }
   }
   foreach(var lamp in GetComponentsInChildren<Light>(true)){
    Color was=lamp.color;if(!Warm(was))continue;
    undo.Add(()=>{if(lamp!=null)lamp.color=was;});lamp.color=new Color(.12f,.81f,1);
   }
  }
  internal void Restore(){
   if(owner!=null){owner.Forget(this);owner=null;}
   for(int i=undo.Count-1;i>=0;i--)try{undo[i]();}catch(Exception e){UnityEngine.Debug.LogError("[Project Albion] Caliburn restore "+e.Message);}
   undo.Clear();motors.Clear();ribbons.Clear();
  }
  void OnDisable(){Restore();}
  void OnDestroy(){Restore();}
 }
}
