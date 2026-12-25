using System;
using System.Linq;
using System.Collections.Generic;
using SeaPower;
using Seapower;

namespace ProjectAlbion.SensorCards {
 public interface ICardCalculations {
  Globals.Frequency Frequency(string value);
  float RadarRange(SensorDataRadarComponent data,float rcs);
  float[] PassiveRanges(string id);
  string ViewArcs(string value);
 }

 // Mirrors the installed v0.9.1 LoadSensors presentation fields. Values are
 // read from the game's merged definitions; detection equations remain native.
 public sealed class SensorCardFactory {
  readonly IniHandler definitions,names;
  readonly ICardCalculations calculations;
  readonly string source;
  public SensorCardFactory(IniHandler definitions,IniHandler names,ICardCalculations calculations,string source) {
   this.definitions=definitions; this.names=names; this.calculations=calculations; this.source=source;
  }
  string S(string id,string key,string fallback="") {return definitions.readValue(id,key,fallback,false);}
  float F(string id,string key,float fallback=0) {return definitions.readValue(id,key,fallback,false);}
  int I(string id,string key,int fallback=0) {return definitions.readValue(id,key,fallback,false);}
  bool B(string id,string key,bool fallback=false) {return definitions.readValue(id,key,fallback,false);}
  string[] Bands(string id) {
   return S(id,"Frequencies").Replace("All","VHF-Band,UHF-Band,L-Band,S-Band,C-Band,X-Band,Ku-Band,K-Band,Ka-Band").Split(',');
  }
  public MuseumSensorEntry Create(string id) {
   if(!definitions.doesSectionExist(id)) throw new InvalidOperationException("Missing sensor definition: "+id);
   MuseumSensorEntry entry;
   switch(S(id,"Kind").ToLowerInvariant()) {
    case "radar": entry=Radar(id); break;
    case "sonar": entry=Sonar(id); break;
    case "visual": entry=new MuseumVisualEntry {
     Type="Visual",UseIRValues=B(id,"UseIRValues"),NightVisionLevel=F(id,"NightVisionLevel"),
     MaxRangeMultiplier=F(id,"MaxRangeMultiplier"),VidRangeMultiplier=F(id,"VIDRangeMultiplier"),
     LookDownMultiplier=F(id,"LookDownMultiplier"),IsRecon=B(id,"Recon")};break;
    case "esm": entry=new MuseumEsmEntry {Type=S(id,"Type")+"ESM",Frequencies=Bands(id)};break;
    case "ecm": entry=new MuseumEcmEntry {Type=S(id,"Type")+"ECM",JamChannels=I(id,"JamChannels"),
     JamChance=F(id,"JamChance",0.15f),CanDeceive=!S(id,"Type").Trim().Equals("Offensive",StringComparison.OrdinalIgnoreCase),Frequencies=Bands(id)};break;
    case "laserdesignator": entry=new MuseumLaserDesignatorEntry {Type="LaserDesignator",
     MaxRange=Length.FromNauticalMiles(F(id,"MaxRange")),TargetChannels=I(id,"TargetChannels"),
     WeaponChannels=I(id,"WeaponChannels"),NightCapable=B(id,"NightCapable")};break;
    default: throw new NotSupportedException("Unsupported Albion display sensor kind: "+S(id,"Kind"));
   }
   var text=(names==null?"":names.readValue("SystemNames",id,"",false)).Split('|');
   var dates=S(id,"ServiceDate").Split('|');
   entry.IniRef=id;entry.DisplayName=string.IsNullOrEmpty(text[0])?id:text[0];
   entry.Description=text.Length>1?text[1]:"";
   entry.ServiceEntryDate=dates[0].Length>0?int.Parse(dates[0]):0;
   entry.ServiceExitDate=dates.Length>1&&dates[1].Length>0?int.Parse(dates[1]):0;
   entry.HiddenInEncyclopedia=definitions.readValue(id,"HideIn",new HashSet<ObjectBase.HiddenIn>(),false).Contains((ObjectBase.HiddenIn)1);
   entry.ModSource=source;
   return entry;
  }
  MuseumRadarEntry Radar(string id) {
   bool targeting=S(id,"Type").ToLowerInvariant()=="targeting";
   float gain=F(id,"Gain"),lookDown=F(id,"LookDownMultiplier",1);
   var data=new SensorDataRadarComponent {
    _maxRange=F(id,"MaxRange",25)*1000f*0.0148809375f,
    _gain=gain,_gainFactor=(float)Math.Pow(10,gain/10f),_peakPower=F(id,"PeakPower",100),
    _frequency=calculations.Frequency(S(id,"Frequency"))
   };
   float airSmall=calculations.RadarRange(data,5);
   return new MuseumRadarEntry {
    Type=S(id,"Role")+S(id,"Type")+"Radar",
    CanDetectAir=S(id,"Role").ToLowerInvariant()!="surface",CanDetectSurface=S(id,"Role").ToLowerInvariant()!="air",
    AirRangeSmall=Length.FromNauticalMiles(airSmall),AirRangeLarge=Length.FromNauticalMiles(calculations.RadarRange(data,100)),
    SurfaceRangeSmall=Length.FromNauticalMiles(calculations.RadarRange(data,1000)),SurfaceRangeLarge=Length.FromNauticalMiles(calculations.RadarRange(data,10000)),
    LandRange=Length.FromNauticalMiles(calculations.RadarRange(data,1)),
    TargetChannels=I(id,"TargetChannels"),WeaponChannels=I(id,"WeaponChannels"),
    MinRange=Length.FromKilometres(F(id,"MinRange")),MaxRange=Length.FromKilometres(F(id,"MaxRange")),
    LookDownApplicable=lookDown!=1,LookDownMaxRange=Length.FromNauticalMiles(airSmall*lookDown),
    MinAltitude=Length.FromMetres(targeting?0:F(id,"MinAltitude")),MaxAltitude=Length.FromMetres(targeting?0:F(id,"MaxAltitude")),
    Frequency=S(id,"Frequency"),Gain=gain,PeakPower=F(id,"PeakPower")
   };
  }
  MuseumSonarEntry Sonar(string id) {
   float passive=F(id,"PassiveRange"),active=F(id,"ActiveRange");
   float[] ranges=passive>0?calculations.PassiveRanges(id):new float[3];
   if(ranges[0]<=0) ranges=new[]{passive/1.852f,passive/1.852f,passive/1.852f};
   return new MuseumSonarEntry {
    Type=S(id,"Type")+"Sonar",PassiveRange=passive,ActiveRange=active,
    PassiveRangeCalculated=Length.FromNauticalMiles(ranges[0]),PassiveRangeLoud=Length.FromNauticalMiles(ranges[1]),PassiveRangeQuiet=Length.FromNauticalMiles(ranges[2]),
    ActiveRangeCalculated=Length.FromKilometres(active),SonarFrequency=S(id,"SonarFrequency"),OutputPower=F(id,"OutputPower"),Gain=F(id,"Gain"),Frequency=S(id,"Frequency"),ActiveGain=F(id,"ActiveGain")
   };
  }
 }
}
