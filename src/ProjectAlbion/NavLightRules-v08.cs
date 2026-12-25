namespace ConquerorVisuals
{
    public enum NavigationLightMode { Auto, On, Off }
    internal static class NavLightRules
    {
        internal static bool ShouldBeOn(NavigationLightMode mode, bool current, bool known,
            float sunAltitude, bool destroyed)
        {
            if (destroyed || mode == NavigationLightMode.Off) return false;
            if (mode == NavigationLightMode.On) return true;
            if (float.IsNaN(sunAltitude) || float.IsInfinity(sunAltitude)) return known && current;
            // Sunset activates the lamps; a small dawn margin prevents flicker.
            return known && current ? sunAltitude < 0.5f : sunAltitude <= 0f;
        }
    }
}
