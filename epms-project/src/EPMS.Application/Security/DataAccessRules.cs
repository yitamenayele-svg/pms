namespace EPMS.Application.Security;

/// <summary>
/// Authorization policy names (v2.0 Phase 0). Registered centrally in EPMS.Web Program.cs and
/// applied per-endpoint with [Authorize(Policy = ...)] plus controller-level role checks where
/// a controller intentionally mixes privileged and self-service actions.
/// </summary>
public static class EpmsPolicies
{
    public const string AdminOnly = "AdminOnly";
    public const string PoliciesManage = "PoliciesManage";
    public const string PlanningConfigure = "PlanningConfigure";
    public const string OrgManage = "OrgManage";
    public const string ScoringFinalize = "ScoringFinalize";
    public const string CalibrationModerate = "CalibrationModerate";
    public const string AuditView = "AuditView";
    public const string IntegrationsManage = "IntegrationsManage";
    public const string CompensationManage = "CompensationManage";
    public const string PeopleManage = "PeopleManage";
    public const string CascadingAllocate = "CascadingAllocate";
}

/// <summary>
/// Pure data-access rules for the generic DevExtreme data endpoint (v2.0 Phase 0 #1).
/// Deny-by-default for sensitive entity families; row scoping is applied in the Web layer
/// using the same rule sets (unit subtree / own-employee records). Unit-testable without HTTP.
/// </summary>
public static class DataAccessRules
{
    /// <summary>Entities never exposed through the generic data endpoint to non-administrators.</summary>
    public static readonly IReadOnlySet<string> AdminOnlyEntities = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        "SystemPolicy", "AspNetUserLink", "RoleScopeAssignment", "TransactionalOutbox",
        // v3 §3.6/3.11/3.12: permission grants, field policies, key references, retention + feature flags are admin-only.
        "RolePermission", "FieldAccessPolicy", "SecurityKeyReference", "RetentionPolicy", "FeatureFlag",
        // v4.0: RLS org access grants and alert rules are admin-only.
        "UserOrgAccess", "AlertRule"
    };

    /// <summary>Entities restricted to audit-privileged roles (SystemAdmin, Auditor, DirectorGeneral).</summary>
    public static readonly IReadOnlySet<string> AuditOnlyEntities = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        "ScoreAuditTrail", "EvidenceCustodyLog", "LegalHold", "SyncBatchReport",
        "PersonalDataAccessLog", // v3 §3.11: personal-data access audit trail
        "ApprovalRecord"
    };

    /// <summary>Entities restricted to compensation-privileged roles (SystemAdmin, HrOfficer, PlanningDirector).</summary>
    public static readonly IReadOnlySet<string> CompensationEntities = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        "CompensationReview", "CompensationBand", "CompensationCycle", "PayEquityFinding"
    };

    /// <summary>Entities restricted to people-privileged roles (SystemAdmin, HrOfficer, PlanningDirector, DirectorGeneral).</summary>
    public static readonly IReadOnlySet<string> PeopleSensitiveEntities = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        "DsarRequest", "AttritionPrediction", "TalentReview",
        "DataSubjectRequest" // v3 §3.11 DSAR lifecycle
    };

    /// <summary>Entities restricted to integration-privileged roles (SystemAdmin, HrOfficer).</summary>
    public static readonly IReadOnlySet<string> IntegrationEntities = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        "IntegrationRegistry"
    };

    /// <summary>True when the entity may be read by a user holding <paramref name="roles"/>.</summary>
    public static bool CanReadEntity(string entityType, IReadOnlyCollection<string> roles)
    {
        bool Has(string r) => roles.Contains(r, StringComparer.OrdinalIgnoreCase);
        if (Has("SystemAdmin")) return true;
        if (AdminOnlyEntities.Contains(entityType)) return false;
        if (AuditOnlyEntities.Contains(entityType)) return Has("Auditor") || Has("DirectorGeneral");
        if (CompensationEntities.Contains(entityType)) return Has("HrOfficer") || Has("PlanningDirector");
        if (PeopleSensitiveEntities.Contains(entityType)) return Has("HrOfficer") || Has("PlanningDirector") || Has("DirectorGeneral");
        if (IntegrationEntities.Contains(entityType)) return Has("HrOfficer");
        return true;
    }

    /// <summary>Entities whose rows are scoped to the caller's org subtree / own employee record.</summary>
    public static readonly IReadOnlySet<string> EmployeeScopedEntities = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        "CompetencyAssessment", "CheckIn", "FeedbackEntry", "ImprovementPlan", "ImprovementPlanAction",
        "ProbationReview", "RecognitionAward", "TalentReview", "AttritionPrediction", "CompensationReview",
        "IndividualDevelopmentPlan", "DevelopmentGoal", "LearningAssignment", "CertificationRecord", "OkrCheckIn"
    };

    /// <summary>Entities with a SubjectId (UNIT/EMPLOYEE) scoping dimension.</summary>
    public static readonly IReadOnlySet<string> SubjectScopedEntities = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        "PerformanceActual", "ScorecardSnapshot", "SnapshotKpiLine",
        "KpiContribution", "KpiPeriodTarget", "CompletenessGateResult", "WaiveRequest" // v3 subject-scoped facts
    };

    /// <summary>Roles that bypass org-subtree scoping for reads (still audited).</summary>
    public static bool IsScopeExempt(IReadOnlyCollection<string> roles)
        => roles.Contains("SystemAdmin", StringComparer.OrdinalIgnoreCase)
           || roles.Contains("Auditor", StringComparer.OrdinalIgnoreCase)
           || roles.Contains("DirectorGeneral", StringComparer.OrdinalIgnoreCase)
           || roles.Contains("PlanningDirector", StringComparer.OrdinalIgnoreCase);
}
