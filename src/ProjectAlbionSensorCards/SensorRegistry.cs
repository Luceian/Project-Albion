using System;
using System.Linq;
using System.Collections.Generic;
using System.IO;
using SeaPower;

namespace ProjectAlbion.SensorCards {
 public sealed class RegistryResult {
  public IniHandler Definitions;
  public int MissingBefore, PreservedRuntimeSections;
  public bool Reloaded, Verified;
  public Exception Error;
 }

 // Uses Sea Power's own enabled-directory merge and publication. This is not
 // a replacement parser, a copy of another mod's repair, or a catalogue rebuild.
 public sealed class SensorRegistry {
  // Discover ownership separately from the game's merged (and potentially
  // modified) section list. Only Sea Power reads and merges the actual values.
  static readonly string[] packageNames={
   "ALB_Albion_Lookouts","ALB_Merlin_Mk1","ALB_Galahad_Mk1","ALB_Percival_Mk1",
   "ALB_Cavall_Mk1","ALB_Tristan_Mk1","ALB_Morgana_Mk1","ALB_Questing_Beast_Mk1",
   "ALB_Bedivere_Mk1","ALB_Bedivere_Air","ALB_Bran_Mk1","ALB_Tristan_Air",
   "ALB_Viviane_Mk1","ALB_Nixie_P_Sonar","ALB_Nixie_A_Sonar","ACT_Towed_Sonar",
   "ALB_Bedivere_Laser","ALB_Bedivere_Air_Laser"
  };
  public static SensorRegistry ForPackage(string path) {
   var headers=new HashSet<string>(StringComparer.Ordinal);
   foreach(var raw in File.ReadLines(path)) {
    var line=raw.TrimStart();
    if(!line.StartsWith("[",StringComparison.Ordinal))continue;
    int end=line.IndexOf(']');
    if(end>1)headers.Add(line.Substring(1,end-1).Trim());
   }
   var absent=packageNames.Where(id=>!headers.Contains(id)).ToArray();
   if(absent.Length!=0)throw new InvalidDataException("Albion systems/sensors.ini is missing "+string.Join(", ",absent));
   return new SensorRegistry(packageNames);
  }
  readonly string[] required;
  public int RequiredCount {get{return required.Length;}}
  readonly Func<IniHandler> reload;
  IniHandler handled;
  public SensorRegistry(IEnumerable<string> required):this(required,NativeReload) {}
  public SensorRegistry(IEnumerable<string> required,Func<IniHandler> reload) {
   this.required=required.Distinct(StringComparer.Ordinal).ToArray();
   if(this.required.Length==0||this.required.Any(x=>string.IsNullOrEmpty(x)||(!x.StartsWith("ALB_",StringComparison.Ordinal)&&x!="ACT_Towed_Sonar")))
    throw new ArgumentException("Expected Albion's own sensor identifiers");
   this.reload=reload;
  }
  static IniHandler NativeReload(){return Utils.openVirtualIniFile("systems","sensors","sensors",false);}
  static Dictionary<string,Dictionary<string,string>> Snapshot(IniHandler definitions) {
   return definitions.getNamesOfAllSections().ToDictionary(x=>x,x=>new Dictionary<string,string>(definitions.GetSectionKeyValues(x)),StringComparer.Ordinal);
  }
  public RegistryResult Ensure() {
   // Native builds use the same lock. No frame loop or recurring timer exists.
   lock(IniHandler.VirtualIniBuildLock) {
    var current=IniHandler.findCompletedVirtualFile("virtual_sensors");
    var result=new RegistryResult{Definitions=current};
    if(current==null||ReferenceEquals(current,handled))return result;
    int missing=required.Count(x=>!current.doesSectionExist(x));
    result.MissingBefore=missing;
    if(missing==0){handled=current;result.Verified=true;return result;}
    var before=Snapshot(current);
    try {
     var fresh=reload();
     if(fresh==null||!ReferenceEquals(fresh,IniHandler.findCompletedVirtualFile("virtual_sensors")))
      throw new InvalidOperationException("Native sensor loader did not publish a completed registry");
     var stillMissing=required.Where(x=>!fresh.doesSectionExist(x)).ToArray();
     if(stillMissing.Length>0)throw new InvalidOperationException("Native reload left missing Albion sensors: "+string.Join(", ",stillMissing));
     // Preserve unrelated definitions injected only at runtime. Existing file
     // definitions and overrides are resolved by the native load-order merge.
     foreach(var section in before) {
      if(fresh.doesSectionExist(section.Key))continue;
      fresh.AddSection(section.Key,new Dictionary<string,string>(section.Value));
      result.PreservedRuntimeSections++;
     }
     result.Definitions=fresh;result.Reloaded=true;result.Verified=true;handled=fresh;return result;
    }catch(Exception e) {
     // The native constructor replaces its filename-keyed cache while building.
     // Restore the prior complete snapshot if a reload fails midway. Never
     // leave the game with a partially built or emptied sensor definition file.
     var restored=new IniHandler("virtual_sensors.ini");
     foreach(var section in before)restored.AddSection(section.Key,new Dictionary<string,string>(section.Value));
     IniHandler.publishCompletedVirtualFile("virtual_sensors",restored);
     handled=restored;result.Definitions=restored;result.Error=e;return result;
    }
   }
  }
 }
}
