using System;
using System.Linq;
using System.Reflection;
using System.IO;
using System.Collections.Generic;
using AnchorChain;
using BepInEx.Logging;
using HarmonyLib;
using SeaPower;

namespace ProjectAlbion.SensorCards {
 [ACPlugin("albion.sensor.cards091", "Albion native sensors and cards", "1.1.0")]
 public sealed class Entry:IAnchorChainMod {
  static Harmony harmony;
  static ManualLogSource log;
  static NativeCalculations calculations;
  static SensorRegistry registry;
  static string modRoot;
  static readonly HashSet<string> logged=new HashSet<string>();
  public void TriggerEntryPoint() {
   if(harmony!=null)return;
   log=BepInEx.Logging.Logger.CreateLogSource("Albion Sensors");
   if(typeof(IniHandler).Module.ModuleVersionId.ToString()!="875e9708-6803-45c5-96b4-008c762358eb") {
    log.LogWarning("Different game assembly; native sensor and card repair skipped pending compatibility review.");return;
   }
   try {
    calculations=new NativeCalculations();
    modRoot=Directory.GetParent(Path.GetDirectoryName(typeof(Entry).Assembly.Location)).FullName;
    harmony=new Harmony("albion.sensor.cards091");
    harmony.Patch(AccessTools.PropertyGetter(typeof(MuseumObjectEntry),"SensorEntriesSearch"),prefix:new HarmonyMethod(typeof(Entry),"BeforeSensorRows"));
    EnsureDefinitions();
    log.LogInfo("Ready: Albion uses the game's own sensor-file loader and repairs its own unit cards. No Tactical UI dependency, catalogue rebuild, frame loop or combat patch.");
   }catch(Exception e){if(harmony!=null)harmony.UnpatchSelf();harmony=null;log.LogError(e);}
  }
  static void EnsureDefinitions() {
   if(!FileManager.InstanceExists(false)||!UnitMetadataProvider.InstanceExists(false)||UnitMetadataProvider.Instance.UnitData==null)return;
   // Respect disabled/duplicate installations and do not force a load while the
   // game is still discovering folders. The official preloader starts us after
   // startup; the card-read path also permits a delayed initialization.
   bool enabled=FileManager.Instance.Directories.Any(d=>d.IsChecked&&d.IsRootLayout&&d.DirectoryInfo!=null&&
    string.Equals(Path.GetFullPath(d.DirectoryInfo.FullName).TrimEnd('\\','/'),Path.GetFullPath(modRoot).TrimEnd('\\','/'),StringComparison.OrdinalIgnoreCase));
   if(!enabled)return;
   if(registry==null) {
    var own=Utils.openIniFile(Path.Combine(modRoot,"systems","sensors.ini"),true,false,false);
    if(own==null)throw new FileNotFoundException("Albion sensor definitions are missing");
    registry=new SensorRegistry(own.getNamesOfAllSections());
   }
   var result=registry.Ensure();
   if(result.Error!=null)log.LogError("Native sensor reload failed; previous registry restored: "+result.Error);
   else if(result.Reloaded)log.LogInfo("Native sensor-file reload restored "+result.MissingBefore+" missing Albion definitions; preserved "+result.PreservedRuntimeSections+" runtime-only sections. Unit catalogue retained.");
  }
  static void BeforeSensorRows(MuseumObjectEntry __instance) {
   if(__instance==null||string.IsNullOrEmpty(__instance.IniRef)||!CardRepair.UnitFolders.ContainsKey(__instance.IniRef))return;
   try {
    EnsureDefinitions();
    if(!UnitMetadataProvider.InstanceExists(false))return;
    var data=UnitMetadataProvider.Instance.UnitData;
    if(data==null)return;
    System.ValueTuple<int,SimpleObjectParameters> item;
    if(!data.TryGetValue(new System.ValueTuple<string,string>(CardRepair.UnitFolders[__instance.IniRef],__instance.IniRef),out item))return;
    var sensors=IniHandler.findCompletedVirtualFile("virtual_sensors");
    var plan=CardRepair.Prepare(__instance,item.Item2._ini,sensors,id=> {
     var names=LocalizationLoader.OpenVirtualLocalizationFile("language_"+LanguageResourceHandler.Instance.Language,"systemgroups","systemgroups",true);
     return new SensorCardFactory(sensors,names,calculations,__instance.ModSource).Create(id);
    },calculations.ViewArcs);
    if(plan==null)return;
    plan.Apply(__instance);
    if(logged.Add(__instance.IniRef))log.LogInfo(__instance.IniRef+": added "+plan.Added+" missing sensor entries to the existing card; total="+plan.Entries.Count+". Unit catalogue retained.");
   }catch(Exception e) {
    if(logged.Add("error:"+__instance.IniRef))log.LogWarning("Sensor rows left unchanged for "+__instance.IniRef+": "+e);
   }
  }
 }
 public sealed class NativeCalculations:ICardCalculations {
  readonly MethodInfo frequency,radar,passive,arcs;
  public NativeCalculations() {
   var assembly=typeof(IniHandler).Assembly;
   var encyclopedia=assembly.GetType("SeaPower.EncyclopedicDataManager",true);
   var scorer=assembly.GetType("SeaPower.PointValueSensorScorer",true);
   const BindingFlags flags=BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Static;
   frequency=encyclopedia.GetMethod("ParseRadarFrequency",flags,null,new[]{typeof(string)},null);
   arcs=encyclopedia.GetMethod("FormatViewArcs",flags,null,new[]{typeof(string)},null);
   radar=scorer.GetMethod("RadarDetectionRangeNmi",flags,null,new[]{typeof(SensorDataRadarComponent).MakeByRefType(),typeof(float)},null);
   passive=scorer.GetMethod("EstimatePassiveSonarRanges",flags,null,new[]{typeof(string),typeof(SensorData),typeof(float),typeof(bool)},null);
   if(new[]{frequency,radar,passive,arcs}.Any(x=>x==null))throw new MissingMethodException("Native sensor display calculations changed");
  }
  public Globals.Frequency Frequency(string value){return (Globals.Frequency)frequency.Invoke(null,new object[]{value});}
  public float RadarRange(SensorDataRadarComponent data,float rcs){return (float)radar.Invoke(null,new object[]{data,rcs});}
  public float[] PassiveRanges(string id) {
   var ranges=passive.Invoke(null,new object[]{id,null,12f,false});var t=ranges.GetType();
   return new[]{(float)t.GetField("Weighted").GetValue(ranges),(float)t.GetProperty("Loud").GetValue(ranges,null),(float)t.GetProperty("Quiet").GetValue(ranges,null)};
  }
  public string ViewArcs(string value){return (string)arcs.Invoke(null,new object[]{value});}
 }
}
