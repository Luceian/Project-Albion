using System;
namespace AlbionFleetDamage {
 internal static class Rules {
  internal static bool Finite(float v){return !float.IsNaN(v)&&!float.IsInfinity(v);}
  internal static float Worst(float current,float lowest,float maximum){if(!Finite(maximum)||maximum<=0||!Finite(current))return 100;float value=Math.Max(0,Math.Min(maximum,current));if(Finite(lowest)&&lowest>=0&&lowest<=maximum)value=Math.Min(value,lowest);return 100*value/maximum;}
  internal static int Stage(float remaining){return remaining>=99?0:remaining>=75?1:remaining>=25?2:3;}
  internal static float DamagedHistory(float value,float lowest,float maximum){return Finite(lowest)&&lowest>=0&&lowest<=maximum?Math.Min(value,lowest):value;}
 }
 internal static class WreckRules {
  internal static bool Weapon(bool destroyed,bool repairable,bool alwaysRepairable){return destroyed&&(!repairable||!alwaysRepairable);}
  internal static int Mode(bool whole,bool weapon){return whole?2:weapon?1:0;}
 }
}
