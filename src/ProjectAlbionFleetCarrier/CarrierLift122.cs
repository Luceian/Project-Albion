using System;
namespace AlbionFleetCarrier
{
 // Pure timing state shared by the game integration and the regression harness.
 internal sealed class LiftExtensionState
 {
  internal float Extension { get; private set; }
  float clearSeconds;
  internal LiftExtensionState(bool occupied){Extension=occupied?1:0;clearSeconds=occupied?0:5;}
  internal void Tick(bool occupied,float dt,bool paused)
  {
   if(paused||dt<=0)return;
   clearSeconds=occupied?0:Math.Min(5,clearSeconds+dt);
   float target=occupied||clearSeconds<5?1:0;
   float step=dt/4;
   Extension=Extension<target?Math.Min(target,Extension+step):Math.Max(target,Extension-step);
  }
  internal float Slide { get {return Math.Max(0,Math.Min(1,Extension/.8f));} }
  internal float Rise { get {return Math.Max(0,Math.Min(1,(Extension-.8f)/.2f));} }
 }
}
