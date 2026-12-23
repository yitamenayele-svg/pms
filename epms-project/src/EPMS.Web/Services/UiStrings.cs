using System.Globalization;

namespace EPMS.Web.Services;

/// <summary>
/// Lightweight layout-chrome localization (v2.0 Phase 2): English/Amharic strings for the
/// shell (brand, nav groups, topbar, footer, skip link). Resolved from CurrentUICulture, which the
/// Account.SetLanguage action sets via the culture cookie (en-US / am-ET). Falls back to
/// English. Page-level content keeps its own bilingual (En/Am) data fields; full page localization
/// of legacy screens is tracked as follow-up (see docs/IMPLEMENTATION_v2.md).
/// </summary>
public static class UiStrings
{
    private static readonly Dictionary<string, Dictionary<string, string>> Strings = new(StringComparer.OrdinalIgnoreCase)
    {
        ["brand.sub"] = new() { ["en"] = "Strategic Balanced Scorecard", ["am"] = "ስትራተጂክ የተመጣጠነ ስኮርካርድ" },
        ["skip"] = new() { ["en"] = "Skip to content", ["am"] = "ወደ ይዘቱ ዝም ብለህ ሂድ" },
        ["nav.dashboards"] = new() { ["en"] = "Dashboards", ["am"] = "ዳሽቦርዶች" },
        ["nav.organisation"] = new() { ["en"] = "Organisation", ["am"] = "ድርጅት" },
        ["nav.strategy"] = new() { ["en"] = "Strategy & Planning", ["am"] = "ስትራቴጂ እና እቅድ" },
        ["nav.portfolio"] = new() { ["en"] = "Strategy Portfolio", ["am"] = "የስትራቴጂ ፖርትፎሊዮ" },
        ["nav.execution"] = new() { ["en"] = "Execution", ["am"] = "አፈፃፀም" },
        ["nav.scoring"] = new() { ["en"] = "Scoring & People", ["am"] = "ነጥብ እና ሰዎች" },
        ["nav.workflow"] = new() { ["en"] = "Workflow & Reports", ["am"] = "የሥራ ፍሰት እና ሪፖርቶች" },
        ["nav.growth"] = new() { ["en"] = "Growth & Talent", ["am"] = "እድገት እና ተሰጥኦ" },
        ["nav.admin"] = new() { ["en"] = "Administration", ["am"] = "አስተዳደር" },
        ["topbar.search"] = new() { ["en"] = "Search employees, units, objectives, KPIs…", ["am"] = "ሰራተኞች፣ ክፍሎች፣ ግቦች፣ KPIዎችን ፈልግ…" },
        ["topbar.notifications"] = new() { ["en"] = "Notifications", ["am"] = "ማሳወቂያዎች" },
        ["topbar.signout"] = new() { ["en"] = "Sign out", ["am"] = "ውጣ" },
        ["topbar.language"] = new() { ["en"] = "Language", ["am"] = "ቋንቋ" },
        ["footer"] = new() { ["en"] = "EPMS Strategic Balanced Scorecard · Ethiopian Pharmaceutical Supply Service · ASP.NET Core 11 · DevExpress 26.1.6 · Spec v4.0", ["am"] = "EPMS ስትራተጂክ የተመጣጠነ ስኮርካርድ · የኢትዮጵያ ፋርማሲዩቲካል አቅርቦት አገልግሎት · ASP.NET Core 11 · DevExpress 26.1.6" },
    };

    public static string Get(string key)
    {
        string lang = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;
        if (Strings.TryGetValue(key, out var byLang))
        {
            if (byLang.TryGetValue(lang, out var value)) return value;
            if (byLang.TryGetValue("en", out var en)) return en;
        }
        return key;
    }
}
