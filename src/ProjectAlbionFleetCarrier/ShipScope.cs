using System;

namespace AlbionFleetCarrier
{
    internal static class ShipScope
    {
        public static bool IsAlbion(string filename)
        {
            if(String.IsNullOrEmpty(filename))return false;
            int start=Math.Max(filename.LastIndexOf('/'),filename.LastIndexOf('\\'))+1;
            int dot=filename.LastIndexOf('.');int end=dot>=start?dot:filename.Length;
            return end-start==17 && String.Compare(filename,start,"afc_fleet_carrier",0,17,StringComparison.Ordinal)==0;
        }
    }
}
