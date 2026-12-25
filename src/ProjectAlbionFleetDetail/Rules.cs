using System;
namespace AlbionFleetRender {
 public static class Rules {
  public static bool IsShip(string id) { return id=="acv_corvette" || id=="ald_destroyer" || id=="alb_cg_conqueror" || id=="act_helicopter_carrier" || id=="afc_fleet_carrier"; }
  public static int Level(double fraction,int previous) {
   if(double.IsNaN(fraction)||double.IsInfinity(fraction)||fraction<0)return 0;
   if(previous==0)return fraction<.16?2:fraction<.55?1:0;
   if(previous==1)return fraction>.65?0:fraction<.16?2:1;
   return fraction>.65?0:fraction>.20?1:2;
  }
 }
}
