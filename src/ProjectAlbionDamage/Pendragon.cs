using System;
using System.Collections.Generic;
using SeaPower;
using UnityEngine;
namespace AlbionFleetDamage.Pendragon {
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
  internal readonly Room[] Rooms={new Room("A","Railgun power",true,37.73f,2),new Room("B","Fire pumps",false,-67.12f,4),new Room("C","Bridge",false,-5.17f,3),new Room("D","Aft switchroom",true,-98f,5),new Room("E","Damage control",true,-24.69f,3),new Room("F","Forepeak stores",false,90.15f,1)};
  internal static readonly string[] RoomParts=new string[]{"APD_A_State0_118","APD_A_State0_119","APD_A_State0_120","APD_B_State0_121","APD_B_State0_122","APD_B_State0_123","APD_C_State0_124","APD_C_State0_125","APD_C_State0_126","APD_C_State0_127","APD_D_State0_128","APD_D_State0_129","APD_D_State0_130","APD_E_State0_131","APD_E_State0_132","APD_E_State0_133","APD_F_State0_134","APD_F_State0_135","APD_F_State0_136","APD_A_State1_137","APD_A_State1_138","APD_A_State1_139","APD_B_State1_140","APD_B_State1_141","APD_B_State1_142","APD_C_State1_143","APD_C_State1_144","APD_C_State1_145","APD_C_State1_146","APD_D_State1_147","APD_D_State1_148","APD_D_State1_149","APD_E_State1_150","APD_E_State1_151","APD_E_State1_152","APD_F_State1_153","APD_F_State1_154","APD_F_State1_155","APD_A_State2_156","APD_A_State2_157","APD_A_State2_158","APD_B_State2_159","APD_B_State2_160","APD_B_State2_161","APD_C_State2_162","APD_C_State2_163","APD_C_State2_164","APD_C_State2_165","APD_D_State2_166","APD_D_State2_167","APD_D_State2_168","APD_E_State2_169","APD_E_State2_170","APD_E_State2_171","APD_F_State2_172","APD_F_State2_173","APD_F_State2_174","APD_A_State3_175","APD_A_State3_176","APD_A_State3_177","APD_B_State3_178","APD_B_State3_179","APD_B_State3_180","APD_C_State3_181","APD_C_State3_182","APD_C_State3_183","APD_D_State3_184","APD_D_State3_185","APD_D_State3_186","APD_E_State3_187","APD_E_State3_188","APD_E_State3_189","APD_F_State3_190","APD_F_State3_191","APD_F_State3_192"};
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
     if(t==null||!t.name.StartsWith("APD_",StringComparison.OrdinalIgnoreCase))continue;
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
    string name="APD_"+r.Key+"_State"+i;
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
    // Pendragon's native five bow-to-stern slots. Derive from the full collider,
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

  // The carrier owns the task and aircraft. Do not cancel flights or remove an airborne helicopter.
  readonly Dictionary<Renderer,bool> embarked=new Dictionary<Renderer,bool>();
  float nextEmbarkedCheck;
  void RestoreEmbarked(){
   foreach(var kv in embarked)if(kv.Key!=null)kv.Key.forceRenderingOff=kv.Value;
   embarked.Clear();
  }
  void WreckDeck(bool whole){
   if(!whole){if(embarked.Count!=0)RestoreEmbarked();return;}
   if(Owner.VP==null)return;
   var d=Owner.VP._flightDeck;
   if(d==null)return;
   if(Owner.IsDestroyed)d.LaunchesDisabled=true;
   if(Time.unscaledTime<nextEmbarkedCheck)return;
   nextEmbarkedCheck=Time.unscaledTime+.12f;
   RestoreEmbarked();
   foreach(var task in d.FlightDeckTasks){
    var vehicle=task.Vehicle;
    if(vehicle==null||vehicle==Owner||!vehicle.transform.IsChildOf(Owner.transform))continue;
    foreach(var r in Meshes(vehicle.gameObject)){
     if(!embarked.ContainsKey(r))embarked.Add(r,r.forceRenderingOff);
     r.forceRenderingOff=true;
    }
   }
  }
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
    if(!added.Add(r))continue;replacements.Add(r);if(PartNames[i].StartsWith("APD_Wreck_"))wreck.Add(r);
    if(Tints[i]!=1){foreach(var m in r.materials){materials.Add(m);if(m.HasProperty("_Color"))m.SetColor("_Color",new Color(Tints[i],Tints[i],Tints[i],1));else Entry.Log.LogWarning("Wreck tint unavailable on "+m.name);}}
   }
   foreach(var r in Meshes(Owner.gameObject))if(!added.Contains(r)&&r.GetComponentInParent<ObjectBase>()==Owner){Remember(r);originals.Add(r);}
   foreach(var w in Weapons){foreach(var n in w.Original)foreach(var r in Meshes(Find(n)))if(!added.Contains(r)&&!w.Before.Contains(r))w.Before.Add(r);foreach(var n in w.Replacement)w.After.AddRange(Meshes(Find(n)));}
   Ready=true;Entry.Trace(Owner.DisplayNameFull+": hull wreck independently bound, "+originals.Count+" original renderers, "+replacements.Count+" replacement renderers; weapon groups bound="+mapped+"/"+Weapons.Length);Apply();return true;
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
   }WreckDeck(whole);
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
   Status=Owner.IsDestroyed?"Native ship destruction: full wreck":"Hull wreck ready; weapon groups bound "+mapped+"/"+Weapons.Length;
  }
  void Restore(){RestoreEmbarked();foreach(var kv in initial)if(kv.Key!=null)kv.Key.forceRenderingOff=kv.Value;Set(replacements,false);HideGenerated();}
  void OnDestroy(){Restore();foreach(var m in materials)if(m!=null)Destroy(m);materials.Clear();Owner=null;}

static readonly string[] PartNames=new string[]{"APD_WD1_000","APD_WD1_001","APD_WD1_002","APD_WD1_003","APD_WD1_004","APD_WD1_005","APD_WD2_006","APD_WD2_007","APD_WD2_008","APD_WD2_009","APD_WD2_010","APD_WD2_011","APD_WD3_012","APD_WD3_013","APD_WD3_014","APD_WD3_015","APD_WD3_016","APD_WD4_017","APD_WD4_018","APD_WD4_019","APD_WD4_020","APD_WD4_021","APD_WD5_022","APD_WD5_023","APD_WD5_024","APD_WD5_025","APD_WD5_026","APD_WD6_027","APD_WD6_028","APD_WD6_029","APD_WD6_030","APD_WD6_031","APD_WD7_032","APD_WD7_033","APD_WD7_034","APD_WD7_035","APD_WD7_036","APD_WD8_037","APD_WD8_038","APD_WD8_039","APD_WD8_040","APD_WD8_041","APD_WD8_042","APD_WD9_043","APD_WD9_044","APD_WD9_045","APD_WD9_046","APD_WD9_047","APD_WD9_048","APD_WD10_049","APD_WD10_050","APD_WD10_051","APD_WD10_052","APD_WD10_053","APD_WD10_054","APD_WD11_055","APD_WD11_056","APD_WD11_057","APD_WD11_058","APD_WD11_059","APD_WD11_060","APD_WD16_061","APD_WD16_062","APD_WD17_063","APD_WD17_064","APD_WD18_065","APD_WD18_066","APD_WD19_067","APD_WD19_068","APD_WD20_069","APD_WD20_070","APD_WD21_071","APD_WD21_072","APD_WD22_073","APD_WD22_074","APD_WD22_075","APD_WD23_076","APD_WD23_077","APD_WD23_078","APD_Wreck_079","APD_Wreck_080","APD_Wreck_081","APD_Wreck_082","APD_Wreck_083","APD_Wreck_084","APD_Wreck_085","APD_Wreck_086","APD_Wreck_087","APD_Wreck_088","APD_Wreck_089","APD_Wreck_090","APD_Wreck_091","APD_Wreck_092","APD_Wreck_093","APD_Wreck_094","APD_Wreck_095","APD_Wreck_096","APD_Wreck_097","APD_Wreck_098","APD_Wreck_099","APD_Wreck_100","APD_Wreck_101","APD_Wreck_102","APD_Wreck_103","APD_Wreck_104","APD_Wreck_105","APD_Wreck_106","APD_Wreck_107","APD_Wreck_108","APD_Wreck_109","APD_Wreck_110","APD_Wreck_111","APD_Wreck_112","APD_Wreck_113","APD_Wreck_114","APD_Wreck_115","APD_Wreck_116","APD_Wreck_117"};
static readonly float[] Tints=new float[]{0.65f,0.65f,0.65f,1.0f,0.65f,0.65f,0.65f,0.65f,0.65f,1.0f,0.65f,0.65f,0.65f,1.0f,0.65f,0.65f,0.65f,0.65f,1.0f,0.65f,0.65f,0.65f,0.65f,0.65f,0.65f,1.0f,0.65f,0.65f,0.65f,0.65f,1.0f,0.65f,0.65f,1.0f,0.65f,0.65f,0.65f,0.65f,0.65f,0.65f,0.65f,0.65f,1.0f,0.65f,0.65f,0.65f,0.65f,0.65f,1.0f,0.65f,0.65f,0.65f,0.65f,0.65f,1.0f,0.65f,0.65f,0.65f,0.65f,0.65f,1.0f,0.65f,1.0f,1.0f,0.65f,0.65f,1.0f,0.65f,1.0f,0.65f,1.0f,0.65f,1.0f,0.65f,0.65f,1.0f,0.65f,0.65f,1.0f,0.65f,1.0f,1.0f,0.65f,0.65f,0.65f,0.65f,0.65f,0.65f,0.65f,0.65f,0.65f,0.65f,0.65f,0.65f,0.65f,0.65f,0.65f,0.65f,0.65f,0.65f,0.65f,0.65f,0.65f,0.65f,0.65f,1.0f,1.0f,1.0f,1.0f,1.0f,1.0f,0.65f,0.65f,0.65f,0.65f,0.65f,0.65f,0.65f};
static WeaponVisual[] MakeWeapons(){return new WeaponVisual[]{new WeaponVisual("Fore railguns","WeaponSystem1",new string[]{"ABB_Main_1_Barrel_1_Visual_00","ABB_Main_1_Barrel_1_Visual_01","ABB_Main_1_Barrel_1_Visual_02","ABB_Main_1_Barrel_1_Visual_03","ABB_Main_1_Barrel_2_Visual_00","ABB_Main_1_Barrel_2_Visual_01","ABB_Main_1_Barrel_2_Visual_02","ABB_Main_1_Barrel_2_Visual_03","ABB_Main_1_Barrel_3_Visual_00","ABB_Main_1_Barrel_3_Visual_01","ABB_Main_1_Barrel_3_Visual_02","ABB_Main_1_Barrel_3_Visual_03","ABB_Main_1_Elevation_Visual_00","ABB_Main_1_Train_Visual_00","ABB_Main_1_Train_Visual_01","ABB_Main_1_Train_Visual_02","ABB_Main_1_Train_Visual_03"},new string[]{"APD_WD1_000","APD_WD1_001","APD_WD1_002","APD_WD1_003","APD_WD1_004","APD_WD1_005"},new string[]{"WeaponSystem1"}),new WeaponVisual("Raised railguns","WeaponSystem2",new string[]{"ABB_Main_2_Barrel_1_Visual_00","ABB_Main_2_Barrel_1_Visual_01","ABB_Main_2_Barrel_1_Visual_02","ABB_Main_2_Barrel_1_Visual_03","ABB_Main_2_Barrel_2_Visual_00","ABB_Main_2_Barrel_2_Visual_01","ABB_Main_2_Barrel_2_Visual_02","ABB_Main_2_Barrel_2_Visual_03","ABB_Main_2_Barrel_3_Visual_00","ABB_Main_2_Barrel_3_Visual_01","ABB_Main_2_Barrel_3_Visual_02","ABB_Main_2_Barrel_3_Visual_03","ABB_Main_2_Elevation_Visual_00","ABB_Main_2_Train_Visual_00","ABB_Main_2_Train_Visual_01","ABB_Main_2_Train_Visual_02","ABB_Main_2_Train_Visual_03"},new string[]{"APD_WD2_006","APD_WD2_007","APD_WD2_008","APD_WD2_009","APD_WD2_010","APD_WD2_011"},new string[]{"WeaponSystem2"}),new WeaponVisual("Aft railguns","WeaponSystem3",new string[]{"ABB_Main_3_Barrel_1_Visual_00","ABB_Main_3_Barrel_1_Visual_01","ABB_Main_3_Barrel_1_Visual_02","ABB_Main_3_Barrel_1_Visual_03","ABB_Main_3_Barrel_2_Visual_00","ABB_Main_3_Barrel_2_Visual_01","ABB_Main_3_Barrel_2_Visual_02","ABB_Main_3_Barrel_2_Visual_03","ABB_Main_3_Barrel_3_Visual_00","ABB_Main_3_Barrel_3_Visual_01","ABB_Main_3_Barrel_3_Visual_02","ABB_Main_3_Barrel_3_Visual_03","ABB_Main_3_Elevation_Visual_00","ABB_Main_3_Train_Visual_00","ABB_Main_3_Train_Visual_01","ABB_Main_3_Train_Visual_02","ABB_Main_3_Train_Visual_03"},new string[]{"APD_WD3_012","APD_WD3_013","APD_WD3_014","APD_WD3_015","APD_WD3_016"},new string[]{"WeaponSystem3"}),new WeaponVisual("Starboard fore secondary","WeaponSystem4",new string[]{"ABB_Secondary_1_Barrel_1_Visual_00","ABB_Secondary_1_Barrel_1_Visual_01","ABB_Secondary_1_Barrel_1_Visual_02","ABB_Secondary_1_Barrel_1_Visual_03","ABB_Secondary_1_Barrel_2_Visual_00","ABB_Secondary_1_Barrel_2_Visual_01","ABB_Secondary_1_Barrel_2_Visual_02","ABB_Secondary_1_Barrel_2_Visual_03","ABB_Secondary_1_Elevation_Visual_00","ABB_Secondary_1_Train_Visual_00","ABB_Secondary_1_Train_Visual_01"},new string[]{"APD_WD4_017","APD_WD4_018","APD_WD4_019","APD_WD4_020","APD_WD4_021"},new string[]{"WeaponSystem4"}),new WeaponVisual("Port fore secondary","WeaponSystem5",new string[]{"ABB_Secondary_2_Barrel_1_Visual_00","ABB_Secondary_2_Barrel_1_Visual_01","ABB_Secondary_2_Barrel_1_Visual_02","ABB_Secondary_2_Barrel_1_Visual_03","ABB_Secondary_2_Barrel_2_Visual_00","ABB_Secondary_2_Barrel_2_Visual_01","ABB_Secondary_2_Barrel_2_Visual_02","ABB_Secondary_2_Barrel_2_Visual_03","ABB_Secondary_2_Elevation_Visual_00","ABB_Secondary_2_Train_Visual_00","ABB_Secondary_2_Train_Visual_01"},new string[]{"APD_WD5_022","APD_WD5_023","APD_WD5_024","APD_WD5_025","APD_WD5_026"},new string[]{"WeaponSystem5"}),new WeaponVisual("Starboard aft secondary","WeaponSystem6",new string[]{"ABB_Secondary_3_Barrel_1_Visual_00","ABB_Secondary_3_Barrel_1_Visual_01","ABB_Secondary_3_Barrel_1_Visual_02","ABB_Secondary_3_Barrel_1_Visual_03","ABB_Secondary_3_Barrel_2_Visual_00","ABB_Secondary_3_Barrel_2_Visual_01","ABB_Secondary_3_Barrel_2_Visual_02","ABB_Secondary_3_Barrel_2_Visual_03","ABB_Secondary_3_Elevation_Visual_00","ABB_Secondary_3_Train_Visual_00","ABB_Secondary_3_Train_Visual_01"},new string[]{"APD_WD6_027","APD_WD6_028","APD_WD6_029","APD_WD6_030","APD_WD6_031"},new string[]{"WeaponSystem6"}),new WeaponVisual("Port aft secondary","WeaponSystem7",new string[]{"ABB_Secondary_4_Barrel_1_Visual_00","ABB_Secondary_4_Barrel_1_Visual_01","ABB_Secondary_4_Barrel_1_Visual_02","ABB_Secondary_4_Barrel_1_Visual_03","ABB_Secondary_4_Barrel_2_Visual_00","ABB_Secondary_4_Barrel_2_Visual_01","ABB_Secondary_4_Barrel_2_Visual_02","ABB_Secondary_4_Barrel_2_Visual_03","ABB_Secondary_4_Elevation_Visual_00","ABB_Secondary_4_Train_Visual_00","ABB_Secondary_4_Train_Visual_01"},new string[]{"APD_WD7_032","APD_WD7_033","APD_WD7_034","APD_WD7_035","APD_WD7_036"},new string[]{"WeaponSystem7"}),new WeaponVisual("Starboard fore CIWS","WeaponSystem8",new string[]{"ABB_CIWS_1_Elevation_Visual_00","ABB_CIWS_1_Elevation_Visual_01","ABB_CIWS_1_Elevation_Visual_02","ABB_CIWS_1_Elevation_Visual_03","ABB_CIWS_1_Elevation_Visual_04","ABB_CIWS_1_Elevation_Visual_05","ABB_CIWS_1_Train_Visual_00","ABB_CIWS_1_Train_Visual_01","ABB_CIWS_1_Train_Visual_02","ABB_CIWS_1_Train_Visual_03"},new string[]{"APD_WD8_037","APD_WD8_038","APD_WD8_039","APD_WD8_040","APD_WD8_041","APD_WD8_042"},new string[]{"WeaponSystem8"}),new WeaponVisual("Port fore CIWS","WeaponSystem9",new string[]{"ABB_CIWS_2_Elevation_Visual_00","ABB_CIWS_2_Elevation_Visual_01","ABB_CIWS_2_Elevation_Visual_02","ABB_CIWS_2_Elevation_Visual_03","ABB_CIWS_2_Elevation_Visual_04","ABB_CIWS_2_Elevation_Visual_05","ABB_CIWS_2_Train_Visual_00","ABB_CIWS_2_Train_Visual_01","ABB_CIWS_2_Train_Visual_02","ABB_CIWS_2_Train_Visual_03"},new string[]{"APD_WD9_043","APD_WD9_044","APD_WD9_045","APD_WD9_046","APD_WD9_047","APD_WD9_048"},new string[]{"WeaponSystem9"}),new WeaponVisual("Starboard aft CIWS","WeaponSystem10",new string[]{"ABB_CIWS_3_Elevation_Visual_00","ABB_CIWS_3_Elevation_Visual_01","ABB_CIWS_3_Elevation_Visual_02","ABB_CIWS_3_Elevation_Visual_03","ABB_CIWS_3_Elevation_Visual_04","ABB_CIWS_3_Elevation_Visual_05","ABB_CIWS_3_Train_Visual_00","ABB_CIWS_3_Train_Visual_01","ABB_CIWS_3_Train_Visual_02","ABB_CIWS_3_Train_Visual_03"},new string[]{"APD_WD10_049","APD_WD10_050","APD_WD10_051","APD_WD10_052","APD_WD10_053","APD_WD10_054"},new string[]{"WeaponSystem10"}),new WeaponVisual("Port aft CIWS","WeaponSystem11",new string[]{"ABB_CIWS_4_Elevation_Visual_00","ABB_CIWS_4_Elevation_Visual_01","ABB_CIWS_4_Elevation_Visual_02","ABB_CIWS_4_Elevation_Visual_03","ABB_CIWS_4_Elevation_Visual_04","ABB_CIWS_4_Elevation_Visual_05","ABB_CIWS_4_Train_Visual_00","ABB_CIWS_4_Train_Visual_01","ABB_CIWS_4_Train_Visual_02","ABB_CIWS_4_Train_Visual_03"},new string[]{"APD_WD11_055","APD_WD11_056","APD_WD11_057","APD_WD11_058","APD_WD11_059","APD_WD11_060"},new string[]{"WeaponSystem11"}),new WeaponVisual("Port aft VLS","WeaponSystem16",new string[]{"ABB_VLS_Hatch_01_Visual_00","ABB_VLS_Hatch_02_Visual_00","ABB_VLS_Hatch_03_Visual_00","ABB_VLS_Hatch_04_Visual_00","ABB_VLS_Hatch_05_Visual_00","ABB_VLS_Hatch_06_Visual_00","ABB_VLS_Hatch_07_Visual_00","ABB_VLS_Hatch_08_Visual_00","ABB_VLS_Hatch_09_Visual_00","ABB_VLS_Hatch_10_Visual_00","ABB_VLS_Hatch_11_Visual_00","ABB_VLS_Hatch_12_Visual_00","ABB_VLS_Hatch_13_Visual_00","ABB_VLS_Hatch_14_Visual_00","ABB_VLS_Hatch_15_Visual_00","ABB_VLS_Hatch_16_Visual_00","ABB_VLS_Hatch_17_Visual_00","ABB_VLS_Hatch_18_Visual_00","ABB_VLS_Hatch_19_Visual_00","ABB_VLS_Hatch_20_Visual_00","ABB_VLS_Hatch_21_Visual_00","ABB_VLS_Hatch_22_Visual_00","ABB_VLS_Hatch_23_Visual_00","ABB_VLS_Hatch_24_Visual_00","ABB_VLS_Hatch_25_Visual_00","ABB_VLS_Hatch_26_Visual_00","ABB_VLS_Hatch_27_Visual_00","ABB_VLS_Hatch_28_Visual_00","ABB_VLS_Hatch_29_Visual_00","ABB_VLS_Hatch_30_Visual_00","ABB_VLS_Hatch_31_Visual_00","ABB_VLS_Hatch_32_Visual_00","ABB_VLS_Hatch_33_Visual_00","ABB_VLS_Hatch_34_Visual_00","ABB_VLS_Hatch_35_Visual_00","ABB_VLS_Hatch_36_Visual_00","ABB_VLS_Hatch_37_Visual_00","ABB_VLS_Hatch_38_Visual_00","ABB_VLS_Hatch_39_Visual_00","ABB_VLS_Hatch_40_Visual_00","ABB_VLS_Hatch_41_Visual_00","ABB_VLS_Hatch_42_Visual_00","ABB_VLS_Hatch_43_Visual_00","ABB_VLS_Hatch_44_Visual_00","ABB_VLS_Hatch_45_Visual_00","ABB_VLS_Hatch_46_Visual_00","ABB_VLS_Hatch_47_Visual_00","ABB_VLS_Hatch_48_Visual_00","ABB_VLS_Hatch_49_Visual_00","ABB_VLS_Hatch_50_Visual_00","ABB_VLS_Hatch_51_Visual_00","ABB_VLS_Hatch_52_Visual_00","ABB_VLS_Hatch_53_Visual_00","ABB_VLS_Hatch_54_Visual_00","ABB_VLS_Hatch_55_Visual_00","ABB_VLS_Hatch_56_Visual_00","ABB_VLS_Hatch_57_Visual_00","ABB_VLS_Hatch_58_Visual_00","ABB_VLS_Hatch_59_Visual_00","ABB_VLS_Hatch_60_Visual_00","ABB_VLS_Hatch_61_Visual_00","ABB_VLS_Hatch_62_Visual_00","ABB_VLS_Hatch_63_Visual_00","ABB_VLS_Hatch_64_Visual_00"},new string[]{"APD_WD16_061","APD_WD16_062"},new string[]{"WeaponSystem16"}),new WeaponVisual("Port middle VLS","WeaponSystem17",new string[]{"ABB_VLS_Hatch_100_Visual_00","ABB_VLS_Hatch_101_Visual_00","ABB_VLS_Hatch_102_Visual_00","ABB_VLS_Hatch_103_Visual_00","ABB_VLS_Hatch_104_Visual_00","ABB_VLS_Hatch_105_Visual_00","ABB_VLS_Hatch_106_Visual_00","ABB_VLS_Hatch_107_Visual_00","ABB_VLS_Hatch_108_Visual_00","ABB_VLS_Hatch_109_Visual_00","ABB_VLS_Hatch_110_Visual_00","ABB_VLS_Hatch_111_Visual_00","ABB_VLS_Hatch_112_Visual_00","ABB_VLS_Hatch_113_Visual_00","ABB_VLS_Hatch_114_Visual_00","ABB_VLS_Hatch_115_Visual_00","ABB_VLS_Hatch_116_Visual_00","ABB_VLS_Hatch_117_Visual_00","ABB_VLS_Hatch_118_Visual_00","ABB_VLS_Hatch_119_Visual_00","ABB_VLS_Hatch_120_Visual_00","ABB_VLS_Hatch_121_Visual_00","ABB_VLS_Hatch_122_Visual_00","ABB_VLS_Hatch_123_Visual_00","ABB_VLS_Hatch_124_Visual_00","ABB_VLS_Hatch_125_Visual_00","ABB_VLS_Hatch_126_Visual_00","ABB_VLS_Hatch_127_Visual_00","ABB_VLS_Hatch_128_Visual_00","ABB_VLS_Hatch_65_Visual_00","ABB_VLS_Hatch_66_Visual_00","ABB_VLS_Hatch_67_Visual_00","ABB_VLS_Hatch_68_Visual_00","ABB_VLS_Hatch_69_Visual_00","ABB_VLS_Hatch_70_Visual_00","ABB_VLS_Hatch_71_Visual_00","ABB_VLS_Hatch_72_Visual_00","ABB_VLS_Hatch_73_Visual_00","ABB_VLS_Hatch_74_Visual_00","ABB_VLS_Hatch_75_Visual_00","ABB_VLS_Hatch_76_Visual_00","ABB_VLS_Hatch_77_Visual_00","ABB_VLS_Hatch_78_Visual_00","ABB_VLS_Hatch_79_Visual_00","ABB_VLS_Hatch_80_Visual_00","ABB_VLS_Hatch_81_Visual_00","ABB_VLS_Hatch_82_Visual_00","ABB_VLS_Hatch_83_Visual_00","ABB_VLS_Hatch_84_Visual_00","ABB_VLS_Hatch_85_Visual_00","ABB_VLS_Hatch_86_Visual_00","ABB_VLS_Hatch_87_Visual_00","ABB_VLS_Hatch_88_Visual_00","ABB_VLS_Hatch_89_Visual_00","ABB_VLS_Hatch_90_Visual_00","ABB_VLS_Hatch_91_Visual_00","ABB_VLS_Hatch_92_Visual_00","ABB_VLS_Hatch_93_Visual_00","ABB_VLS_Hatch_94_Visual_00","ABB_VLS_Hatch_95_Visual_00","ABB_VLS_Hatch_96_Visual_00","ABB_VLS_Hatch_97_Visual_00","ABB_VLS_Hatch_98_Visual_00","ABB_VLS_Hatch_99_Visual_00"},new string[]{"APD_WD17_063","APD_WD17_064"},new string[]{"WeaponSystem17"}),new WeaponVisual("Port forward VLS","WeaponSystem18",new string[]{"ABB_VLS_Hatch_129_Visual_00","ABB_VLS_Hatch_130_Visual_00","ABB_VLS_Hatch_131_Visual_00","ABB_VLS_Hatch_132_Visual_00","ABB_VLS_Hatch_133_Visual_00","ABB_VLS_Hatch_134_Visual_00","ABB_VLS_Hatch_135_Visual_00","ABB_VLS_Hatch_136_Visual_00","ABB_VLS_Hatch_137_Visual_00","ABB_VLS_Hatch_138_Visual_00","ABB_VLS_Hatch_139_Visual_00","ABB_VLS_Hatch_140_Visual_00","ABB_VLS_Hatch_141_Visual_00","ABB_VLS_Hatch_142_Visual_00","ABB_VLS_Hatch_143_Visual_00","ABB_VLS_Hatch_144_Visual_00","ABB_VLS_Hatch_145_Visual_00","ABB_VLS_Hatch_146_Visual_00","ABB_VLS_Hatch_147_Visual_00","ABB_VLS_Hatch_148_Visual_00","ABB_VLS_Hatch_149_Visual_00","ABB_VLS_Hatch_150_Visual_00","ABB_VLS_Hatch_151_Visual_00","ABB_VLS_Hatch_152_Visual_00","ABB_VLS_Hatch_153_Visual_00","ABB_VLS_Hatch_154_Visual_00","ABB_VLS_Hatch_155_Visual_00","ABB_VLS_Hatch_156_Visual_00","ABB_VLS_Hatch_157_Visual_00","ABB_VLS_Hatch_158_Visual_00","ABB_VLS_Hatch_159_Visual_00","ABB_VLS_Hatch_160_Visual_00","ABB_VLS_Hatch_161_Visual_00","ABB_VLS_Hatch_162_Visual_00","ABB_VLS_Hatch_163_Visual_00","ABB_VLS_Hatch_164_Visual_00","ABB_VLS_Hatch_165_Visual_00","ABB_VLS_Hatch_166_Visual_00","ABB_VLS_Hatch_167_Visual_00","ABB_VLS_Hatch_168_Visual_00","ABB_VLS_Hatch_169_Visual_00","ABB_VLS_Hatch_170_Visual_00","ABB_VLS_Hatch_171_Visual_00","ABB_VLS_Hatch_172_Visual_00","ABB_VLS_Hatch_173_Visual_00","ABB_VLS_Hatch_174_Visual_00","ABB_VLS_Hatch_175_Visual_00","ABB_VLS_Hatch_176_Visual_00","ABB_VLS_Hatch_177_Visual_00","ABB_VLS_Hatch_178_Visual_00","ABB_VLS_Hatch_179_Visual_00","ABB_VLS_Hatch_180_Visual_00","ABB_VLS_Hatch_181_Visual_00","ABB_VLS_Hatch_182_Visual_00","ABB_VLS_Hatch_183_Visual_00","ABB_VLS_Hatch_184_Visual_00","ABB_VLS_Hatch_185_Visual_00","ABB_VLS_Hatch_186_Visual_00","ABB_VLS_Hatch_187_Visual_00","ABB_VLS_Hatch_188_Visual_00","ABB_VLS_Hatch_189_Visual_00","ABB_VLS_Hatch_190_Visual_00","ABB_VLS_Hatch_191_Visual_00","ABB_VLS_Hatch_192_Visual_00"},new string[]{"APD_WD18_065","APD_WD18_066"},new string[]{"WeaponSystem18"}),new WeaponVisual("Starboard aft VLS","WeaponSystem19",new string[]{"ABB_VLS_Hatch_193_Visual_00","ABB_VLS_Hatch_194_Visual_00","ABB_VLS_Hatch_195_Visual_00","ABB_VLS_Hatch_196_Visual_00","ABB_VLS_Hatch_197_Visual_00","ABB_VLS_Hatch_198_Visual_00","ABB_VLS_Hatch_199_Visual_00","ABB_VLS_Hatch_200_Visual_00","ABB_VLS_Hatch_201_Visual_00","ABB_VLS_Hatch_202_Visual_00","ABB_VLS_Hatch_203_Visual_00","ABB_VLS_Hatch_204_Visual_00","ABB_VLS_Hatch_205_Visual_00","ABB_VLS_Hatch_206_Visual_00","ABB_VLS_Hatch_207_Visual_00","ABB_VLS_Hatch_208_Visual_00","ABB_VLS_Hatch_209_Visual_00","ABB_VLS_Hatch_210_Visual_00","ABB_VLS_Hatch_211_Visual_00","ABB_VLS_Hatch_212_Visual_00","ABB_VLS_Hatch_213_Visual_00","ABB_VLS_Hatch_214_Visual_00","ABB_VLS_Hatch_215_Visual_00","ABB_VLS_Hatch_216_Visual_00","ABB_VLS_Hatch_217_Visual_00","ABB_VLS_Hatch_218_Visual_00","ABB_VLS_Hatch_219_Visual_00","ABB_VLS_Hatch_220_Visual_00","ABB_VLS_Hatch_221_Visual_00","ABB_VLS_Hatch_222_Visual_00","ABB_VLS_Hatch_223_Visual_00","ABB_VLS_Hatch_224_Visual_00","ABB_VLS_Hatch_225_Visual_00","ABB_VLS_Hatch_226_Visual_00","ABB_VLS_Hatch_227_Visual_00","ABB_VLS_Hatch_228_Visual_00","ABB_VLS_Hatch_229_Visual_00","ABB_VLS_Hatch_230_Visual_00","ABB_VLS_Hatch_231_Visual_00","ABB_VLS_Hatch_232_Visual_00","ABB_VLS_Hatch_233_Visual_00","ABB_VLS_Hatch_234_Visual_00","ABB_VLS_Hatch_235_Visual_00","ABB_VLS_Hatch_236_Visual_00","ABB_VLS_Hatch_237_Visual_00","ABB_VLS_Hatch_238_Visual_00","ABB_VLS_Hatch_239_Visual_00","ABB_VLS_Hatch_240_Visual_00","ABB_VLS_Hatch_241_Visual_00","ABB_VLS_Hatch_242_Visual_00","ABB_VLS_Hatch_243_Visual_00","ABB_VLS_Hatch_244_Visual_00","ABB_VLS_Hatch_245_Visual_00","ABB_VLS_Hatch_246_Visual_00","ABB_VLS_Hatch_247_Visual_00","ABB_VLS_Hatch_248_Visual_00","ABB_VLS_Hatch_249_Visual_00","ABB_VLS_Hatch_250_Visual_00","ABB_VLS_Hatch_251_Visual_00","ABB_VLS_Hatch_252_Visual_00","ABB_VLS_Hatch_253_Visual_00","ABB_VLS_Hatch_254_Visual_00","ABB_VLS_Hatch_255_Visual_00","ABB_VLS_Hatch_256_Visual_00"},new string[]{"APD_WD19_067","APD_WD19_068"},new string[]{"WeaponSystem19"}),new WeaponVisual("Starboard middle VLS","WeaponSystem20",new string[]{"ABB_VLS_Hatch_257_Visual_00","ABB_VLS_Hatch_258_Visual_00","ABB_VLS_Hatch_259_Visual_00","ABB_VLS_Hatch_260_Visual_00","ABB_VLS_Hatch_261_Visual_00","ABB_VLS_Hatch_262_Visual_00","ABB_VLS_Hatch_263_Visual_00","ABB_VLS_Hatch_264_Visual_00","ABB_VLS_Hatch_265_Visual_00","ABB_VLS_Hatch_266_Visual_00","ABB_VLS_Hatch_267_Visual_00","ABB_VLS_Hatch_268_Visual_00","ABB_VLS_Hatch_269_Visual_00","ABB_VLS_Hatch_270_Visual_00","ABB_VLS_Hatch_271_Visual_00","ABB_VLS_Hatch_272_Visual_00","ABB_VLS_Hatch_273_Visual_00","ABB_VLS_Hatch_274_Visual_00","ABB_VLS_Hatch_275_Visual_00","ABB_VLS_Hatch_276_Visual_00","ABB_VLS_Hatch_277_Visual_00","ABB_VLS_Hatch_278_Visual_00","ABB_VLS_Hatch_279_Visual_00","ABB_VLS_Hatch_280_Visual_00","ABB_VLS_Hatch_281_Visual_00","ABB_VLS_Hatch_282_Visual_00","ABB_VLS_Hatch_283_Visual_00","ABB_VLS_Hatch_284_Visual_00","ABB_VLS_Hatch_285_Visual_00","ABB_VLS_Hatch_286_Visual_00","ABB_VLS_Hatch_287_Visual_00","ABB_VLS_Hatch_288_Visual_00","ABB_VLS_Hatch_289_Visual_00","ABB_VLS_Hatch_290_Visual_00","ABB_VLS_Hatch_291_Visual_00","ABB_VLS_Hatch_292_Visual_00","ABB_VLS_Hatch_293_Visual_00","ABB_VLS_Hatch_294_Visual_00","ABB_VLS_Hatch_295_Visual_00","ABB_VLS_Hatch_296_Visual_00","ABB_VLS_Hatch_297_Visual_00","ABB_VLS_Hatch_298_Visual_00","ABB_VLS_Hatch_299_Visual_00","ABB_VLS_Hatch_300_Visual_00","ABB_VLS_Hatch_301_Visual_00","ABB_VLS_Hatch_302_Visual_00","ABB_VLS_Hatch_303_Visual_00","ABB_VLS_Hatch_304_Visual_00","ABB_VLS_Hatch_305_Visual_00","ABB_VLS_Hatch_306_Visual_00","ABB_VLS_Hatch_307_Visual_00","ABB_VLS_Hatch_308_Visual_00","ABB_VLS_Hatch_309_Visual_00","ABB_VLS_Hatch_310_Visual_00","ABB_VLS_Hatch_311_Visual_00","ABB_VLS_Hatch_312_Visual_00","ABB_VLS_Hatch_313_Visual_00","ABB_VLS_Hatch_314_Visual_00","ABB_VLS_Hatch_315_Visual_00","ABB_VLS_Hatch_316_Visual_00","ABB_VLS_Hatch_317_Visual_00","ABB_VLS_Hatch_318_Visual_00","ABB_VLS_Hatch_319_Visual_00","ABB_VLS_Hatch_320_Visual_00"},new string[]{"APD_WD20_069","APD_WD20_070"},new string[]{"WeaponSystem20"}),new WeaponVisual("Starboard forward VLS","WeaponSystem21",new string[]{"ABB_VLS_Hatch_321_Visual_00","ABB_VLS_Hatch_322_Visual_00","ABB_VLS_Hatch_323_Visual_00","ABB_VLS_Hatch_324_Visual_00","ABB_VLS_Hatch_325_Visual_00","ABB_VLS_Hatch_326_Visual_00","ABB_VLS_Hatch_327_Visual_00","ABB_VLS_Hatch_328_Visual_00","ABB_VLS_Hatch_329_Visual_00","ABB_VLS_Hatch_330_Visual_00","ABB_VLS_Hatch_331_Visual_00","ABB_VLS_Hatch_332_Visual_00","ABB_VLS_Hatch_333_Visual_00","ABB_VLS_Hatch_334_Visual_00","ABB_VLS_Hatch_335_Visual_00","ABB_VLS_Hatch_336_Visual_00","ABB_VLS_Hatch_337_Visual_00","ABB_VLS_Hatch_338_Visual_00","ABB_VLS_Hatch_339_Visual_00","ABB_VLS_Hatch_340_Visual_00","ABB_VLS_Hatch_341_Visual_00","ABB_VLS_Hatch_342_Visual_00","ABB_VLS_Hatch_343_Visual_00","ABB_VLS_Hatch_344_Visual_00","ABB_VLS_Hatch_345_Visual_00","ABB_VLS_Hatch_346_Visual_00","ABB_VLS_Hatch_347_Visual_00","ABB_VLS_Hatch_348_Visual_00","ABB_VLS_Hatch_349_Visual_00","ABB_VLS_Hatch_350_Visual_00","ABB_VLS_Hatch_351_Visual_00","ABB_VLS_Hatch_352_Visual_00","ABB_VLS_Hatch_353_Visual_00","ABB_VLS_Hatch_354_Visual_00","ABB_VLS_Hatch_355_Visual_00","ABB_VLS_Hatch_356_Visual_00","ABB_VLS_Hatch_357_Visual_00","ABB_VLS_Hatch_358_Visual_00","ABB_VLS_Hatch_359_Visual_00","ABB_VLS_Hatch_360_Visual_00","ABB_VLS_Hatch_361_Visual_00","ABB_VLS_Hatch_362_Visual_00","ABB_VLS_Hatch_363_Visual_00","ABB_VLS_Hatch_364_Visual_00","ABB_VLS_Hatch_365_Visual_00","ABB_VLS_Hatch_366_Visual_00","ABB_VLS_Hatch_367_Visual_00","ABB_VLS_Hatch_368_Visual_00","ABB_VLS_Hatch_369_Visual_00","ABB_VLS_Hatch_370_Visual_00","ABB_VLS_Hatch_371_Visual_00","ABB_VLS_Hatch_372_Visual_00","ABB_VLS_Hatch_373_Visual_00","ABB_VLS_Hatch_374_Visual_00","ABB_VLS_Hatch_375_Visual_00","ABB_VLS_Hatch_376_Visual_00","ABB_VLS_Hatch_377_Visual_00","ABB_VLS_Hatch_378_Visual_00","ABB_VLS_Hatch_379_Visual_00","ABB_VLS_Hatch_380_Visual_00","ABB_VLS_Hatch_381_Visual_00","ABB_VLS_Hatch_382_Visual_00","ABB_VLS_Hatch_383_Visual_00","ABB_VLS_Hatch_384_Visual_00"},new string[]{"APD_WD21_071","APD_WD21_072"},new string[]{"WeaponSystem21"}),new WeaponVisual("Forward Dart","WeaponSystem22",new string[]{"ABB_Dart_1_Cap_01_Visual_00","ABB_Dart_1_Cap_02_Visual_00","ABB_Dart_1_Cap_03_Visual_00","ABB_Dart_1_Cap_04_Visual_00","ABB_Dart_1_Cap_05_Visual_00","ABB_Dart_1_Cap_06_Visual_00","ABB_Dart_1_Cap_07_Visual_00","ABB_Dart_1_Cap_08_Visual_00","ABB_Dart_1_Cap_09_Visual_00","ABB_Dart_1_Cap_10_Visual_00","ABB_Dart_1_Cap_11_Visual_00","ABB_Dart_1_Cap_12_Visual_00","ABB_Dart_1_Cap_13_Visual_00","ABB_Dart_1_Cap_14_Visual_00","ABB_Dart_1_Cap_15_Visual_00","ABB_Dart_1_Cap_16_Visual_00","ABB_Dart_1_Cap_17_Visual_00","ABB_Dart_1_Cap_18_Visual_00","ABB_Dart_1_Cap_19_Visual_00","ABB_Dart_1_Cap_20_Visual_00","ABB_Dart_1_Cap_21_Visual_00","ABB_Dart_1_Elevation_Visual_00","ABB_Dart_1_Elevation_Visual_01","ABB_Dart_1_Train_Visual_00","ABB_Dart_1_Train_Visual_01"},new string[]{"APD_WD22_073","APD_WD22_074","APD_WD22_075"},new string[]{"WeaponSystem22"}),new WeaponVisual("Aft Dart","WeaponSystem23",new string[]{"ABB_Dart_2_Cap_01_Visual_00","ABB_Dart_2_Cap_02_Visual_00","ABB_Dart_2_Cap_03_Visual_00","ABB_Dart_2_Cap_04_Visual_00","ABB_Dart_2_Cap_05_Visual_00","ABB_Dart_2_Cap_06_Visual_00","ABB_Dart_2_Cap_07_Visual_00","ABB_Dart_2_Cap_08_Visual_00","ABB_Dart_2_Cap_09_Visual_00","ABB_Dart_2_Cap_10_Visual_00","ABB_Dart_2_Cap_11_Visual_00","ABB_Dart_2_Cap_12_Visual_00","ABB_Dart_2_Cap_13_Visual_00","ABB_Dart_2_Cap_14_Visual_00","ABB_Dart_2_Cap_15_Visual_00","ABB_Dart_2_Cap_16_Visual_00","ABB_Dart_2_Cap_17_Visual_00","ABB_Dart_2_Cap_18_Visual_00","ABB_Dart_2_Cap_19_Visual_00","ABB_Dart_2_Cap_20_Visual_00","ABB_Dart_2_Cap_21_Visual_00","ABB_Dart_2_Elevation_Visual_00","ABB_Dart_2_Elevation_Visual_01","ABB_Dart_2_Train_Visual_00","ABB_Dart_2_Train_Visual_01"},new string[]{"APD_WD23_076","APD_WD23_077","APD_WD23_078"},new string[]{"WeaponSystem23"})};}
 }
}
