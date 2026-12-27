using System;
using System.Collections.Generic;
namespace ProjectAlbion.Workshop
{
    internal static class PennantRules
    {
        internal static string Ensign(string ship)
        {
            switch (ship)
            {
                case "acv_corvette": return "ACV_Flag_Mast";
                case "ald_destroyer": return "ALD_Flag_Mast";
                case "alb_cg_conqueror_mk2":
                case "alb_cg_conqueror": return "CQ_Flag_Main";
                case "act_helicopter_carrier": return "ACT_Flag_Mast";
                case "afc_fleet_carrier": return "AFC_Ensign";
                case "abb_battleship_trials": return "ABB_Flag_Mast";
                default: return null;
            }
        }

        internal static bool Match(string a, string b)
        {
            return !string.IsNullOrWhiteSpace(a) && string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
        }

        // The generated campaign objective names the ship section, not a UI selection.
        internal static string Section(Dictionary<string, Dictionary<string,string>> sections)
        {
            if (sections == null) return null;
            foreach (var item in sections)
            {
                if (!item.Key.StartsWith("Trigger",StringComparison.OrdinalIgnoreCase) || item.Value == null) continue;
                string name, disabled, kind, id;
                if (item.Value.TryGetValue("Name",out name) && Match(name,"ForceFlagshipMustSurvive")
                    && (!item.Value.TryGetValue("Disabled",out disabled) || (!Match(disabled,"True") && disabled!="1"))
                    && item.Value.TryGetValue("Condition_Condition1_Type",out kind) && Match(kind,"UnitDestroyed")
                    && item.Value.TryGetValue("Condition_Condition1_Units",out id) && !string.IsNullOrWhiteSpace(id)
                    && sections.ContainsKey(id.Trim())) return id.Trim();
            }
            return null;
        }

        internal static bool Fly(bool live, bool player, string section, string tag, string nominatedSection,
                                  string nominatedTag, bool leader, bool companion)
        {
            if (!live) return false;
            if (player && !string.IsNullOrWhiteSpace(nominatedTag)) return Match(tag,nominatedTag);
            if (player && !string.IsNullOrWhiteSpace(nominatedSection)) return Match(section,nominatedSection);
            return leader && companion;
        }
    }
}
