using System;
using System.Collections.Generic;
using SeaPower;
using UnityEngine;
namespace AlbionFleetDamage.Swift {
 internal sealed class Room {
  internal readonly SpawnAudit SpawnCheck=new SpawnAudit();
  internal readonly string Key,Name;internal readonly bool Port;internal readonly float X;
  internal readonly GameObject[] Groups=new GameObject[4];internal FloodingCompartment Native;
  internal float Current=float.NaN,Worst=float.NaN;internal int State=-1,Index=-1;
  internal Room(string key,string name,bool port,float x){Key=key;Name=name;Port=port;X=x;}
  internal string Side {get{return Port?"Port":"Starboard";}}
 }
 public sealed class Controller:MonoBehaviour {
  internal Vessel Owner;internal string Status="Loading six rooms";
  internal readonly Room[] Rooms={new Room("A","Electrical workshop",true,-5),new Room("B","Machinery service bay",false,-23),new Room("C","Operations room",false,5.5f),new Room("D","Damage-control stores",false,17),new Room("E","Auxiliary pump bay",true,-16),new Room("F","Communications room",true,12.5f)};
  bool bound,failed;float nextBind,nextSample;int tries;
  internal void Bind(Vessel v){Owner=v;}
  GameObject Find(string n){GameObject o;return Owner.VP._objectsDictionary.TryGetValue(n,out o)?o:null;}
  bool BindParts(){
   foreach(var r in Rooms)for(int i=0;i<4;i++){string prefix=r.Key=="A"?"ASD_":"ASD_"+r.Key+"_";r.Groups[i]=Find(prefix+"State"+i);if(r.Groups[i]==null||Find(prefix+"Patch"+i)==null||Find(prefix+"Interior"+i)==null){Status="Waiting for "+r.Key+" stage "+i;return false;}}
   foreach(var r in Rooms)Apply(r,0);return true;
  }
  bool MapCompartments(){
   var c=Owner.Compartments;if(c==null||c._portCompartments==null||c._starboardCompartments==null||c._compartmentsCount<1)return false;
   foreach(var r in Rooms){var list=r.Port?c._portCompartments:c._starboardCompartments;float location=r.X*.01488094f;r.Index=-1;
    for(int i=0;i<Math.Min(c._compartmentsCount,list.Length);i++){var p=list[i];if(p!=null&&Rules.Finite(p._maxIntegrity)&&p._maxIntegrity>0&&location>=Math.Min(p._minPosition,p._maxPosition)&&location<=Math.Max(p._minPosition,p._maxPosition)){r.Index=i+1;r.Native=p;break;}}
    if(r.Index<1){Status="Waiting for "+r.Key+" native bounds";return false;}
   }
   for(int i=0;i<Rooms.Length;i++)for(int j=0;j<i;j++)if(Rooms[i].Port==Rooms[j].Port&&Rooms[i].Index==Rooms[j].Index)throw new InvalidOperationException("Two rooms mapped to the same side compartment: "+Rooms[i].Key+" / "+Rooms[j].Key);
   foreach(var r in Rooms)Entry.Trace("Mapped "+Owner.DisplayNameFull+" room "+r.Key+" "+r.Name+" to "+r.Side+" "+r.Index+", bounds "+r.Native._minPosition+".."+r.Native._maxPosition);
   return true;
  }
  bool MappingCurrent(){var c=Owner.Compartments;if(c==null)return false;foreach(var r in Rooms){var a=r.Port?c._portCompartments:c._starboardCompartments;if(a==null||r.Index<1||r.Index>a.Length||a[r.Index-1]!=r.Native)return false;}return true;}
  void LateUpdate(){
   if(failed||Owner==null)return;
   try{
    if(!bound){if(Time.unscaledTime<nextBind)return;nextBind=Time.unscaledTime+1;if(++tries>60){failed=true;Status="Bind failed; inspect BepInEx log";Entry.Log.LogError(Status);return;}if(!BindParts()||!MapCompartments())return;bound=true;}
    if(Time.unscaledTime>=nextSample){nextSample=Time.unscaledTime+.2f;if(!MappingCurrent()&&!MapCompartments())return;
     foreach(var r in Rooms){var p=r.Native;if(!Rules.Finite(p._currentIntegrity)||!Rules.Finite(p._maxIntegrity)||p._maxIntegrity<=0)continue;
      r.Current=Mathf.Clamp(100*p._currentIntegrity/p._maxIntegrity,0,100);r.Worst=Rules.Worst(p._currentIntegrity,p._lowestIntegrity,p._maxIntegrity);int stage=Owner.IsDestroyed?3:Rules.Stage(r.Worst);
      r.SpawnCheck.CheckRoom(Owner.DisplayNameFull,r.Key,stage,r.Groups,null,Owner.IsDestroyed);
      if(stage!=r.State){Apply(r,stage);Entry.Trace(Owner.DisplayNameFull+": "+r.Key+" "+r.Side+" "+r.Index+" current="+r.Current.ToString("F1")+" worst="+r.Worst.ToString("F1")+" stage="+r.State);}
     }
     Status=Owner.IsDestroyed?"Destroyed: full-wreck controller has visual priority":"Following native history independently on both sides";
    }
    foreach(var r in Rooms)for(int i=0;i<4;i++)if(r.Groups[i]!=null&&r.Groups[i].activeSelf!=(i==r.State))r.Groups[i].SetActive(i==r.State);
   }catch(Exception e){failed=true;Status="Controller stopped; inspect log";Entry.Log.LogError(e);}
  }
  void Apply(Room r,int state){if(state>0)RoomVisibility.Enable(r.Groups[state]);r.State=state;for(int i=0;i<4;i++)if(r.Groups[i]!=null)r.Groups[i].SetActive(i==state);}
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
    if(!added.Add(r))continue;replacements.Add(r);if(PartNames[i].StartsWith("ASD_Wreck_"))wreck.Add(r);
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
static readonly string[] PartNames=new string[]{"ASD_Wreck_000","ASD_Wreck_001","ASD_Wreck_002","ASD_Wreck_003","ASD_Wreck_004","ASD_Wreck_005","ASD_Wreck_006","ASD_Wreck_007","ASD_Wreck_008","ASD_Wreck_009","ASD_Wreck_010","ASD_Wreck_011","ASD_Wreck_012","ASD_Wreck_013","ASD_Wreck_014","ASD_Wreck_015","ASD_Wreck_016","ASD_Wreck_017","ASD_Wreck_018","ASD_Wreck_019","ASD_Wreck_020","ASD_WD0_021","ASD_WD0_022","ASD_WD1_023","ASD_WD1_024","ASD_WD2_025","ASD_WD2_026","ASD_WD3_027","ASD_WD3_028","ASD_WD3_029","ASD_WD3_030","ASD_WD4_031","ASD_WD4_032","ASD_WD5_033","ASD_WD5_034","ASD_WD6_035","ASD_WD6_036","ASD_WD7_037","ASD_WD7_038","ASD_WD8_039","ASD_WD8_040","ASD_Wreck_Liner0","ASD_WD0_Liner","ASD_Wreck_Liner1","ASD_WD1_Liner"};
static readonly float[] Tints=new float[]{1.0f,1.0f,0.64f,0.64f,0.64f,0.64f,0.64f,0.64f,0.64f,0.64f,0.64f,0.64f,0.64f,0.64f,0.64f,1.0f,1.0f,1.0f,0.64f,0.64f,0.64f,0.64f,1.0f,0.64f,1.0f,0.64f,1.0f,0.64f,0.64f,0.64f,1.0f,0.64f,1.0f,0.64f,1.0f,0.64f,1.0f,0.64f,1.0f,0.64f,1.0f,1.0f,1.0f,1.0f,1.0f};
static WeaponVisual[] MakeWeapons(){return new WeaponVisual[]{new WeaponVisual("Forward 76mm","WeaponSystem4",new string[]{"ACV_Gun_Forward_Recoil_Visual_00","ACV_Gun_Forward_Traverse_Visual_00"},new string[]{"ASD_WD0_021","ASD_WD0_022","ASD_WD0_Liner"},new string[]{"WeaponSystem4","WeaponSystem4Default","WeaponSystem4ACV_SAPOMER","WeaponSystem4ACV_VULCANO"}),new WeaponVisual("Aft 76mm","WeaponSystem5",new string[]{"ACV_Gun_Aft_Recoil_Visual_00","ACV_Gun_Aft_Traverse_Visual_00"},new string[]{"ASD_WD1_023","ASD_WD1_024","ASD_WD1_Liner"},new string[]{"WeaponSystem5","WeaponSystem5Default","WeaponSystem5ACV_SAPOMER","WeaponSystem5ACV_VULCANO"}),new WeaponVisual("CIWS","WeaponSystem6",new string[]{"ACV_CIWS_Elevation_Visual_00","ACV_CIWS_Traverse_Visual_00"},new string[]{"ASD_WD2_025","ASD_WD2_026"},new string[]{"WeaponSystem6"}),new WeaponVisual("Dart","WeaponSystem7",new string[]{"ACV_Dart_Cap_01_Visual_00","ACV_Dart_Cap_02_Visual_00","ACV_Dart_Cap_03_Visual_00","ACV_Dart_Cap_04_Visual_00","ACV_Dart_Cap_05_Visual_00","ACV_Dart_Cap_06_Visual_00","ACV_Dart_Cap_07_Visual_00","ACV_Dart_Cap_08_Visual_00","ACV_Dart_Cap_09_Visual_00","ACV_Dart_Cap_10_Visual_00","ACV_Dart_Cap_11_Visual_00","ACV_Dart_Cap_12_Visual_00","ACV_Dart_Cap_13_Visual_00","ACV_Dart_Cap_14_Visual_00","ACV_Dart_Cap_15_Visual_00","ACV_Dart_Cap_16_Visual_00","ACV_Dart_Cap_17_Visual_00","ACV_Dart_Cap_18_Visual_00","ACV_Dart_Cap_19_Visual_00","ACV_Dart_Cap_20_Visual_00","ACV_Dart_Cap_21_Visual_00","ACV_Dart_Elevation_Visual_00","ACV_Dart_Elevation_Visual_01","ACV_Dart_Elevation_Visual_02","ACV_Dart_Traverse_Visual_00","ACV_Dart_Traverse_Visual_01","ACV_Dart_Traverse_Visual_02"},new string[]{"ASD_WD3_027","ASD_WD3_028","ASD_WD3_029","ASD_WD3_030"},new string[]{"WeaponSystem7"}),new WeaponVisual("Port forward bank","WeaponSystem2",new string[]{"ACV_Hatch_01_Visual_00","ACV_Hatch_02_Visual_00","ACV_Hatch_03_Visual_00","ACV_Hatch_04_Visual_00","ACV_Hatch_05_Visual_00","ACV_Hatch_06_Visual_00"},new string[]{"ASD_WD4_031","ASD_WD4_032"},new string[]{"WeaponSystem2"}),new WeaponVisual("Port aft bank","WeaponSystem2",new string[]{"ACV_Hatch_07_Visual_00","ACV_Hatch_08_Visual_00","ACV_Hatch_09_Visual_00","ACV_Hatch_10_Visual_00","ACV_Hatch_11_Visual_00","ACV_Hatch_12_Visual_00"},new string[]{"ASD_WD5_033","ASD_WD5_034"},new string[]{"WeaponSystem2"}),new WeaponVisual("Starboard forward bank","WeaponSystem3",new string[]{"ACV_Hatch_13_Visual_00","ACV_Hatch_14_Visual_00","ACV_Hatch_15_Visual_00","ACV_Hatch_16_Visual_00","ACV_Hatch_17_Visual_00","ACV_Hatch_18_Visual_00"},new string[]{"ASD_WD6_035","ASD_WD6_036"},new string[]{"WeaponSystem3"}),new WeaponVisual("Starboard aft bank","WeaponSystem3",new string[]{"ACV_Hatch_19_Visual_00","ACV_Hatch_20_Visual_00","ACV_Hatch_21_Visual_00","ACV_Hatch_22_Visual_00","ACV_Hatch_23_Visual_00","ACV_Hatch_24_Visual_00"},new string[]{"ASD_WD7_037","ASD_WD7_038"},new string[]{"WeaponSystem3"}),new WeaponVisual("Forward VLS","WeaponSystem1",new string[]{"ACV_Hatch_25_Visual_00","ACV_Hatch_26_Visual_00","ACV_Hatch_27_Visual_00","ACV_Hatch_28_Visual_00","ACV_Hatch_29_Visual_00","ACV_Hatch_30_Visual_00","ACV_Hatch_31_Visual_00","ACV_Hatch_32_Visual_00","ACV_Hatch_33_Visual_00","ACV_Hatch_34_Visual_00","ACV_Hatch_35_Visual_00","ACV_Hatch_36_Visual_00","ACV_Hatch_37_Visual_00","ACV_Hatch_38_Visual_00","ACV_Hatch_39_Visual_00","ACV_Hatch_40_Visual_00"},new string[]{"ASD_WD8_039","ASD_WD8_040"},new string[]{"WeaponSystem1"})};}
 }

}
