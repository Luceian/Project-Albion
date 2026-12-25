using System;

namespace AlbionCarrierTest
{
    internal static class ShipScope
    {
        public static bool IsAlbion(string filename)
        {
            if(String.IsNullOrEmpty(filename))return false;
            int start=Math.Max(filename.LastIndexOf('/'),filename.LastIndexOf('\\'))+1;
            int dot=filename.LastIndexOf('.');int end=dot>=start?dot:filename.Length;
            return end-start==22 && String.Compare(filename,start,"act_helicopter_carrier",0,22,StringComparison.Ordinal)==0;
        }
    }
}
