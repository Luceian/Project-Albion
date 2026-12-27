using System;
using System.Collections.Generic;
using System.Linq;
using SeaPower;

namespace ProjectAlbion.SensorCards {
 public sealed class RepairPlan {
  public List<MuseumSensorEntry> Entries;
  public Dictionary<string,List<int>> Indices;
  public Dictionary<string,string> Arcs;
  public int Added;
  public void Apply(MuseumObjectEntry card) {
   // These native setters only assign fields. Build and validate everything
   // before replacing these three card-local fields; never clear a catalogue.
   card.SensorEntries=Entries;
   card.SensorIndicesByRef=Indices;
   card.SensorFieldOfViewByRef=Arcs;
  }
 }
 public static class CardRepair {
  public static readonly HashSet<string> ShipIds=new HashSet<string>(StringComparer.Ordinal) {
   "alb_cg_conqueror","acv_corvette","ald_destroyer","act_helicopter_carrier","afc_fleet_carrier",
   "alb_cg_conqueror_mk2","abb_battleship_trials","ara_ssn_trials"
  };
  public static readonly Dictionary<string,string> UnitFolders=new Dictionary<string,string>(StringComparer.Ordinal) {
   {"alb_cg_conqueror","vessels"},{"acv_corvette","vessels"},{"ald_destroyer","vessels"},
   {"act_helicopter_carrier","vessels"},{"afc_fleet_carrier","vessels"},
   {"alb_cg_conqueror_mk2","vessels"},{"abb_battleship_trials","vessels"},{"ara_ssn_trials","vessels"},
   {"alb_wyvern_has1","aircraft"},{"alb_wyvern_ah2","aircraft"}
  };
  public static RepairPlan Prepare(MuseumObjectEntry card,IniHandler unit,IniHandler sensors,
    Func<string,MuseumSensorEntry> create,Func<string,string> formatArcs) {
   if(card==null || string.IsNullOrEmpty(card.IniRef) || !UnitFolders.ContainsKey(card.IniRef) || unit==null || sensors==null) return null;
   int mounts=unit.readValue("SensorSystems","NumberOfSensorSystems",0,false);
   var old=card.SensorEntries??new List<MuseumSensorEntry>();
   var names=new HashSet<string>(old.Where(x=>x!=null).Select(x=>x.IniRef),StringComparer.Ordinal);
   var needed=new List<Tuple<int,string,string>>();
   for(int i=1;i<=mounts;i++) {
    string section="SensorSystem"+i;
    string id=unit.readValue(section,"SystemName","",false);
    if(string.IsNullOrEmpty(id)||names.Contains(id))continue;
    // A failed or incomplete native definition reload leaves the card intact.
    if(!sensors.doesSectionExist(id)) return null;
    needed.Add(Tuple.Create(i,id,unit.readValue(section,"ViewArcs","",false)));
   }
   if(needed.Count==0)return null;
   var result=new RepairPlan {
    Entries=new List<MuseumSensorEntry>(old),
    Indices=card.SensorIndicesByRef==null?new Dictionary<string,List<int>>():card.SensorIndicesByRef.ToDictionary(x=>x.Key,x=>new List<int>(x.Value)),
    Arcs=card.SensorFieldOfViewByRef==null?new Dictionary<string,string>():new Dictionary<string,string>(card.SensorFieldOfViewByRef)
   };
   foreach(var mount in needed) {
    if(names.Add(mount.Item2)) {
     var sensor=create(mount.Item2);
     if(sensor==null||sensor.IniRef!=mount.Item2)throw new InvalidOperationException("Sensor factory mismatch: "+mount.Item2);
     result.Entries.Add(sensor);result.Added++;
    }
    List<int> indices;
    if(!result.Indices.TryGetValue(mount.Item2,out indices))result.Indices[mount.Item2]=indices=new List<int>();
    if(!indices.Contains(mount.Item1))indices.Add(mount.Item1);
    if(!result.Arcs.ContainsKey(mount.Item2)) {
     string arcs=formatArcs(mount.Item3);
     if(arcs!=null)result.Arcs[mount.Item2]=arcs;
    }
   }
   return result;
  }
 }
}
