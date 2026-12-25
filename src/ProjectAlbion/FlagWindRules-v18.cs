using System;
namespace ConquerorVisuals {
 public static class FlagWindRules {
  public static void Point(double length,double height,double u,double v,double baseY,double dx,double dz,double speed,double phase,out double x,out double y,out double z) {
   double tension=Math.Max(0,Math.Min(1,speed/10.0));
   double stretch=.12+.88*Math.Sqrt(tension);
   double ripple=height*u*tension*(.10*Math.Sin(7*u-phase+v)+.025*Math.Sin(15*u-1.6*phase));
   x=dx*length*stretch-dz*ripple;
   z=dz*length*stretch+dx*ripple;
   y=baseY-length*.65*(1-tension)*u;
  }
 }
}
