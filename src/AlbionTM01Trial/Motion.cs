using System;
namespace Albion.MortarTrial {
 internal static class Motion {
  internal const float ReadyAngle=30f, LoadAngle=15f;
  // Use a bounded acceleration and brake before reaching the stop.
  // Substeps also handle low frame rates and accelerated game time.
  internal static void Turn(ref float angle,ref float speed,float goal,float dt){
   if(dt<=0)return;
   if(dt>=6){angle=goal;speed=0;return;}
   const float vmax=56f,accel=96f;
   int steps=(int)Math.Ceiling(dt*120.0);
   float h=dt/steps;
   for(int n=0;n<steps;n++){
    float error=goal-angle;
    // Brake with a small margin for the next integration step.
    float demand=Math.Sign(error)*Math.Min(vmax,(float)Math.Sqrt(1.82f*accel*Math.Abs(error)));
    float next=speed+Math.Max(-accel*h,Math.Min(accel*h,demand-speed));
    float dx=(speed+next)*.5f*h;
    if(Math.Abs(error)<.001f&&Math.Abs(speed)<1){angle=goal;speed=0;return;}
    if(Math.Abs(error)<=Math.Abs(dx)&&error*dx>=0&&Math.Abs(speed)<3){angle=goal;speed=0;return;}
    angle+=dx;speed=next;
    if(angle>105||angle< -105){angle=Math.Sign(angle)*105;speed=0;}
   }
  }
  internal static float Ease(float t){
   t=Math.Max(0f,Math.Min(1f,t));
   return t*t*t*(10f+t*(-15f+6f*t));
  }
  internal static float Phase(float x,float a,float b){return Ease((x-a)/(b-a));}
  internal static float Gate(float x){return Phase(x,0,.86f)*(1-Phase(x,2.50f,3.36f));}
  internal static float Lower(float x){return Phase(x,-1.65f,-.02f)*(1-Phase(x,3.36f,4));}
  internal static float Travel(float x){return Phase(x,.88f,2.48f);}
 }
}
