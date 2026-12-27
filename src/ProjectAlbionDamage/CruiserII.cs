using System;
using System.Collections.Generic;
using SeaPower;
using UnityEngine;
namespace AlbionFleetDamage.CruiserII {
 internal sealed class Room {
  internal readonly SpawnAudit SpawnCheck=new SpawnAudit();
  internal readonly string Key,Name;internal readonly bool Port;internal readonly float X;
  internal readonly GameObject[] Groups=new GameObject[4];internal FloodingCompartment Native;
  internal float Worst=float.NaN;internal int State=-1,Index=-1;
  internal readonly int Expected;
  internal readonly List<GameObject>[] Children={new List<GameObject>(),new List<GameObject>(),new List<GameObject>(),new List<GameObject>()};
  internal bool Visual;
  internal int EnabledStage=-1;
  internal string PartIssue="";
  internal Room(string key,string name,bool port,float x,int expected){Expected=expected;Key=key;Name=name;Port=port;X=x;}
 }
 public sealed class Controller:MonoBehaviour {
  internal Vessel Owner;
  internal readonly Room[] Rooms={new Room("A","Electrical workshop",true,-4.5f,3),new Room("B","Pump room",false,-37.5f,4),new Room("C","Bridge",false,16.0f,3),new Room("D","Port hangar",true,-56.5f,4),new Room("E","Damage control stores",false,42.5f,2),new Room("F","Radio workshop",true,25.3f,2)};
  internal static readonly string[] RoomParts=new string[]{"ACQ_A_State0_174","ACQ_A_State1_175","ACQ_A_State2_176","ACQ_A_State2_177","ACQ_A_State3_178","ACQ_A_State3_179","ACQ_B_State0_180","ACQ_B_State1_181","ACQ_B_State2_182","ACQ_B_State2_183","ACQ_B_State3_184","ACQ_B_State3_185","ACQ_C_State0_186","ACQ_C_State0_187","ACQ_C_State1_188","ACQ_C_State1_189","ACQ_C_State2_190","ACQ_C_State2_191","ACQ_C_State3_192","ACQ_C_State3_193","ACQ_D_State0_194","ACQ_D_State0_195","ACQ_D_State1_196","ACQ_D_State1_197","ACQ_D_State2_198","ACQ_D_State2_199","ACQ_D_State3_200","ACQ_D_State3_201","ACQ_E_State0_202","ACQ_E_State1_203","ACQ_E_State2_204","ACQ_E_State2_205","ACQ_E_State3_206","ACQ_E_State3_207","ACQ_F_State0_208","ACQ_F_State1_209","ACQ_F_State2_210","ACQ_F_State2_211","ACQ_F_State3_212","ACQ_F_State3_213"};
  float nextBind,nextSample;
  bool complete;
  string lastError;
  internal void Bind(Vessel v){Owner=v;}
  GameObject Find(string key,ref Dictionary<string,GameObject> hierarchy){
   GameObject obj;
   if(Owner.VP!=null && Owner.VP._objectsDictionary!=null && Owner.VP._objectsDictionary.TryGetValue(key,out obj) && obj!=null)return obj;
   if(hierarchy==null){
    hierarchy=new Dictionary<string,GameObject>(StringComparer.OrdinalIgnoreCase);
    foreach(var t in Owner.gameObject.GetComponentsInChildren<Transform>(true)){
     if(t==null||!t.name.StartsWith("ACQ_",StringComparison.OrdinalIgnoreCase))continue;
     if(hierarchy.ContainsKey(t.name))hierarchy[t.name]=null;
     else hierarchy.Add(t.name,t.gameObject);
    }
   }
   return hierarchy.TryGetValue(key,out obj)?obj:null;
  }
  void BindParts(Room r,ref Dictionary<string,GameObject> hierarchy){
   string detail="";
   r.Visual=true;r.EnabledStage=-1;
   for(int i=0;i<4;i++){
    string name="ACQ_"+r.Key+"_State"+i;
    r.Groups[i]=Find(name,ref hierarchy);
    var children=r.Children[i];children.Clear();
    foreach(string part in RoomParts){
     if(!part.StartsWith(name+"_",StringComparison.Ordinal))continue;
     var obj=Find(part,ref hierarchy);
     if(obj!=null)children.Add(obj);
     else detail+=" missing "+part;
    }
    if(r.Groups[i]==null)detail+=" no parent "+name;
    if(children.Count==0 && (r.Groups[i]==null||r.Groups[i].GetComponentsInChildren<Renderer>(true).Length==0)){
     r.Visual=false;detail+=" empty "+name;
    }
   }
   r.PartIssue=detail;
  }
  bool Current(Room r){
   var c=Owner.Compartments;
   if(c==null||r.Native==null||r.Index<1)return false;
   var a=r.Port?c._portCompartments:c._starboardCompartments;
   return a!=null && r.Index<=a.Length && a[r.Index-1]==r.Native && Rules.Finite(r.Native._maxIntegrity) && r.Native._maxIntegrity>0 && Rules.Finite(r.Native._currentIntegrity);
  }
  void Map(Room r){
   var c=Owner.Compartments;
   var a=c==null?null:(r.Port?c._portCompartments:c._starboardCompartments);
   r.Index=-1;r.Native=null;
   if(a!=null){
    int count=a.Length;
    // Conqueror's native five bow-to-stern slots. Derive from the full collider,
    // independent of bounds sampled from the small primary visual at startup.
    if(count==5)r.Index=r.Expected;
    else{
     float z=r.X*.01488094f;
     for(int i=0;i<count;i++){
      var p=a[i];
      if(p==null||p._maxPosition==p._minPosition)continue;
      if(z>=Math.Min(p._minPosition,p._maxPosition)&&z<=Math.Max(p._minPosition,p._maxPosition)){
       if(r.Index>0){r.Index=-1;break;}
       r.Index=i+1;
      }
     }
    }
    if(r.Index>0)r.Native=a[r.Index-1];
   }
  }
  void Resolve(){
   Dictionary<string,GameObject> hierarchy=null;
   complete=true;
   foreach(var r in Rooms){
    if(!r.Visual||r.PartIssue.Length!=0||r.Groups[0]==null)BindParts(r,ref hierarchy);
    if(!r.Visual||r.PartIssue.Length!=0)complete=false;
    Map(r);
   }
   foreach(var r in Rooms){
    if(r.Native==null)continue;
    foreach(var other in Rooms)if(other!=r&&other.Port==r.Port&&other.Index==r.Index){
     r.Native=null;break;
    }
   }
  }
  void LateUpdate(){
   if(Owner==null)return;
   try{
    float now=Time.unscaledTime;
    if(now>=nextSample){
     nextSample=now+.2f;
     bool resolve=!complete&&now>=nextBind;
     if(complete)foreach(var r in Rooms)if(!Current(r)){resolve=true;break;}
     if(resolve){nextBind=now+1;Resolve();}
     foreach(var r in Rooms){
      if(!Current(r)){
       complete=false;r.Worst=float.NaN;
       continue;
      }
      var p=r.Native;

      r.Worst=Rules.Worst(p._currentIntegrity,p._lowestIntegrity,p._maxIntegrity);
      if(!r.Visual){continue;}
      int stage=Owner.IsDestroyed?3:Rules.Stage(r.Worst);
      r.SpawnCheck.CheckRoom(stage,r.Groups,r.Children,Owner.IsDestroyed);
      if(stage!=r.State){
       r.State=stage;
      }
     }
    }
    foreach(var r in Rooms)Apply(r,Math.Max(0,r.State));
    lastError=null;
   }catch(Exception e){

    if(lastError!=e.Message){lastError=e.Message;UnityEngine.Debug.LogError("[Project Albion] " + Owner.DisplayNameFull+" "+e);}
   }
  }
  void Apply(Room r,int stage){
   if(stage!=r.EnabledStage){
    if(stage>0){
     if(r.Groups[stage]!=null)RoomVisibility.Enable(r.Groups[stage]);
     // Some loading paths put individual room meshes outside the group.
     foreach(var child in r.Children[stage])
      if(child!=null && (r.Groups[stage]==null || !child.transform.IsChildOf(r.Groups[stage].transform)))
       RoomVisibility.Enable(child);
    }
    r.EnabledStage=stage;
   }
   for(int i=0;i<4;i++){
    bool show=i==stage;var g=r.Groups[i];
    if(g!=null&&g.activeSelf!=show)g.SetActive(show);
    // Also handle models whose empty parent was omitted or flattened at load.
    foreach(var child in r.Children[i])if(child!=null&&child.activeSelf!=show)child.SetActive(show);
   }
  }
  void OnDestroy(){Owner=null;foreach(var r in Rooms)r.Native=null;}
 }
 internal sealed class WeaponVisual {
  internal string Name,System;internal string[] Original,Replacement,Sections;internal WeaponSystem Native;internal int LastVisual=-1;
  internal readonly List<Renderer> Before=new List<Renderer>(),After=new List<Renderer>();
  internal WeaponVisual(string n,string s,string[] a,string[] b,string[] sections){Name=n;System=s;Original=a;Replacement=b;Sections=sections;}
 }
 public sealed class WreckController:MonoBehaviour {
  internal Vessel Owner;internal bool Ready;internal string Status="Loading wreck and weapon parts";
  readonly List<Renderer> originals=new List<Renderer>(),wreck=new List<Renderer>(),replacements=new List<Renderer>();
  readonly Dictionary<Renderer,bool> initial=new Dictionary<Renderer,bool>();
  readonly List<Material> materials=new List<Material>();
  internal readonly WeaponVisual[] Weapons=MakeWeapons();
  bool failed;int tries;float retry;
  internal void Bind(Vessel v){Owner=v;TryBind();}
  GameObject Find(string n){GameObject o;return Owner!=null&&Owner.VP!=null&&Owner.VP._objectsDictionary!=null&&Owner.VP._objectsDictionary.TryGetValue(n,out o)?o:null;}
  Renderer[] Meshes(GameObject g){var a=new List<Renderer>();if(g!=null){a.AddRange(g.GetComponentsInChildren<MeshRenderer>(true));a.AddRange(g.GetComponentsInChildren<SkinnedMeshRenderer>(true));}return a.ToArray();}
  void Remember(Renderer r){if(!initial.ContainsKey(r))initial.Add(r,r.forceRenderingOff);}
  void HideGenerated(){foreach(var n in PartNames){var g=Find(n);foreach(var r in Meshes(g)){Remember(r);r.forceRenderingOff=true;}}}
  bool TryBind(){
   if(Owner==null||Owner.VP==null)return false;
   HideGenerated();
   foreach(var n in PartNames){var g=Find(n);if(g==null||Meshes(g).Length==0){Status="Waiting for "+n;return false;}}
   foreach(var w in Weapons)foreach(var n in w.Original)if(Find(n)==null){Status="Waiting for original "+n;return false;}
   MapSystems();
   var added=new HashSet<Renderer>();
   for(int i=0;i<PartNames.Length;i++)foreach(var r in Meshes(Find(PartNames[i]))){
    if(!added.Add(r))continue;replacements.Add(r);if(PartNames[i].StartsWith("ACQ_Wreck_"))wreck.Add(r);
    if(Tints[i]!=1){foreach(var m in r.materials){materials.Add(m);if(m.HasProperty("_Color"))m.SetColor("_Color",new Color(Tints[i],Tints[i],Tints[i],1));else UnityEngine.Debug.LogError("[Project Albion] Wreck tint unavailable on "+m.name);}}
   }
   foreach(var r in Meshes(Owner.gameObject))if(!added.Contains(r)){Remember(r);originals.Add(r);}
   foreach(var w in Weapons){foreach(var n in w.Original)foreach(var r in Meshes(Find(n)))if(!added.Contains(r)&&!w.Before.Contains(r))w.Before.Add(r);foreach(var n in w.Replacement)w.After.AddRange(Meshes(Find(n)));}
   Ready=true;Apply();return true;
  }
  void MapSystems(){
   var systems=Owner.VP._weaponSystems;
   foreach(var w in Weapons){w.Native=null;int matches=0;if(systems!=null)foreach(var s in systems)if(s!=null){foreach(var section in w.Sections)if(string.Equals(s._sectionName,section,StringComparison.OrdinalIgnoreCase)){w.Native=s;matches++;break;}}
    if(matches!=1)w.Native=null;
   }
  }
  void LateUpdate(){if(failed||Owner==null)return;try{if(!Ready){if(Time.unscaledTime<retry)return;retry=Time.unscaledTime+1;if(++tries>60)throw new InvalidOperationException("Wreck mesh binding timeout: "+Status);TryBind();return;}MapSystems();Apply();}catch(Exception e){failed=true;Ready=false;Restore();UnityEngine.Debug.LogError("[Project Albion] " + e);}}
  void Set(IEnumerable<Renderer> rs,bool show){foreach(var r in rs)if(r!=null){r.forceRenderingOff=!show;if(show)r.enabled=true;}}
  readonly SpawnAudit spawnCheck=new SpawnAudit();
  void Apply(){
   bool whole=Owner.IsDestroyed;
   bool audit=spawnCheck.Due();
   foreach(var r in originals)if(r!=null)r.forceRenderingOff=whole||initial[r];
   Set(replacements,false);Set(wreck,whole);
   foreach(var w in Weapons){bool damaged=w.Native!=null&&WreckRules.Weapon(w.Native.IsDestroyed,w.Native.Repairable,w.Native._alwaysRepairable);if(damaged&&!whole){Set(w.Before,false);Set(w.After,true);}int visual=whole?2:damaged?1:0;w.LastVisual=visual;}
   if(audit){
    int remaining=SpawnAudit.Difference(wreck,whole);
    foreach(var test in Weapons)remaining+=SpawnAudit.Difference(test.After,test.LastVisual==1);
    if(spawnCheck.FinalPass&&!whole)foreach(var w in Weapons)if(w.Native==null)UnityEngine.Debug.LogError("[Project Albion] "+Owner.DisplayNameFull+" could not bind damaged model for "+w.Name);
    if(remaining>0&&spawnCheck.FinalPass)UnityEngine.Debug.LogError("[Project Albion] Spawn visual mismatch "+Owner.DisplayNameFull+" remaining="+remaining);
   }
  }
  void Restore(){foreach(var kv in initial)if(kv.Key!=null)kv.Key.forceRenderingOff=kv.Value;Set(replacements,false);HideGenerated();}
  void OnDestroy(){Restore();foreach(var m in materials)if(m!=null)Destroy(m);materials.Clear();Owner=null;}
static readonly string[] PartNames=new string[]{"ACQ_Wreck_269","ACQ_Wreck_270","ACQ_Wreck_271","ACQ_Wreck_272","ACQ_Wreck_273","ACQ_Wreck_274","ACQ_Wreck_275","ACQ_Wreck_276","ACQ_Wreck_277","ACQ_Wreck_278","ACQ_Wreck_279","ACQ_Wreck_280","ACQ_Wreck_281","ACQ_Wreck_282","ACQ_Wreck_283","ACQ_Wreck_284","ACQ_Wreck_285","ACQ_Wreck_286","ACQ_Wreck_287","ACQ_Wreck_288","ACQ_Wreck_289","ACQ_Wreck_290","ACQ_Wreck_291","ACQ_Wreck_292","ACQ_Wreck_293","ACQ_Wreck_294","ACQ_Wreck_295","ACQ_Wreck_296","ACQ_Wreck_297","ACQ_Wreck_298","ACQ_Wreck_299","ACQ_Wreck_300","ACQ_Wreck_301","ACQ_Wreck_302","ACQ_Wreck_303","ACQ_Wreck_304","ACQ_Wreck_305","ACQ_Wreck_306","ACQ_Wreck_307","ACQ_Wreck_308","ACQ_Wreck_309","ACQ_Wreck_310","ACQ_Wreck_311","ACQ_Wreck_312","ACQ_Wreck_313","ACQ_Wreck_314","ACQ_Wreck_315","ACQ_Wreck_316","ACQ_WD01_214","ACQ_WD01_215","ACQ_WD02_216","ACQ_WD02_217","ACQ_WD03_218","ACQ_WD03_219","ACQ_WD04_220","ACQ_WD04_221","ACQ_WD05_222","ACQ_WD05_223","ACQ_WD06_224","ACQ_WD06_225","ACQ_WD07_227","ACQ_WD07_228","ACQ_WD07_229","ACQ_WD08_231","ACQ_WD08_232","ACQ_WD08_233","ACQ_WD09_235","ACQ_WD09_236","ACQ_WD09_237","ACQ_WD10_239","ACQ_WD10_240","ACQ_WD10_241","ACQ_WD11_243","ACQ_WD11_244","ACQ_WD11_245","ACQ_WD12_247","ACQ_WD12_248","ACQ_WD12_249","ACQ_WD13_252","ACQ_WD14_255","ACQ_WD15_257","ACQ_WD15_258","ACQ_WD16_260","ACQ_WD17_262","ACQ_WD18_264","ACQ_WD19_266","ACQ_WD20_268"};
static readonly float[] Tints=new float[]{0.78f,0.78f,0.78f,0.78f,0.78f,0.78f,0.78f,0.78f,0.78f,0.78f,0.78f,0.78f,0.78f,0.78f,0.78f,0.78f,0.78f,0.78f,0.78f,0.78f,0.78f,0.78f,0.78f,0.78f,0.78f,0.78f,0.78f,0.78f,0.78f,0.78f,0.78f,0.78f,0.78f,0.78f,0.78f,0.78f,0.78f,0.78f,0.78f,0.78f,0.78f,0.78f,0.78f,0.78f,0.78f,0.78f,0.78f,0.78f,0.82f,0.82f,0.82f,0.82f,0.82f,0.82f,0.82f,0.82f,0.82f,0.82f,0.82f,0.82f,0.82f,0.82f,0.82f,0.82f,0.82f,0.82f,0.82f,0.82f,0.82f,0.82f,0.82f,0.82f,0.82f,0.82f,0.82f,0.82f,0.82f,0.82f,0.82f,0.82f,0.82f,0.82f,0.82f,0.82f,0.82f,0.82f,0.82f};
static WeaponVisual[] MakeWeapons(){return new WeaponVisual[]{new WeaponVisual("155 mm gun","WeaponSystem15",new string[]{"CQ_Main_Gun_Traverse_Visual_00","CQ_Main_Gun_Elevation_Visual_00","CQ2Mount15_256"},new string[]{"ACQ_WD15_257","ACQ_WD15_258"},new string[]{"WeaponSystem15","WeaponSystem15Default","WeaponSystem15ALB_PENDRAGON_AUTO","WeaponSystem15ALB_PENDRAGON_LR"}),new WeaponVisual("Forward VLS 1","WeaponSystem1",new string[]{"CQ_Forward_VLS_Cell_001_Hatch_Visual_00","CQ_Forward_VLS_Cell_002_Hatch_Visual_00","CQ_Forward_VLS_Cell_003_Hatch_Visual_00","CQ_Forward_VLS_Cell_004_Hatch_Visual_00","CQ_Forward_VLS_Cell_005_Hatch_Visual_00","CQ_Forward_VLS_Cell_006_Hatch_Visual_00","CQ_Forward_VLS_Cell_007_Hatch_Visual_00","CQ_Forward_VLS_Cell_008_Hatch_Visual_00","CQ_Forward_VLS_Cell_009_Hatch_Visual_00","CQ_Forward_VLS_Cell_010_Hatch_Visual_00","CQ_Forward_VLS_Cell_011_Hatch_Visual_00","CQ_Forward_VLS_Cell_012_Hatch_Visual_00","CQ_Forward_VLS_Cell_013_Hatch_Visual_00","CQ_Forward_VLS_Cell_014_Hatch_Visual_00","CQ_Forward_VLS_Cell_015_Hatch_Visual_00","CQ_Forward_VLS_Cell_016_Hatch_Visual_00","CQ_Forward_VLS_Cell_017_Hatch_Visual_00","CQ_Forward_VLS_Cell_018_Hatch_Visual_00","CQ_Forward_VLS_Cell_019_Hatch_Visual_00","CQ_Forward_VLS_Cell_020_Hatch_Visual_00","CQ_Forward_VLS_Cell_021_Hatch_Visual_00","CQ_Forward_VLS_Cell_022_Hatch_Visual_00","CQ_Forward_VLS_Cell_023_Hatch_Visual_00","CQ_Forward_VLS_Cell_024_Hatch_Visual_00","CQ_Forward_VLS_Cell_025_Hatch_Visual_00","CQ_Forward_VLS_Cell_026_Hatch_Visual_00","CQ_Forward_VLS_Cell_027_Hatch_Visual_00","CQ_Forward_VLS_Cell_028_Hatch_Visual_00","CQ_Forward_VLS_Cell_029_Hatch_Visual_00","CQ_Forward_VLS_Cell_030_Hatch_Visual_00","CQ_Forward_VLS_Cell_031_Hatch_Visual_00","CQ_Forward_VLS_Cell_032_Hatch_Visual_00","CQ_Forward_VLS_Cell_033_Hatch_Visual_00","CQ_Forward_VLS_Cell_034_Hatch_Visual_00","CQ_Forward_VLS_Cell_035_Hatch_Visual_00","CQ_Forward_VLS_Cell_036_Hatch_Visual_00","CQ_Forward_VLS_Cell_037_Hatch_Visual_00","CQ_Forward_VLS_Cell_038_Hatch_Visual_00","CQ_Forward_VLS_Cell_039_Hatch_Visual_00","CQ_Forward_VLS_Cell_040_Hatch_Visual_00","CQ_Forward_VLS_Cell_041_Hatch_Visual_00","CQ_Forward_VLS_Cell_042_Hatch_Visual_00","CQ_Forward_VLS_Cell_043_Hatch_Visual_00","CQ_Forward_VLS_Cell_044_Hatch_Visual_00","CQ_Forward_VLS_Cell_045_Hatch_Visual_00","CQ_Forward_VLS_Cell_046_Hatch_Visual_00","CQ_Forward_VLS_Cell_047_Hatch_Visual_00","CQ_Forward_VLS_Cell_048_Hatch_Visual_00"},new string[]{"ACQ_WD01_214","ACQ_WD01_215"},new string[]{"WeaponSystem1"}),new WeaponVisual("Forward VLS 2","WeaponSystem2",new string[]{"CQ_Forward_VLS_Cell_049_Hatch_Visual_00","CQ_Forward_VLS_Cell_050_Hatch_Visual_00","CQ_Forward_VLS_Cell_051_Hatch_Visual_00","CQ_Forward_VLS_Cell_052_Hatch_Visual_00","CQ_Forward_VLS_Cell_053_Hatch_Visual_00","CQ_Forward_VLS_Cell_054_Hatch_Visual_00","CQ_Forward_VLS_Cell_055_Hatch_Visual_00","CQ_Forward_VLS_Cell_056_Hatch_Visual_00","CQ_Forward_VLS_Cell_057_Hatch_Visual_00","CQ_Forward_VLS_Cell_058_Hatch_Visual_00","CQ_Forward_VLS_Cell_059_Hatch_Visual_00","CQ_Forward_VLS_Cell_060_Hatch_Visual_00","CQ_Forward_VLS_Cell_061_Hatch_Visual_00","CQ_Forward_VLS_Cell_062_Hatch_Visual_00","CQ_Forward_VLS_Cell_063_Hatch_Visual_00","CQ_Forward_VLS_Cell_064_Hatch_Visual_00","CQ_Forward_VLS_Cell_065_Hatch_Visual_00","CQ_Forward_VLS_Cell_066_Hatch_Visual_00","CQ_Forward_VLS_Cell_067_Hatch_Visual_00","CQ_Forward_VLS_Cell_068_Hatch_Visual_00","CQ_Forward_VLS_Cell_069_Hatch_Visual_00","CQ_Forward_VLS_Cell_070_Hatch_Visual_00","CQ_Forward_VLS_Cell_071_Hatch_Visual_00","CQ_Forward_VLS_Cell_072_Hatch_Visual_00","CQ_Forward_VLS_Cell_073_Hatch_Visual_00","CQ_Forward_VLS_Cell_074_Hatch_Visual_00","CQ_Forward_VLS_Cell_075_Hatch_Visual_00","CQ_Forward_VLS_Cell_076_Hatch_Visual_00","CQ_Forward_VLS_Cell_077_Hatch_Visual_00","CQ_Forward_VLS_Cell_078_Hatch_Visual_00","CQ_Forward_VLS_Cell_079_Hatch_Visual_00","CQ_Forward_VLS_Cell_080_Hatch_Visual_00","CQ_Forward_VLS_Cell_081_Hatch_Visual_00","CQ_Forward_VLS_Cell_082_Hatch_Visual_00","CQ_Forward_VLS_Cell_083_Hatch_Visual_00","CQ_Forward_VLS_Cell_084_Hatch_Visual_00","CQ_Forward_VLS_Cell_085_Hatch_Visual_00","CQ_Forward_VLS_Cell_086_Hatch_Visual_00","CQ_Forward_VLS_Cell_087_Hatch_Visual_00","CQ_Forward_VLS_Cell_088_Hatch_Visual_00","CQ_Forward_VLS_Cell_089_Hatch_Visual_00","CQ_Forward_VLS_Cell_090_Hatch_Visual_00","CQ_Forward_VLS_Cell_091_Hatch_Visual_00","CQ_Forward_VLS_Cell_092_Hatch_Visual_00","CQ_Forward_VLS_Cell_093_Hatch_Visual_00","CQ_Forward_VLS_Cell_094_Hatch_Visual_00","CQ_Forward_VLS_Cell_095_Hatch_Visual_00","CQ_Forward_VLS_Cell_096_Hatch_Visual_00"},new string[]{"ACQ_WD02_216","ACQ_WD02_217"},new string[]{"WeaponSystem2"}),new WeaponVisual("Side VLS 1","WeaponSystem3",new string[]{"CQ_Port_VLS_Cell_001_Hatch_Visual_00","CQ_Port_VLS_Cell_002_Hatch_Visual_00","CQ_Port_VLS_Cell_003_Hatch_Visual_00","CQ_Port_VLS_Cell_004_Hatch_Visual_00","CQ_Port_VLS_Cell_005_Hatch_Visual_00","CQ_Port_VLS_Cell_006_Hatch_Visual_00","CQ_Port_VLS_Cell_007_Hatch_Visual_00","CQ_Port_VLS_Cell_008_Hatch_Visual_00","CQ_Port_VLS_Cell_009_Hatch_Visual_00","CQ_Port_VLS_Cell_010_Hatch_Visual_00","CQ_Port_VLS_Cell_011_Hatch_Visual_00","CQ_Port_VLS_Cell_012_Hatch_Visual_00","CQ_Port_VLS_Cell_013_Hatch_Visual_00","CQ_Port_VLS_Cell_014_Hatch_Visual_00","CQ_Port_VLS_Cell_015_Hatch_Visual_00","CQ_Port_VLS_Cell_016_Hatch_Visual_00","CQ_Port_VLS_Cell_017_Hatch_Visual_00","CQ_Port_VLS_Cell_018_Hatch_Visual_00","CQ_Starboard_VLS_Cell_001_Hatch_Visual_00","CQ_Starboard_VLS_Cell_002_Hatch_Visual_00","CQ_Starboard_VLS_Cell_003_Hatch_Visual_00","CQ_Starboard_VLS_Cell_004_Hatch_Visual_00","CQ_Starboard_VLS_Cell_005_Hatch_Visual_00","CQ_Starboard_VLS_Cell_006_Hatch_Visual_00","CQ_Starboard_VLS_Cell_007_Hatch_Visual_00","CQ_Starboard_VLS_Cell_008_Hatch_Visual_00","CQ_Starboard_VLS_Cell_009_Hatch_Visual_00","CQ_Starboard_VLS_Cell_010_Hatch_Visual_00","CQ_Starboard_VLS_Cell_011_Hatch_Visual_00","CQ_Starboard_VLS_Cell_012_Hatch_Visual_00","CQ_Starboard_VLS_Cell_013_Hatch_Visual_00","CQ_Starboard_VLS_Cell_014_Hatch_Visual_00","CQ_Starboard_VLS_Cell_015_Hatch_Visual_00","CQ_Starboard_VLS_Cell_016_Hatch_Visual_00","CQ_Starboard_VLS_Cell_017_Hatch_Visual_00","CQ_Starboard_VLS_Cell_018_Hatch_Visual_00"},new string[]{"ACQ_WD03_218","ACQ_WD03_219"},new string[]{"WeaponSystem3"}),new WeaponVisual("Side VLS 2","WeaponSystem4",new string[]{"CQ_Port_VLS_Cell_019_Hatch_Visual_00","CQ_Port_VLS_Cell_020_Hatch_Visual_00","CQ_Port_VLS_Cell_021_Hatch_Visual_00","CQ_Port_VLS_Cell_022_Hatch_Visual_00","CQ_Port_VLS_Cell_023_Hatch_Visual_00","CQ_Port_VLS_Cell_024_Hatch_Visual_00","CQ_Port_VLS_Cell_025_Hatch_Visual_00","CQ_Port_VLS_Cell_026_Hatch_Visual_00","CQ_Port_VLS_Cell_027_Hatch_Visual_00","CQ_Port_VLS_Cell_028_Hatch_Visual_00","CQ_Port_VLS_Cell_029_Hatch_Visual_00","CQ_Port_VLS_Cell_030_Hatch_Visual_00","CQ_Port_VLS_Cell_031_Hatch_Visual_00","CQ_Port_VLS_Cell_032_Hatch_Visual_00","CQ_Port_VLS_Cell_033_Hatch_Visual_00","CQ_Port_VLS_Cell_034_Hatch_Visual_00","CQ_Port_VLS_Cell_035_Hatch_Visual_00","CQ_Port_VLS_Cell_036_Hatch_Visual_00","CQ_Starboard_VLS_Cell_019_Hatch_Visual_00","CQ_Starboard_VLS_Cell_020_Hatch_Visual_00","CQ_Starboard_VLS_Cell_021_Hatch_Visual_00","CQ_Starboard_VLS_Cell_022_Hatch_Visual_00","CQ_Starboard_VLS_Cell_023_Hatch_Visual_00","CQ_Starboard_VLS_Cell_024_Hatch_Visual_00","CQ_Starboard_VLS_Cell_025_Hatch_Visual_00","CQ_Starboard_VLS_Cell_026_Hatch_Visual_00","CQ_Starboard_VLS_Cell_027_Hatch_Visual_00","CQ_Starboard_VLS_Cell_028_Hatch_Visual_00","CQ_Starboard_VLS_Cell_029_Hatch_Visual_00","CQ_Starboard_VLS_Cell_030_Hatch_Visual_00","CQ_Starboard_VLS_Cell_031_Hatch_Visual_00","CQ_Starboard_VLS_Cell_032_Hatch_Visual_00","CQ_Starboard_VLS_Cell_033_Hatch_Visual_00","CQ_Starboard_VLS_Cell_034_Hatch_Visual_00","CQ_Starboard_VLS_Cell_035_Hatch_Visual_00","CQ_Starboard_VLS_Cell_036_Hatch_Visual_00"},new string[]{"ACQ_WD04_220","ACQ_WD04_221"},new string[]{"WeaponSystem4"}),new WeaponVisual("Dart bridge","WeaponSystem5",new string[]{"CQ_Dart_Bridge_Traverse_Visual_00","CQ_Dart_Bridge_Elevation_Visual_00","CQ_Bridge_Cell_01_Cover_Control_Visual_00","CQ_Bridge_Cell_02_Cover_Control_Visual_00","CQ_Bridge_Cell_03_Cover_Control_Visual_00","CQ_Bridge_Cell_04_Cover_Control_Visual_00","CQ_Bridge_Cell_05_Cover_Control_Visual_00","CQ_Bridge_Cell_06_Cover_Control_Visual_00","CQ_Bridge_Cell_07_Cover_Control_Visual_00","CQ_Bridge_Cell_08_Cover_Control_Visual_00","CQ_Bridge_Cell_09_Cover_Control_Visual_00","CQ_Bridge_Cell_10_Cover_Control_Visual_00","CQ_Bridge_Cell_11_Cover_Control_Visual_00","CQ_Bridge_Cell_12_Cover_Control_Visual_00","CQ_Bridge_Cell_13_Cover_Control_Visual_00","CQ_Bridge_Cell_14_Cover_Control_Visual_00","CQ_Bridge_Cell_15_Cover_Control_Visual_00","CQ_Bridge_Cell_16_Cover_Control_Visual_00","CQ_Bridge_Cell_17_Cover_Control_Visual_00","CQ_Bridge_Cell_18_Cover_Control_Visual_00","CQ_Bridge_Cell_19_Cover_Control_Visual_00","CQ_Bridge_Cell_20_Cover_Control_Visual_00","CQ_Bridge_Cell_21_Cover_Control_Visual_00"},new string[]{"ACQ_WD05_222","ACQ_WD05_223"},new string[]{"WeaponSystem5"}),new WeaponVisual("Dart hangar","WeaponSystem6",new string[]{"CQ_Dart_Hangars_Traverse_Visual_00","CQ_Dart_Hangars_Elevation_Visual_00","CQ_Hangars_Cell_01_Cover_Control_Visual_00","CQ_Hangars_Cell_02_Cover_Control_Visual_00","CQ_Hangars_Cell_03_Cover_Control_Visual_00","CQ_Hangars_Cell_04_Cover_Control_Visual_00","CQ_Hangars_Cell_05_Cover_Control_Visual_00","CQ_Hangars_Cell_06_Cover_Control_Visual_00","CQ_Hangars_Cell_07_Cover_Control_Visual_00","CQ_Hangars_Cell_08_Cover_Control_Visual_00","CQ_Hangars_Cell_09_Cover_Control_Visual_00","CQ_Hangars_Cell_10_Cover_Control_Visual_00","CQ_Hangars_Cell_11_Cover_Control_Visual_00","CQ_Hangars_Cell_12_Cover_Control_Visual_00","CQ_Hangars_Cell_13_Cover_Control_Visual_00","CQ_Hangars_Cell_14_Cover_Control_Visual_00","CQ_Hangars_Cell_15_Cover_Control_Visual_00","CQ_Hangars_Cell_16_Cover_Control_Visual_00","CQ_Hangars_Cell_17_Cover_Control_Visual_00","CQ_Hangars_Cell_18_Cover_Control_Visual_00","CQ_Hangars_Cell_19_Cover_Control_Visual_00","CQ_Hangars_Cell_20_Cover_Control_Visual_00","CQ_Hangars_Cell_21_Cover_Control_Visual_00"},new string[]{"ACQ_WD06_224","ACQ_WD06_225"},new string[]{"WeaponSystem6"}),new WeaponVisual("Harpoon P1","WeaponSystem7",new string[]{"CQ_Harpoon_01_01_Caps_Visual_00","CQ_Harpoon_01_02_Caps_Visual_00","CQ_Harpoon_01_03_Caps_Visual_00","CQ_Harpoon_01_04_Caps_Visual_00","CQ_Harpoon_01_05_Caps_Visual_00","CQ_Harpoon_01_06_Caps_Visual_00","CQ2Mount07_226"},new string[]{"ACQ_WD07_227","ACQ_WD07_228","ACQ_WD07_229"},new string[]{"WeaponSystem7"}),new WeaponVisual("Harpoon S1","WeaponSystem8",new string[]{"CQ_Harpoon_02_01_Caps_Visual_00","CQ_Harpoon_02_02_Caps_Visual_00","CQ_Harpoon_02_03_Caps_Visual_00","CQ_Harpoon_02_04_Caps_Visual_00","CQ_Harpoon_02_05_Caps_Visual_00","CQ_Harpoon_02_06_Caps_Visual_00","CQ2Mount08_230"},new string[]{"ACQ_WD08_231","ACQ_WD08_232","ACQ_WD08_233"},new string[]{"WeaponSystem8"}),new WeaponVisual("Harpoon P2","WeaponSystem9",new string[]{"CQ_Harpoon_03_01_Caps_Visual_00","CQ_Harpoon_03_02_Caps_Visual_00","CQ_Harpoon_03_03_Caps_Visual_00","CQ_Harpoon_03_04_Caps_Visual_00","CQ_Harpoon_03_05_Caps_Visual_00","CQ_Harpoon_03_06_Caps_Visual_00","CQ2Mount09_234"},new string[]{"ACQ_WD09_235","ACQ_WD09_236","ACQ_WD09_237"},new string[]{"WeaponSystem9"}),new WeaponVisual("Harpoon S2","WeaponSystem10",new string[]{"CQ_Harpoon_04_01_Caps_Visual_00","CQ_Harpoon_04_02_Caps_Visual_00","CQ_Harpoon_04_03_Caps_Visual_00","CQ_Harpoon_04_04_Caps_Visual_00","CQ_Harpoon_04_05_Caps_Visual_00","CQ_Harpoon_04_06_Caps_Visual_00","CQ2Mount10_238"},new string[]{"ACQ_WD10_239","ACQ_WD10_240","ACQ_WD10_241"},new string[]{"WeaponSystem10"}),new WeaponVisual("Harpoon P3","WeaponSystem11",new string[]{"CQ_Harpoon_05_01_Caps_Visual_00","CQ_Harpoon_05_02_Caps_Visual_00","CQ_Harpoon_05_03_Caps_Visual_00","CQ_Harpoon_05_04_Caps_Visual_00","CQ_Harpoon_05_05_Caps_Visual_00","CQ_Harpoon_05_06_Caps_Visual_00","CQ2Mount11_242"},new string[]{"ACQ_WD11_243","ACQ_WD11_244","ACQ_WD11_245"},new string[]{"WeaponSystem11"}),new WeaponVisual("Harpoon S3","WeaponSystem12",new string[]{"CQ_Harpoon_06_01_Caps_Visual_00","CQ_Harpoon_06_02_Caps_Visual_00","CQ_Harpoon_06_03_Caps_Visual_00","CQ_Harpoon_06_04_Caps_Visual_00","CQ_Harpoon_06_05_Caps_Visual_00","CQ_Harpoon_06_06_Caps_Visual_00","CQ2Mount12_246"},new string[]{"ACQ_WD12_247","ACQ_WD12_248","ACQ_WD12_249"},new string[]{"WeaponSystem12"}),new WeaponVisual("Port torpedo","WeaponSystem13",new string[]{"CQ2Mount13_250","CQ2Mount13_251"},new string[]{"ACQ_WD13_252"},new string[]{"WeaponSystem13"}),new WeaponVisual("Starboard torpedo","WeaponSystem14",new string[]{"CQ2Mount14_253","CQ2Mount14_254"},new string[]{"ACQ_WD14_255"},new string[]{"WeaponSystem14"}),new WeaponVisual("CIWS forward P","WeaponSystem16",new string[]{"CQ_CIWS_Forward_Port_Traverse","CQ_CIWS_Forward_Port_Elevation","CQ_CIWS_Forward_Port_Traverse_Phalanx_1","CQ_CIWS_Forward_Port_Traverse_Phalanx_2","CQ_CIWS_Forward_Port_Traverse_Phalanx_4","CQ_CIWS_Forward_Port_Elevation_Phalanx_1","CQ_CIWS_Forward_Port_Elevation_Phalanx_2","CQ_CIWS_Forward_Port_Elevation_Phalanx_3","CQ_CIWS_Forward_Port_Elevation_Phalanx_5","CQ_CIWS_Forward_Port_Elevation_Phalanx_6","CQ2Mount16_259"},new string[]{"ACQ_WD16_260"},new string[]{"WeaponSystem16"}),new WeaponVisual("CIWS forward S","WeaponSystem17",new string[]{"CQ_CIWS_Forward_Starboard_Traverse","CQ_CIWS_Forward_Starboard_Elevation","CQ_CIWS_Forward_Starboard_Traverse_Phalanx_1","CQ_CIWS_Forward_Starboard_Traverse_Phalanx_2","CQ_CIWS_Forward_Starboard_Traverse_Phalanx_4","CQ_CIWS_Forward_Starboard_Elevation_Phalanx_1","CQ_CIWS_Forward_Starboard_Elevation_Phalanx_2","CQ_CIWS_Forward_Starboard_Elevation_Phalanx_3","CQ_CIWS_Forward_Starboard_Elevation_Phalanx_5","CQ_CIWS_Forward_Starboard_Elevation_Phalanx_6","CQ2Mount17_261"},new string[]{"ACQ_WD17_262"},new string[]{"WeaponSystem17"}),new WeaponVisual("CIWS midships","WeaponSystem18",new string[]{"CQ_CIWS_Behind_Tower_Traverse","CQ_CIWS_Behind_Tower_Elevation","CQ_CIWS_Behind_Tower_Traverse_Phalanx_1","CQ_CIWS_Behind_Tower_Traverse_Phalanx_2","CQ_CIWS_Behind_Tower_Traverse_Phalanx_4","CQ_CIWS_Behind_Tower_Elevation_Phalanx_1","CQ_CIWS_Behind_Tower_Elevation_Phalanx_2","CQ_CIWS_Behind_Tower_Elevation_Phalanx_3","CQ_CIWS_Behind_Tower_Elevation_Phalanx_5","CQ_CIWS_Behind_Tower_Elevation_Phalanx_6","CQ2Mount18_263"},new string[]{"ACQ_WD18_264"},new string[]{"WeaponSystem18"}),new WeaponVisual("CIWS aft P","WeaponSystem19",new string[]{"CQ_CIWS_Aft_Port_Traverse","CQ_CIWS_Aft_Port_Elevation","CQ_CIWS_Aft_Port_Traverse_Phalanx_1","CQ_CIWS_Aft_Port_Traverse_Phalanx_2","CQ_CIWS_Aft_Port_Traverse_Phalanx_4","CQ_CIWS_Aft_Port_Elevation_Phalanx_1","CQ_CIWS_Aft_Port_Elevation_Phalanx_2","CQ_CIWS_Aft_Port_Elevation_Phalanx_3","CQ_CIWS_Aft_Port_Elevation_Phalanx_5","CQ_CIWS_Aft_Port_Elevation_Phalanx_6","CQ2Mount19_265"},new string[]{"ACQ_WD19_266"},new string[]{"WeaponSystem19"}),new WeaponVisual("CIWS aft S","WeaponSystem20",new string[]{"CQ_CIWS_Aft_Starboard_Traverse","CQ_CIWS_Aft_Starboard_Elevation","CQ_CIWS_Aft_Starboard_Traverse_Phalanx_1","CQ_CIWS_Aft_Starboard_Traverse_Phalanx_2","CQ_CIWS_Aft_Starboard_Traverse_Phalanx_4","CQ_CIWS_Aft_Starboard_Elevation_Phalanx_1","CQ_CIWS_Aft_Starboard_Elevation_Phalanx_2","CQ_CIWS_Aft_Starboard_Elevation_Phalanx_3","CQ_CIWS_Aft_Starboard_Elevation_Phalanx_5","CQ_CIWS_Aft_Starboard_Elevation_Phalanx_6","CQ2Mount20_267"},new string[]{"ACQ_WD20_268"},new string[]{"WeaponSystem20"})};}
 }
}
