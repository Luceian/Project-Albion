using System;
using System.Collections.Generic;
using SeaPower;
using UnityEngine;
namespace AlbionFleetDamage.Endeavour {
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
  internal readonly Room[] Rooms={new Room("A","Aviation workshop",true,-14f,3),new Room("B","Pump room",false,-64.5f,4),new Room("C","Island bridge",false,31.8f,2),new Room("D","Hangar",true,-91.5f,5),new Room("E","Damage control stores",true,45f,2),new Room("F","Electrical switchroom",false,9f,3)};
  internal static readonly string[] RoomParts=new string[]{"AED_A_State0_055","AED_A_State0_056","AED_A_State0_057","AED_A_State0_058","AED_A_State0_059","AED_B_State0_060","AED_B_State0_061","AED_B_State0_062","AED_B_State0_063","AED_B_State0_064","AED_B_State0_065","AED_C_State0_066","AED_C_State0_067","AED_C_State0_068","AED_C_State0_069","AED_C_State0_070","AED_D_State0_071","AED_D_State0_072","AED_D_State0_073","AED_D_State0_074","AED_D_State0_075","AED_D_State0_076","AED_E_State0_077","AED_E_State0_078","AED_E_State0_079","AED_E_State0_080","AED_E_State0_081","AED_E_State0_082","AED_F_State0_083","AED_F_State0_084","AED_F_State0_085","AED_F_State0_086","AED_F_State0_087","AED_A_State1_088","AED_A_State1_089","AED_A_State1_090","AED_A_State1_091","AED_A_State1_092","AED_B_State1_093","AED_B_State1_094","AED_B_State1_095","AED_B_State1_096","AED_B_State1_097","AED_B_State1_098","AED_C_State1_099","AED_C_State1_100","AED_C_State1_101","AED_C_State1_102","AED_C_State1_103","AED_D_State1_104","AED_D_State1_105","AED_D_State1_106","AED_D_State1_107","AED_D_State1_108","AED_D_State1_109","AED_E_State1_110","AED_E_State1_111","AED_E_State1_112","AED_E_State1_113","AED_E_State1_114","AED_E_State1_115","AED_F_State1_116","AED_F_State1_117","AED_F_State1_118","AED_F_State1_119","AED_F_State1_120","AED_A_State2_121","AED_A_State2_122","AED_A_State2_123","AED_A_State2_124","AED_A_State2_125","AED_B_State2_126","AED_B_State2_127","AED_B_State2_128","AED_B_State2_129","AED_B_State2_130","AED_B_State2_131","AED_C_State2_132","AED_C_State2_133","AED_C_State2_134","AED_C_State2_135","AED_C_State2_136","AED_D_State2_137","AED_D_State2_138","AED_D_State2_139","AED_D_State2_140","AED_D_State2_141","AED_D_State2_142","AED_E_State2_143","AED_E_State2_144","AED_E_State2_145","AED_E_State2_146","AED_E_State2_147","AED_E_State2_148","AED_F_State2_149","AED_F_State2_150","AED_F_State2_151","AED_F_State2_152","AED_F_State2_153","AED_A_State3_154","AED_A_State3_155","AED_A_State3_156","AED_A_State3_157","AED_A_State3_158","AED_B_State3_159","AED_B_State3_160","AED_B_State3_161","AED_B_State3_162","AED_B_State3_163","AED_B_State3_164","AED_C_State3_165","AED_C_State3_166","AED_C_State3_167","AED_C_State3_168","AED_D_State3_169","AED_D_State3_170","AED_D_State3_171","AED_D_State3_172","AED_D_State3_173","AED_D_State3_174","AED_E_State3_175","AED_E_State3_176","AED_E_State3_177","AED_E_State3_178","AED_E_State3_179","AED_E_State3_180","AED_F_State3_181","AED_F_State3_182","AED_F_State3_183","AED_F_State3_184","AED_F_State3_185"};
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
     if(t==null||!t.name.StartsWith("AED_",StringComparison.OrdinalIgnoreCase))continue;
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
    string name="AED_"+r.Key+"_State"+i;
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
    // Endeavour's native five bow-to-stern slots. Derive from the full collider,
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
    if(!added.Add(r))continue;replacements.Add(r);if(PartNames[i].StartsWith("AED_Wreck_"))wreck.Add(r);
    if(Tints[i]!=1){foreach(var m in r.materials){materials.Add(m);if(m.HasProperty("_Color"))m.SetColor("_Color",new Color(Tints[i],Tints[i],Tints[i],1));else Entry.Log.LogWarning("Wreck tint unavailable on "+m.name);}}
   }
   foreach(var r in Meshes(Owner.gameObject))if(!added.Contains(r)){Remember(r);originals.Add(r);}
   foreach(var w in Weapons){foreach(var n in w.Original)foreach(var r in Meshes(Find(n)))if(!added.Contains(r)&&!w.Before.Contains(r))w.Before.Add(r);foreach(var n in w.Replacement)w.After.AddRange(Meshes(Find(n)));}
   Ready=true;Entry.Trace(Owner.DisplayNameFull+": hull wreck independently bound, "+originals.Count+" original renderers, "+replacements.Count+" replacement renderers; weapon groups bound="+mapped+"/9");Apply();return true;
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
   Status=Owner.IsDestroyed?"Native ship destruction: full wreck":"Hull wreck ready; weapon groups bound "+mapped+"/9";
  }
  void Restore(){foreach(var kv in initial)if(kv.Key!=null)kv.Key.forceRenderingOff=kv.Value;Set(replacements,false);HideGenerated();}
  void OnDestroy(){Restore();foreach(var m in materials)if(m!=null)Destroy(m);materials.Clear();Owner=null;}

static readonly string[] PartNames=new string[]{"AED_WD1_004","AED_WD1_005","AED_WD2_006","AED_WD2_007","AED_WD3_008","AED_WD4_009","AED_WD4_010","AED_WD4_011","AED_WD4_012","AED_WD5_013","AED_WD5_014","AED_WD6_015","AED_WD7_016","AED_WD8_017","AED_WD9_018","AED_Wreck_019","AED_Wreck_020","AED_Wreck_021","AED_Wreck_022","AED_Wreck_023","AED_Wreck_024","AED_Wreck_025","AED_Wreck_026","AED_Wreck_027","AED_Wreck_028","AED_Wreck_029","AED_Wreck_030","AED_Wreck_031","AED_Wreck_032","AED_Wreck_033","AED_Wreck_034","AED_Wreck_035","AED_Wreck_036","AED_Wreck_037","AED_Wreck_038","AED_Wreck_039","AED_Wreck_040","AED_Wreck_041","AED_Wreck_042","AED_Wreck_043","AED_Wreck_044","AED_Wreck_045","AED_Wreck_046","AED_Wreck_047","AED_Wreck_048","AED_Wreck_049","AED_Wreck_050","AED_Wreck_051","AED_Wreck_052","AED_Wreck_053","AED_Wreck_054"};
static readonly float[] Tints=new float[]{0.65f,1.0f,0.65f,1.0f,0.65f,0.65f,1.0f,0.65f,0.65f,0.65f,1.0f,0.65f,0.65f,0.65f,0.65f,0.65f,0.65f,1.0f,1.0f,0.65f,0.65f,0.65f,0.65f,0.65f,0.65f,0.65f,0.65f,0.65f,0.65f,0.65f,0.65f,0.65f,0.65f,0.65f,0.65f,0.65f,0.65f,0.65f,0.65f,0.65f,0.65f,0.65f,0.65f,0.65f,0.65f,1.0f,1.0f,1.0f,0.65f,0.65f,0.65f};
static WeaponVisual[] MakeWeapons(){return new WeaponVisual[]{new WeaponVisual("After VLS bank","WeaponSystem1",new string[]{"ACT_VLS_01_Visual_00","ACT_VLS_02_Visual_00","ACT_VLS_03_Visual_00","ACT_VLS_04_Visual_00","ACT_VLS_05_Visual_00","ACT_VLS_06_Visual_00","ACT_VLS_07_Visual_00","ACT_VLS_08_Visual_00","ACT_VLS_09_Visual_00","ACT_VLS_10_Visual_00","ACT_VLS_11_Visual_00","ACT_VLS_12_Visual_00","ACT_VLS_13_Visual_00","ACT_VLS_14_Visual_00","ACT_VLS_15_Visual_00","ACT_VLS_16_Visual_00","ACT_VLS_17_Visual_00","ACT_VLS_18_Visual_00"},new string[]{"AED_WD1_004","AED_WD1_005"},new string[]{"WeaponSystem1"}),new WeaponVisual("Forward VLS bank","WeaponSystem2",new string[]{"ACT_VLS_19_Visual_00","ACT_VLS_20_Visual_00","ACT_VLS_21_Visual_00","ACT_VLS_22_Visual_00","ACT_VLS_23_Visual_00","ACT_VLS_24_Visual_00","ACT_VLS_25_Visual_00","ACT_VLS_26_Visual_00","ACT_VLS_27_Visual_00","ACT_VLS_28_Visual_00","ACT_VLS_29_Visual_00","ACT_VLS_30_Visual_00","ACT_VLS_31_Visual_00","ACT_VLS_32_Visual_00","ACT_VLS_33_Visual_00","ACT_VLS_34_Visual_00","ACT_VLS_35_Visual_00","ACT_VLS_36_Visual_00"},new string[]{"AED_WD2_006","AED_WD2_007"},new string[]{"WeaponSystem2"}),new WeaponVisual("Dart","WeaponSystem3",new string[]{"ACT_Dart_Cap_01_Visual_00","ACT_Dart_Cap_02_Visual_00","ACT_Dart_Cap_03_Visual_00","ACT_Dart_Cap_04_Visual_00","ACT_Dart_Cap_05_Visual_00","ACT_Dart_Cap_06_Visual_00","ACT_Dart_Cap_07_Visual_00","ACT_Dart_Cap_08_Visual_00","ACT_Dart_Cap_09_Visual_00","ACT_Dart_Cap_10_Visual_00","ACT_Dart_Cap_11_Visual_00","ACT_Dart_Cap_12_Visual_00","ACT_Dart_Cap_13_Visual_00","ACT_Dart_Cap_14_Visual_00","ACT_Dart_Cap_15_Visual_00","ACT_Dart_Cap_16_Visual_00","ACT_Dart_Cap_17_Visual_00","ACT_Dart_Cap_18_Visual_00","ACT_Dart_Cap_19_Visual_00","ACT_Dart_Cap_20_Visual_00","ACT_Dart_Cap_21_Visual_00","ACT_Dart_Elevation_Visual_00","ACT_Dart_Traverse_Visual_00"},new string[]{"AED_WD3_008"},new string[]{"WeaponSystem3"}),new WeaponVisual("Arbalest","WeaponSystem4",new string[]{"ACT_Arbalest_Cap_01_Visual_00","ACT_Arbalest_Cap_02_Visual_00","ACT_Arbalest_Cap_03_Visual_00","ACT_Arbalest_Cap_04_Visual_00","AED_Rack4_000","AED_Rack4_001","AED_Rack4_002","AED_Rack4_003"},new string[]{"AED_WD4_009","AED_WD4_010","AED_WD4_011","AED_WD4_012"},new string[]{"WeaponSystem4"}),new WeaponVisual("Main gun","WeaponSystem5",new string[]{"ACT_Gun_Elevation_Visual_00","ACT_Gun_Traverse_Visual_00"},new string[]{"AED_WD5_013","AED_WD5_014"},new string[]{"WeaponSystem5","WeaponSystem5Default","WeaponSystem5ALB_PENDRAGON_AUTO","WeaponSystem5ALB_PENDRAGON_LR"}),new WeaponVisual("Bridge Phalanx","WeaponSystem6",new string[]{"ACT_CIWS_Bridge_Elevation_Visual_00","ACT_CIWS_Bridge_Traverse_Visual_00"},new string[]{"AED_WD6_015"},new string[]{"WeaponSystem6"}),new WeaponVisual("Island aft Phalanx","WeaponSystem7",new string[]{"ACT_CIWS_AftIsland_Elevation_Visual_00","ACT_CIWS_AftIsland_Traverse_Visual_00"},new string[]{"AED_WD7_016"},new string[]{"WeaponSystem7"}),new WeaponVisual("Stern starboard Phalanx","WeaponSystem8",new string[]{"ACT_CIWS_AftStarboard_Elevation_Visual_00","ACT_CIWS_AftStarboard_Traverse_Visual_00"},new string[]{"AED_WD8_017"},new string[]{"WeaponSystem8"}),new WeaponVisual("Stern port Phalanx","WeaponSystem9",new string[]{"ACT_CIWS_AftPort_Elevation_Visual_00","ACT_CIWS_AftPort_Traverse_Visual_00"},new string[]{"AED_WD9_018"},new string[]{"WeaponSystem9"})};}
 }
}
