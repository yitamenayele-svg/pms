using System.Globalization;

namespace EPMS.Web.Services;

/// <summary>
/// Lightweight layout-chrome localization (v2.0 Phase 2): English/Amharic/Arabic strings for the
/// shell (brand, nav groups, topbar, footer, skip link). Resolved from CurrentUICulture, which the
/// Account.SetLanguage action sets via the culture cookie (en-US / am-ET / ar-EG). Falls back to
/// English. Page-level content keeps its own bilingual (En/Am) data fields; full page localization
/// of legacy screens is tracked as follow-up (see docs/IMPLEMENTATION_v2.md).
/// </summary>
public static class UiStrings
{
    private static readonly Dictionary<string, Dictionary<string, string>> Strings = new(StringComparer.OrdinalIgnoreCase)
    {
        ["brand.sub"] = new() { ["en"] = "Strategic Balanced Scorecard", ["am"] = "ስትራተጂክ የተመጣጠነ ስኮርካርድ", ["ar"] = "بطاقة الأداء المتوازنة الاستراتيجية" },
        ["skip"] = new() { ["en"] = "Skip to content", ["am"] = "ወደ ይዘቱ ዝም ብለህ ሂድ", ["ar"] = "تخطي إلى المحتوى" },
        ["nav.dashboards"] = new() { ["en"] = "Dashboards", ["am"] = "ዳሽቦርዶች", ["ar"] = "لوحات المعلومات" },
        ["nav.organisation"] = new() { ["en"] = "Organisation", ["am"] = "ድርጅት", ["ar"] = "المنظمة" },
        ["nav.strategy"] = new() { ["en"] = "Strategy & Planning", ["am"] = "ስትራቴጂ እና እቅድ", ["ar"] = "الاستراتيجية والتخطيط" },
        ["nav.portfolio"] = new() { ["en"] = "Strategy Portfolio", ["am"] = "የስትራቴጂ ፖርትፎሊዮ", ["ar"] = "محفظة الاستراتيجية" },
        ["nav.execution"] = new() { ["en"] = "Execution", ["am"] = "አፈፃፀም", ["ar"] = "التنفيذ" },
        ["nav.scoring"] = new() { ["en"] = "Scoring & People", ["am"] = "ነጥብ እና ሰዎች", ["ar"] = "التقييم والأفراد" },
        ["nav.workflow"] = new() { ["en"] = "Workflow & Reports", ["am"] = "የሥራ ፍሰት እና ሪፖርቶች", ["ar"] = "سير العمل والتقارير" },
        ["nav.growth"] = new() { ["en"] = "Growth & Talent", ["am"] = "እድገት እና ተሰጥኦ", ["ar"] = "النمو والمواهب" },
        ["nav.admin"] = new() { ["en"] = "Administration", ["am"] = "አስተዳደር", ["ar"] = "الإدارة" },
        ["topbar.search"] = new() { ["en"] = "Search employees, units, objectives, KPIs…", ["am"] = "ሰራተኞች፣ ክፍሎች፣ ግቦች፣ KPIዎችን ፈልግ…", ["ar"] = "ابحث عن الموظفين والوحدات والأهداف ومؤشرات الأداء…" },
        ["topbar.notifications"] = new() { ["en"] = "Notifications", ["am"] = "ማሳወቂያዎች", ["ar"] = "الإشعارات" },
        ["topbar.signout"] = new() { ["en"] = "Sign out", ["am"] = "ውጣ", ["ar"] = "تسجيل الخروج" },
        ["topbar.language"] = new() { ["en"] = "Language", ["am"] = "ቋንቋ", ["ar"] = "اللغة" },
        ["footer"] = new() { ["en"] = "EPMS Strategic Balanced Scorecard · Ethiopian Pharmaceutical Supply Service · ASP.NET Core 11 · DevExpress 26.1.6 · Spec v4.0", ["am"] = "EPMS ስትራተጂክ የተመጣጠነ ስኮርካርድ · የኢትዮጵያ ፋርማሲዩቲካል አቅርቦት አገልግሎት · ASP.NET Core 11 · DevExpress 26.1.6", ["ar"] = "بطاقة الأداء المتوازنة الاستراتيجية EPMS · خدمة الإمداد الدوائي الإثيوبية · ASP.NET Core 11 · DevExpress 26.1.6" },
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

    public static bool IsRtl => string.Equals(CultureInfo.CurrentUICulture.TwoLetterISOLanguageName, "ar", StringComparison.OrdinalIgnoreCase);
}
