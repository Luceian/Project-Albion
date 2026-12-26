using System;
using System.Collections.Generic;
using SeaPower;
using UnityEngine;
namespace AlbionFleetDamage.Conqueror {
 internal sealed class Room {
  internal readonly SpawnAudit SpawnCheck=new SpawnAudit();
  internal readonly string Key,Name;internal readonly bool Port;internal readonly float X;
  internal readonly GameObject[] Groups=new GameObject[4];internal FloodingCompartment Native;
  internal float Current=float.NaN,Worst=float.NaN;internal int State=-1,Index=-1;
  internal readonly int Expected;
  internal readonly List<GameObject>[] Children={new List<GameObject>(),new List<GameObject>(),new List<GameObject>(),new List<GameObject>()};
  internal bool Visual;
  internal int EnabledStage=-1;
  internal string Note,PartIssue="";
  internal Room(string key,string name,bool port,float x,int expected){Expected=expected;Key=key;Name=name;Port=port;X=x;}
  internal string Side {get{return Port?"Port":"Starboard";}}
 }
 public sealed class Controller:MonoBehaviour {
  internal Vessel Owner;internal string Status="Loading six rooms";
  internal readonly Room[] Rooms={new Room("A","Electrical workshop",true,-4.5f,3),new Room("B","Pump room",false,-37.5f,4),new Room("C","Bridge",false,16.0f,3),new Room("D","Port hangar",true,-56.5f,4),new Room("E","Damage control stores",false,42.5f,2),new Room("F","Radio workshop",true,25.3f,2)};
  internal static readonly string[] RoomParts=new string[]{"ACQ_A_State0_201","ACQ_A_State0_202","ACQ_A_State0_203","ACQ_A_State0_204","ACQ_B_State0_205","ACQ_B_State0_206","ACQ_B_State0_207","ACQ_B_State0_208","ACQ_B_State0_209","ACQ_B_State0_210","ACQ_B_State0_211","ACQ_C_State0_212","ACQ_C_State0_213","ACQ_C_State0_214","ACQ_C_State0_215","ACQ_C_State0_216","ACQ_D_State0_217","ACQ_D_State0_218","ACQ_D_State0_219","ACQ_D_State0_220","ACQ_D_State0_221","ACQ_D_State0_222","ACQ_D_State0_223","ACQ_E_State0_224","ACQ_E_State0_225","ACQ_E_State0_226","ACQ_E_State0_227","ACQ_F_State0_228","ACQ_F_State0_229","ACQ_F_State0_230","ACQ_F_State0_231","ACQ_A_State1_232","ACQ_A_State1_233","ACQ_A_State1_234","ACQ_A_State1_235","ACQ_B_State1_236","ACQ_B_State1_237","ACQ_B_State1_238","ACQ_B_State1_239","ACQ_B_State1_240","ACQ_B_State1_241","ACQ_B_State1_242","ACQ_C_State1_243","ACQ_C_State1_244","ACQ_C_State1_245","ACQ_C_State1_246","ACQ_C_State1_247","ACQ_D_State1_248","ACQ_D_State1_249","ACQ_D_State1_250","ACQ_D_State1_251","ACQ_D_State1_252","ACQ_D_State1_253","ACQ_D_State1_254","ACQ_E_State1_255","ACQ_E_State1_256","ACQ_E_State1_257","ACQ_E_State1_258","ACQ_F_State1_259","ACQ_F_State1_260","ACQ_F_State1_261","ACQ_F_State1_262","ACQ_A_State2_263","ACQ_A_State2_264","ACQ_A_State2_265","ACQ_A_State2_266","ACQ_B_State2_267","ACQ_B_State2_268","ACQ_B_State2_269","ACQ_B_State2_270","ACQ_B_State2_271","ACQ_B_State2_272","ACQ_B_State2_273","ACQ_C_State2_274","ACQ_C_State2_275","ACQ_C_State2_276","ACQ_C_State2_277","ACQ_C_State2_278","ACQ_D_State2_279","ACQ_D_State2_280","ACQ_D_State2_281","ACQ_D_State2_282","ACQ_D_State2_283","ACQ_D_State2_284","ACQ_D_State2_285","ACQ_E_State2_286","ACQ_E_State2_287","ACQ_E_State2_288","ACQ_E_State2_289","ACQ_F_State2_290","ACQ_F_State2_291","ACQ_F_State2_292","ACQ_F_State2_293","ACQ_A_State3_294","ACQ_A_State3_295","ACQ_A_State3_296","ACQ_A_State3_297","ACQ_B_State3_298","ACQ_B_State3_299","ACQ_B_State3_300","ACQ_B_State3_301","ACQ_B_State3_302","ACQ_B_State3_303","ACQ_B_State3_304","ACQ_C_State3_305","ACQ_C_State3_306","ACQ_C_State3_307","ACQ_C_State3_308","ACQ_D_State3_309","ACQ_D_State3_310","ACQ_D_State3_311","ACQ_D_State3_312","ACQ_D_State3_313","ACQ_D_State3_314","ACQ_D_State3_315","ACQ_E_State3_316","ACQ_E_State3_317","ACQ_E_State3_318","ACQ_E_State3_319","ACQ_F_State3_320","ACQ_F_State3_321","ACQ_F_State3_322","ACQ_F_State3_323"};
  float nextBind,nextSample;
  bool complete;
  string summary,lastError;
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
   string info="no native records";
   if(a!=null){
    int count=a.Length;
    info="records="+count+" reported="+c._compartmentsCount;
    // Conqueror's native five bow-to-stern slots. Derive from the full collider,
    // independent of bounds sampled from the small primary visual at startup.
    if(count==5)r.Index=r.Expected;
    else{
     float z=r.X*.01488094f;
     for(int i=0;i<count;i++){
      var p=a[i];
      if(p==null||p._maxPosition==p._minPosition)continue;
      if(z>=Math.Min(p._minPosition,p._maxPosition)&&z<=Math.Max(p._minPosition,p._maxPosition)){
       if(r.Index>0){r.Index=-1;info+=" ambiguous bounds";break;}
       r.Index=i+1;
      }
     }
    }
    if(r.Index>0)r.Native=a[r.Index-1];
    if(r.Native!=null){
     var p=r.Native;
     info+=" bounds="+p._minPosition+".."+p._maxPosition+" max="+p._maxIntegrity;
     if(!(r.X*.01488094f>=Math.Min(p._minPosition,p._maxPosition)&&r.X*.01488094f<=Math.Max(p._minPosition,p._maxPosition)))info+=" (station outside live bounds)";
    }
   }
   string note=r.Side+" "+r.Index+" "+info+(Current(r)?"":" waiting for integrity")+(r.Visual?"":" waiting for visuals")+r.PartIssue;
   if(note!=r.Note){Entry.Trace(Owner.DisplayNameFull+" room "+r.Key+" "+r.Name+" "+note);r.Note=note;}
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
     int ready=0;string waiting="";
     foreach(var r in Rooms){
      if(!Current(r)){
       complete=false;r.Current=r.Worst=float.NaN;
       waiting+=" "+r.Key+" data";continue;
      }
      var p=r.Native;
      r.Current=Mathf.Clamp(100*p._currentIntegrity/p._maxIntegrity,0,100);
      r.Worst=Rules.Worst(p._currentIntegrity,p._lowestIntegrity,p._maxIntegrity);
      if(!r.Visual){waiting+=" "+r.Key+" model";continue;}
      ready++;
      int stage=Owner.IsDestroyed?3:Rules.Stage(r.Worst);
      r.SpawnCheck.CheckRoom(Owner.DisplayNameFull,r.Key,stage,r.Groups,r.Children,Owner.IsDestroyed);
      if(stage!=r.State){
       r.State=stage;
       Entry.Trace(Owner.DisplayNameFull+": "+r.Key+" "+r.Side+" "+r.Index+" current="+r.Current.ToString("F1")+" worst="+r.Worst.ToString("F1")+" stage="+stage+" destroyed="+Owner.IsDestroyed);
      }
     }
     Status="Rooms "+ready+"/6"+(ready<6?" — retrying:"+waiting:Owner.IsDestroyed?" — full wreck active":!complete?" — using available model parts, see log":" — following damage history on both sides");
     if(summary!=Status){summary=Status;Entry.Trace(Owner.DisplayNameFull+": "+Status);}
    }
    foreach(var r in Rooms)Apply(r,Math.Max(0,r.State));
    lastError=null;
   }catch(Exception e){
    Status="Room update failed — retrying, see log";
    if(lastError!=e.Message){lastError=e.Message;Entry.Log.LogError(Owner.DisplayNameFull+" "+e);}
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
  internal string Name,System,Binding;internal string[] Original,Replacement,Sections;internal WeaponSystem Native;internal int LastVisual=-1;
  internal readonly List<Renderer> Before=new List<Renderer>(),After=new List<Renderer>();
  internal WeaponVisual(string n,string s,string[] a,string[] b,string[] sections){Name=n;System=s;Original=a;Replacement=b;Sections=sections;}
 }
 public sealed class WreckController:MonoBehaviour {
  internal Vessel Owner;internal bool Ready;internal string Status="Loading wreck and weapon parts";
  readonly List<Renderer> originals=new List<Renderer>(),wreck=new List<Renderer>(),replacements=new List<Renderer>();
  readonly Dictionary<Renderer,bool> initial=new Dictionary<Renderer,bool>();
  readonly List<Material> materials=new List<Material>();
  internal readonly WeaponVisual[] Weapons=MakeWeapons();
  bool failed;int tries,lastMode=-1,mapped;float retry;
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
    if(Tints[i]!=1){foreach(var m in r.materials){materials.Add(m);if(m.HasProperty("_Color"))m.SetColor("_Color",new Color(Tints[i],Tints[i],Tints[i],1));else Entry.Log.LogWarning("Wreck tint unavailable on "+m.name);}}
   }
   foreach(var r in Meshes(Owner.gameObject))if(!added.Contains(r)){Remember(r);originals.Add(r);}
   foreach(var w in Weapons){foreach(var n in w.Original)foreach(var r in Meshes(Find(n)))if(!added.Contains(r)&&!w.Before.Contains(r))w.Before.Add(r);foreach(var n in w.Replacement)w.After.AddRange(Meshes(Find(n)));}
   Ready=true;Entry.Trace(Owner.DisplayNameFull+": hull wreck independently bound, "+originals.Count+" original renderers, "+replacements.Count+" replacement renderers; weapon groups bound="+mapped+"/20");Apply();return true;
  }
  bool MapSystems(){
   var systems=Owner.VP._weaponSystems;mapped=0;
   foreach(var w in Weapons){w.Native=null;int matches=0;if(systems!=null)foreach(var s in systems)if(s!=null){foreach(var section in w.Sections)if(string.Equals(s._sectionName,section,StringComparison.OrdinalIgnoreCase)){w.Native=s;matches++;break;}}
    if(matches!=1)w.Native=null;else mapped++;
    string binding=w.Native!=null?w.Native._sectionName:matches>1?"AMBIGUOUS":"UNRESOLVED";
    if(binding!=w.Binding){w.Binding=binding;if(w.Native!=null)Entry.Trace(Owner.DisplayNameFull+": "+w.Name+" binds "+binding);else{var available=new List<string>();if(systems!=null)foreach(var s in systems)if(s!=null)available.Add(s._sectionName);Entry.Log.LogWarning(Owner.DisplayNameFull+": "+w.Name+" "+binding+"; available="+string.Join(",",available.ToArray())+"; hull wreck remains independent");}}
   }return mapped==Weapons.Length;
  }
  void LateUpdate(){if(failed||Owner==null)return;try{if(!Ready){if(Time.unscaledTime<retry)return;retry=Time.unscaledTime+1;if(++tries>60)throw new InvalidOperationException("Wreck mesh binding timeout: "+Status);TryBind();return;}MapSystems();Apply();}catch(Exception e){failed=true;Ready=false;Restore();Status="Wreck controller stopped; check log";Entry.Log.LogError(e);}}
  void Set(IEnumerable<Renderer> rs,bool show){foreach(var r in rs)if(r!=null){r.forceRenderingOff=!show;if(show)r.enabled=true;}}
  readonly SpawnAudit spawnCheck=new SpawnAudit();
  void Apply(){
   bool whole=Owner.IsDestroyed;
   bool audit=spawnCheck.Due();
   int mismatch=audit?SpawnAudit.Difference(wreck,whole):0;
   if(audit)foreach(var test in Weapons){
    bool broken=!whole && test.Native!=null && WreckRules.Weapon(test.Native.IsDestroyed,test.Native.Repairable,test.Native._alwaysRepairable);
    mismatch+=SpawnAudit.Difference(test.After,broken);
   }
   foreach(var r in originals)if(r!=null)r.forceRenderingOff=whole||initial[r];
   Set(replacements,false);Set(wreck,whole);
   foreach(var w in Weapons){bool damaged=w.Native!=null&&WreckRules.Weapon(w.Native.IsDestroyed,w.Native.Repairable,w.Native._alwaysRepairable);if(damaged&&!whole){Set(w.Before,false);Set(w.After,true);}int visual=whole?2:damaged?1:0;if(visual!=w.LastVisual){w.LastVisual=visual;Entry.Trace(Owner.DisplayNameFull+": "+w.Name+" appearance="+visual+" native="+w.Binding+(w.Native==null?"":" integrity="+w.Native.CurrentIntegrityPercent.ToString("F1")+" destroyed="+w.Native.IsDestroyed+" repairable="+w.Native.Repairable+" alwaysRepairable="+w.Native._alwaysRepairable));}}
   if(audit){
    int remaining=SpawnAudit.Difference(wreck,whole);
    foreach(var test in Weapons)remaining+=SpawnAudit.Difference(test.After,test.LastVisual==1);
    if(remaining>0)Entry.Log.LogWarning("Spawn visual mismatch "+Owner.DisplayNameFull+" remaining="+remaining);
    else if(lastMode<0 || mismatch>0)Entry.Log.LogInfo("Spawn checked "+Owner.DisplayNameFull+" destroyed="+whole+" systems="+mapped+"/"+Weapons.Length+" reconciled="+mismatch);
   }
   int mode=whole?2:0;if(mode!=lastMode){lastMode=mode;Entry.Trace(Owner.DisplayNameFull+": full wreck="+whole+", native destroyed="+Owner.IsDestroyed);}
   Status=Owner.IsDestroyed?"Native ship destruction: full wreck":"Hull wreck ready; weapon groups bound "+mapped+"/20";
  }
  void Restore(){foreach(var kv in initial)if(kv.Key!=null)kv.Key.forceRenderingOff=kv.Value;Set(replacements,false);HideGenerated();}
  void OnDestroy(){Restore();foreach(var m in materials)if(m!=null)Destroy(m);materials.Clear();Owner=null;}
static readonly string[] PartNames=new string[]{"ACQ_Wreck_000","ACQ_Wreck_001","ACQ_Wreck_002","ACQ_Wreck_003","ACQ_Wreck_004","ACQ_Wreck_005","ACQ_Wreck_006","ACQ_Wreck_007","ACQ_Wreck_008","ACQ_Wreck_009","ACQ_Wreck_010","ACQ_Wreck_011","ACQ_Wreck_012","ACQ_Wreck_013","ACQ_Wreck_014","ACQ_Wreck_015","ACQ_Wreck_016","ACQ_Wreck_017","ACQ_Wreck_018","ACQ_Wreck_019","ACQ_Wreck_020","ACQ_Wreck_021","ACQ_Wreck_022","ACQ_Wreck_023","ACQ_Wreck_024","ACQ_Wreck_025","ACQ_Wreck_026","ACQ_Wreck_027","ACQ_Wreck_028","ACQ_Wreck_029","ACQ_Wreck_030","ACQ_Wreck_031","ACQ_Wreck_032","ACQ_Wreck_033","ACQ_Wreck_034","ACQ_Wreck_035","ACQ_Wreck_036","ACQ_Wreck_037","ACQ_Wreck_038","ACQ_Wreck_039","ACQ_Wreck_040","ACQ_Wreck_041","ACQ_Wreck_042","ACQ_Wreck_043","ACQ_Wreck_044","ACQ_Wreck_045","ACQ_Wreck_046","ACQ_Wreck_047","ACQ_Wreck_048","ACQ_Wreck_049","ACQ_Wreck_050","ACQ_Wreck_051","ACQ_Wreck_052","ACQ_Wreck_053","ACQ_Wreck_054","ACQ_Wreck_055","ACQ_Wreck_056","ACQ_Wreck_057","ACQ_Wreck_058","ACQ_Wreck_059","ACQ_Wreck_060","ACQ_Wreck_061","ACQ_Wreck_062","ACQ_Wreck_063","ACQ_Wreck_064","ACQ_Wreck_065","ACQ_Wreck_066","ACQ_WD15_071","ACQ_WD15_072","ACQ_WD1_073","ACQ_WD1_074","ACQ_WD2_075","ACQ_WD2_076","ACQ_WD3_077","ACQ_WD3_078","ACQ_WD4_079","ACQ_WD4_080","ACQ_WD5_081","ACQ_WD6_082","ACQ_WD7_089","ACQ_WD7_090","ACQ_WD7_091","ACQ_WD7_092","ACQ_WD7_093","ACQ_WD7_094","ACQ_WD7_095","ACQ_WD7_096","ACQ_WD8_104","ACQ_WD8_105","ACQ_WD8_106","ACQ_WD8_107","ACQ_WD8_108","ACQ_WD8_109","ACQ_WD8_110","ACQ_WD8_111","ACQ_WD8_112","ACQ_WD9_119","ACQ_WD9_120","ACQ_WD9_121","ACQ_WD9_122","ACQ_WD9_123","ACQ_WD9_124","ACQ_WD9_125","ACQ_WD9_126","ACQ_WD10_133","ACQ_WD10_134","ACQ_WD10_135","ACQ_WD10_136","ACQ_WD10_137","ACQ_WD10_138","ACQ_WD10_139","ACQ_WD10_140","ACQ_WD11_147","ACQ_WD11_148","ACQ_WD11_149","ACQ_WD11_150","ACQ_WD11_151","ACQ_WD11_152","ACQ_WD11_153","ACQ_WD11_154","ACQ_WD12_161","ACQ_WD12_162","ACQ_WD12_163","ACQ_WD12_164","ACQ_WD12_165","ACQ_WD12_166","ACQ_WD12_167","ACQ_WD12_168","ACQ_WD13_169","ACQ_WD14_170","ACQ_WD16_171","ACQ_WD16_172","ACQ_WD16_173","ACQ_WD16_174","ACQ_WD16_175","ACQ_WD16_176","ACQ_WD17_177","ACQ_WD17_178","ACQ_WD17_179","ACQ_WD17_180","ACQ_WD17_181","ACQ_WD17_182","ACQ_WD18_183","ACQ_WD18_184","ACQ_WD18_185","ACQ_WD18_186","ACQ_WD18_187","ACQ_WD18_188","ACQ_WD19_189","ACQ_WD19_190","ACQ_WD19_191","ACQ_WD19_192","ACQ_WD19_193","ACQ_WD19_194","ACQ_WD20_195","ACQ_WD20_196","ACQ_WD20_197","ACQ_WD20_198","ACQ_WD20_199","ACQ_WD20_200"};
static readonly float[] Tints=new float[]{1.0f,1.0f,0.65f,0.65f,0.65f,0.65f,0.65f,0.65f,0.65f,1.0f,1.0f,0.65f,0.65f,0.65f,0.65f,0.65f,0.65f,0.65f,0.65f,0.65f,0.65f,0.65f,0.65f,0.65f,0.65f,0.65f,0.65f,0.65f,0.65f,0.65f,0.65f,0.65f,0.65f,0.65f,0.65f,0.65f,0.65f,0.65f,0.65f,0.65f,0.65f,0.65f,0.65f,0.65f,0.65f,0.65f,0.65f,0.65f,0.65f,0.65f,0.65f,0.65f,0.65f,0.65f,0.65f,0.65f,0.65f,0.65f,0.65f,1.0f,1.0f,0.65f,0.65f,0.65f,0.65f,0.65f,0.65f,0.65f,1.0f,0.65f,1.0f,0.65f,1.0f,0.65f,1.0f,0.65f,1.0f,0.65f,0.65f,0.65f,0.65f,0.65f,0.65f,0.65f,0.65f,0.65f,1.0f,0.65f,0.65f,0.65f,0.65f,0.65f,0.65f,0.65f,0.65f,1.0f,0.65f,0.65f,0.65f,0.65f,0.65f,0.65f,0.65f,1.0f,0.65f,0.65f,0.65f,0.65f,0.65f,0.65f,0.65f,1.0f,0.65f,0.65f,0.65f,0.65f,0.65f,0.65f,0.65f,1.0f,0.65f,0.65f,0.65f,0.65f,0.65f,0.65f,0.65f,1.0f,0.65f,0.65f,0.65f,0.65f,0.65f,0.65f,0.65f,0.65f,0.65f,0.65f,0.65f,0.65f,0.65f,0.65f,0.65f,0.65f,0.65f,0.65f,0.65f,0.65f,0.65f,0.65f,0.65f,0.65f,0.65f,0.65f,0.65f,0.65f,0.65f,0.65f,0.65f,0.65f};
static WeaponVisual[] MakeWeapons(){return new WeaponVisual[]{new WeaponVisual("155 mm gun","WeaponSystem15",new string[]{"CQ_Main_Gun_Elevation_Visual_00","CQ_Main_Gun_Traverse_Visual_00"},new string[]{"ACQ_WD15_071","ACQ_WD15_072"},new string[]{"WeaponSystem15","WeaponSystem15Default","WeaponSystem15ALB_PENDRAGON_AUTO","WeaponSystem15ALB_PENDRAGON_LR"}),new WeaponVisual("Forward VLS 1","WeaponSystem1",new string[]{"CQ_Forward_VLS_Cell_001_Hatch_Visual_00","CQ_Forward_VLS_Cell_002_Hatch_Visual_00","CQ_Forward_VLS_Cell_003_Hatch_Visual_00","CQ_Forward_VLS_Cell_004_Hatch_Visual_00","CQ_Forward_VLS_Cell_005_Hatch_Visual_00","CQ_Forward_VLS_Cell_006_Hatch_Visual_00","CQ_Forward_VLS_Cell_007_Hatch_Visual_00","CQ_Forward_VLS_Cell_008_Hatch_Visual_00","CQ_Forward_VLS_Cell_009_Hatch_Visual_00","CQ_Forward_VLS_Cell_010_Hatch_Visual_00","CQ_Forward_VLS_Cell_011_Hatch_Visual_00","CQ_Forward_VLS_Cell_012_Hatch_Visual_00","CQ_Forward_VLS_Cell_013_Hatch_Visual_00","CQ_Forward_VLS_Cell_014_Hatch_Visual_00","CQ_Forward_VLS_Cell_015_Hatch_Visual_00","CQ_Forward_VLS_Cell_016_Hatch_Visual_00","CQ_Forward_VLS_Cell_017_Hatch_Visual_00","CQ_Forward_VLS_Cell_018_Hatch_Visual_00","CQ_Forward_VLS_Cell_019_Hatch_Visual_00","CQ_Forward_VLS_Cell_020_Hatch_Visual_00","CQ_Forward_VLS_Cell_021_Hatch_Visual_00","CQ_Forward_VLS_Cell_022_Hatch_Visual_00","CQ_Forward_VLS_Cell_023_Hatch_Visual_00","CQ_Forward_VLS_Cell_024_Hatch_Visual_00","CQ_Forward_VLS_Cell_025_Hatch_Visual_00","CQ_Forward_VLS_Cell_026_Hatch_Visual_00","CQ_Forward_VLS_Cell_027_Hatch_Visual_00","CQ_Forward_VLS_Cell_028_Hatch_Visual_00","CQ_Forward_VLS_Cell_029_Hatch_Visual_00","CQ_Forward_VLS_Cell_030_Hatch_Visual_00","CQ_Forward_VLS_Cell_031_Hatch_Visual_00","CQ_Forward_VLS_Cell_032_Hatch_Visual_00","CQ_Forward_VLS_Cell_033_Hatch_Visual_00","CQ_Forward_VLS_Cell_034_Hatch_Visual_00","CQ_Forward_VLS_Cell_035_Hatch_Visual_00","CQ_Forward_VLS_Cell_036_Hatch_Visual_00","CQ_Forward_VLS_Cell_037_Hatch_Visual_00","CQ_Forward_VLS_Cell_038_Hatch_Visual_00","CQ_Forward_VLS_Cell_039_Hatch_Visual_00","CQ_Forward_VLS_Cell_040_Hatch_Visual_00","CQ_Forward_VLS_Cell_041_Hatch_Visual_00","CQ_Forward_VLS_Cell_042_Hatch_Visual_00","CQ_Forward_VLS_Cell_043_Hatch_Visual_00","CQ_Forward_VLS_Cell_044_Hatch_Visual_00","CQ_Forward_VLS_Cell_045_Hatch_Visual_00","CQ_Forward_VLS_Cell_046_Hatch_Visual_00","CQ_Forward_VLS_Cell_047_Hatch_Visual_00","CQ_Forward_VLS_Cell_048_Hatch_Visual_00"},new string[]{"ACQ_WD1_073","ACQ_WD1_074"},new string[]{"WeaponSystem1"}),new WeaponVisual("Forward VLS 2","WeaponSystem2",new string[]{"CQ_Forward_VLS_Cell_049_Hatch_Visual_00","CQ_Forward_VLS_Cell_050_Hatch_Visual_00","CQ_Forward_VLS_Cell_051_Hatch_Visual_00","CQ_Forward_VLS_Cell_052_Hatch_Visual_00","CQ_Forward_VLS_Cell_053_Hatch_Visual_00","CQ_Forward_VLS_Cell_054_Hatch_Visual_00","CQ_Forward_VLS_Cell_055_Hatch_Visual_00","CQ_Forward_VLS_Cell_056_Hatch_Visual_00","CQ_Forward_VLS_Cell_057_Hatch_Visual_00","CQ_Forward_VLS_Cell_058_Hatch_Visual_00","CQ_Forward_VLS_Cell_059_Hatch_Visual_00","CQ_Forward_VLS_Cell_060_Hatch_Visual_00","CQ_Forward_VLS_Cell_061_Hatch_Visual_00","CQ_Forward_VLS_Cell_062_Hatch_Visual_00","CQ_Forward_VLS_Cell_063_Hatch_Visual_00","CQ_Forward_VLS_Cell_064_Hatch_Visual_00","CQ_Forward_VLS_Cell_065_Hatch_Visual_00","CQ_Forward_VLS_Cell_066_Hatch_Visual_00","CQ_Forward_VLS_Cell_067_Hatch_Visual_00","CQ_Forward_VLS_Cell_068_Hatch_Visual_00","CQ_Forward_VLS_Cell_069_Hatch_Visual_00","CQ_Forward_VLS_Cell_070_Hatch_Visual_00","CQ_Forward_VLS_Cell_071_Hatch_Visual_00","CQ_Forward_VLS_Cell_072_Hatch_Visual_00","CQ_Forward_VLS_Cell_073_Hatch_Visual_00","CQ_Forward_VLS_Cell_074_Hatch_Visual_00","CQ_Forward_VLS_Cell_075_Hatch_Visual_00","CQ_Forward_VLS_Cell_076_Hatch_Visual_00","CQ_Forward_VLS_Cell_077_Hatch_Visual_00","CQ_Forward_VLS_Cell_078_Hatch_Visual_00","CQ_Forward_VLS_Cell_079_Hatch_Visual_00","CQ_Forward_VLS_Cell_080_Hatch_Visual_00","CQ_Forward_VLS_Cell_081_Hatch_Visual_00","CQ_Forward_VLS_Cell_082_Hatch_Visual_00","CQ_Forward_VLS_Cell_083_Hatch_Visual_00","CQ_Forward_VLS_Cell_084_Hatch_Visual_00","CQ_Forward_VLS_Cell_085_Hatch_Visual_00","CQ_Forward_VLS_Cell_086_Hatch_Visual_00","CQ_Forward_VLS_Cell_087_Hatch_Visual_00","CQ_Forward_VLS_Cell_088_Hatch_Visual_00","CQ_Forward_VLS_Cell_089_Hatch_Visual_00","CQ_Forward_VLS_Cell_090_Hatch_Visual_00","CQ_Forward_VLS_Cell_091_Hatch_Visual_00","CQ_Forward_VLS_Cell_092_Hatch_Visual_00","CQ_Forward_VLS_Cell_093_Hatch_Visual_00","CQ_Forward_VLS_Cell_094_Hatch_Visual_00","CQ_Forward_VLS_Cell_095_Hatch_Visual_00","CQ_Forward_VLS_Cell_096_Hatch_Visual_00"},new string[]{"ACQ_WD2_075","ACQ_WD2_076"},new string[]{"WeaponSystem2"}),new WeaponVisual("Side VLS 1","WeaponSystem3",new string[]{"CQ_Port_VLS_Cell_001_Hatch_Visual_00","CQ_Port_VLS_Cell_002_Hatch_Visual_00","CQ_Port_VLS_Cell_003_Hatch_Visual_00","CQ_Port_VLS_Cell_004_Hatch_Visual_00","CQ_Port_VLS_Cell_005_Hatch_Visual_00","CQ_Port_VLS_Cell_006_Hatch_Visual_00","CQ_Port_VLS_Cell_007_Hatch_Visual_00","CQ_Port_VLS_Cell_008_Hatch_Visual_00","CQ_Port_VLS_Cell_009_Hatch_Visual_00","CQ_Port_VLS_Cell_010_Hatch_Visual_00","CQ_Port_VLS_Cell_011_Hatch_Visual_00","CQ_Port_VLS_Cell_012_Hatch_Visual_00","CQ_Port_VLS_Cell_013_Hatch_Visual_00","CQ_Port_VLS_Cell_014_Hatch_Visual_00","CQ_Port_VLS_Cell_015_Hatch_Visual_00","CQ_Port_VLS_Cell_016_Hatch_Visual_00","CQ_Port_VLS_Cell_017_Hatch_Visual_00","CQ_Port_VLS_Cell_018_Hatch_Visual_00","CQ_Starboard_VLS_Cell_001_Hatch_Visual_00","CQ_Starboard_VLS_Cell_002_Hatch_Visual_00","CQ_Starboard_VLS_Cell_003_Hatch_Visual_00","CQ_Starboard_VLS_Cell_004_Hatch_Visual_00","CQ_Starboard_VLS_Cell_005_Hatch_Visual_00","CQ_Starboard_VLS_Cell_006_Hatch_Visual_00","CQ_Starboard_VLS_Cell_007_Hatch_Visual_00","CQ_Starboard_VLS_Cell_008_Hatch_Visual_00","CQ_Starboard_VLS_Cell_009_Hatch_Visual_00","CQ_Starboard_VLS_Cell_010_Hatch_Visual_00","CQ_Starboard_VLS_Cell_011_Hatch_Visual_00","CQ_Starboard_VLS_Cell_012_Hatch_Visual_00","CQ_Starboard_VLS_Cell_013_Hatch_Visual_00","CQ_Starboard_VLS_Cell_014_Hatch_Visual_00","CQ_Starboard_VLS_Cell_015_Hatch_Visual_00","CQ_Starboard_VLS_Cell_016_Hatch_Visual_00","CQ_Starboard_VLS_Cell_017_Hatch_Visual_00","CQ_Starboard_VLS_Cell_018_Hatch_Visual_00"},new string[]{"ACQ_WD3_077","ACQ_WD3_078"},new string[]{"WeaponSystem3"}),new WeaponVisual("Side VLS 2","WeaponSystem4",new string[]{"CQ_Port_VLS_Cell_019_Hatch_Visual_00","CQ_Port_VLS_Cell_020_Hatch_Visual_00","CQ_Port_VLS_Cell_021_Hatch_Visual_00","CQ_Port_VLS_Cell_022_Hatch_Visual_00","CQ_Port_VLS_Cell_023_Hatch_Visual_00","CQ_Port_VLS_Cell_024_Hatch_Visual_00","CQ_Port_VLS_Cell_025_Hatch_Visual_00","CQ_Port_VLS_Cell_026_Hatch_Visual_00","CQ_Port_VLS_Cell_027_Hatch_Visual_00","CQ_Port_VLS_Cell_028_Hatch_Visual_00","CQ_Port_VLS_Cell_029_Hatch_Visual_00","CQ_Port_VLS_Cell_030_Hatch_Visual_00","CQ_Port_VLS_Cell_031_Hatch_Visual_00","CQ_Port_VLS_Cell_032_Hatch_Visual_00","CQ_Port_VLS_Cell_033_Hatch_Visual_00","CQ_Port_VLS_Cell_034_Hatch_Visual_00","CQ_Port_VLS_Cell_035_Hatch_Visual_00","CQ_Port_VLS_Cell_036_Hatch_Visual_00","CQ_Starboard_VLS_Cell_019_Hatch_Visual_00","CQ_Starboard_VLS_Cell_020_Hatch_Visual_00","CQ_Starboard_VLS_Cell_021_Hatch_Visual_00","CQ_Starboard_VLS_Cell_022_Hatch_Visual_00","CQ_Starboard_VLS_Cell_023_Hatch_Visual_00","CQ_Starboard_VLS_Cell_024_Hatch_Visual_00","CQ_Starboard_VLS_Cell_025_Hatch_Visual_00","CQ_Starboard_VLS_Cell_026_Hatch_Visual_00","CQ_Starboard_VLS_Cell_027_Hatch_Visual_00","CQ_Starboard_VLS_Cell_028_Hatch_Visual_00","CQ_Starboard_VLS_Cell_029_Hatch_Visual_00","CQ_Starboard_VLS_Cell_030_Hatch_Visual_00","CQ_Starboard_VLS_Cell_031_Hatch_Visual_00","CQ_Starboard_VLS_Cell_032_Hatch_Visual_00","CQ_Starboard_VLS_Cell_033_Hatch_Visual_00","CQ_Starboard_VLS_Cell_034_Hatch_Visual_00","CQ_Starboard_VLS_Cell_035_Hatch_Visual_00","CQ_Starboard_VLS_Cell_036_Hatch_Visual_00"},new string[]{"ACQ_WD4_079","ACQ_WD4_080"},new string[]{"WeaponSystem4"}),new WeaponVisual("Dart bridge","WeaponSystem5",new string[]{"CQ_Bridge_Cell_01_Cover_Control_Visual_00","CQ_Bridge_Cell_02_Cover_Control_Visual_00","CQ_Bridge_Cell_03_Cover_Control_Visual_00","CQ_Bridge_Cell_04_Cover_Control_Visual_00","CQ_Bridge_Cell_05_Cover_Control_Visual_00","CQ_Bridge_Cell_06_Cover_Control_Visual_00","CQ_Bridge_Cell_07_Cover_Control_Visual_00","CQ_Bridge_Cell_08_Cover_Control_Visual_00","CQ_Bridge_Cell_09_Cover_Control_Visual_00","CQ_Bridge_Cell_10_Cover_Control_Visual_00","CQ_Bridge_Cell_11_Cover_Control_Visual_00","CQ_Bridge_Cell_12_Cover_Control_Visual_00","CQ_Bridge_Cell_13_Cover_Control_Visual_00","CQ_Bridge_Cell_14_Cover_Control_Visual_00","CQ_Bridge_Cell_15_Cover_Control_Visual_00","CQ_Bridge_Cell_16_Cover_Control_Visual_00","CQ_Bridge_Cell_17_Cover_Control_Visual_00","CQ_Bridge_Cell_18_Cover_Control_Visual_00","CQ_Bridge_Cell_19_Cover_Control_Visual_00","CQ_Bridge_Cell_20_Cover_Control_Visual_00","CQ_Bridge_Cell_21_Cover_Control_Visual_00","CQ_Dart_Bridge_Elevation_Visual_00","CQ_Dart_Bridge_Traverse_Visual_00"},new string[]{"ACQ_WD5_081"},new string[]{"WeaponSystem5"}),new WeaponVisual("Dart hangar","WeaponSystem6",new string[]{"CQ_Dart_Hangars_Elevation_Visual_00","CQ_Dart_Hangars_Traverse_Visual_00","CQ_Hangars_Cell_01_Cover_Control_Visual_00","CQ_Hangars_Cell_02_Cover_Control_Visual_00","CQ_Hangars_Cell_03_Cover_Control_Visual_00","CQ_Hangars_Cell_04_Cover_Control_Visual_00","CQ_Hangars_Cell_05_Cover_Control_Visual_00","CQ_Hangars_Cell_06_Cover_Control_Visual_00","CQ_Hangars_Cell_07_Cover_Control_Visual_00","CQ_Hangars_Cell_08_Cover_Control_Visual_00","CQ_Hangars_Cell_09_Cover_Control_Visual_00","CQ_Hangars_Cell_10_Cover_Control_Visual_00","CQ_Hangars_Cell_11_Cover_Control_Visual_00","CQ_Hangars_Cell_12_Cover_Control_Visual_00","CQ_Hangars_Cell_13_Cover_Control_Visual_00","CQ_Hangars_Cell_14_Cover_Control_Visual_00","CQ_Hangars_Cell_15_Cover_Control_Visual_00","CQ_Hangars_Cell_16_Cover_Control_Visual_00","CQ_Hangars_Cell_17_Cover_Control_Visual_00","CQ_Hangars_Cell_18_Cover_Control_Visual_00","CQ_Hangars_Cell_19_Cover_Control_Visual_00","CQ_Hangars_Cell_20_Cover_Control_Visual_00","CQ_Hangars_Cell_21_Cover_Control_Visual_00"},new string[]{"ACQ_WD6_082"},new string[]{"WeaponSystem6"}),new WeaponVisual("Harpoon P1","WeaponSystem7",new string[]{"CQ_Harpoon_01_01_Caps_Visual_00","CQ_Harpoon_01_02_Caps_Visual_00","CQ_Harpoon_01_03_Caps_Visual_00","CQ_Harpoon_01_04_Caps_Visual_00","CQ_Harpoon_01_05_Caps_Visual_00","CQ_Harpoon_01_06_Caps_Visual_00","ACQ_Rack7_083","ACQ_Rack7_084","ACQ_Rack7_085","ACQ_Rack7_086","ACQ_Rack7_087","ACQ_Rack7_088"},new string[]{"ACQ_WD7_089","ACQ_WD7_090","ACQ_WD7_091","ACQ_WD7_092","ACQ_WD7_093","ACQ_WD7_094","ACQ_WD7_095","ACQ_WD7_096"},new string[]{"WeaponSystem7"}),new WeaponVisual("Harpoon S1","WeaponSystem8",new string[]{"CQ_Harpoon_02_01_Caps_Visual_00","CQ_Harpoon_02_02_Caps_Visual_00","CQ_Harpoon_02_03_Caps_Visual_00","CQ_Harpoon_02_04_Caps_Visual_00","CQ_Harpoon_02_05_Caps_Visual_00","CQ_Harpoon_02_06_Caps_Visual_00","ACQ_Rack8_097","ACQ_Rack8_098","ACQ_Rack8_099","ACQ_Rack8_100","ACQ_Rack8_101","ACQ_Rack8_102","ACQ_Rack8_103"},new string[]{"ACQ_WD8_104","ACQ_WD8_105","ACQ_WD8_106","ACQ_WD8_107","ACQ_WD8_108","ACQ_WD8_109","ACQ_WD8_110","ACQ_WD8_111","ACQ_WD8_112"},new string[]{"WeaponSystem8"}),new WeaponVisual("Harpoon P2","WeaponSystem9",new string[]{"CQ_Harpoon_03_01_Caps_Visual_00","CQ_Harpoon_03_02_Caps_Visual_00","CQ_Harpoon_03_03_Caps_Visual_00","CQ_Harpoon_03_04_Caps_Visual_00","CQ_Harpoon_03_05_Caps_Visual_00","CQ_Harpoon_03_06_Caps_Visual_00","ACQ_Rack9_113","ACQ_Rack9_114","ACQ_Rack9_115","ACQ_Rack9_116","ACQ_Rack9_117","ACQ_Rack9_118"},new string[]{"ACQ_WD9_119","ACQ_WD9_120","ACQ_WD9_121","ACQ_WD9_122","ACQ_WD9_123","ACQ_WD9_124","ACQ_WD9_125","ACQ_WD9_126"},new string[]{"WeaponSystem9"}),new WeaponVisual("Harpoon S2","WeaponSystem10",new string[]{"CQ_Harpoon_04_01_Caps_Visual_00","CQ_Harpoon_04_02_Caps_Visual_00","CQ_Harpoon_04_03_Caps_Visual_00","CQ_Harpoon_04_04_Caps_Visual_00","CQ_Harpoon_04_05_Caps_Visual_00","CQ_Harpoon_04_06_Caps_Visual_00","ACQ_Rack10_127","ACQ_Rack10_128","ACQ_Rack10_129","ACQ_Rack10_130","ACQ_Rack10_131","ACQ_Rack10_132"},new string[]{"ACQ_WD10_133","ACQ_WD10_134","ACQ_WD10_135","ACQ_WD10_136","ACQ_WD10_137","ACQ_WD10_138","ACQ_WD10_139","ACQ_WD10_140"},new string[]{"WeaponSystem10"}),new WeaponVisual("Harpoon P3","WeaponSystem11",new string[]{"CQ_Harpoon_05_01_Caps_Visual_00","CQ_Harpoon_05_02_Caps_Visual_00","CQ_Harpoon_05_03_Caps_Visual_00","CQ_Harpoon_05_04_Caps_Visual_00","CQ_Harpoon_05_05_Caps_Visual_00","CQ_Harpoon_05_06_Caps_Visual_00","ACQ_Rack11_141","ACQ_Rack11_142","ACQ_Rack11_143","ACQ_Rack11_144","ACQ_Rack11_145","ACQ_Rack11_146"},new string[]{"ACQ_WD11_147","ACQ_WD11_148","ACQ_WD11_149","ACQ_WD11_150","ACQ_WD11_151","ACQ_WD11_152","ACQ_WD11_153","ACQ_WD11_154"},new string[]{"WeaponSystem11"}),new WeaponVisual("Harpoon S3","WeaponSystem12",new string[]{"CQ_Harpoon_06_01_Caps_Visual_00","CQ_Harpoon_06_02_Caps_Visual_00","CQ_Harpoon_06_03_Caps_Visual_00","CQ_Harpoon_06_04_Caps_Visual_00","CQ_Harpoon_06_05_Caps_Visual_00","CQ_Harpoon_06_06_Caps_Visual_00","ACQ_Rack12_155","ACQ_Rack12_156","ACQ_Rack12_157","ACQ_Rack12_158","ACQ_Rack12_159","ACQ_Rack12_160"},new string[]{"ACQ_WD12_161","ACQ_WD12_162","ACQ_WD12_163","ACQ_WD12_164","ACQ_WD12_165","ACQ_WD12_166","ACQ_WD12_167","ACQ_WD12_168"},new string[]{"WeaponSystem12"}),new WeaponVisual("Port torpedo","WeaponSystem13",new string[]{"CQ_Torpedo_Hatch_Port_Visual_00"},new string[]{"ACQ_WD13_169"},new string[]{"WeaponSystem13"}),new WeaponVisual("Starboard torpedo","WeaponSystem14",new string[]{"CQ_Torpedo_Hatch_Starboard_Visual_00"},new string[]{"ACQ_WD14_170"},new string[]{"WeaponSystem14"}),new WeaponVisual("CIWS forward P","WeaponSystem16",new string[]{"CQ_CIWS_Forward_Port_Elevation","CQ_CIWS_Forward_Port_Elevation_Phalanx_1","CQ_CIWS_Forward_Port_Elevation_Phalanx_2","CQ_CIWS_Forward_Port_Elevation_Phalanx_3","CQ_CIWS_Forward_Port_Elevation_Phalanx_5","CQ_CIWS_Forward_Port_Elevation_Phalanx_6","CQ_CIWS_Forward_Port_Traverse_Phalanx_1","CQ_CIWS_Forward_Port_Traverse_Phalanx_2","CQ_CIWS_Forward_Port_Traverse_Phalanx_4"},new string[]{"ACQ_WD16_171","ACQ_WD16_172","ACQ_WD16_173","ACQ_WD16_174","ACQ_WD16_175","ACQ_WD16_176"},new string[]{"WeaponSystem16"}),new WeaponVisual("CIWS forward S","WeaponSystem17",new string[]{"CQ_CIWS_Forward_Starboard_Elevation","CQ_CIWS_Forward_Starboard_Elevation_Phalanx_1","CQ_CIWS_Forward_Starboard_Elevation_Phalanx_2","CQ_CIWS_Forward_Starboard_Elevation_Phalanx_3","CQ_CIWS_Forward_Starboard_Elevation_Phalanx_5","CQ_CIWS_Forward_Starboard_Elevation_Phalanx_6","CQ_CIWS_Forward_Starboard_Traverse_Phalanx_1","CQ_CIWS_Forward_Starboard_Traverse_Phalanx_2","CQ_CIWS_Forward_Starboard_Traverse_Phalanx_4"},new string[]{"ACQ_WD17_177","ACQ_WD17_178","ACQ_WD17_179","ACQ_WD17_180","ACQ_WD17_181","ACQ_WD17_182"},new string[]{"WeaponSystem17"}),new WeaponVisual("CIWS midships","WeaponSystem18",new string[]{"CQ_CIWS_Behind_Tower_Elevation","CQ_CIWS_Behind_Tower_Elevation_Phalanx_1","CQ_CIWS_Behind_Tower_Elevation_Phalanx_2","CQ_CIWS_Behind_Tower_Elevation_Phalanx_3","CQ_CIWS_Behind_Tower_Elevation_Phalanx_5","CQ_CIWS_Behind_Tower_Elevation_Phalanx_6","CQ_CIWS_Behind_Tower_Traverse_Phalanx_1","CQ_CIWS_Behind_Tower_Traverse_Phalanx_2","CQ_CIWS_Behind_Tower_Traverse_Phalanx_4"},new string[]{"ACQ_WD18_183","ACQ_WD18_184","ACQ_WD18_185","ACQ_WD18_186","ACQ_WD18_187","ACQ_WD18_188"},new string[]{"WeaponSystem18"}),new WeaponVisual("CIWS aft P","WeaponSystem19",new string[]{"CQ_CIWS_Aft_Port_Elevation","CQ_CIWS_Aft_Port_Elevation_Phalanx_1","CQ_CIWS_Aft_Port_Elevation_Phalanx_2","CQ_CIWS_Aft_Port_Elevation_Phalanx_3","CQ_CIWS_Aft_Port_Elevation_Phalanx_5","CQ_CIWS_Aft_Port_Elevation_Phalanx_6","CQ_CIWS_Aft_Port_Traverse_Phalanx_1","CQ_CIWS_Aft_Port_Traverse_Phalanx_2","CQ_CIWS_Aft_Port_Traverse_Phalanx_4"},new string[]{"ACQ_WD19_189","ACQ_WD19_190","ACQ_WD19_191","ACQ_WD19_192","ACQ_WD19_193","ACQ_WD19_194"},new string[]{"WeaponSystem19"}),new WeaponVisual("CIWS aft S","WeaponSystem20",new string[]{"CQ_CIWS_Aft_Starboard_Elevation","CQ_CIWS_Aft_Starboard_Elevation_Phalanx_1","CQ_CIWS_Aft_Starboard_Elevation_Phalanx_2","CQ_CIWS_Aft_Starboard_Elevation_Phalanx_3","CQ_CIWS_Aft_Starboard_Elevation_Phalanx_5","CQ_CIWS_Aft_Starboard_Elevation_Phalanx_6","CQ_CIWS_Aft_Starboard_Traverse_Phalanx_1","CQ_CIWS_Aft_Starboard_Traverse_Phalanx_2","CQ_CIWS_Aft_Starboard_Traverse_Phalanx_4"},new string[]{"ACQ_WD20_195","ACQ_WD20_196","ACQ_WD20_197","ACQ_WD20_198","ACQ_WD20_199","ACQ_WD20_200"},new string[]{"WeaponSystem20"})};}
 }
}
