using System;
using System.Collections.Generic;
using SeaPower;
using UnityEngine;
namespace AlbionFleetDamage.Monarch {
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
  internal readonly Room[] Rooms={new Room("A","Aviation workshop",true,55f,2),new Room("B","Fire pump room",false,-85f,4),new Room("C","Island bridge",false,4.5f,3),new Room("D","Hangar",true,-70f,4),new Room("E","Aft switchroom",true,-128.5f,5),new Room("F","Damage control stores",false,110f,1)};
  internal static readonly string[] RoomParts=new string[]{"AMD_A_State0_088","AMD_A_State0_089","AMD_A_State0_090","AMD_A_State0_091","AMD_B_State0_092","AMD_B_State0_093","AMD_B_State0_094","AMD_B_State0_095","AMD_B_State0_096","AMD_C_State0_097","AMD_C_State0_098","AMD_C_State0_099","AMD_C_State0_100","AMD_C_State0_101","AMD_C_State0_102","AMD_D_State0_103","AMD_D_State0_104","AMD_D_State0_105","AMD_D_State0_106","AMD_D_State0_107","AMD_E_State0_108","AMD_E_State0_109","AMD_E_State0_110","AMD_E_State0_111","AMD_F_State0_112","AMD_F_State0_113","AMD_A_State1_114","AMD_A_State1_115","AMD_A_State1_116","AMD_A_State1_117","AMD_B_State1_118","AMD_B_State1_119","AMD_B_State1_120","AMD_B_State1_121","AMD_B_State1_122","AMD_C_State1_123","AMD_C_State1_124","AMD_C_State1_125","AMD_C_State1_126","AMD_C_State1_127","AMD_C_State1_128","AMD_D_State1_129","AMD_D_State1_130","AMD_D_State1_131","AMD_D_State1_132","AMD_D_State1_133","AMD_E_State1_134","AMD_E_State1_135","AMD_E_State1_136","AMD_E_State1_137","AMD_F_State1_138","AMD_F_State1_139","AMD_A_State2_140","AMD_A_State2_141","AMD_A_State2_142","AMD_A_State2_143","AMD_B_State2_144","AMD_B_State2_145","AMD_B_State2_146","AMD_B_State2_147","AMD_B_State2_148","AMD_C_State2_149","AMD_C_State2_150","AMD_C_State2_151","AMD_C_State2_152","AMD_C_State2_153","AMD_C_State2_154","AMD_D_State2_155","AMD_D_State2_156","AMD_D_State2_157","AMD_D_State2_158","AMD_D_State2_159","AMD_E_State2_160","AMD_E_State2_161","AMD_E_State2_162","AMD_E_State2_163","AMD_F_State2_164","AMD_F_State2_165","AMD_A_State3_166","AMD_A_State3_167","AMD_A_State3_168","AMD_A_State3_169","AMD_B_State3_170","AMD_B_State3_171","AMD_B_State3_172","AMD_B_State3_173","AMD_B_State3_174","AMD_C_State3_175","AMD_C_State3_176","AMD_C_State3_177","AMD_C_State3_178","AMD_C_State3_179","AMD_D_State3_180","AMD_D_State3_181","AMD_D_State3_182","AMD_D_State3_183","AMD_D_State3_184","AMD_E_State3_185","AMD_E_State3_186","AMD_E_State3_187","AMD_E_State3_188","AMD_F_State3_189","AMD_F_State3_190"};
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
     if(t==null||!t.name.StartsWith("AMD_",StringComparison.OrdinalIgnoreCase))continue;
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
    string name="AMD_"+r.Key+"_State"+i;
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
    // Monarch's native five bow-to-stern slots. Derive from the full collider,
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
    if(!added.Add(r))continue;replacements.Add(r);if(PartNames[i].StartsWith("AMD_Wreck_"))wreck.Add(r);
    if(Tints[i]!=1){foreach(var m in r.materials){materials.Add(m);if(m.HasProperty("_Color"))m.SetColor("_Color",new Color(Tints[i],Tints[i],Tints[i],1));else Entry.Log.LogWarning("Wreck tint unavailable on "+m.name);}}
   }
   foreach(var r in Meshes(Owner.gameObject))if(!added.Contains(r)){Remember(r);originals.Add(r);}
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
   Status=Owner.IsDestroyed?"Native ship destruction: full wreck":"Hull wreck ready; weapon groups bound "+mapped+"/"+Weapons.Length;
  }
  void Restore(){foreach(var kv in initial)if(kv.Key!=null)kv.Key.forceRenderingOff=kv.Value;Set(replacements,false);HideGenerated();}
  void OnDestroy(){Restore();foreach(var m in materials)if(m!=null)Destroy(m);materials.Clear();Owner=null;}

static readonly string[] PartNames=new string[]{"AMD_WD3_000","AMD_WD3_001","AMD_WD3_002","AMD_WD3_003","AMD_WD3_004","AMD_WD10_005","AMD_WD10_006","AMD_WD10_007","AMD_WD10_008","AMD_WD10_009","AMD_WD10_010","AMD_WD1_114","AMD_WD1_115","AMD_WD1_116","AMD_WD1_117","AMD_WD1_118","AMD_WD1_119","AMD_WD2_120","AMD_WD2_121","AMD_WD2_122","AMD_WD2_123","AMD_WD4_124","AMD_WD4_125","AMD_WD4_126","AMD_WD4_127","AMD_WD5_128","AMD_WD5_129","AMD_WD5_130","AMD_WD5_131","AMD_WD5_132","AMD_WD5_133","AMD_WD6_134","AMD_WD6_135","AMD_WD6_136","AMD_WD6_137","AMD_WD6_138","AMD_WD6_139","AMD_WD7_140","AMD_WD7_141","AMD_WD7_142","AMD_WD7_143","AMD_WD8_144","AMD_WD8_145","AMD_WD8_146","AMD_WD8_147","AMD_WD8_148","AMD_WD8_149","AMD_WD9_150","AMD_WD9_151","AMD_WD9_152","AMD_WD9_153","AMD_Wreck_154","AMD_Wreck_155","AMD_Wreck_156","AMD_Wreck_157","AMD_Wreck_158","AMD_Wreck_159","AMD_Wreck_160","AMD_Wreck_161","AMD_Wreck_162","AMD_Wreck_163","AMD_Wreck_164","AMD_Wreck_165","AMD_Wreck_166","AMD_Wreck_167","AMD_Wreck_168","AMD_Wreck_169","AMD_Wreck_170","AMD_Wreck_171","AMD_Wreck_172","AMD_Wreck_173","AMD_Wreck_174","AMD_Wreck_175","AMD_Wreck_176","AMD_Wreck_177","AMD_Wreck_178","AMD_Wreck_179","AMD_Wreck_180","AMD_Wreck_181","AMD_Wreck_182","AMD_Wreck_183","AMD_Wreck_184","AMD_Wreck_185","AMD_Wreck_186","AMD_Wreck_187","AMD_Wreck_188","AMD_Wreck_189","AMD_Wreck_190","AMD_Wreck_191","AMD_Wreck_192","AMD_Wreck_193","AMD_Wreck_194","AMD_Wreck_195","AMD_Wreck_196","AMD_Wreck_197","AMD_Wreck_198","AMD_Wreck_199","AMD_Wreck_200","AMD_Wreck_201","AMD_Wreck_202","AMD_Wreck_203","AMD_Wreck_204","AMD_Wreck_205","AMD_Wreck_206","AMD_Wreck_207","AMD_Wreck_208","AMD_Wreck_209","AMD_Wreck_210","AMD_Wreck_211","AMD_Wreck_212","AMD_Wreck_213","AMD_Wreck_214","AMD_Wreck_215","AMD_Wreck_216","AMD_Wreck_217","AMD_Wreck_218","AMD_Wreck_219","AMD_Wreck_220","AMD_Wreck_221","AMD_Wreck_222","AMD_Wreck_223","AMD_Wreck_224","AMD_Wreck_225","AMD_Wreck_226","AMD_Wreck_227","AMD_Wreck_228"};
static readonly float[] Tints=new float[]{0.65f,0.65f,0.65f,0.65f,1.0f,0.65f,0.65f,0.65f,0.65f,0.65f,1.0f,0.65f,0.65f,0.65f,0.65f,0.65f,1.0f,0.65f,0.65f,0.65f,1.0f,0.65f,0.65f,0.65f,1.0f,0.65f,0.65f,0.65f,0.65f,0.65f,1.0f,0.65f,0.65f,0.65f,0.65f,0.65f,1.0f,0.65f,0.65f,0.65f,1.0f,0.65f,0.65f,0.65f,0.65f,0.65f,1.0f,0.65f,0.65f,0.65f,1.0f,0.65f,0.65f,0.65f,0.65f,0.65f,0.65f,1.0f,1.0f,1.0f,0.65f,0.65f,0.65f,0.65f,0.65f,0.65f,0.65f,0.65f,0.65f,0.65f,0.65f,0.65f,0.65f,0.65f,0.65f,0.65f,0.65f,0.65f,0.65f,0.65f,0.65f,0.65f,0.65f,0.65f,0.65f,0.65f,0.65f,0.65f,0.65f,0.65f,0.65f,0.65f,0.65f,0.65f,0.65f,0.65f,0.65f,0.65f,0.65f,0.65f,0.65f,0.65f,0.65f,0.65f,0.65f,0.65f,0.65f,0.65f,0.65f,0.65f,0.65f,0.65f,0.65f,0.65f,0.65f,0.65f,1.0f,1.0f,0.65f,0.65f,0.65f,0.65f,0.65f,0.65f,0.65f,0.65f};
static WeaponVisual[] MakeWeapons(){return new WeaponVisual[]{new WeaponVisual("Port forward CIWS","WeaponSystem1",new string[]{"AFC_port_forward_elevator_guard_gun_Elevation_Visual_00","AFC_port_forward_elevator_guard_gun_Elevation_Visual_01","AFC_port_forward_elevator_guard_gun_Elevation_Visual_02","AFC_port_forward_elevator_guard_gun_Elevation_Visual_03","AFC_port_forward_elevator_guard_gun_Elevation_Visual_04","AFC_port_forward_elevator_guard_gun_Elevation_Visual_05","AFC_port_forward_elevator_guard_gun_Traverse_Visual_00","AFC_port_forward_elevator_guard_gun_Traverse_Visual_01","AFC_port_forward_elevator_guard_gun_Traverse_Visual_02","AFC_port_forward_elevator_guard_gun_Traverse_Visual_03"},new string[]{"AMD_WD1_114","AMD_WD1_115","AMD_WD1_116","AMD_WD1_117","AMD_WD1_118","AMD_WD1_119"},new string[]{"WeaponSystem1"}),new WeaponVisual("Port forward Dart","WeaponSystem2",new string[]{"AFC_port_forward_waist_launcher_Cap_01_Visual_00","AFC_port_forward_waist_launcher_Cap_01_Visual_01","AFC_port_forward_waist_launcher_Cap_02_Visual_00","AFC_port_forward_waist_launcher_Cap_02_Visual_01","AFC_port_forward_waist_launcher_Cap_03_Visual_00","AFC_port_forward_waist_launcher_Cap_03_Visual_01","AFC_port_forward_waist_launcher_Cap_04_Visual_00","AFC_port_forward_waist_launcher_Cap_04_Visual_01","AFC_port_forward_waist_launcher_Cap_05_Visual_00","AFC_port_forward_waist_launcher_Cap_05_Visual_01","AFC_port_forward_waist_launcher_Cap_06_Visual_00","AFC_port_forward_waist_launcher_Cap_06_Visual_01","AFC_port_forward_waist_launcher_Cap_07_Visual_00","AFC_port_forward_waist_launcher_Cap_07_Visual_01","AFC_port_forward_waist_launcher_Cap_08_Visual_00","AFC_port_forward_waist_launcher_Cap_08_Visual_01","AFC_port_forward_waist_launcher_Cap_09_Visual_00","AFC_port_forward_waist_launcher_Cap_09_Visual_01","AFC_port_forward_waist_launcher_Cap_10_Visual_00","AFC_port_forward_waist_launcher_Cap_10_Visual_01","AFC_port_forward_waist_launcher_Cap_11_Visual_00","AFC_port_forward_waist_launcher_Cap_11_Visual_01","AFC_port_forward_waist_launcher_Cap_12_Visual_00","AFC_port_forward_waist_launcher_Cap_12_Visual_01","AFC_port_forward_waist_launcher_Cap_13_Visual_00","AFC_port_forward_waist_launcher_Cap_13_Visual_01","AFC_port_forward_waist_launcher_Cap_14_Visual_00","AFC_port_forward_waist_launcher_Cap_14_Visual_01","AFC_port_forward_waist_launcher_Cap_15_Visual_00","AFC_port_forward_waist_launcher_Cap_15_Visual_01","AFC_port_forward_waist_launcher_Cap_16_Visual_00","AFC_port_forward_waist_launcher_Cap_16_Visual_01","AFC_port_forward_waist_launcher_Cap_17_Visual_00","AFC_port_forward_waist_launcher_Cap_17_Visual_01","AFC_port_forward_waist_launcher_Cap_18_Visual_00","AFC_port_forward_waist_launcher_Cap_18_Visual_01","AFC_port_forward_waist_launcher_Cap_19_Visual_00","AFC_port_forward_waist_launcher_Cap_19_Visual_01","AFC_port_forward_waist_launcher_Cap_20_Visual_00","AFC_port_forward_waist_launcher_Cap_20_Visual_01","AFC_port_forward_waist_launcher_Cap_21_Visual_00","AFC_port_forward_waist_launcher_Cap_21_Visual_01","AFC_port_forward_waist_launcher_Elevation_Visual_00","AFC_port_forward_waist_launcher_Elevation_Visual_01","AFC_port_forward_waist_launcher_Elevation_Visual_02","AFC_port_forward_waist_launcher_Traverse_Visual_00","AFC_port_forward_waist_launcher_Traverse_Visual_01","AFC_port_forward_waist_launcher_Traverse_Visual_02"},new string[]{"AMD_WD2_120","AMD_WD2_121","AMD_WD2_122","AMD_WD2_123"},new string[]{"WeaponSystem2"}),new WeaponVisual("Port waist CIWS","WeaponSystem3",new string[]{"AFC_port_middle_waist_gun_Elevation_Visual_00","AFC_port_middle_waist_gun_Elevation_Visual_01","AFC_port_middle_waist_gun_Elevation_Visual_02","AFC_port_middle_waist_gun_Elevation_Visual_03","AFC_port_middle_waist_gun_Elevation_Visual_04","AFC_port_middle_waist_gun_Elevation_Visual_05","AFC_port_middle_waist_gun_Traverse_Visual_00","AFC_port_middle_waist_gun_Traverse_Visual_01","AFC_port_middle_waist_gun_Traverse_Visual_02","AFC_port_middle_waist_gun_Traverse_Visual_03"},new string[]{"AMD_WD3_000","AMD_WD3_001","AMD_WD3_002","AMD_WD3_003","AMD_WD3_004"},new string[]{"WeaponSystem3"}),new WeaponVisual("Port aft Dart","WeaponSystem4",new string[]{"AFC_port_aft_waist_launcher_Cap_01_Visual_00","AFC_port_aft_waist_launcher_Cap_01_Visual_01","AFC_port_aft_waist_launcher_Cap_02_Visual_00","AFC_port_aft_waist_launcher_Cap_02_Visual_01","AFC_port_aft_waist_launcher_Cap_03_Visual_00","AFC_port_aft_waist_launcher_Cap_03_Visual_01","AFC_port_aft_waist_launcher_Cap_04_Visual_00","AFC_port_aft_waist_launcher_Cap_04_Visual_01","AFC_port_aft_waist_launcher_Cap_05_Visual_00","AFC_port_aft_waist_launcher_Cap_05_Visual_01","AFC_port_aft_waist_launcher_Cap_06_Visual_00","AFC_port_aft_waist_launcher_Cap_06_Visual_01","AFC_port_aft_waist_launcher_Cap_07_Visual_00","AFC_port_aft_waist_launcher_Cap_07_Visual_01","AFC_port_aft_waist_launcher_Cap_08_Visual_00","AFC_port_aft_waist_launcher_Cap_08_Visual_01","AFC_port_aft_waist_launcher_Cap_09_Visual_00","AFC_port_aft_waist_launcher_Cap_09_Visual_01","AFC_port_aft_waist_launcher_Cap_10_Visual_00","AFC_port_aft_waist_launcher_Cap_10_Visual_01","AFC_port_aft_waist_launcher_Cap_11_Visual_00","AFC_port_aft_waist_launcher_Cap_11_Visual_01","AFC_port_aft_waist_launcher_Cap_12_Visual_00","AFC_port_aft_waist_launcher_Cap_12_Visual_01","AFC_port_aft_waist_launcher_Cap_13_Visual_00","AFC_port_aft_waist_launcher_Cap_13_Visual_01","AFC_port_aft_waist_launcher_Cap_14_Visual_00","AFC_port_aft_waist_launcher_Cap_14_Visual_01","AFC_port_aft_waist_launcher_Cap_15_Visual_00","AFC_port_aft_waist_launcher_Cap_15_Visual_01","AFC_port_aft_waist_launcher_Cap_16_Visual_00","AFC_port_aft_waist_launcher_Cap_16_Visual_01","AFC_port_aft_waist_launcher_Cap_17_Visual_00","AFC_port_aft_waist_launcher_Cap_17_Visual_01","AFC_port_aft_waist_launcher_Cap_18_Visual_00","AFC_port_aft_waist_launcher_Cap_18_Visual_01","AFC_port_aft_waist_launcher_Cap_19_Visual_00","AFC_port_aft_waist_launcher_Cap_19_Visual_01","AFC_port_aft_waist_launcher_Cap_20_Visual_00","AFC_port_aft_waist_launcher_Cap_20_Visual_01","AFC_port_aft_waist_launcher_Cap_21_Visual_00","AFC_port_aft_waist_launcher_Cap_21_Visual_01","AFC_port_aft_waist_launcher_Elevation_Visual_00","AFC_port_aft_waist_launcher_Elevation_Visual_01","AFC_port_aft_waist_launcher_Elevation_Visual_02","AFC_port_aft_waist_launcher_Traverse_Visual_00","AFC_port_aft_waist_launcher_Traverse_Visual_01","AFC_port_aft_waist_launcher_Traverse_Visual_02"},new string[]{"AMD_WD4_124","AMD_WD4_125","AMD_WD4_126","AMD_WD4_127"},new string[]{"WeaponSystem4"}),new WeaponVisual("Port aft CIWS","WeaponSystem5",new string[]{"AFC_port_aft_elevator_guard_gun_Elevation_Visual_00","AFC_port_aft_elevator_guard_gun_Elevation_Visual_01","AFC_port_aft_elevator_guard_gun_Elevation_Visual_02","AFC_port_aft_elevator_guard_gun_Elevation_Visual_03","AFC_port_aft_elevator_guard_gun_Elevation_Visual_04","AFC_port_aft_elevator_guard_gun_Elevation_Visual_05","AFC_port_aft_elevator_guard_gun_Traverse_Visual_00","AFC_port_aft_elevator_guard_gun_Traverse_Visual_01","AFC_port_aft_elevator_guard_gun_Traverse_Visual_02","AFC_port_aft_elevator_guard_gun_Traverse_Visual_03"},new string[]{"AMD_WD5_128","AMD_WD5_129","AMD_WD5_130","AMD_WD5_131","AMD_WD5_132","AMD_WD5_133"},new string[]{"WeaponSystem5"}),new WeaponVisual("Starboard forward CIWS","WeaponSystem6",new string[]{"AFC_starboard_forward_elevator_guard_gun_Elevation_Visual_00","AFC_starboard_forward_elevator_guard_gun_Elevation_Visual_01","AFC_starboard_forward_elevator_guard_gun_Elevation_Visual_02","AFC_starboard_forward_elevator_guard_gun_Elevation_Visual_03","AFC_starboard_forward_elevator_guard_gun_Elevation_Visual_04","AFC_starboard_forward_elevator_guard_gun_Elevation_Visual_05","AFC_starboard_forward_elevator_guard_gun_Traverse_Visual_00","AFC_starboard_forward_elevator_guard_gun_Traverse_Visual_01","AFC_starboard_forward_elevator_guard_gun_Traverse_Visual_02","AFC_starboard_forward_elevator_guard_gun_Traverse_Visual_03"},new string[]{"AMD_WD6_134","AMD_WD6_135","AMD_WD6_136","AMD_WD6_137","AMD_WD6_138","AMD_WD6_139"},new string[]{"WeaponSystem6"}),new WeaponVisual("Starboard forward Dart","WeaponSystem7",new string[]{"AFC_starboard_forward_waist_launcher_Cap_01_Visual_00","AFC_starboard_forward_waist_launcher_Cap_01_Visual_01","AFC_starboard_forward_waist_launcher_Cap_02_Visual_00","AFC_starboard_forward_waist_launcher_Cap_02_Visual_01","AFC_starboard_forward_waist_launcher_Cap_03_Visual_00","AFC_starboard_forward_waist_launcher_Cap_03_Visual_01","AFC_starboard_forward_waist_launcher_Cap_04_Visual_00","AFC_starboard_forward_waist_launcher_Cap_04_Visual_01","AFC_starboard_forward_waist_launcher_Cap_05_Visual_00","AFC_starboard_forward_waist_launcher_Cap_05_Visual_01","AFC_starboard_forward_waist_launcher_Cap_06_Visual_00","AFC_starboard_forward_waist_launcher_Cap_06_Visual_01","AFC_starboard_forward_waist_launcher_Cap_07_Visual_00","AFC_starboard_forward_waist_launcher_Cap_07_Visual_01","AFC_starboard_forward_waist_launcher_Cap_08_Visual_00","AFC_starboard_forward_waist_launcher_Cap_08_Visual_01","AFC_starboard_forward_waist_launcher_Cap_09_Visual_00","AFC_starboard_forward_waist_launcher_Cap_09_Visual_01","AFC_starboard_forward_waist_launcher_Cap_10_Visual_00","AFC_starboard_forward_waist_launcher_Cap_10_Visual_01","AFC_starboard_forward_waist_launcher_Cap_11_Visual_00","AFC_starboard_forward_waist_launcher_Cap_11_Visual_01","AFC_starboard_forward_waist_launcher_Cap_12_Visual_00","AFC_starboard_forward_waist_launcher_Cap_12_Visual_01","AFC_starboard_forward_waist_launcher_Cap_13_Visual_00","AFC_starboard_forward_waist_launcher_Cap_13_Visual_01","AFC_starboard_forward_waist_launcher_Cap_14_Visual_00","AFC_starboard_forward_waist_launcher_Cap_14_Visual_01","AFC_starboard_forward_waist_launcher_Cap_15_Visual_00","AFC_starboard_forward_waist_launcher_Cap_15_Visual_01","AFC_starboard_forward_waist_launcher_Cap_16_Visual_00","AFC_starboard_forward_waist_launcher_Cap_16_Visual_01","AFC_starboard_forward_waist_launcher_Cap_17_Visual_00","AFC_starboard_forward_waist_launcher_Cap_17_Visual_01","AFC_starboard_forward_waist_launcher_Cap_18_Visual_00","AFC_starboard_forward_waist_launcher_Cap_18_Visual_01","AFC_starboard_forward_waist_launcher_Cap_19_Visual_00","AFC_starboard_forward_waist_launcher_Cap_19_Visual_01","AFC_starboard_forward_waist_launcher_Cap_20_Visual_00","AFC_starboard_forward_waist_launcher_Cap_20_Visual_01","AFC_starboard_forward_waist_launcher_Cap_21_Visual_00","AFC_starboard_forward_waist_launcher_Cap_21_Visual_01","AFC_starboard_forward_waist_launcher_Elevation_Visual_00","AFC_starboard_forward_waist_launcher_Elevation_Visual_01","AFC_starboard_forward_waist_launcher_Elevation_Visual_02","AFC_starboard_forward_waist_launcher_Traverse_Visual_00","AFC_starboard_forward_waist_launcher_Traverse_Visual_01","AFC_starboard_forward_waist_launcher_Traverse_Visual_02"},new string[]{"AMD_WD7_140","AMD_WD7_141","AMD_WD7_142","AMD_WD7_143"},new string[]{"WeaponSystem7"}),new WeaponVisual("Starboard waist CIWS","WeaponSystem8",new string[]{"AFC_starboard_middle_waist_gun_Elevation_Visual_00","AFC_starboard_middle_waist_gun_Elevation_Visual_01","AFC_starboard_middle_waist_gun_Elevation_Visual_02","AFC_starboard_middle_waist_gun_Elevation_Visual_03","AFC_starboard_middle_waist_gun_Elevation_Visual_04","AFC_starboard_middle_waist_gun_Elevation_Visual_05","AFC_starboard_middle_waist_gun_Traverse_Visual_00","AFC_starboard_middle_waist_gun_Traverse_Visual_01","AFC_starboard_middle_waist_gun_Traverse_Visual_02","AFC_starboard_middle_waist_gun_Traverse_Visual_03"},new string[]{"AMD_WD8_144","AMD_WD8_145","AMD_WD8_146","AMD_WD8_147","AMD_WD8_148","AMD_WD8_149"},new string[]{"WeaponSystem8"}),new WeaponVisual("Starboard aft Dart","WeaponSystem9",new string[]{"AFC_starboard_aft_waist_launcher_Cap_01_Visual_00","AFC_starboard_aft_waist_launcher_Cap_01_Visual_01","AFC_starboard_aft_waist_launcher_Cap_02_Visual_00","AFC_starboard_aft_waist_launcher_Cap_02_Visual_01","AFC_starboard_aft_waist_launcher_Cap_03_Visual_00","AFC_starboard_aft_waist_launcher_Cap_03_Visual_01","AFC_starboard_aft_waist_launcher_Cap_04_Visual_00","AFC_starboard_aft_waist_launcher_Cap_04_Visual_01","AFC_starboard_aft_waist_launcher_Cap_05_Visual_00","AFC_starboard_aft_waist_launcher_Cap_05_Visual_01","AFC_starboard_aft_waist_launcher_Cap_06_Visual_00","AFC_starboard_aft_waist_launcher_Cap_06_Visual_01","AFC_starboard_aft_waist_launcher_Cap_07_Visual_00","AFC_starboard_aft_waist_launcher_Cap_07_Visual_01","AFC_starboard_aft_waist_launcher_Cap_08_Visual_00","AFC_starboard_aft_waist_launcher_Cap_08_Visual_01","AFC_starboard_aft_waist_launcher_Cap_09_Visual_00","AFC_starboard_aft_waist_launcher_Cap_09_Visual_01","AFC_starboard_aft_waist_launcher_Cap_10_Visual_00","AFC_starboard_aft_waist_launcher_Cap_10_Visual_01","AFC_starboard_aft_waist_launcher_Cap_11_Visual_00","AFC_starboard_aft_waist_launcher_Cap_11_Visual_01","AFC_starboard_aft_waist_launcher_Cap_12_Visual_00","AFC_starboard_aft_waist_launcher_Cap_12_Visual_01","AFC_starboard_aft_waist_launcher_Cap_13_Visual_00","AFC_starboard_aft_waist_launcher_Cap_13_Visual_01","AFC_starboard_aft_waist_launcher_Cap_14_Visual_00","AFC_starboard_aft_waist_launcher_Cap_14_Visual_01","AFC_starboard_aft_waist_launcher_Cap_15_Visual_00","AFC_starboard_aft_waist_launcher_Cap_15_Visual_01","AFC_starboard_aft_waist_launcher_Cap_16_Visual_00","AFC_starboard_aft_waist_launcher_Cap_16_Visual_01","AFC_starboard_aft_waist_launcher_Cap_17_Visual_00","AFC_starboard_aft_waist_launcher_Cap_17_Visual_01","AFC_starboard_aft_waist_launcher_Cap_18_Visual_00","AFC_starboard_aft_waist_launcher_Cap_18_Visual_01","AFC_starboard_aft_waist_launcher_Cap_19_Visual_00","AFC_starboard_aft_waist_launcher_Cap_19_Visual_01","AFC_starboard_aft_waist_launcher_Cap_20_Visual_00","AFC_starboard_aft_waist_launcher_Cap_20_Visual_01","AFC_starboard_aft_waist_launcher_Cap_21_Visual_00","AFC_starboard_aft_waist_launcher_Cap_21_Visual_01","AFC_starboard_aft_waist_launcher_Elevation_Visual_00","AFC_starboard_aft_waist_launcher_Elevation_Visual_01","AFC_starboard_aft_waist_launcher_Elevation_Visual_02","AFC_starboard_aft_waist_launcher_Traverse_Visual_00","AFC_starboard_aft_waist_launcher_Traverse_Visual_01","AFC_starboard_aft_waist_launcher_Traverse_Visual_02"},new string[]{"AMD_WD9_150","AMD_WD9_151","AMD_WD9_152","AMD_WD9_153"},new string[]{"WeaponSystem9"}),new WeaponVisual("Starboard aft CIWS","WeaponSystem10",new string[]{"AFC_starboard_aft_elevator_guard_gun_Elevation_Visual_00","AFC_starboard_aft_elevator_guard_gun_Elevation_Visual_01","AFC_starboard_aft_elevator_guard_gun_Elevation_Visual_02","AFC_starboard_aft_elevator_guard_gun_Elevation_Visual_03","AFC_starboard_aft_elevator_guard_gun_Elevation_Visual_04","AFC_starboard_aft_elevator_guard_gun_Elevation_Visual_05","AFC_starboard_aft_elevator_guard_gun_Traverse_Visual_00","AFC_starboard_aft_elevator_guard_gun_Traverse_Visual_01","AFC_starboard_aft_elevator_guard_gun_Traverse_Visual_02","AFC_starboard_aft_elevator_guard_gun_Traverse_Visual_03"},new string[]{"AMD_WD10_005","AMD_WD10_006","AMD_WD10_007","AMD_WD10_008","AMD_WD10_009","AMD_WD10_010"},new string[]{"WeaponSystem10"})};}
 }
}
