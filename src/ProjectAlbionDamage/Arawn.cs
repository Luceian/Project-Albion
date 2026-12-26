using System;
using System.Collections.Generic;
using SeaPower;
using UnityEngine;
namespace AlbionFleetDamage.Arawn {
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
  internal Submarine Owner;internal string Status="Loading six rooms";
  internal readonly Room[] Rooms={new Room("A","Torpedo service",true,38.3f,1),new Room("B","Sonar electronics",true,26.475f,2),new Room("C","Control room",false,16.3f,2),new Room("D","Missile service",false,-6.925f,3),new Room("E","Aft switchboard",true,-29.315f,4),new Room("F","Trim pumps",false,-42.31f,5)};
  internal static readonly string[] RoomParts=new string[]{"ARD_A_State0_087","ARD_A_State0_088","ARD_A_State0_089","ARD_B_State0_090","ARD_B_State0_091","ARD_C_State0_092","ARD_C_State0_093","ARD_D_State0_094","ARD_D_State0_095","ARD_D_State0_096","ARD_E_State0_097","ARD_E_State0_098","ARD_E_State0_099","ARD_F_State0_100","ARD_F_State0_101","ARD_A_State1_102","ARD_A_State1_103","ARD_A_State1_104","ARD_B_State1_105","ARD_B_State1_106","ARD_C_State1_107","ARD_C_State1_108","ARD_D_State1_109","ARD_D_State1_110","ARD_D_State1_111","ARD_E_State1_112","ARD_E_State1_113","ARD_E_State1_114","ARD_F_State1_115","ARD_F_State1_116","ARD_A_State2_117","ARD_A_State2_118","ARD_A_State2_119","ARD_B_State2_120","ARD_B_State2_121","ARD_C_State2_122","ARD_C_State2_123","ARD_D_State2_124","ARD_D_State2_125","ARD_D_State2_126","ARD_E_State2_127","ARD_E_State2_128","ARD_E_State2_129","ARD_F_State2_130","ARD_F_State2_131","ARD_A_State3_132","ARD_A_State3_133","ARD_A_State3_134","ARD_B_State3_135","ARD_B_State3_136","ARD_C_State3_137","ARD_C_State3_138","ARD_D_State3_139","ARD_D_State3_140","ARD_D_State3_141","ARD_E_State3_142","ARD_E_State3_143","ARD_E_State3_144","ARD_F_State3_145","ARD_F_State3_146"};
  float nextBind,nextSample;
  bool complete;
  string summary,lastError;
  internal void Bind(Submarine v){Owner=v;}
  GameObject Find(string key,ref Dictionary<string,GameObject> hierarchy){
   GameObject obj;
   if(Owner.SP!=null && Owner.SP._objectsDictionary!=null && Owner.SP._objectsDictionary.TryGetValue(key,out obj) && obj!=null)return obj;
   if(hierarchy==null){
    hierarchy=new Dictionary<string,GameObject>(StringComparer.OrdinalIgnoreCase);
    foreach(var t in Owner.gameObject.GetComponentsInChildren<Transform>(true)){
     if(t==null||!t.name.StartsWith("ARD_",StringComparison.OrdinalIgnoreCase))continue;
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
    string name="ARD_"+r.Key+"_State"+i;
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
    // Arawn's native five bow-to-stern slots. Derive from the full collider,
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
  internal string Name,System,Binding;internal string[] Original,Replacement,Sections;internal BaseSystem Native;internal int LastVisual=-1;
  internal readonly List<Renderer> Before=new List<Renderer>(),After=new List<Renderer>();
  internal WeaponVisual(string n,string s,string[] a,string[] b,string[] sections){Name=n;System=s;Original=a;Replacement=b;Sections=sections;}
 }
 public sealed class WreckController:MonoBehaviour {
  internal Submarine Owner;internal bool Ready;internal string Status="Loading wreck and weapon parts";
  readonly List<Renderer> originals=new List<Renderer>(),wreck=new List<Renderer>(),replacements=new List<Renderer>();
  readonly Dictionary<Renderer,bool> initial=new Dictionary<Renderer,bool>();
  readonly List<Material> materials=new List<Material>();
  internal readonly WeaponVisual[] Weapons=MakeWeapons();
  bool failed;int tries,lastMode=-1,mapped;float retry;
  internal void Bind(Submarine v){Owner=v;TryBind();}
  GameObject Find(string n){GameObject o;return Owner!=null&&Owner.SP!=null&&Owner.SP._objectsDictionary!=null&&Owner.SP._objectsDictionary.TryGetValue(n,out o)?o:null;}
  Renderer[] Meshes(GameObject g){var a=new List<Renderer>();if(g!=null){a.AddRange(g.GetComponentsInChildren<MeshRenderer>(true));a.AddRange(g.GetComponentsInChildren<SkinnedMeshRenderer>(true));}return a.ToArray();}
  void Remember(Renderer r){if(!initial.ContainsKey(r))initial.Add(r,r.forceRenderingOff);}
  void HideGenerated(){foreach(var n in PartNames){var g=Find(n);foreach(var r in Meshes(g)){Remember(r);r.forceRenderingOff=true;}}}
  bool TryBind(){
   if(Owner==null||Owner.SP==null)return false;
   HideGenerated();
   foreach(var n in PartNames){var g=Find(n);if(g==null||Meshes(g).Length==0){Status="Waiting for "+n;return false;}}
   foreach(var w in Weapons)foreach(var n in w.Original)if(Find(n)==null||Meshes(Find(n)).Length==0){Status="Waiting for original "+n;return false;}
   MapSystems();
   var added=new HashSet<Renderer>();
   for(int i=0;i<PartNames.Length;i++)foreach(var r in Meshes(Find(PartNames[i]))){
    if(!added.Add(r))continue;replacements.Add(r);if(PartNames[i].StartsWith("ARD_Wreck_"))wreck.Add(r);
    if(Tints[i]!=1){foreach(var m in r.materials){materials.Add(m);if(m.HasProperty("_Color"))m.SetColor("_Color",new Color(Tints[i],Tints[i],Tints[i],1));else Entry.Log.LogWarning("Wreck tint unavailable on "+m.name);}}
   }
   foreach(var r in Meshes(Owner.gameObject))if(!added.Contains(r)){Remember(r);originals.Add(r);}
   foreach(var w in Weapons){foreach(var n in w.Original)foreach(var r in Meshes(Find(n)))if(!added.Contains(r)&&!w.Before.Contains(r))w.Before.Add(r);foreach(var n in w.Replacement)w.After.AddRange(Meshes(Find(n)));}
   Ready=true;Entry.Trace(Owner.DisplayNameFull+": hull wreck independently bound, "+originals.Count+" original renderers, "+replacements.Count+" replacement renderers; system groups bound="+mapped+"/"+Weapons.Length);Apply();return true;
  }
  readonly List<BaseSystem> systems=new List<BaseSystem>();
  bool MapSystems(){
   systems.Clear();
   if(Owner.SP==null)return false;
   if(Owner.SP._weaponSystems!=null)foreach(var weapon in Owner.SP._weaponSystems)systems.Add(weapon);
   if(Owner.SP._sensorSystems!=null)foreach(var sensor in Owner.SP._sensorSystems)systems.Add(sensor);
   mapped=0;
   foreach(var w in Weapons){w.Native=null;int matches=0;if(systems!=null)foreach(var s in systems)if(s!=null){foreach(var section in w.Sections)if(string.Equals(s._sectionName,section,StringComparison.OrdinalIgnoreCase)){w.Native=s;matches++;break;}}
    if(matches!=1)w.Native=null;else mapped++;
    string binding=w.Native!=null?w.Native._sectionName:matches>1?"AMBIGUOUS":"UNRESOLVED";
    if(binding!=w.Binding){w.Binding=binding;if(w.Native!=null)Entry.Trace(Owner.DisplayNameFull+": "+w.Name+" binds "+binding);else{var available=new List<string>();if(systems!=null)foreach(var s in systems)if(s!=null)available.Add(s._sectionName);Entry.Log.LogWarning(Owner.DisplayNameFull+": "+w.Name+" "+binding+"; available="+string.Join(",",available.ToArray())+"; hull wreck remains independent");}}
   }return mapped==Weapons.Length;
  }
  void LateUpdate(){if(failed||Owner==null)return;try{if(!Ready){if(Time.unscaledTime<retry)return;retry=Time.unscaledTime+1;if(++tries%15==0)Entry.Log.LogWarning("Arawn visual binding retry "+tries+" "+Status);TryBind();return;}MapSystems();Apply();}catch(Exception e){failed=true;Ready=false;Restore();Status="Wreck controller stopped; check log";Entry.Log.LogError(e);}}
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
   Status=Owner.IsDestroyed?"Native ship destruction: full wreck":"Hull wreck ready; system groups bound "+mapped+"/"+Weapons.Length;
  }
  void Restore(){foreach(var kv in initial)if(kv.Key!=null)kv.Key.forceRenderingOff=kv.Value;Set(replacements,false);HideGenerated();}
  void OnDestroy(){Restore();foreach(var m in materials)if(m!=null)Destroy(m);materials.Clear();Owner=null;}

static readonly string[] PartNames=new string[]{"ARD_WD1_012","ARD_WD1_013","ARD_WD1_014","ARD_WD1_015","ARD_WD2_016","ARD_WD2_017","ARD_WD2_018","ARD_WD2_019","ARD_WD3_020","ARD_WD3_021","ARD_WD3_022","ARD_WD3_023","ARD_WD4_024","ARD_WD4_025","ARD_WD4_026","ARD_WD4_027","ARD_WD5_028","ARD_WD5_029","ARD_WD5_030","ARD_WD6_031","ARD_WD6_032","ARD_WD6_033","ARD_WD7_034","ARD_WD7_035","ARD_WD7_036","ARD_WD8_037","ARD_WD8_038","ARD_WD8_039","ARD_WD9_040","ARD_WD9_041","ARD_WD9_042","ARD_WD10_043","ARD_WD10_044","ARD_WD10_045","ARD_WD11_046","ARD_WD11_047","ARD_WD11_048","ARD_WD12_049","ARD_WD12_050","ARD_WD12_051","ARD_WD13_052","ARD_WD13_053","ARD_WD13_054","ARD_WD14_055","ARD_WD15_056","ARD_WD15_057","ARD_WD15_058","ARD_WD16_059","ARD_WD16_060","ARD_WD16_061","ARD_Wreck_062","ARD_Wreck_063","ARD_Wreck_064","ARD_Wreck_065","ARD_Wreck_066","ARD_Wreck_067","ARD_Wreck_068","ARD_Wreck_069","ARD_Wreck_070","ARD_Wreck_071","ARD_Wreck_072","ARD_Wreck_073","ARD_Wreck_074","ARD_Wreck_075","ARD_Wreck_076","ARD_Wreck_077","ARD_Wreck_078","ARD_Wreck_079","ARD_Wreck_080","ARD_Wreck_081","ARD_Wreck_082","ARD_Wreck_083","ARD_Wreck_084","ARD_Wreck_085","ARD_Wreck_086"};
static readonly float[] Tints=new float[]{0.6f,0.6f,0.78f,1.0f,0.6f,0.6f,0.78f,1.0f,0.6f,0.6f,0.78f,1.0f,0.6f,0.6f,0.78f,1.0f,0.6f,0.6f,1.0f,0.6f,0.6f,1.0f,0.6f,0.6f,1.0f,0.6f,0.6f,1.0f,0.6f,0.6f,1.0f,0.6f,0.6f,1.0f,0.6f,0.6f,1.0f,0.6f,0.6f,1.0f,1.0f,0.6f,0.6f,1.0f,1.0f,0.6f,0.6f,0.78f,0.78f,1.0f,0.78f,0.78f,0.78f,0.78f,0.78f,0.78f,0.78f,1.0f,1.0f,0.78f,0.78f,0.78f,0.78f,0.6f,0.6f,0.6f,0.78f,1.0f,1.0f,1.0f,0.6f,0.6f,0.6f,0.6f,0.6f};
static WeaponVisual[] MakeWeapons(){return new WeaponVisual[]{new WeaponVisual("Torpedo door SB1","WeaponSystem1",new string[]{"ARA_tt_port_1_door_hinge_Visual_0","ARA_tt_port_1_door_hinge_Visual_1","ARA_tt_port_1_door_hinge_Visual_2"},new string[]{"ARD_WD1_012","ARD_WD1_013","ARD_WD1_014","ARD_WD1_015"},new string[]{"WeaponSystem1"}),new WeaponVisual("Torpedo door SB2","WeaponSystem2",new string[]{"ARA_tt_port_2_door_hinge_Visual_0","ARA_tt_port_2_door_hinge_Visual_1","ARA_tt_port_2_door_hinge_Visual_2"},new string[]{"ARD_WD2_016","ARD_WD2_017","ARD_WD2_018","ARD_WD2_019"},new string[]{"WeaponSystem2"}),new WeaponVisual("Torpedo door P1","WeaponSystem3",new string[]{"ARA_tt_starboard_1_door_hinge_Visual_0","ARA_tt_starboard_1_door_hinge_Visual_1","ARA_tt_starboard_1_door_hinge_Visual_2"},new string[]{"ARD_WD3_020","ARD_WD3_021","ARD_WD3_022","ARD_WD3_023"},new string[]{"WeaponSystem3"}),new WeaponVisual("Torpedo door P2","WeaponSystem4",new string[]{"ARA_tt_starboard_2_door_hinge_Visual_0","ARA_tt_starboard_2_door_hinge_Visual_1","ARA_tt_starboard_2_door_hinge_Visual_2"},new string[]{"ARD_WD4_024","ARD_WD4_025","ARD_WD4_026","ARD_WD4_027"},new string[]{"WeaponSystem4"}),new WeaponVisual("Missile hatch SB1","WeaponSystem5",new string[]{"ARA_vls_1_port_door_hinge_Visual_0","ARA_vls_1_port_door_hinge_Visual_1"},new string[]{"ARD_WD5_028","ARD_WD5_029","ARD_WD5_030"},new string[]{"WeaponSystem5"}),new WeaponVisual("Missile hatch P1","WeaponSystem6",new string[]{"ARA_vls_1_starboard_door_hinge_Visual_0","ARA_vls_1_starboard_door_hinge_Visual_1"},new string[]{"ARD_WD6_031","ARD_WD6_032","ARD_WD6_033"},new string[]{"WeaponSystem6"}),new WeaponVisual("Missile hatch SB2","WeaponSystem7",new string[]{"ARA_vls_2_port_door_hinge_Visual_0","ARA_vls_2_port_door_hinge_Visual_1"},new string[]{"ARD_WD7_034","ARD_WD7_035","ARD_WD7_036"},new string[]{"WeaponSystem7"}),new WeaponVisual("Missile hatch P2","WeaponSystem8",new string[]{"ARA_vls_2_starboard_door_hinge_Visual_0","ARA_vls_2_starboard_door_hinge_Visual_1"},new string[]{"ARD_WD8_037","ARD_WD8_038","ARD_WD8_039"},new string[]{"WeaponSystem8"}),new WeaponVisual("Missile hatch SB3","WeaponSystem9",new string[]{"ARA_vls_3_port_door_hinge_Visual_0","ARA_vls_3_port_door_hinge_Visual_1"},new string[]{"ARD_WD9_040","ARD_WD9_041","ARD_WD9_042"},new string[]{"WeaponSystem9"}),new WeaponVisual("Missile hatch P3","WeaponSystem10",new string[]{"ARA_vls_3_starboard_door_hinge_Visual_0","ARA_vls_3_starboard_door_hinge_Visual_1"},new string[]{"ARD_WD10_043","ARD_WD10_044","ARD_WD10_045"},new string[]{"WeaponSystem10"}),new WeaponVisual("Missile hatch SB4","WeaponSystem11",new string[]{"ARA_vls_4_port_door_hinge_Visual_0","ARA_vls_4_port_door_hinge_Visual_1"},new string[]{"ARD_WD11_046","ARD_WD11_047","ARD_WD11_048"},new string[]{"WeaponSystem11"}),new WeaponVisual("Missile hatch P4","WeaponSystem12",new string[]{"ARA_vls_4_starboard_door_hinge_Visual_0","ARA_vls_4_starboard_door_hinge_Visual_1"},new string[]{"ARD_WD12_049","ARD_WD12_050","ARD_WD12_051"},new string[]{"WeaponSystem12"}),new WeaponVisual("Periscope","SensorSystem2",new string[]{"Periscope_Visual_0","Periscope_Visual_1","ARA_periscope_vertical_travel_Visual_0"},new string[]{"ARD_WD13_052","ARD_WD13_053","ARD_WD13_054"},new string[]{"SensorSystem2"}),new WeaponVisual("ESM","SensorSystem4",new string[]{"ESM_Visual_0","ESM_Visual_1","ARA_esm_vertical_travel_Visual_0"},new string[]{"ARD_WD14_055"},new string[]{"SensorSystem4"}),new WeaponVisual("Radar","SensorSystem3",new string[]{"ARA_radar_vertical_travel_Visual_0","Radar_Visual_0","Radar_Visual_1"},new string[]{"ARD_WD15_056","ARD_WD15_057","ARD_WD15_058"},new string[]{"SensorSystem3"}),new WeaponVisual("Flank panels (pair)","SensorSystem6",new string[]{"ARD_Array_010","ARD_Array_011"},new string[]{"ARD_WD16_059","ARD_WD16_060","ARD_WD16_061"},new string[]{"SensorSystem6"})};}
 }
}
