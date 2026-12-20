using System.Reflection;
using System.Text.Json;
using EPMS.Application;
using EPMS.Application.Scoring;
using EPMS.Application.Security;
using System.Linq.Expressions;
using EPMS.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace EPMS.Web.Controllers.Api;

/// <summary>
/// Universal CRUD engine (Master §1): every manageable entity gets Create/Read/Update/Delete
/// (+restore) through one audited, authorized, dependency-aware API, driven by runtime metadata
/// so the CrudManager UI renders validated forms per entity. Read lists reuse DataController's
/// DevExtreme server-mode endpoint. Finalized/immutable records (snapshots, audit trail, custody
/// log, FINALIZED/APPROVED/LOCKED statuses) can never be modified or deleted here (§1.2/§1.5).
/// </summary>
[ApiController]
[Authorize]
[Route("api/v1/crud")]
public sealed class ApiCrudController : ControllerBase
{
    private readonly EpmsDbContext _db;
    private readonly IAuditService _audit;
    private readonly ICurrentUser _user;

    public ApiCrudController(EpmsDbContext db, IAuditService audit, ICurrentUser user) { _db = db; _audit = audit; _user = user; }

    private static readonly HashSet<string> ImmutableEntities = new(StringComparer.OrdinalIgnoreCase)
    { "ScorecardSnapshot", "SnapshotKpiLine", "ScoreAuditTrail", "EvidenceCustodyLog",
      "DataQualityResult", "JobRunLog", "ReportExportJob", "SyncBatchReport", "TransactionalOutbox",
      "ActualVerificationHistory", "TargetAllocationHistory", "PersonalDataAccessLog",
      "OrgClosureNode", "ScorecardLine", "CascadeRunStep", "CascadeLineage", "ApprovalRecord" }; // v3 & v4 append-only ledgers

    private static readonly Dictionary<string, string[]> RequiredFields = new(StringComparer.OrdinalIgnoreCase)
    {
        ["KPI"] = new[] { "KpiCode", "NameEn", "ObjectiveId" },
        ["StrategicObjective"] = new[] { "ObjectiveCode", "TitleEn", "PerspectiveId" },
        ["Perspective"] = new[] { "PerspectiveCode", "NameEn" },
        ["PlanningCycle"] = new[] { "FiscalYearLabel" },
        ["FiscalPeriod"] = new[] { "PeriodCode" },
        ["Employee"] = new[] { "FullNameEn" },
        ["OrganizationalUnit"] = new[] { "UnitCode", "NameEn" },
        ["OperationalTask"] = new[] { "Title" },
        ["SystemPolicy"] = new[] { "PolicyKey", "PolicyValueJson" },
        ["CompensationBand"] = new[] { "GradeCode" },
        ["Branch"] = new[] { "BranchCode", "NameEn" },
        ["RatingScale"] = new[] { "ScaleCode", "NameEn" },
        ["ScoringPolicy"] = new[] { "PolicyCode" },
        ["CascadeSession"] = new[] { "SessionCode", "Title", "CycleId" },
        ["FeatureFlag"] = new[] { "FlagCode" },
        ["NotificationTemplate"] = new[] { "TemplateCode" },
        ["RetentionPolicy"] = new[] { "EntityName" },
        ["EngagementSurvey"] = new[] { "Title" },
        ["FormTemplate"] = new[] { "Name" },
        ["Region"] = new[] { "RegionCode", "RegionName" },
        ["JobGrade"] = new[] { "JobGradeCode", "JobGradeName" },
        ["Currency"] = new[] { "CurrencyCode", "CurrencyName" },
        ["FiscalCalendar"] = new[] { "CalendarName" },
        ["StrategyMapVersion"] = new[] { "VersionName" },
        ["ScoringBand"] = new[] { "BandName" },
        ["ValidationRule"] = new[] { "RuleCode" },
        ["PeerGroup"] = new[] { "PeerGroupCode", "PeerGroupName" },
        ["AlertRule"] = new[] { "RuleName", "ConditionExpression" },
        ["Translation"] = new[] { "EntityType", "LanguageCode", "FieldName", "TranslatedText" },
    };

    private static string ModuleOf(string entity) => entity switch
    {
        "PlanningCycle" or "FiscalPeriod" or "Perspective" or "StrategicObjective" or "KPI" or "KPIFormulaVersion" or "KPIMilestone" or "ObjectiveCascadingLink" or "StrategicInitiative" or "StrategyMapVersion" or "FiscalCalendar" or "InitiativeProgress" => "Strategic Planning",
        "PerformanceActual" or "ScorecardSnapshot" or "SnapshotKpiLine" or "OperationalTask" or "ImprovementPlan" or "ImprovementPlanAction" or "EvidenceDocument" => "Performance Measurement",
        "Employee" or "OrganizationalUnit" or "Position" or "JobFamily" or "JobPosition" or "AspNetUserLink" or "Region" or "JobGrade" or "EmployeeReportingLine" or "OrgClosureNode" => "Organizational Management",
        "StrategicTheme" or "InitiativeMilestone" or "StrategyLink" or "ActionPlan" or "ActionPlanItem" or "RiskRegisterItem" or "AssumptionRecord" or "HypothesisRecord" => "Strategic Planning",
        "MetricDefinition" or "KpiTargetScenario" or "KpiForecast" or "ValidationRule" or "DataLoadBatch" or "ValidationResult" or "PeerGroup" or "PeerGroupMember" or "Benchmark" => "Performance Measurement",
        "Branch" or "UnitManagerHistory" or "OrgHierarchySnapshot" or "OrgHierarchySnapshotNode" or "OrganizationalChangeEvent" or "LegalEntity" or "CostCenter" => "Organizational Management",
        "CascadeSession" or "KpiPeriodTarget" or "CascadeAllocation" or "TargetAllocationHistory" or "CascadeApproval" or "CascadeImpactAnalysis" or "ObjectiveLibrary" or "CompetencyKpiLink" or "CascadeMap" or "CascadeAllocationRule" or "CascadeRun" or "CascadeRunStep" or "CascadeLineage" => "Strategic Planning",
        "RatingScale" or "AchievementBand" or "ScoringPolicy" or "ScoreMapping" or "ScoreCalculationRun" or "Scorecard" or "ScorecardLine" or "ScorecardComment" or "WeightingRule" or "ScoringBand" => "Scoring & Calibration",
        "ActualVerificationHistory" or "PeriodCloseRun" or "FinalizationBatch" or "CompletenessGateResult" or "WaiveRequest" => "Performance Measurement",
        "WorkflowStepDefinition" or "WorkflowTransition" or "ApprovalMatrix" or "EscalationRule" or "ApprovalRecord" => "Workflow & Approvals",
        "Permission" or "RolePermission" or "FieldAccessPolicy" or "DataClassification" or "UserOrgAccess" => "System Administration",
        "NotificationTemplate" or "NotificationDispatch" or "AlertRule" => "Notifications",
        "UnitPerformanceSummary" or "CalendarDimension" => "Analytics & Reporting",
        "RetentionPolicy" or "DataSubjectRequest" or "PersonalDataAccessLog" or "SecurityKeyReference" or "Translation" or "Currency" or "ExchangeRate" => "System Administration",
        "KpiContribution" or "BudgetLine" or "SyncConflict" or "FeatureFlag" or "IntegrationReconciliation" => "System Administration",
        _ when entity.StartsWith("Compensation") || entity.Contains("Payroll") => "Compensation",
        _ when entity.Contains("Survey") || entity.Contains("Feedback") || entity.Contains("Recognition") || entity.Contains("Okr") || entity.Contains("Talent") || entity.Contains("Succession") || entity.Contains("Probation") || entity.Contains("CheckIn") => "Growth & Talent",
        _ => "System Administration"
    };

    private sealed record EntityDef(Type Type, PropertyInfo DbSetProp, PropertyInfo KeyProp);

    private Dictionary<string, EntityDef> Registry()
    {
        var result = new Dictionary<string, EntityDef>(StringComparer.OrdinalIgnoreCase);
        foreach (var prop in typeof(EpmsDbContext).GetProperties(BindingFlags.Public | BindingFlags.Instance))
        {
            var t = prop.PropertyType;
            if (!t.IsGenericType || t.GetGenericTypeDefinition() != typeof(DbSet<>)) continue;
            var entityType = t.GetGenericArguments()[0];
            var key = FindKey(entityType);
            if (key is null) continue;
            result[entityType.Name] = new EntityDef(entityType, prop, key);
        }
        return result;
    }

    private static PropertyInfo? FindKey(Type entityType)
    {
        var props = entityType.GetProperties();
        return props.FirstOrDefault(p => p.Name == entityType.Name + "Id")
            ?? props.FirstOrDefault(p => p.Name == "PolicyKey")
            ?? props.FirstOrDefault(p => p.Name.EndsWith("Id") && (p.PropertyType == typeof(Guid) || p.PropertyType == typeof(long) || p.PropertyType == typeof(int) || Nullable.GetUnderlyingType(p.PropertyType) == typeof(Guid)));
    }

    // v2.0 Phase 0: mutation rights follow DataAccessRules families + module ownership.
    private bool CanMutate(string entity)
    {
        if (!DataAccessRules.CanReadEntity(entity, _user.Roles)) return false;
        if (_user.Roles.Contains("SystemAdmin", StringComparer.OrdinalIgnoreCase)) return true;
        bool hr = _user.Roles.Contains("HrOfficer", StringComparer.OrdinalIgnoreCase);
        bool planning = _user.Roles.Contains("PlanningDirector", StringComparer.OrdinalIgnoreCase);
        if (DataAccessRules.CompensationEntities.Contains(entity) || entity == "PayEquityFinding")
            return hr;
        if (DataAccessRules.PeopleSensitiveEntities.Contains(entity))
            return hr || planning;
        if (DataAccessRules.IntegrationEntities.Contains(entity))
            return hr;
        if (planning && ModuleOf(entity) is "Strategic Planning" or "Performance Measurement") return true;
        if (hr && ModuleOf(entity) is "Organizational Management" or "Growth & Talent") return true;
        return false;
    }

    private static string FieldType(PropertyInfo p)
    {
        var t = Nullable.GetUnderlyingType(p.PropertyType) ?? p.PropertyType;
        if (t == typeof(bool)) return "bool";
        if (t == typeof(Guid)) return "guid";
        if (t.IsEnum) return "enum";
        if (t == typeof(DateTimeOffset) || t == typeof(DateTime) || t == typeof(DateOnly)) return "date";
        if (t == typeof(decimal) || t == typeof(double) || t == typeof(float)) return "number";
        if (IsIntegerType(t)) return "int";
        return "text";
    }

    private static bool IsIntegerType(Type t) => t == typeof(int) || t == typeof(long) || t == typeof(short) || t == typeof(byte);

    [HttpGet("entities")]
    public IActionResult Entities()
    {
        var defs = Registry().Values
            .Where(d => DataAccessRules.CanReadEntity(d.Type.Name, _user.Roles)) // v2.0: never advertise restricted families
            .OrderBy(d => ModuleOf(d.Type.Name)).ThenBy(d => d.Type.Name).Select(d =>
        {
            var props = d.Type.GetProperties().Where(p => p.CanRead && p.CanWrite && p.Name != "RowVersion").ToList();
            var required = RequiredFields.TryGetValue(d.Type.Name, out var r) ? r : Array.Empty<string>();
            return new
            {
                entity = d.Type.Name,
                module = ModuleOf(d.Type.Name),
                keyField = d.KeyProp.Name,
                keyType = FieldType(d.KeyProp),
                immutable = ImmutableEntities.Contains(d.Type.Name),
                softDelete = props.Any(p => p.Name == "IsActive" && p.PropertyType == typeof(bool)),
                canMutate = CanMutate(d.Type.Name),
                fields = props.Select(p => new
                {
                    name = p.Name,
                    label = System.Text.RegularExpressions.Regex.Replace(p.Name, "(?<=[a-z0-9])([A-Z])", " $1"),
                    type = FieldType(p),
                    required = required.Contains(p.Name, StringComparer.OrdinalIgnoreCase),
                    isKey = p.Name == d.KeyProp.Name,
                    nullable = Nullable.GetUnderlyingType(p.PropertyType) != null || !p.PropertyType.IsValueType
                }).ToList()
            };
        }).ToList();
        return Ok(defs);
    }

    private EntityDef? Resolve(string entity, out IActionResult? error)
    {
        error = null;
        if (!Registry().TryGetValue(entity, out var def))
        { error = BadRequest(new { error = "ERR_UNKNOWN_ENTITY", details = $"Entity '{entity}' is not manageable." }); return null; }
        return def;
    }

    private async Task<object?> FindByKeyAsync(EntityDef def, string key)
    {
        // v2.0: server-side async key lookup (no full-set materialisation at 8,000-employee scale).
        var keyType = Nullable.GetUnderlyingType(def.KeyProp.PropertyType) ?? def.KeyProp.PropertyType;
        object? typedKey = keyType == typeof(Guid) ? Guid.TryParse(key, out var g) ? (object)g : null
            : keyType == typeof(long) ? long.TryParse(key, out var l) ? (object)l : null
            : keyType == typeof(int) ? int.TryParse(key, out var i) ? (object)i : null
            : keyType == typeof(short) ? short.TryParse(key, out var sh) ? (object)sh : null
            : keyType == typeof(byte) ? byte.TryParse(key, out var b) ? (object)b : null
            : key;
        if (typedKey is null && keyType != typeof(string)) return null;
        var query = (System.Linq.IQueryable)def.DbSetProp.GetValue(_db)!;
        var param = Expression.Parameter(def.Type, "e");
        var efCall = typeof(EF).GetMethod(nameof(EF.Property))!.MakeGenericMethod(def.KeyProp.PropertyType);
        var left = Expression.Call(efCall, param, Expression.Constant(def.KeyProp.Name));
        var right = Expression.Constant(typedKey, def.KeyProp.PropertyType);
        var lambda = Expression.Lambda(Expression.Equal(left, right), param);
        var whereMethod = typeof(Queryable).GetMethods()
            .First(m => m.Name == nameof(Queryable.Where) && m.GetParameters().Length == 2 && m.GetParameters()[1].ParameterType.Name.StartsWith("Expression"))
            .MakeGenericMethod(def.Type);
        var filtered = (System.Linq.IQueryable)whereMethod.Invoke(null, new object[] { query, lambda })!;
        var firstAsync = typeof(EntityFrameworkQueryableExtensions).GetMethods()
            .First(m => m.Name == nameof(EntityFrameworkQueryableExtensions.FirstOrDefaultAsync) && m.GetParameters().Length == 2)
            .MakeGenericMethod(def.Type);
        var task = (Task)firstAsync.Invoke(null, new object[] { filtered, CancellationToken.None })!;
        await task;
        return task.GetType().GetProperty("Result")?.GetValue(task);
    }

    private static async Task<int> CountReferencesAsync(EpmsDbContext db, Dictionary<string, EntityDef> registry, EntityDef target, object keyValue)
    {
        if (keyValue is not Guid targetGuid) return 0;
        int count = 0;
        foreach (var def in registry.Values)
        {
            if (def.Type == target.Type) continue;
            var fkProps = def.Type.GetProperties().Where(p =>
            {
                var t = Nullable.GetUnderlyingType(p.PropertyType) ?? p.PropertyType;
                return t == typeof(Guid) && p.Name.EndsWith("Id") && p.Name != def.KeyProp.Name;
            }).ToList();
            if (!fkProps.Any()) continue;

            var set = (System.Linq.IQueryable)def.DbSetProp.GetValue(db)!;
            var param = Expression.Parameter(def.Type, "x");
            Expression? combined = null;
            foreach (var fk in fkProps)
            {
                var efCall = typeof(EF).GetMethod(nameof(EF.Property))!.MakeGenericMethod(fk.PropertyType);
                var left = Expression.Call(efCall, param, Expression.Constant(fk.Name));
                var right = fk.PropertyType == typeof(Guid?)
                    ? Expression.Constant((Guid?)targetGuid, typeof(Guid?))
                    : Expression.Constant(targetGuid, typeof(Guid));
                var eq = Expression.Equal(left, right);
                combined = combined is null ? eq : Expression.OrElse(combined, eq);
            }
            if (combined is null) continue;
            var lambda = Expression.Lambda(combined, param);
            var countAsync = typeof(EntityFrameworkQueryableExtensions).GetMethods()
                .First(m => m.Name == nameof(EntityFrameworkQueryableExtensions.CountAsync)
                    && m.GetParameters().Length == 3
                    && m.GetParameters()[1].ParameterType.Name.StartsWith("Expression"))
                .MakeGenericMethod(def.Type);
            count += await (Task<int>)countAsync.Invoke(null, new object[] { set, lambda, CancellationToken.None })!;
        }
        return count;
    }

    private static bool IsImmutableStatus(object entity)
    {
        var statusProp = entity.GetType().GetProperty("Status") ?? entity.GetType().GetProperty("ApprovalStatus");
        var v = statusProp?.GetValue(entity)?.ToString();
        return v is not null && (v.Equals("FINALIZED", StringComparison.OrdinalIgnoreCase) || v.Equals("APPROVED", StringComparison.OrdinalIgnoreCase) || v.Equals("LOCKED", StringComparison.OrdinalIgnoreCase));
    }

    private static List<string> ValidateRequired(EntityDef def, JsonElement body, object? existing)
    {
        var errors = new List<string>();
        if (!RequiredFields.TryGetValue(def.Type.Name, out var required)) return errors;
        foreach (var field in required)
        {
            if (body.TryGetProperty(field, out var el) && el.ValueKind != JsonValueKind.Null
                && el.ValueKind != JsonValueKind.Undefined
                && !(el.ValueKind == JsonValueKind.String && string.IsNullOrWhiteSpace(el.GetString())))
                continue;
            if (existing is not null && existing.GetType().GetProperty(field)?.GetValue(existing) is not null) continue;
            errors.Add($"{field} is required.");
        }
        return errors;
    }

    private static List<string> ApplyBody(object entity, JsonElement body, string keyFieldName)
    {
        var errors = new List<string>();
        foreach (var prop in entity.GetType().GetProperties().Where(p => p.CanWrite && p.Name != "RowVersion"))
        {
            if (prop.Name == keyFieldName) continue;
            var field = body.EnumerateObject().FirstOrDefault(f => string.Equals(f.Name, prop.Name, StringComparison.OrdinalIgnoreCase));
            if (field.Value.ValueKind == JsonValueKind.Undefined) continue;
            try
            {
                var targetType = Nullable.GetUnderlyingType(prop.PropertyType) ?? prop.PropertyType;
                object? value;
                var v = field.Value;
                if (v.ValueKind == JsonValueKind.Null)
                {
                    value = null;
                }
                else if (targetType == typeof(string))
                {
                    value = v.ValueKind == JsonValueKind.String ? v.GetString() : v.GetRawText();
                }
                else if (targetType == typeof(Guid))
                {
                    var s = v.GetString();
                    if (string.IsNullOrWhiteSpace(s)) value = null;
                    else if (Guid.TryParse(s, out var gv)) value = gv;
                    else { errors.Add($"{prop.Name} must be a valid GUID."); continue; }
                }
                else if (targetType == typeof(bool))
                {
                    value = v.ValueKind == JsonValueKind.String
                        ? bool.Parse(v.GetString()!)
                        : v.GetBoolean();
                }
                else if (targetType == typeof(byte))
                {
                    value = v.ValueKind == JsonValueKind.String ? byte.Parse(v.GetString()!) : v.GetByte();
                }
                else if (targetType == typeof(short))
                {
                    value = v.ValueKind == JsonValueKind.String ? short.Parse(v.GetString()!) : v.GetInt16();
                }
                else if (targetType == typeof(int))
                {
                    value = v.ValueKind == JsonValueKind.String ? int.Parse(v.GetString()!) : v.GetInt32();
                }
                else if (targetType == typeof(long))
                {
                    value = v.ValueKind == JsonValueKind.String ? long.Parse(v.GetString()!) : v.GetInt64();
                }
                else if (targetType == typeof(decimal))
                {
                    value = v.ValueKind == JsonValueKind.String ? decimal.Parse(v.GetString()!, System.Globalization.CultureInfo.InvariantCulture) : v.GetDecimal();
                }
                else if (targetType == typeof(double))
                {
                    value = v.ValueKind == JsonValueKind.String ? double.Parse(v.GetString()!, System.Globalization.CultureInfo.InvariantCulture) : v.GetDouble();
                }
                else if (targetType == typeof(float))
                {
                    value = v.ValueKind == JsonValueKind.String ? float.Parse(v.GetString()!, System.Globalization.CultureInfo.InvariantCulture) : (float)v.GetDouble();
                }
                else if (targetType == typeof(DateTimeOffset))
                {
                    value = v.ValueKind == JsonValueKind.String ? DateTimeOffset.Parse(v.GetString()!, System.Globalization.CultureInfo.InvariantCulture) : v.GetDateTimeOffset();
                }
                else if (targetType == typeof(DateTime))
                {
                    value = v.ValueKind == JsonValueKind.String ? DateTime.Parse(v.GetString()!, System.Globalization.CultureInfo.InvariantCulture) : v.GetDateTime();
                }
                else if (targetType == typeof(DateOnly))
                {
                    value = DateOnly.Parse(v.GetString()!, System.Globalization.CultureInfo.InvariantCulture);
                }
                else if (targetType.IsEnum)
                {
                    value = v.ValueKind == JsonValueKind.String
                        ? Enum.Parse(targetType, v.GetString()!, ignoreCase: true)
                        : Enum.ToObject(targetType, v.GetInt32());
                }
                else
                {
                    value = v.GetRawText();
                }

                if (value is null && prop.PropertyType.IsValueType && Nullable.GetUnderlyingType(prop.PropertyType) is null)
                {
                    errors.Add($"{prop.Name} cannot be null.");
                    continue;
                }
                prop.SetValue(entity, value);
            }
            catch (Exception ex)
            {
                errors.Add($"{prop.Name}: invalid value ({ex.Message}).");
            }
        }
        return errors;
    }

    private void StampAuditFields(object entity, bool isCreate)
    {
        var now = DateTimeOffset.UtcNow;
        var actor = _user.UserId ?? "system";
        void SetIfPresent(string name, object val)
        {
            var p = entity.GetType().GetProperty(name);
            if (p is null || !p.CanWrite) return;
            var t = Nullable.GetUnderlyingType(p.PropertyType) ?? p.PropertyType;
            if (t == val.GetType()) p.SetValue(entity, val);
            else if (t == typeof(DateTime) && val is DateTimeOffset dto) p.SetValue(entity, dto.UtcDateTime);
        }
        if (isCreate)
        {
            SetIfPresent("CreatedAtUtc", now);
            SetIfPresent("CreatedBy", actor);
        }
        SetIfPresent("ModifiedAtUtc", now);
        SetIfPresent("ModifiedBy", actor);
    }

    private IActionResult DenyMutation()
        => StatusCode(403, new { error = "ERR_FORBIDDEN", details = "You do not have permission to modify this entity." });

    private async Task<IActionResult?> ValidatePerspectiveRulesAsync(object instance, bool isUpdate)
    {
        if (instance is StrategicObjective obj)
        {
            var persp = obj.PerspectiveId != Guid.Empty
                ? await _db.Perspectives.AsNoTracking().FirstOrDefaultAsync(p => p.PerspectiveId == obj.PerspectiveId)
                : null;
            var check = PerspectiveClassificationValidator.ValidateObjectivePerspective(
                obj.PerspectiveId, obj.CycleId, persp?.CycleId, persp?.PerspectiveCode ?? persp?.NameEn);
            if (!check.IsValid)
                return BadRequest(new { error = check.ErrorCode, details = check.Message });

            var candidates = await _db.StrategicObjectives.AsNoTracking()
                .Where(x => (!isUpdate || x.ObjectiveId != obj.ObjectiveId)
                    && x.CycleId == obj.CycleId && x.PerspectiveId == obj.PerspectiveId)
                .Select(x => new { x.ObjectiveId, x.ObjectiveCode, x.TitleEn })
                .ToListAsync();
            var dup = candidates.FirstOrDefault(x =>
                PerspectiveClassificationValidator.IsExactDuplicate(obj.ObjectiveCode, obj.TitleEn, x.ObjectiveCode, x.TitleEn));
            if (dup is not null)
                return Conflict(new
                {
                    error = "ERR_DUPLICATE_OBJECTIVE",
                    details = $"Duplicate objective in '{check.CanonicalLabel}': {dup.ObjectiveCode} — {dup.TitleEn}. Please reuse the existing objective.",
                    existingId = dup.ObjectiveId,
                    existingCode = dup.ObjectiveCode,
                    existingTitle = dup.TitleEn
                });
        }
        else if (instance is KPI kpi)
        {
            var parentObj = await _db.StrategicObjectives.AsNoTracking().FirstOrDefaultAsync(o => o.ObjectiveId == kpi.ObjectiveId);
            if (parentObj is null)
                return BadRequest(new { error = "ERR_OBJECTIVE_NOT_FOUND", details = "Selected Strategic Objective does not exist." });
            var persp = await _db.Perspectives.AsNoTracking().FirstOrDefaultAsync(p => p.PerspectiveId == parentObj.PerspectiveId);
            var check = PerspectiveClassificationValidator.ValidateKpiPerspective(
                kpi.PerspectiveId, parentObj.PerspectiveId, persp?.PerspectiveCode ?? persp?.NameEn);
            if (!check.IsValid)
                return BadRequest(new { error = check.ErrorCode, details = check.Message });

            kpi.PerspectiveId = parentObj.PerspectiveId;
            if (string.IsNullOrWhiteSpace(kpi.Category))
                kpi.Category = check.CanonicalCategory ?? "PROCESS";

            var candidates = await _db.KPIs.AsNoTracking()
                .Where(x => (!isUpdate || x.KpiId != kpi.KpiId) && x.PerspectiveId == parentObj.PerspectiveId)
                .Select(x => new { x.KpiId, x.KpiCode, x.NameEn })
                .ToListAsync();
            var dup = candidates.FirstOrDefault(x =>
                PerspectiveClassificationValidator.IsExactDuplicate(kpi.KpiCode, kpi.NameEn, x.KpiCode, x.NameEn));
            if (dup is not null)
                return Conflict(new
                {
                    error = "ERR_DUPLICATE_KPI",
                    details = $"Duplicate KPI in '{check.CanonicalLabel}': {dup.KpiCode} — {dup.NameEn}. Please reuse the existing KPI.",
                    existingId = dup.KpiId,
                    existingCode = dup.KpiCode,
                    existingName = dup.NameEn
                });
        }
        else if (instance is ObjectiveCascadingLink link)
        {
            var parentObj = await _db.StrategicObjectives.AsNoTracking().FirstOrDefaultAsync(o => o.ObjectiveId == link.ParentObjectiveId);
            var childObj = await _db.StrategicObjectives.AsNoTracking().FirstOrDefaultAsync(o => o.ObjectiveId == link.ChildObjectiveId);
            if (parentObj is null || childObj is null)
                return BadRequest(new { error = "ERR_OBJECTIVE_NOT_FOUND", details = "Parent and Child Objectives must exist." });
            Guid? parentKpiPersp = null;
            if (link.ParentKpiId is Guid pkid)
            {
                var pk = await _db.KPIs.AsNoTracking().FirstOrDefaultAsync(k => k.KpiId == pkid);
                parentKpiPersp = pk?.PerspectiveId;
            }
            var persp = await _db.Perspectives.AsNoTracking().FirstOrDefaultAsync(p => p.PerspectiveId == parentObj.PerspectiveId);
            var check = PerspectiveClassificationValidator.ValidateCascadePerspective(
                parentObj.PerspectiveId, childObj.PerspectiveId, parentKpiPersp, persp?.PerspectiveCode ?? persp?.NameEn);
            if (!check.IsValid)
                return BadRequest(new { error = check.ErrorCode, details = check.Message });
            if (link.ChildKpiId is Guid ckid)
            {
                var ck = await _db.KPIs.AsNoTracking().FirstOrDefaultAsync(k => k.KpiId == ckid);
                if (ck is not null && ck.PerspectiveId is Guid ckp && ckp != parentObj.PerspectiveId)
                    return BadRequest(new { error = "ERR_PERSPECTIVE_MISMATCH", details = "Child KPI does not belong to the same Balanced Scorecard Perspective." });
            }
            link.PerspectiveId = parentObj.PerspectiveId;
        }
        return null;
    }

    [HttpPost("{entity}")]
    public async Task<IActionResult> Create(string entity, JsonElement body)
    {
        var def = Resolve(entity, out var error);
        if (def is null) return error!;
        if (ImmutableEntities.Contains(def.Type.Name)) return StatusCode(403, new { error = "ERR_IMMUTABLE", details = $"{def.Type.Name} records are system-generated and cannot be created manually." });
        if (!CanMutate(def.Type.Name)) return DenyMutation();
        var errors = ValidateRequired(def, body, null);
        if (errors.Count > 0) return BadRequest(new { error = "ERR_VALIDATION", details = errors });
        var instance = Activator.CreateInstance(def.Type)!;
        var keyType = Nullable.GetUnderlyingType(def.KeyProp.PropertyType) ?? def.KeyProp.PropertyType;
        if (keyType == typeof(Guid) && (Guid)def.KeyProp.GetValue(instance)! == Guid.Empty)
            def.KeyProp.SetValue(instance, Guid.NewGuid());
        var fieldErrors = ApplyBody(instance, body, def.KeyProp.Name);
        if (fieldErrors.Count > 0) return BadRequest(new { error = "ERR_VALIDATION", details = fieldErrors });
        var perspError = await ValidatePerspectiveRulesAsync(instance, isUpdate: false);
        if (perspError is not null) return perspError;
        StampAuditFields(instance, isCreate: true);
        _db.Add(instance);
        await _db.SaveChangesAsync();
        await _audit.AppendAsync(def.Type.Name, def.KeyProp.GetValue(instance) as Guid?, "CRUD_CREATED", _user.UserId, null, "created via CrudManager", null);
        return Created($"/api/v1/crud/{def.Type.Name}/{def.KeyProp.GetValue(instance)}", instance);
    }

    [HttpPut("{entity}/{key}")]
    public async Task<IActionResult> Update(string entity, string key, JsonElement body)
    {
        var def = Resolve(entity, out var error);
        if (def is null) return error!;
        if (ImmutableEntities.Contains(def.Type.Name)) return StatusCode(403, new { error = "ERR_IMMUTABLE", details = $"{def.Type.Name} records are immutable historical records." });
        if (!CanMutate(def.Type.Name)) return DenyMutation();
        var instance = await FindByKeyAsync(def, key);
        if (instance is null) return NotFound(new { error = "ERR_NOT_FOUND" });
        if (IsImmutableStatus(instance)) return StatusCode(403, new { error = "ERR_IMMUTABLE", details = "Finalized/approved/locked records cannot be modified (§1.2)." });
        var errors = ValidateRequired(def, body, instance);
        if (errors.Count > 0) return BadRequest(new { error = "ERR_VALIDATION", details = errors });
        var fieldErrors = ApplyBody(instance, body, def.KeyProp.Name);
        if (fieldErrors.Count > 0) return BadRequest(new { error = "ERR_VALIDATION", details = fieldErrors });
        var perspError = await ValidatePerspectiveRulesAsync(instance, isUpdate: true);
        if (perspError is not null) return perspError;
        StampAuditFields(instance, isCreate: false);
        await _db.SaveChangesAsync();
        await _audit.AppendAsync(def.Type.Name, def.KeyProp.GetValue(instance) as Guid?, "CRUD_UPDATED", _user.UserId, null, "updated via CrudManager", null);
        return Ok(instance);
    }

    [HttpDelete("{entity}/{key}")]
    public async Task<IActionResult> Delete(string entity, string key)
    {
        var def = Resolve(entity, out var error);
        if (def is null) return error!;
        if (ImmutableEntities.Contains(def.Type.Name)) return StatusCode(403, new { error = "ERR_IMMUTABLE", details = $"{def.Type.Name} records are immutable historical records and can never be deleted." });
        if (!CanMutate(def.Type.Name)) return DenyMutation();
        var instance = await FindByKeyAsync(def, key);
        if (instance is null) return NotFound(new { error = "ERR_NOT_FOUND" });
        if (IsImmutableStatus(instance)) return StatusCode(403, new { error = "ERR_IMMUTABLE", details = "Finalized/approved/locked records cannot be deleted. Use a reversal/restatement instead." });
        var keyValue = def.KeyProp.GetValue(instance);

        var isActiveProp = def.Type.GetProperty("IsActive");
        var statusProp = def.Type.GetProperty("Status") ?? def.Type.GetProperty("EmploymentStatus");
        if (isActiveProp?.PropertyType == typeof(bool))
        {
            isActiveProp.SetValue(instance, false);
            await _db.SaveChangesAsync();
            await _audit.AppendAsync(def.Type.Name, keyValue as Guid?, "CRUD_DEACTIVATED", _user.UserId, null, "soft delete (deactivated)", null);
            return Ok(new { deactivated = true, key });
        }
        if (statusProp is not null && statusProp.PropertyType == typeof(string))
        {
            var current = statusProp.GetValue(instance)?.ToString();
            if (string.Equals(current, "ACTIVE", StringComparison.OrdinalIgnoreCase) || string.Equals(current, "DRAFT", StringComparison.OrdinalIgnoreCase))
            {
                statusProp.SetValue(instance, "INACTIVE");
                await _db.SaveChangesAsync();
                await _audit.AppendAsync(def.Type.Name, keyValue as Guid?, "CRUD_DEACTIVATED", _user.UserId, null, "soft delete (Status=INACTIVE)", null);
                return Ok(new { deactivated = true, key });
            }
        }
        var references = await CountReferencesAsync(_db, Registry(), def, keyValue!);
        if (references > 0)
            return Conflict(new { error = "ERR_DEPENDENCY", details = $"{def.Type.Name} {key} is referenced by {references} record(s). Deletion blocked — deactivate or remove dependents first (§1.5)." });
        _db.Remove(instance);
        await _db.SaveChangesAsync();
        await _audit.AppendAsync(def.Type.Name, keyValue as Guid?, "CRUD_DELETED", _user.UserId, null, "hard delete (no references)", null);
        return Ok(new { deleted = true, key });
    }

    [HttpPost("{entity}/{key}/restore")]
    public async Task<IActionResult> Restore(string entity, string key)
    {
        var def = Resolve(entity, out var error);
        if (def is null) return error!;
        if (!CanMutate(def.Type.Name)) return DenyMutation();
        var instance = await FindByKeyAsync(def, key);
        if (instance is null) return NotFound(new { error = "ERR_NOT_FOUND" });
        var isActiveProp = def.Type.GetProperty("IsActive");
        var statusProp = def.Type.GetProperty("Status") ?? def.Type.GetProperty("EmploymentStatus");
        if (isActiveProp?.PropertyType == typeof(bool)) isActiveProp.SetValue(instance, true);
        else if (statusProp?.PropertyType == typeof(string)) statusProp.SetValue(instance, "ACTIVE");
        else return BadRequest(new { error = "ERR_NOT_SOFT_DELETABLE", details = "This entity has no IsActive/Status flag to restore." });
        await _db.SaveChangesAsync();
        await _audit.AppendAsync(def.Type.Name, def.KeyProp.GetValue(instance) as Guid?, "CRUD_RESTORED", _user.UserId, null, "restored via CrudManager", null);
        return Ok(instance);
    }
}
