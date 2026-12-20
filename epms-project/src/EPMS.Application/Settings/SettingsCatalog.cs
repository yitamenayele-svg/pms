using EPMS.Domain;

namespace EPMS.Application.Settings;

/// <summary>Configuration scope / inheritance level (Master §2.13). Precedence (highest first):
/// User > Period > Plan > Organization > Global > Catalog default.</summary>
public enum SettingScope { Global, Organization, Plan, Period, User }

/// <summary>Value kind understood by the Settings Center UI + validator.</summary>
public enum SettingValueType { Text, Integer, Decimal, Boolean, Color, Select, TimeZone, Currency, Language }

/// <summary>One configurable setting: key, section, type, safe default, scope, validation range/options.</summary>
public sealed record SettingDefinition(
    string Key, string Section, string Label, string Description, SettingValueType Type,
    string DefaultValue, SettingScope Scope = SettingScope.Organization,
    decimal? Min = null, decimal? Max = null,
    IReadOnlyList<string>? Options = null, bool IsSensitive = false, bool RestartRequired = false);

/// <summary>
/// Strongly-typed settings catalog (Master §2.14): the single source of truth for every
/// General Settings key. Controllers/views never hardcode business rules — they read through
/// the SettingsService, which resolves values from this catalog + persisted SystemPolicy rows.
/// Defaults are safe and match current behaviour (changing a default never rewrites history).
/// </summary>
public static class SettingsCatalog
{
    public const string SectionOrganization = "Organization";
    public const string SectionApplication = "Application";
    public const string SectionStrategicPlanning = "Strategic Planning";
    public const string SectionPerformance = "Performance Evaluation";
    public const string SectionKpi = "KPI & Measurement";
    public const string SectionAppearance = "Appearance";
    public const string SectionSecurity = "Security";
    public const string SectionNotifications = "Notifications";
    public const string SectionWorkflow = "Workflow & Approvals";
    public const string SectionData = "Data & Maintenance";

    private static SettingDefinition S(string key, string section, string label, string desc, SettingValueType type, string def,
        SettingScope scope = SettingScope.Organization, decimal? min = null, decimal? max = null, IReadOnlyList<string>? options = null, bool sensitive = false, bool restart = false)
        => new(key, section, label, desc, type, def, scope, min, max, options, sensitive, restart);

    public static readonly IReadOnlyList<SettingDefinition> All = new List<SettingDefinition>
    {
        // ---- Organization (§2.3) ----
        S("Organization.Name", SectionOrganization, "Organization name", "Legal/display name used in headers, reports and documents.", SettingValueType.Text, "Ethiopian Pharmaceutical Supply Service"),
        S("Organization.Description", SectionOrganization, "Organization description", "Short description shown on the login screen and reports.", SettingValueType.Text, "EPMS — Strategic Balanced Scorecard"),
        S("Organization.Address", SectionOrganization, "Address", "Head office address printed on official reports.", SettingValueType.Text, "Addis Ababa, Ethiopia"),
        S("Organization.ContactEmail", SectionOrganization, "Contact email", "Public contact email.", SettingValueType.Text, "info@epss.local"),
        S("Organization.ContactPhone", SectionOrganization, "Contact phone", "Public contact phone.", SettingValueType.Text, "+251-11-000-0000"),
        S("Organization.Website", SectionOrganization, "Website", "Organization website URL.", SettingValueType.Text, "https://www.epss.local"),
        S("Organization.FiscalYearStartMonth", SectionOrganization, "Fiscal year start month", "Month (1-12) the fiscal year begins; drives default period dates (§2.3).", SettingValueType.Integer, "7", min: 1, max: 12),
        S("Organization.DefaultLanguage", SectionOrganization, "Default language", "Default UI/report language.", SettingValueType.Language, "en", options: new[] { "en", "am" }),
        S("Organization.DefaultCountry", SectionOrganization, "Default country", "ISO country code for regional defaults.", SettingValueType.Text, "ET"),
        S("Organization.TimeZoneId", SectionOrganization, "Time zone", "Windows/IANA time-zone ID used for business dates.", SettingValueType.TimeZone, "Africa/Addis_Ababa"),
        S("Organization.DateFormat", SectionOrganization, "Date format", "Short date pattern used across grids and reports.", SettingValueType.Text, "yyyy-MM-dd"),
        S("Organization.NumberFormat", SectionOrganization, "Number format", "Thousands/decimal pattern.", SettingValueType.Text, "#,##0.00"),
        S("Organization.CurrencyCode", SectionOrganization, "Currency", "Default currency for compensation/payroll exports.", SettingValueType.Currency, "ETB", options: new[] { "ETB", "USD", "EUR", "GBP" }),

        // ---- Application (§2.4) ----
        S("Application.Name", SectionApplication, "Application name", "Shown in the sidebar brand and browser title.", SettingValueType.Text, "EPMS BSC"),
        S("Application.Description", SectionApplication, "Application description", "Subtitle under the application name.", SettingValueType.Text, "Strategic Balanced Scorecard"),
        S("Application.DefaultLandingPage", SectionApplication, "Default landing page", "First page after sign-in for non-privileged users.", SettingValueType.Select, "/Dashboard/Mine", options: new[] { "/Dashboard/Mine", "/Dashboard/Executive", "/Growth/CheckIns" }),
        S("Application.SessionTimeoutMinutes", SectionApplication, "Session timeout (minutes)", "Idle session lifetime. Applied at startup (restart required).", SettingValueType.Integer, "480", min: 5, max: 43200, restart: true),
        S("Application.DefaultPageSize", SectionApplication, "Default grid page size", "Rows per page in grids until the user changes it.", SettingValueType.Integer, "20", min: 5, max: 500),
        S("Application.MaxUploadMb", SectionApplication, "Max upload size (MB)", "Evidence/attachment limit enforced server-side on upload.", SettingValueType.Integer, "25", min: 1, max: 512),
        S("Application.AllowedUploadExtensions", SectionApplication, "Allowed upload extensions", "Comma-separated extensions (without dots) accepted for evidence uploads.", SettingValueType.Text, "pdf,jpg,jpeg,png,xlsx,docx,csv"),
        S("Application.MaintenanceMode", SectionApplication, "Maintenance mode", "When ON, non-admin users see a maintenance notice instead of the application.", SettingValueType.Boolean, "false"),
        S("Application.MaintenanceMessage", SectionApplication, "Maintenance message", "Message shown during maintenance mode.", SettingValueType.Text, "EPMS is under scheduled maintenance. Please try again later."),

        // ---- Strategic planning (§2.5) ----
        S("Planning.DefaultFramework", SectionStrategicPlanning, "Default framework", "Framework used for new performance plans. OKR/hybrid reuse the same engine (§3).", SettingValueType.Select, "BSC", options: new[] { "BSC", "OKR", "HYBRID" }),
        S("Planning.BscPerspectives", SectionStrategicPlanning, "BSC perspectives", "Comma-separated perspective codes for BSC plans (order = display order).", SettingValueType.Text, "FIN,CUS,INT,LRN"),
        S("Planning.PlanNumberingPrefix", SectionStrategicPlanning, "Plan numbering prefix", "Prefix for generated plan codes.", SettingValueType.Text, "SP"),
        S("Planning.DefaultCycleLabel", SectionStrategicPlanning, "Default planning cycle", "Label pre-filled for new cycles.", SettingValueType.Text, "ANN"),
        S("Planning.AllowCascading", SectionStrategicPlanning, "Allow cascading", "Master switch for objective cascading workflows.", SettingValueType.Boolean, "true"),
        S("Planning.AllowPlanCloning", SectionStrategicPlanning, "Allow plan cloning", "Master switch for cloning plans into new years.", SettingValueType.Boolean, "true"),
        S("Planning.RequireParentAlignment", SectionStrategicPlanning, "Require parent alignment", "Child objectives must link to an approved parent objective.", SettingValueType.Boolean, "false"),
        S("Planning.MaxCascadeDepth", SectionStrategicPlanning, "Max cascade depth", "Maximum parent→child chain length (circular cascades are always rejected).", SettingValueType.Integer, "7", min: 1, max: 20),
        S("Planning.DefaultObjectiveWeightPct", SectionStrategicPlanning, "Default objective weight %", "Pre-filled weight for new strategic objectives.", SettingValueType.Decimal, "5", min: 0, max: 100),

        // ---- Performance evaluation (§2.6) ----
        S("Performance.PeriodsPerYear", SectionPerformance, "Evaluation periods per year", "Standard structure: 4 quarters → S1/S2 → Annual.", SettingValueType.Integer, "4", min: 1, max: 12),
        S("Performance.QuarterLabels", SectionPerformance, "Quarter labels", "Comma-separated quarter codes in order.", SettingValueType.Text, "Q1,Q2,Q3,Q4"),
        S("Performance.SemesterLabels", SectionPerformance, "Semester labels", "Comma-separated semester codes.", SettingValueType.Text, "S1,S2"),
        S("Performance.RollupMode", SectionPerformance, "Semester/annual rollup", "How semesters and the year are derived (§4).", SettingValueType.Select, "AVERAGE_QUARTERS", options: new[] { "AVERAGE_QUARTERS", "FORMAL_SNAPSHOTS_ONLY" }),
        S("Performance.AllowPartialRollup", SectionPerformance, "Allow partial rollup", "Average present quarters when some are missing (always flagged incomplete).", SettingValueType.Boolean, "false"),
        S("Performance.MaxAchievementPct", SectionPerformance, "Default max achievement %", "Default cap for measures without their own (§2.6 overachievement).", SettingValueType.Decimal, "120", min: 100, max: 1000),
        S("Performance.OverachievementRule", SectionPerformance, "Overachievement rule", "CAP_PCT = score capped at measure cap; UNCAPPED = no cap; BONUS_POOL = capped + exception report.", SettingValueType.Select, "CAP_PCT", options: new[] { "CAP_PCT", "UNCAPPED", "BONUS_POOL" }),
        S("Performance.MissingMeasurementHandling", SectionPerformance, "Missing measurement handling", "Missing is never silently 0 or 100 in the engine; this controls reporting(s).", SettingValueType.Select, "NOT_REPORTED_EXCLUDED", options: new[] { "NOT_REPORTED_EXCLUDED", "ZERO_WITH_GATE", "CARRY_FORWARD" }),
        S("Performance.FinalizationGatePct", SectionPerformance, "Finalization completeness gate %", "Minimum completeness required to finalize a period evaluation.", SettingValueType.Decimal, "80", min: 0, max: 100),
        S("Performance.EarlyBonusEnabled", SectionPerformance, "Early-completion bonus", "Master switch for the §6 early-completion score bonus.", SettingValueType.Boolean, "false"),
        S("Performance.EarlyBonusPctPerDay", SectionPerformance, "Early bonus % per day", "Score points per day completed before the due date.", SettingValueType.Decimal, "0.5", min: 0, max: 10),
        S("Performance.EarlyBonusMaxPct", SectionPerformance, "Early bonus max %", "Cap on the early-completion bonus.", SettingValueType.Decimal, "5", min: 0, max: 50),

        // ---- KPI & measurement (§2.7) ----
        S("Kpi.AllowedFrequencies", SectionKpi, "Allowed measurement frequencies", "Comma-separated subset of DAILY,WEEKLY,MONTHLY,QUARTERLY,SEMIANNUAL,ANNUAL,MILESTONE_BASED,CUSTOM_RANGE,EVENT_BASED.", SettingValueType.Text, "DAILY,WEEKLY,MONTHLY,QUARTERLY,SEMIANNUAL,ANNUAL,MILESTONE_BASED,CUSTOM_RANGE,EVENT_BASED"),
        S("Kpi.DefaultDirection", SectionKpi, "Default measurement direction", "Pre-selected direction for new measures.", SettingValueType.Select, "HIGHER_IS_BETTER", options: new[] { "HIGHER_IS_BETTER", "LOWER_IS_BETTER", "EXACT_TARGET", "BINARY_COMPLETION", "MILESTONE_BASED", "QUALITATIVE_RUBRIC" }),
        S("Kpi.RequireBaseline", SectionKpi, "Require baseline", "New KPIs must carry a baseline value.", SettingValueType.Boolean, "false"),
        S("Kpi.RequireTarget", SectionKpi, "Require target", "New KPIs must carry a target value.", SettingValueType.Boolean, "true"),
        S("Kpi.DefaultEvidenceRequirement", SectionKpi, "Default evidence requirement", "Evidence rule pre-filled for new KPIs.", SettingValueType.Select, "OPTIONAL", options: new[] { "NONE", "OPTIONAL", "MANDATORY" }),
        S("Kpi.RequireApproval", SectionKpi, "KPI approval required", "KPIs need approval before activation.", SettingValueType.Boolean, "true"),
        S("Kpi.MilestoneWeightsMustSum100", SectionKpi, "Milestone weights sum to 100%", "Enforce milestone weight validation on save.", SettingValueType.Boolean, "true"),
        S("Kpi.DefaultScoringStrategy", SectionKpi, "Default scoring strategy", "Accumulation method pre-filled for new KPIs.", SettingValueType.Select, "POINT_IN_TIME", options: new[] { "POINT_IN_TIME", "CUMULATIVE_SUM", "WEIGHTED_AVERAGE", "PERIOD_RATE" }),

        // ---- Appearance (§2.8) ----
        S("Appearance.Theme", SectionAppearance, "Theme", "Light/dark application theme (organization default; users may override).", SettingValueType.Select, "LIGHT", options: new[] { "LIGHT", "DARK" }, scope: SettingScope.User),
        S("Appearance.PrimaryColor", SectionAppearance, "Primary color", "Brand primary (sidebar/KPI accents). Hex colour.", SettingValueType.Color, "#16a34a"),
        S("Appearance.AccentColor", SectionAppearance, "Accent color", "Highlight accent. Hex colour.", SettingValueType.Color, "#e8a33d"),
        S("Appearance.SidebarStyle", SectionAppearance, "Sidebar style", "Sidebar visual style.", SettingValueType.Select, "GRADIENT", options: new[] { "GRADIENT", "SOLID", "LIGHT" }),
        S("Appearance.TableDensity", SectionAppearance, "Table density", "Grid row density across the application.", SettingValueType.Select, "COMFORTABLE", options: new[] { "COMPACT", "COMFORTABLE", "SPACIOUS" }),
        S("Appearance.DefaultChartType", SectionAppearance, "Default chart style", "Default DevExtreme chart type for dashboards.", SettingValueType.Select, "BAR", options: new[] { "BAR", "LINE", "POINT", "AREA" }),
        S("Appearance.BrandText", SectionAppearance, "Brand text", "Sidebar brand line (organization initials).", SettingValueType.Text, "EPSS"),

        // ---- Security (§2.9, sensitive) ----
        S("Security.PasswordMinLength", SectionSecurity, "Password minimum length", "Applied at startup (restart required).", SettingValueType.Integer, "8", min: 6, max: 64, sensitive: true, restart: true),
        S("Security.PasswordRequireDigit", SectionSecurity, "Require digit", "Applied at startup.", SettingValueType.Boolean, "true", sensitive: true, restart: true),
        S("Security.PasswordRequireUppercase", SectionSecurity, "Require uppercase", "Applied at startup.", SettingValueType.Boolean, "true", sensitive: true, restart: true),
        S("Security.MaxFailedAttempts", SectionSecurity, "Account lockout threshold", "Failed sign-ins before lockout (Identity default 5 when lockout enabled).", SettingValueType.Integer, "5", min: 3, max: 20, sensitive: true),
        S("Security.LockoutMinutes", SectionSecurity, "Lockout duration (minutes)", "Duration of account lockout.", SettingValueType.Integer, "15", min: 1, max: 1440, sensitive: true),
        S("Security.RequireConfirmedAccount", SectionSecurity, "Require confirmed account", "Email confirmation requirement.", SettingValueType.Boolean, "false", sensitive: true),
        S("Security.AuditLoggingEnabled", SectionSecurity, "Audit logging", "Hash-chained audit trail (§10). Disabling is strongly discouraged.", SettingValueType.Boolean, "true", sensitive: true),
        S("Security.ScimProvisioningEnabled", SectionSecurity, "SCIM provisioning", "Enable /scim/v2/Users bearer-token provisioning.", SettingValueType.Boolean, "true", sensitive: true),
        S("Security.OidcEnabled", SectionSecurity, "OIDC single sign-on", "Enable OpenIdConnect (Authentication:OpenIdConnect config still required).", SettingValueType.Boolean, "false", sensitive: true),

        // ---- Notifications (§2.10 — only real channels are exposed) ----
        S("Notifications.InAppEnabled", SectionNotifications, "In-app notifications", "SignalR/bell notifications.", SettingValueType.Boolean, "true"),
        S("Notifications.EmailEnabled", SectionNotifications, "Email notifications", "Requires Notify.Email.SmtpHost policy (Admin → Policies).", SettingValueType.Boolean, "false"),
        S("Notifications.SmsEnabled", SectionNotifications, "SMS notifications", "Requires Notify.Sms.GatewayUrl policy (Admin → Policies).", SettingValueType.Boolean, "false"),
        S("Notifications.SubmissionAlerts", SectionNotifications, "Submission alerts", "Notify approvers when actuals/evaluations are submitted.", SettingValueType.Boolean, "true"),
        S("Notifications.OverdueReminders", SectionNotifications, "Overdue reminders", "Daily overdue-target reminder sweep (JOB-02).", SettingValueType.Boolean, "true"),
        S("Notifications.DeadlineReminders", SectionNotifications, "Deadline reminders", "Reminders before period submission closes.", SettingValueType.Boolean, "true"),
        S("Notifications.ReminderHourUtc", SectionNotifications, "Reminder sweep hour (UTC)", "Hour of day for reminder jobs.", SettingValueType.Integer, "8", min: 0, max: 23),
        S("Notifications.WebhookUrl", SectionNotifications, "Webhook URL (low-detail)", "Low-detail HMAC-SHA256-signed webhook for notification events (JOB-07).", SettingValueType.Text, "", scope: SettingScope.Global, sensitive: true),
        S("Notifications.WebhookSecret", SectionNotifications, "Webhook secret", "HMAC signing secret for the notification webhook.", SettingValueType.Text, "", scope: SettingScope.Global, sensitive: true),
        S("Notify.Email.SmtpHost", SectionNotifications, "SMTP host", "Email transport host (NotificationDeliveryService).", SettingValueType.Text, "", scope: SettingScope.Global, sensitive: true),
        S("Notify.Email.SmtpPort", SectionNotifications, "SMTP port", "Email transport port.", SettingValueType.Integer, "587", scope: SettingScope.Global, min: 1, max: 65535, sensitive: true),
        S("Notify.Email.SmtpUser", SectionNotifications, "SMTP user", "Email transport user.", SettingValueType.Text, "", scope: SettingScope.Global, sensitive: true),
        S("Notify.Email.SmtpPassword", SectionNotifications, "SMTP password", "Email transport password (masked in Settings UI).", SettingValueType.Text, "", scope: SettingScope.Global, sensitive: true),
        S("Notify.Email.FromAddress", SectionNotifications, "Email from address", "Sender address for system email.", SettingValueType.Text, "no-reply@epms.local", scope: SettingScope.Global, sensitive: true),
        S("Notify.Email.UseSsl", SectionNotifications, "SMTP use SSL", "Use TLS for SMTP.", SettingValueType.Boolean, "true", scope: SettingScope.Global, sensitive: true),
        S("Notify.Sms.GatewayUrl", SectionNotifications, "SMS gateway URL", "SMS gateway endpoint (NotificationDeliveryService).", SettingValueType.Text, "", scope: SettingScope.Global, sensitive: true),
        S("Notify.Sms.ApiKey", SectionNotifications, "SMS API key", "SMS gateway API key (masked in Settings UI).", SettingValueType.Text, "", scope: SettingScope.Global, sensitive: true),

        // ---- Workflow (§2.11) ----
        S("Workflow.PlanApprovalRequired", SectionWorkflow, "Plan approval required", "Strategic plans need approval before activation.", SettingValueType.Boolean, "true"),
        S("Workflow.ObjectiveApprovalRequired", SectionWorkflow, "Objective approval required", "Objectives follow DRAFT→SUBMITTED→APPROVED.", SettingValueType.Boolean, "true"),
        S("Workflow.ActualVerificationRequired", SectionWorkflow, "Actual verification required", "Evidence verification level enforced before scoring.", SettingValueType.Boolean, "true"),
        S("Workflow.AllowRejectionResubmission", SectionWorkflow, "Allow rejection & resubmission", "Rejected items can be corrected and resubmitted.", SettingValueType.Boolean, "true"),
        S("Workflow.EscalationAfterHours", SectionWorkflow, "Escalation after (hours)", "SLA hours before escalation (JOB-02).", SettingValueType.Integer, "48", min: 1, max: 720),
        S("Workflow.MaxApprovalLevels", SectionWorkflow, "Max approval levels", "Approval chain depth.", SettingValueType.Integer, "3", min: 1, max: 10),

        // ---- Data & maintenance (§2.12 — only genuinely supported operations) ----
        S("Data.ExportFormatDefault", SectionData, "Default export format", "Default format for grid/report exports.", SettingValueType.Select, "CSV", options: new[] { "CSV", "XLSX", "PDF" }),
        S("Data.AuditRetentionDays", SectionData, "Audit log retention (days)", "Retention policy for audit/siem exports (archival enforced by DBA job).", SettingValueType.Integer, "2555", min: 30, max: 36500),
        S("Data.EvidenceRetentionDays", SectionData, "Evidence retention (days)", "Retention policy for evidence blobs.", SettingValueType.Integer, "2555", min: 30, max: 36500),
        S("Data.BackupSchedule", SectionData, "Backup schedule (note)", "Descriptive schedule — backups run at database level (SQL Server Agent), not in-app.", SettingValueType.Text, "Daily full + hourly log (SQL Agent)"),
        S("Data.ImportEnabled", SectionData, "Import enabled", "Allow bulk imports (actuals batch, SCIM).", SettingValueType.Boolean, "true"),
        S("Retention.OutboxDays", SectionData, "Outbox retention (days)", "JOB-08 purges outbox rows older than this.", SettingValueType.Integer, "180", min: 1, max: 3650),
        S("Retention.QualityResultDays", SectionData, "Data-quality result retention (days)", "JOB-08 purges data-quality results older than this.", SettingValueType.Integer, "90", min: 1, max: 3650),
        S("Retention.JobRunLogDays", SectionData, "Job run-log retention (days)", "JOB-08 purges JobRunLog rows older than this.", SettingValueType.Integer, "365", min: 1, max: 3650),
        S("Retention.NotificationDays", SectionData, "Read-notification retention (days)", "JOB-08 purges read notifications older than this.", SettingValueType.Integer, "365", min: 1, max: 3650),
    };

    public static readonly IReadOnlyList<string> Sections = All.Select(s => s.Section).Distinct().ToList();

    public static SettingDefinition? Find(string key)
        => All.FirstOrDefault(s => string.Equals(s.Key, key, StringComparison.OrdinalIgnoreCase));

    public static string DefaultFor(string key) => Find(key)?.DefaultValue ?? "";

    /// <summary>Server-side validation (§2.14): type/range/options/hex-colour checks with field-level errors.</summary>
    public static IReadOnlyList<string> Validate(string key, string? rawValue)
    {
        var def = Find(key);
        if (def is null) return new[] { $"Unknown setting key '{key}'." };
        var value = (rawValue ?? "").Trim();
        var errors = new List<string>();
        switch (def.Type)
        {
            case SettingValueType.Integer:
                if (!int.TryParse(value, out var iv)) errors.Add($"{def.Label} must be a whole number.");
                else if (def.Min is not null && iv < def.Min) errors.Add($"{def.Label} must be >= {def.Min}.");
                else if (def.Max is not null && iv > def.Max) errors.Add($"{def.Label} must be <= {def.Max}.");
                break;
            case SettingValueType.Decimal:
                if (!decimal.TryParse(value, System.Globalization.NumberStyles.Number, System.Globalization.CultureInfo.InvariantCulture, out var dv)) errors.Add($"{def.Label} must be a number.");
                else if (def.Min is not null && dv < def.Min.Value) errors.Add($"{def.Label} must be >= {def.Min.Value}.");
                else if (def.Max is not null && dv > def.Max.Value) errors.Add($"{def.Label} must be <= {def.Max.Value}.");
                break;
            case SettingValueType.Boolean:
                if (!bool.TryParse(value, out _)) errors.Add($"{def.Label} must be true or false.");
                break;
            case SettingValueType.Select:
            case SettingValueType.Currency:
            case SettingValueType.Language:
                if (def.Options is not null && !def.Options.Contains(value, StringComparer.OrdinalIgnoreCase))
                    errors.Add($"{def.Label} must be one of: {string.Join(", ", def.Options)}.");
                break;
            case SettingValueType.Color:
                if (!System.Text.RegularExpressions.Regex.IsMatch(value, "^#[0-9a-fA-F]{6}$"))
                    errors.Add($"{def.Label} must be a hex colour like #16a34a.");
                break;
        }
        if (def.Key == "Kpi.AllowedFrequencies")
        {
            var allowed = new HashSet<string>(MeasurementFrequencies.All, StringComparer.OrdinalIgnoreCase);
            foreach (var f in value.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                if (!allowed.Contains(f)) errors.Add($"Unknown measurement frequency '{f}' in AllowedFrequencies.");
        }
        return errors;
    }

    /// <summary>
    /// Precedence resolver (§2.13): User > Period > Plan > Organization > Global > catalog default.
    /// <paramref name="valuesByScope"/> maps scope name → raw value (null/blank = not set at that level).
    /// </summary>
    public static string Resolve(string key, IReadOnlyDictionary<string, string?> valuesByScope)
    {
        foreach (var scope in new[] { "User", "Period", "Plan", "Organization", "Global" })
            if (valuesByScope.TryGetValue(scope, out var v) && !string.IsNullOrWhiteSpace(v)) return v;
        return DefaultFor(key);
    }

    public static bool GetBool(string key, IReadOnlyDictionary<string, string?> valuesByScope)
        => bool.TryParse(Resolve(key, valuesByScope), out var b) && b;

    public static int GetInt(string key, IReadOnlyDictionary<string, string?> valuesByScope, int fallback)
        => int.TryParse(Resolve(key, valuesByScope), out var i) ? i : fallback;

    public static decimal GetDecimal(string key, IReadOnlyDictionary<string, string?> valuesByScope, decimal fallback)
        => decimal.TryParse(Resolve(key, valuesByScope), System.Globalization.NumberStyles.Number, System.Globalization.CultureInfo.InvariantCulture, out var d) ? d : fallback;
}
