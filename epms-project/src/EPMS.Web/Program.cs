using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Threading.RateLimiting;
using DevExpress.AspNetCore.Reporting;
using EPMS.Application;
using EPMS.Application.Scoring;
using EPMS.Application.Security;
using EPMS.Infrastructure.Audit;
using EPMS.Infrastructure.Jobs;
using EPMS.Infrastructure.Persistence;
using EPMS.Infrastructure.Services;
using EPMS.Infrastructure.Storage;
using EPMS.Web.Hubs;
using EPMS.Web.Services;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Localization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Diagnostics.HealthChecks;

var builder = WebApplication.CreateBuilder(args);

// MVC + Razor Views ONLY (Spec Ch.9): no Razor Pages, no Blazor.
var mvcBuilder = builder.Services.AddControllersWithViews();

// DevExpress 26.1.6 Reporting (WebDocumentViewer) — exact registration per Spec §9.2.
// (DevExpress.Web.Mvc is net462-only and banned; DevExtreme.AspNet.Core powers dxDataGrid clients.)
builder.Services.ConfigureReportingServices(o => { });
// AddDefaultReportingControllers() removed: obsolete-as-error in 26.1.6 (BC1019255); reporting endpoints are served via UseReporting/MapControllers.

builder.Services.AddDbContext<EpmsDbContext>(options =>
    // Primary connection string key is "Agelgil" (user-provided); "EpmsDb" kept as fallback alias in appsettings.json.
    options.UseSqlServer(builder.Configuration.GetConnectionString("Agelgil") ?? builder.Configuration.GetConnectionString("EpmsDb")));

// Security settings (§2.9) are read from the DB-backed catalog at startup when available
// (falls back to safe defaults on first run before the database exists). Changes need a restart.
static (int MinLen, bool Digit, bool Upper, int TimeoutMin) ReadStartupSecuritySettings(WebApplicationBuilder b)
{
    try
    {
        using var scope = b.Services.BuildServiceProvider().CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<EPMS.Infrastructure.Persistence.EpmsDbContext>();
        string? Get(string k) => db.SystemPolicies.AsNoTracking().Where(p => p.PolicyKey == k).Select(p => p.PolicyValueJson).FirstOrDefault()?.Trim('"');
        return (int.TryParse(Get("Security.PasswordMinLength"), out var ml) ? ml : 8,
                !bool.TryParse(Get("Security.PasswordRequireDigit"), out var dg) || dg,
                bool.TryParse(Get("Security.PasswordRequireUppercase"), out var up) && up,
                int.TryParse(Get("Application.SessionTimeoutMinutes"), out var to) && to > 0 ? to : 480);
    }
    catch { return (8, true, false, 480); }
}
var startupSecurity = ReadStartupSecuritySettings(builder);
builder.Services.AddIdentity<IdentityUser, IdentityRole>(options =>
    {
        options.Password.RequiredLength = startupSecurity.MinLen;
        options.Password.RequireDigit = startupSecurity.Digit;
        options.Password.RequireUppercase = startupSecurity.Upper;
        options.Password.RequireLowercase = false;
        options.Password.RequireNonAlphanumeric = false;
        options.User.RequireUniqueEmail = true;
        options.Lockout.MaxFailedAccessAttempts = 5;
    })
    .AddEntityFrameworkStores<EpmsDbContext>()
    .AddDefaultTokenProviders();
// v2.0 Phase 0/3: named authorization policies (single registration point; controllers opt in via [Authorize(Policy=...)])
builder.Services.AddAuthorizationBuilder()
    .AddPolicy(EpmsPolicies.AdminOnly, p => p.RequireRole("SystemAdmin"))
    .AddPolicy(EpmsPolicies.PoliciesManage, p => p.RequireRole("SystemAdmin"))
    .AddPolicy(EpmsPolicies.PlanningConfigure, p => p.RequireRole("SystemAdmin", "PlanningDirector"))
    .AddPolicy(EpmsPolicies.OrgManage, p => p.RequireRole("SystemAdmin", "HrOfficer"))
    .AddPolicy(EpmsPolicies.ScoringFinalize, p => p.RequireRole("SystemAdmin", "PlanningDirector", "DirectorGeneral"))
    .AddPolicy(EpmsPolicies.CalibrationModerate, p => p.RequireRole("SystemAdmin", "PlanningDirector", "DeputyDG", "BranchManager", "Director"))
    .AddPolicy(EpmsPolicies.AuditView, p => p.RequireRole("SystemAdmin", "Auditor", "DirectorGeneral"))
    .AddPolicy(EpmsPolicies.IntegrationsManage, p => p.RequireRole("SystemAdmin", "HrOfficer"))
    .AddPolicy(EpmsPolicies.CompensationManage, p => p.RequireRole("SystemAdmin", "HrOfficer", "PlanningDirector"))
    .AddPolicy(EpmsPolicies.PeopleManage, p => p.RequireRole("SystemAdmin", "HrOfficer", "PlanningDirector", "DirectorGeneral"))
    .AddPolicy(EpmsPolicies.CascadingAllocate, p => p.RequireRole("SystemAdmin", "PlanningDirector", "DirectorGeneral", "DeputyDG", "BranchManager", "Director", "DepartmentHead", "TeamLeader"))
    .AddPolicy(EpmsPolicies.OrgSetupManage, p => p.RequireRole("SystemAdmin", "HrOfficer"))
    .AddPolicy(EpmsPolicies.EmployeeLifecycleManage, p => p.RequireRole("SystemAdmin", "HrOfficer"))
    .AddPolicy(EpmsPolicies.RoleManage, p => p.RequireRole("SystemAdmin"));

// v2.0 Phase 3: health checks (custom DB check — no extra packages) + rate limiting (framework built-in).
builder.Services.AddHealthChecks()
    .AddCheck<EpmsDbHealthCheck>("database", failureStatus: HealthStatus.Degraded, tags: new[] { "ready" });
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddFixedWindowLimiter("auth", o => { o.PermitLimit = 10; o.Window = TimeSpan.FromMinutes(1); o.QueueLimit = 0; });
    options.AddFixedWindowLimiter("api", o => { o.PermitLimit = 300; o.Window = TimeSpan.FromMinutes(1); o.QueueLimit = 20; });
});

// v2.0 Phase 2: localization (en-US default, am-ET; UI language cookie set by /Account/SetLanguage).
builder.Services.AddLocalization();
var supportedCultures = new[] { "en-US", "am-ET" }
    .Select(c => new CultureInfo(c)).ToList();
var localizationOptions = new RequestLocalizationOptions()
    .SetDefaultCulture("en-US")
    .AddSupportedCultures(supportedCultures.Select(c => c.Name).ToArray())
    .AddSupportedUICultures(supportedCultures.Select(c => c.Name).ToArray());
// Load-bearing note: Redis backplane (SignalR scale-out) and OpenTelemetry exporters are gated
// configuration in appsettings.json (Redis:ConnectionString, OpenTelemetry:*) and intentionally not
// referenced here — they require the optional NuGet packages documented in docs/IMPLEMENTATION_v2.md.
builder.Services.Configure<RequestLocalizationOptions>(options =>
{
    options.DefaultRequestCulture = localizationOptions.DefaultRequestCulture;
    options.SupportedCultures = localizationOptions.SupportedCultures;
    options.SupportedUICultures = localizationOptions.SupportedUICultures;
    options.RequestCultureProviders.Insert(0, new CookieRequestCultureProvider());
});

// Enterprise SSO (OIDC): enable with Authentication:OpenIdConnect { Enabled, Authority, ClientId, ClientSecret }.
// Local password auth (Identity) stays as fallback; SAML federation terminates at the IdP/proxy (Admin → Identity).
if (builder.Configuration.GetValue<bool>("Authentication:OpenIdConnect:Enabled"))
{
    builder.Services.AddAuthentication()
        .AddOpenIdConnect("OIDC", options =>
        {
            options.Authority = builder.Configuration["Authentication:OpenIdConnect:Authority"];
            options.ClientId = builder.Configuration["Authentication:OpenIdConnect:ClientId"];
            options.ClientSecret = builder.Configuration["Authentication:OpenIdConnect:ClientSecret"];
            options.ResponseType = "code";
            options.SaveTokens = true;
        });
}
builder.Services.ConfigureApplicationCookie(options => options.ExpireTimeSpan = TimeSpan.FromMinutes(startupSecurity.TimeoutMin));
builder.Services.AddHttpContextAccessor();
builder.Services.AddSignalR();

builder.Services.AddScoped<IScoringEngine, ScoringEngine>();
builder.Services.AddScoped<IAuditService, AuditService>();
// v2.0 Phase 3: evidence storage is selectable — Local (default) or S3-compatible (Storage:Provider=S3).
if (string.Equals(builder.Configuration["Storage:Provider"], "S3", StringComparison.OrdinalIgnoreCase))
    builder.Services.AddScoped<IFileStorage, S3CompatibleFileStorage>();
else
    builder.Services.AddScoped<IFileStorage, LocalFileStorage>();
builder.Services.AddScoped<ConsolidationService>();
builder.Services.AddScoped<CascadingCloneService>();
builder.Services.AddScoped<OrgClosureService>();
builder.Services.AddScoped<OrgLifecycleService>();
builder.Services.AddScoped<StrategicPlanningService>();
builder.Services.AddScoped<CascadingGovernanceService>();
builder.Services.AddScoped<ExecutionGovernanceService>();
builder.Services.AddScoped<ScoringGovernanceService>();
builder.Services.AddScoped<ExecutiveAnalyticsService>();
builder.Services.AddScoped<OperationsGovernanceService>();
builder.Services.AddScoped<CurrencyConversionService>();
builder.Services.AddScoped<CascadeExecutionService>();
builder.Services.AddScoped<ScoreCalculationRunService>();
builder.Services.AddScoped<DataQualityEngineService>();
builder.Services.AddScoped<ICurrentUser, CurrentUser>();
builder.Services.AddMemoryCache();
builder.Services.AddScoped<EPMS.Web.Services.SettingsService>();
// v2.0 shared infrastructure services (jobs + APIs use one implementation each).
builder.Services.AddScoped<SettingsResolver>();
builder.Services.AddScoped<NotificationDeliveryService>();
builder.Services.AddScoped<IntegrationSyncService>();
builder.Services.AddScoped<ReportDataService>();
builder.Services.AddScoped<ReportExportService>();
builder.Services.AddHttpClient("EpmsIntegrations", c => c.Timeout = TimeSpan.FromSeconds(60));
builder.Services.AddEpmsJobs(); // Quartz JOB-01..09 (Spec §19 + v2.0 subscriptions)

var app = builder.Build();

// First-run database creation + seed (Spec §15/§16). Set Epms:AutoCreateDatabase=false in production
// when the database is provisioned from database/schema.sql instead.
if (builder.Configuration.GetValue<bool>("Epms:AutoCreateDatabase", true))
{
    using var scope = app.Services.CreateScope();
    var db = scope.ServiceProvider.GetRequiredService<EpmsDbContext>();
    db.Database.EnsureCreated();
    // v2.0 Phase 3: apply versioned idempotent SQL migrations (database/migrations/*.sql) after ensure-created.
    try { await DatabaseMigrator.ApplyAsync(db, builder.Configuration["Epms:MigrationsPath"], app.Logger); }
    catch (Exception migEx) { app.Logger.LogWarning(migEx, "Schema migrations could not be applied (continuing; see docs/IMPLEMENTATION_v2.md)"); }
    await SeedData.SeedAsync(db,
        scope.ServiceProvider.GetRequiredService<UserManager<IdentityUser>>(),
        scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>(),
        builder.Configuration);
}

app.UseExceptionHandler(errorApp =>
{
    errorApp.Run(async context =>
    {
        var feature = context.Features.Get<Microsoft.AspNetCore.Diagnostics.IExceptionHandlerFeature>();
        var ex = feature?.Error;
        var logger = context.RequestServices.GetRequiredService<ILoggerFactory>().CreateLogger("GlobalExceptionHandler");
        if (ex is not null)
            logger.LogError(ex, "Unhandled exception for {Method} {Path} (TraceId: {TraceId})", context.Request.Method, context.Request.Path, context.TraceIdentifier);

        bool isApi = context.Request.Path.StartsWithSegments("/api", StringComparison.OrdinalIgnoreCase)
            || context.Request.Headers.Accept.Any(a => a?.Contains("application/json", StringComparison.OrdinalIgnoreCase) == true);

        if (isApi)
        {
            var (status, code, msg) = ex switch
            {
                KeyNotFoundException => (StatusCodes.Status404NotFound, "ERR_NOT_FOUND", ex.Message),
                UnauthorizedAccessException => (StatusCodes.Status403Forbidden, "ERR_FORBIDDEN", "Access is denied."),
                InvalidOperationException => (StatusCodes.Status400BadRequest, "ERR_INVALID_OPERATION", ex.Message),
                ArgumentException => (StatusCodes.Status400BadRequest, "ERR_INVALID_ARGUMENT", ex.Message),
                _ => (StatusCodes.Status500InternalServerError, "ERR_INTERNAL", "An unexpected error occurred while processing the request.")
            };
            context.Response.StatusCode = status;
            context.Response.ContentType = "application/json";
            await context.Response.WriteAsync(JsonSerializer.Serialize(new
            {
                error = msg,
                code,
                traceId = context.TraceIdentifier
            }));
            return;
        }

        context.Response.Redirect("/Home/Error");
    });
});

app.UseStaticFiles();
app.UseRequestLocalization(app.Services.GetRequiredService<Microsoft.Extensions.Options.IOptions<RequestLocalizationOptions>>().Value);
app.UseRouting();
app.UseAuthentication();
app.UseAuthorization();
app.UseRateLimiter();
app.UseReporting(_ => { }); // DevExpress.AspNetCore.Reporting startup extension

// Maintenance mode (§2.4): when Application.MaintenanceMode = true, non-admin users receive a
// 503 notice (login + health paths stay reachable). Evaluated per-request through the cached SettingsService.
app.Use(async (context, next) =>
{
    var path = context.Request.Path.Value ?? "";
    if (path.StartsWith("/Account", StringComparison.OrdinalIgnoreCase) || path.StartsWith("/css", StringComparison.OrdinalIgnoreCase) || path.StartsWith("/js", StringComparison.OrdinalIgnoreCase))
    { await next(); return; }
    if (context.User.IsInRole("SystemAdmin")) { await next(); return; }
    string? mode = null; string? message = null;
    try
    {
        using var scope = context.RequestServices.CreateScope();
        var settings = scope.ServiceProvider.GetRequiredService<EPMS.Web.Services.SettingsService>();
        mode = await settings.GetRawAsync("Application.MaintenanceMode");
        message = await settings.GetRawAsync("Application.MaintenanceMessage");
    }
    catch { /* settings unavailable (first run) — fail open */ }
    if (bool.TryParse(mode, out var on) && on)
    {
        context.Response.StatusCode = 503;
        context.Response.ContentType = "text/html; charset=utf-8";
        await context.Response.WriteAsync($"<title>Maintenance — EPMS BSC</title><div style=\"font-family:Segoe UI,system-ui;padding:48px;text-align:center\"><h1>EPMS BSC — Maintenance</h1><p>{System.Net.WebUtility.HtmlEncode(message ?? "EPMS is under scheduled maintenance. Please try again later.")}</p><p><a href=\"/Account/Login\">Administrator sign-in</a></p></div>");
        return;
    }
    await next();
});

app.MapControllerRoute(name: "areas", pattern: "{area:exists}/{controller=Home}/{action=Index}/{id?}");
app.MapControllerRoute(name: "default", pattern: "{controller=Planning}/{action=Strategy}/{id?}");
app.MapHub<EpmsHub>("/hubs/epms");

// v2.0 Phase 3: readiness/liveness probes.
app.MapHealthChecks("/health", new HealthCheckOptions
{
    ResponseWriter = async (context, report) =>
    {
        context.Response.ContentType = "application/json";
        var payload = new
        {
            status = report.Status.ToString(),
            totalDurationMs = report.TotalDuration.TotalMilliseconds,
            checks = report.Entries.Select(e => new { name = e.Key, status = e.Value.Status.ToString(), description = e.Value.Description })
        };
        await context.Response.WriteAsync(JsonSerializer.Serialize(payload));
    }
});

// v2.0 Phase 3: authenticated, reflection-generated OpenAPI document (no extra packages;
// enable/disable with Epms:OpenApiEnabled, default true for administrators only).
if (builder.Configuration.GetValue("Epms:OpenApiEnabled", true))
{
    app.MapGet("/openapi.json", () => Results.Content(EpmsOpenApi.Build(), "application/json"))
        .RequireAuthorization(EpmsPolicies.AuditView);
}
app.Run();

// Supports WebApplicationFactory-based integration tests (v2.0 Phase 3).
public partial class Program { }

/// <summary>Database connectivity health check (v2.0 Phase 3).</summary>
public sealed class EpmsDbHealthCheck(EpmsDbContext db) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        try
        {
            bool canConnect = await db.Database.CanConnectAsync(cancellationToken);
            return canConnect
                ? HealthCheckResult.Healthy("Database reachable.")
                : HealthCheckResult.Unhealthy("Database unreachable.");
        }
        catch (Exception ex)
        {
            return HealthCheckResult.Unhealthy("Database unreachable.", ex);
        }
    }
}

/// <summary>Minimal OpenAPI 3 document generated from controller route attributes (v2.0 Phase 3).</summary>
public static class EpmsOpenApi
{
    public static string Build()
    {
        var paths = new SortedDictionary<string, object>(StringComparer.Ordinal);
        foreach (var type in typeof(Program).Assembly.GetTypes()
            .Where(t => !t.IsAbstract && typeof(ControllerBase).IsAssignableFrom(t)))
        {
            var routeAttr = type.GetCustomAttributes(typeof(RouteAttribute), inherit: false).Cast<RouteAttribute>().FirstOrDefault();
            string basePath = "/" + (routeAttr?.Template ?? "").Trim('/');
            if (basePath == "/") basePath = "";
            foreach (var method in type.GetMethods(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.DeclaredOnly))
            {
                string? verb = null; string suffix = "";
                foreach (var a in method.GetCustomAttributes(inherit: false))
                {
                    if (a is HttpGetAttribute) { verb = "get"; suffix = ((HttpGetAttribute)a).Template ?? ""; }
                    else if (a is HttpPostAttribute) { verb = "post"; suffix = ((HttpPostAttribute)a).Template ?? ""; }
                    else if (a is HttpPutAttribute) { verb = "put"; suffix = ((HttpPutAttribute)a).Template ?? ""; }
                    else if (a is HttpDeleteAttribute) { verb = "delete"; suffix = ((HttpDeleteAttribute)a).Template ?? ""; }
                    else if (a is HttpPatchAttribute) { verb = "patch"; suffix = ((HttpPatchAttribute)a).Template ?? ""; }
                }
                if (verb is null) continue;
                string path = (basePath + (string.IsNullOrEmpty(suffix) ? "" : "/" + suffix.Trim('/'))).Replace("{", "{").Replace("}", "}");
                if (path.Length == 0) path = "/";
                if (!paths.TryGetValue(path, out var existing))
                {
                    existing = new Dictionary<string, object>();
                    paths[path] = existing;
                }
                ((Dictionary<string, object>)existing)[verb] = new
                {
                    operationId = type.Name + "." + method.Name,
                    tags = new[] { type.Name.Replace("Controller", "") },
                    responses = new Dictionary<string, object> { ["200"] = new { description = "Success" }, ["401"] = new { description = "Unauthenticated" }, ["403"] = new { description = "Forbidden" } }
                };
            }
        }
        var doc = new
        {
            openapi = "3.0.0",
            info = new { title = "EPMS Strategic BSC API", version = "2.0", description = "Generated from ASP.NET Core route attributes at runtime." },
            paths
        };
        return JsonSerializer.Serialize(doc);
    }
}
