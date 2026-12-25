using System;
namespace AlbionFleetCarrier
{
 internal static class CarrierDeck
 {
  // One conversion into carrier-local metres can protect every nearby lift.
  internal static int NearLiftMask(float x,float y,float z)
  {
   if(!(y>8&&y<23))return 0;
   int side=x<0?0:1;float outward=Math.Abs(x);
   if(!(outward>18&&outward<45))return 0;
   int mask=0;
   if(Math.Abs(z-36f)<12)mask|=1<<side;
   if(Math.Abs(z-(-105.940055f))<12)mask|=1<<(side+2);
   return mask;
  }
 }
}
