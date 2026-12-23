using System.Linq.Expressions;
using System.Reflection;
using DevExtreme.AspNet.Data;
using DevExtreme.AspNet.Data.Helpers;
using DevExtreme.AspNet.Mvc;
using EPMS.Application;
using EPMS.Application.Security;
using EPMS.Domain;
using EPMS.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace EPMS.Web.Controllers.Api;

/// <summary>
/// DevExtreme server-mode data source for every dxDataGrid/dxTreeList (Spec §9.4 DEV-01..07):
/// GET /api/data/{Entity}?skip=&amp;take=&amp;sort=&amp;filter= — remote paging/sorting/filtering via
/// DevExtreme.AspNet.Data.DataSourceLoader (never load-all). 8,000+ employees stay smooth because
/// SQL Server executes skip/take; grids never pull the full set.
///
/// v2.0 Phase 0 security hardening (#1): deny-by-default entity allowlist (DataAccessRules),
/// org-subtree / own-employee row scoping for people-sensitive and subject-scoped entities,
/// and audit logging of sensitive-family reads. The generic endpoint is read-only.
/// </summary>
[ApiController]
[Authorize]
[Route("api/data")]
public sealed class DataController : ControllerBase
{
    private readonly EpmsDbContext _db;
    private readonly ICurrentUser _current;
    private readonly IAuditService _audit;

    public DataController(EpmsDbContext db, ICurrentUser current, IAuditService audit)
    {
        _db = db; _current = current; _audit = audit;
    }

    // Friendly aliases used by the generated views.
    private static readonly Dictionary<string, string> Aliases = new(StringComparer.OrdinalIgnoreCase)
    {
        ["employees"] = "Employee", ["units"] = "OrganizationalUnit", ["positions"] = "JobPosition",
        ["families"] = "JobFamily", ["assignments"] = "EmployeeAssignment", ["cycles"] = "PlanningCycle",
        ["periods"] = "FiscalPeriod", ["perspectives"] = "Perspective", ["objectives"] = "StrategicObjective",
        ["kpis"] = "KPI", ["formulaversions"] = "KPIFormulaVersion", ["milestones"] = "KPIMilestone",
        ["links"] = "ObjectiveCascadingLink", ["actuals"] = "PerformanceActual", ["tasks"] = "OperationalTask",
        ["evidence"] = "EvidenceDocument", ["snapshots"] = "ScorecardSnapshot", ["snapshotlines"] = "SnapshotKpiLine",
        ["competency"] = "CompetencyAssessment", ["frameworks"] = "CompetencyFramework", ["competencyitems"] = "CompetencyItem",
        ["calibration"] = "CalibrationSession", ["pips"] = "ImprovementPlan", ["pipactions"] = "ImprovementPlanAction",
        ["workflows"] = "WorkflowInstance", ["delegations"] = "Delegation", ["notifications"] = "Notification",
        ["audit"] = "ScoreAuditTrail", ["outbox"] = "TransactionalOutbox", ["integrations"] = "IntegrationRegistry",
        ["syncbatches"] = "SyncBatchReport", ["legalholds"] = "LegalHold", ["holidays"] = "EthiopianHoliday",
        ["policies"] = "SystemPolicy", ["announcements"] = "Announcement", ["userlinks"] = "AspNetUserLink",
        ["rolescopes"] = "RoleScopeAssignment", ["themes"] = "StrategicTheme", ["initiatives"] = "StrategicInitiative",
        ["quality"] = "DataQualityResult", ["exports"] = "ReportExportJob", ["subscriptions"] = "ReportSubscription",
        ["idps"] = "IndividualDevelopmentPlan", ["certifications"] = "CertificationRecord",
        ["regions"] = "Region", ["jobgrades"] = "JobGrade", ["reportinglines"] = "EmployeeReportingLine",
        ["orgclosure"] = "OrgClosureNode", ["currencies"] = "Currency", ["exchangerates"] = "ExchangeRate",
        ["fiscalcalendars"] = "FiscalCalendar", ["strategymapversions"] = "StrategyMapVersion",
        ["scoreruns"] = "ScoreCalculationRun", ["scorecards"] = "Scorecard", ["scorecardlines"] = "ScorecardLine",
        ["scorecardcomments"] = "ScorecardComment", ["weightingrules"] = "WeightingRule", ["scoringbands"] = "ScoringBand",
        ["cascademaps"] = "CascadeMap", ["allocationrules"] = "CascadeAllocationRule", ["cascaderuns"] = "CascadeRun",
        ["cascadelineage"] = "CascadeLineage", ["validationrules"] = "ValidationRule", ["dataloadbatches"] = "DataLoadBatch",
        ["validationresults"] = "ValidationResult", ["initiativeprogress"] = "InitiativeProgress",
        ["peergroups"] = "PeerGroup", ["benchmarks"] = "Benchmark", ["userorgaccess"] = "UserOrgAccess",
        ["alertrules"] = "AlertRule", ["translations"] = "Translation",
        ["cascadesessions"] = "CascadeSession", ["cascadeallocations"] = "CascadeAllocation", ["periodtargets"] = "KpiPeriodTarget",
        ["branches"] = "Branch", ["legalentities"] = "LegalEntity", ["orgchanges"] = "OrganizationalChangeEvent", ["unitmanagerhistory"] = "UnitManagerHistory"
    };

    [HttpGet("{entity}")]
    public async Task<IActionResult> Load(string entity)
    {
        string typeName = Aliases.TryGetValue(entity, out var alias) ? alias : entity;
        if (!DataAccessRules.CanReadEntity(typeName, _current.Roles))
            return StatusCode(StatusCodes.Status403Forbidden, new { error = $"Entity '{typeName}' is not readable with your roles." });

        var dbSetProp = typeof(EpmsDbContext).GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .FirstOrDefault(p => p.PropertyType.IsGenericType
                && string.Equals(p.PropertyType.GetGenericArguments().FirstOrDefault()?.Name, typeName, StringComparison.OrdinalIgnoreCase));
        if (dbSetProp is null) return NotFound(new { error = $"Unknown entity '{entity}'" });

        var entityClrType = dbSetProp.PropertyType.GetGenericArguments()[0];
        var query = (System.Linq.IQueryable)dbSetProp.GetValue(_db)!;

        // Row scoping (skipped for scope-exempt roles).
        if (!DataAccessRules.IsScopeExempt(_current.Roles))
        {
            var scoped = await ApplyScopeAsync(query, entityClrType, typeName);
            if (scoped is null) return StatusCode(StatusCodes.Status403Forbidden, new { error = "No data scope is assigned to your account." });
            query = scoped;
        }

        var options = new DataSourceLoadOptions();
        DataSourceLoadOptionsParser.Parse(options, key => Request.Query[key].ToString());

        var loadAsync = typeof(DataSourceLoader).GetMethods()
            .First(m => m.Name == "LoadAsync" && m.GetParameters().Length == 3);
        var generic = loadAsync.MakeGenericMethod(entityClrType);
        var task = (Task)generic.Invoke(null, new object[] { query, options, HttpContext.RequestAborted })!;
        await task;
        var result = task.GetType().GetProperty("Result")!.GetValue(task);

        // Audit sensitive-family reads (compensation / people-sensitive / integration).
        if (DataAccessRules.CompensationEntities.Contains(typeName)
            || DataAccessRules.PeopleSensitiveEntities.Contains(typeName)
            || DataAccessRules.IntegrationEntities.Contains(typeName))
        {
            try
            {
                await _audit.AppendAsync("DataAccess", null, "SENSITIVE_READ",
                    _current.UserId, null,
                    $"{{\"entity\":\"{typeName}\",\"url\":\"{Request.Path}\"}}", null,
                    ct: HttpContext.RequestAborted);
            }
            catch { /* audit failure must not break the read path; chain lock failures surface in governance checks */ }
        }

        return new JsonResult(result);
    }

    private async Task<IQueryable?> ApplyScopeAsync(IQueryable query, Type entityType, string typeName)
    {
        Guid? empId = _current.EmployeeId;
        var param = Expression.Parameter(entityType, "e");

        // Employee-master scoping: own record + employees in my subtree.
        if (string.Equals(typeName, "Employee", StringComparison.OrdinalIgnoreCase))
        {
            var subtreeIds = await SubtreeUnitIdsAsync();
            var primaryUnit = EfProp<Guid?>(param, "PrimaryUnitId");
            Expression filter = Expression.Equal(EfProp<Guid>(param, "EmployeeId"),
                Expression.Constant(empId ?? Guid.Empty, typeof(Guid)));
            if (subtreeIds.Count > 0)
            {
                var inSubtree = Expression.Call(typeof(Enumerable), nameof(Enumerable.Contains),
                    new[] { typeof(Guid?) }, Expression.Constant(subtreeIds.Select(id => (Guid?)id).ToList()), primaryUnit);
                filter = Expression.OrElse(filter, inSubtree);
            }
            return ApplyFilter(query, entityType, param, filter);
        }

        // EmployeeAssignment scoping: supervisory tiers see their subtree assignments; staff see own rows.
        if (string.Equals(typeName, "EmployeeAssignment", StringComparison.OrdinalIgnoreCase) && DataAccessRules.IsSupervisoryRole(_current.Roles))
        {
            var subtreeIds = await SubtreeUnitIdsAsync();
            Expression filter = Expression.Equal(EfProp<Guid>(param, "EmployeeId"), Expression.Constant(empId ?? Guid.Empty, typeof(Guid)));
            if (subtreeIds.Count > 0)
            {
                var inSubtree = Expression.Call(typeof(Enumerable), nameof(Enumerable.Contains),
                    new[] { typeof(Guid) }, Expression.Constant(subtreeIds), EfProp<Guid>(param, "UnitId"));
                filter = Expression.OrElse(filter, inSubtree);
            }
            return ApplyFilter(query, entityType, param, filter);
        }

        // Employee-scoped people entities: own rows only.
        if (DataAccessRules.EmployeeScopedEntities.Contains(typeName))
        {
            if (empId is null) return null;
            foreach (var (name, nullable) in new[] { ("EmployeeId", false), ("EmployeeId", true), ("OwnerEmployeeId", true) })
            {
                var prop = entityType.GetProperty(name);
                if (prop is null) continue;
                if (nullable && prop.PropertyType == typeof(Guid?))
                {
                    var f = Expression.Equal(EfProp<Guid?>(param, name), Expression.Constant((Guid?)empId, typeof(Guid?)));
                    return ApplyFilter(query, entityType, param, f);
                }
                if (!nullable && prop.PropertyType == typeof(Guid))
                {
                    var f = Expression.Equal(EfProp<Guid>(param, name), Expression.Constant(empId.Value, typeof(Guid)));
                    return ApplyFilter(query, entityType, param, f);
                }
            }
            return null; // cannot scope reliably → deny
        }

        // Subject-scoped entities: own employee subjects + UNIT subjects in my subtree.
        if (DataAccessRules.SubjectScopedEntities.Contains(typeName))
        {
            var subtreeIds = await SubtreeUnitIdsAsync();
            if (typeName.Equals("SnapshotKpiLine", StringComparison.OrdinalIgnoreCase))
            {
                var snapQuery = _db.ScorecardSnapshots.AsNoTracking()
                    .Where(s => s.SubjectId == (empId ?? Guid.Empty)
                        || (s.SubjectType == ScoringCodes.SubjectUnit && subtreeIds.Contains(s.SubjectId)))
                    .Select(s => s.SnapshotId);
                var containsMethod = typeof(Queryable).GetMethods()
                    .First(m => m.Name == nameof(Queryable.Contains) && m.GetParameters().Length == 2)
                    .MakeGenericMethod(typeof(Guid));
                var f = Expression.Call(containsMethod, snapQuery.Expression, EfProp<Guid>(param, "SnapshotId"));
                return ApplyFilter(query, entityType, param, f);
            }
            var subjectId = EfProp<Guid>(param, "SubjectId");
            var subjectType = EfProp<string>(param, "SubjectType");
            Expression filter2 = Expression.Equal(subjectId, Expression.Constant(empId ?? Guid.Empty, typeof(Guid)));
            if (subtreeIds.Count > 0)
            {
                var inSubtree = Expression.AndAlso(
                    Expression.Equal(subjectType, Expression.Constant(ScoringCodes.SubjectUnit)),
                    Expression.Call(typeof(Enumerable), nameof(Enumerable.Contains),
                        new[] { typeof(Guid) }, Expression.Constant(subtreeIds), subjectId));
                filter2 = Expression.OrElse(filter2, inSubtree);
            }
            return ApplyFilter(query, entityType, param, filter2);
        }

        return query;
    }

    private async Task<List<Guid>> SubtreeUnitIdsAsync()
    {
        string? prefix = _current.OrgPathPrefix;
        if (string.IsNullOrWhiteSpace(prefix) && _current.EmployeeId is Guid empId)
        {
            var emp = await _db.Employees.AsNoTracking()
                .Where(e => e.EmployeeId == empId).Select(e => new { e.PrimaryUnitId }).FirstOrDefaultAsync();
            if (emp?.PrimaryUnitId is Guid puid)
            {
                prefix = await _db.OrganizationalUnits.AsNoTracking()
                    .Where(u => u.UnitId == puid).Select(u => u.HierarchyPathText).FirstOrDefaultAsync();
            }
        }
        if (string.IsNullOrWhiteSpace(prefix)) return new List<Guid>();
        string p = prefix!;
        return await _db.OrganizationalUnits.AsNoTracking()
            .Where(u => u.HierarchyPathText.StartsWith(p)).Select(u => u.UnitId).ToListAsync();
    }

    private static Expression EfProp<T>(ParameterExpression param, string name)
    {
        var call = typeof(EF).GetMethod(nameof(EF.Property))!.MakeGenericMethod(typeof(T));
        return Expression.Call(call, param, Expression.Constant(name));
    }

    private static IQueryable ApplyFilter(IQueryable query, Type entityType, ParameterExpression param, Expression filter)
    {
        var lambda = Expression.Lambda(filter, param);
        var where = typeof(Queryable).GetMethods()
            .First(m => m.Name == nameof(Queryable.Where) && m.GetParameters().Length == 2 && m.GetParameters()[1].ParameterType.Name.StartsWith("Expression"))
            .MakeGenericMethod(entityType);
        return (IQueryable)where.Invoke(null, new object[] { query, lambda })!;
    }
}
