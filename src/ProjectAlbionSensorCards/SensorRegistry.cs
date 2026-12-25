using System;
using System.Linq;
using System.Collections.Generic;
using SeaPower;

namespace ProjectAlbion.SensorCards {
 public sealed class RegistryResult {
  public IniHandler Definitions;
  public int MissingBefore, PreservedRuntimeSections;
  public bool Reloaded;
  public Exception Error;
 }

 // Uses Sea Power's own enabled-directory merge and publication. This is not
 // a replacement parser, a copy of another mod's repair, or a catalogue rebuild.
 public sealed class SensorRegistry {
  readonly string[] required;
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
    if(missing==0){handled=current;return result;}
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
     result.Definitions=fresh;result.Reloaded=true;handled=fresh;return result;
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
