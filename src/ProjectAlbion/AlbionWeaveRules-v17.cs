using System;
namespace AlbionMissileFlight
{
    // Game-only flight-path shaping. No guidance, speed, damage or hit override.
    public static class WeaveRules
    {
        public const double MaximumAngle = 2.5;
        public const double PeriodSeconds = 12.0;
        public const double StopMetres = 926.0; // 0.5 nautical miles
        public const double FullMetres = 3704.0; // 2 nautical miles
        public static bool IsWeapon(string id)
        { return id == "alb_tidebreaker_as1" || id == "alb_harpoon_hp01"; }
        public static bool IsStage(int stage)
        { return stage == 6 || (stage >= 8 && stage <= 12) || stage == 14; }
        private static double Smooth(double v)
        { v = Math.Max(0.0, Math.Min(1.0, v)); return v * v * (3.0 - 2.0 * v); }
        public static double Angle(double age, int seed, double distanceMetres)
        {
            if (Double.IsNaN(age) || Double.IsInfinity(age) || Double.IsNaN(distanceMetres) || Double.IsInfinity(distanceMetres)) return 0;
            double ramp = Smooth((age - 4.0) / 6.0);
            double fade = Smooth((distanceMetres - StopMetres) / (FullMetres - StopMetres));
            double phase = ((uint)seed % 997u) * (2.0 * Math.PI / 997.0);
            return MaximumAngle * ramp * fade * Math.Sin(age * 2.0 * Math.PI / PeriodSeconds + phase);
        }
        public static void RotateHorizontal(double dx, double dz, double angle, out double x, out double z)
        {
            double r = angle * Math.PI / 180.0, c = Math.Cos(r), s = Math.Sin(r);
            x = c * dx + s * dz;
            z = -s * dx + c * dz;
        }
    }
}
