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
    public const string OrgSetupManage = "OrgSetupManage";
    public const string EmployeeLifecycleManage = "EmployeeLifecycleManage";
    public const string RoleManage = "RoleManage";
}

/// <summary>
/// Pure data-access rules for the generic DevExtreme data endpoint.
/// True deny-by-default: entities must appear in an explicit allowlist or privileged family.
/// Row scoping is applied in the Web layer using unit subtree / own-employee records.
/// </summary>
public static class DataAccessRules
{
    /// <summary>Entities never exposed through the generic data endpoint to non-administrators.</summary>
    public static readonly IReadOnlySet<string> AdminOnlyEntities = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        "SystemPolicy", "AspNetUserLink", "RoleScopeAssignment", "TransactionalOutbox",
        "RolePermission", "FieldAccessPolicy", "SecurityKeyReference", "RetentionPolicy", "FeatureFlag",
        "UserOrgAccess", "AlertRule"
    };

    /// <summary>Entities restricted to audit-privileged roles (SystemAdmin, Auditor, DirectorGeneral).</summary>
    public static readonly IReadOnlySet<string> AuditOnlyEntities = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        "ScoreAuditTrail", "EvidenceCustodyLog", "LegalHold", "SyncBatchReport",
        "PersonalDataAccessLog", "ApprovalRecord"
    };

    /// <summary>Entities restricted to compensation-privileged roles (SystemAdmin, HrOfficer, PlanningDirector).</summary>
    public static readonly IReadOnlySet<string> CompensationEntities = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        "CompensationReview", "CompensationBand", "CompensationCycle", "PayEquityFinding"
    };

    /// <summary>Entities restricted to people-privileged roles (SystemAdmin, HrOfficer, PlanningDirector, DirectorGeneral).</summary>
    public static readonly IReadOnlySet<string> PeopleSensitiveEntities = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        "DsarRequest", "AttritionPrediction", "TalentReview", "DataSubjectRequest"
    };

    /// <summary>Entities restricted to integration-privileged roles (SystemAdmin, HrOfficer).</summary>
    public static readonly IReadOnlySet<string> IntegrationEntities = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        "IntegrationRegistry"
    };

    /// <summary>Explicit allowlist of non-sensitive core entities readable by authenticated users (subject to row scoping).</summary>
    public static readonly IReadOnlySet<string> StandardReadableEntities = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        // Organization & Lifecycle
        "OrganizationalUnit", "Branch", "Region", "LegalEntity", "CostCenter",
        "Employee", "JobPosition", "JobFamily", "JobGrade",
        "EmployeeAssignment", "EmployeeReportingLine", "UnitManagerHistory",
        "OrgHierarchySnapshot", "OrgHierarchySnapshotNode", "OrganizationalChangeEvent", "OrgClosureNode",
        // Planning & Calendars
        "PlanningCycle", "FiscalPeriod", "FiscalCalendar", "CalendarDimension", "EthiopianHoliday",
        "Perspective", "StrategicTheme", "StrategicObjective", "ObjectiveLibrary",
        "KPI", "KPIFormulaVersion", "KPIMilestone", "KpiPeriodTarget",
        "StrategicPlanCloneLog", "StrategyMapVersion",
        // Cascading
        "ObjectiveCascadingLink", "CascadeSession", "CascadeAllocation", "TargetAllocationHistory",
        "CascadeApproval", "CascadeImpactAnalysis", "CascadeMap", "CascadeAllocationRule",
        "CascadeRun", "CascadeRunStep", "CascadeLineage", "KpiContribution",
        // Execution & Scoring
        "UnitScoreCompositionPolicy", "PerformanceActual", "ActualVerificationHistory",
        "OperationalTask", "EvidenceDocument", "ScorecardSnapshot", "SnapshotKpiLine",
        "UnitPerformanceSummary", "RatingScale", "AchievementBand", "ScoringPolicy",
        "ScoreMapping", "ScoreCalculationRun", "Scorecard", "ScorecardLine",
        "ScorecardComment", "WeightingRule", "ScoringBand",
        // People & Evaluation (row-scoped via EmployeeScopedEntities)
        "CompetencyFramework", "CompetencyItem", "CompetencyAssessment", "CompetencyKpiLink",
        "CalibrationSession", "CalibrationAdjustment", "ImprovementPlan", "ImprovementPlanAction",
        "CheckIn", "FeedbackEntry", "IndividualDevelopmentPlan", "DevelopmentGoal",
        "LearningAssignment", "CertificationRecord", "ProbationReview", "RecognitionAward",
        "SuccessionPlan", "EngagementSurvey", "SurveyQuestion", "Okr", "KeyResult", "OkrCheckIn",
        // Initiatives, Risks & Analytics
        "StrategicInitiative", "InitiativeMilestone", "InitiativeObjectiveLink", "InitiativeProgress",
        "ActionPlan", "ActionPlanItem", "StrategicRisk", "RiskKpiLink", "StrategicAssumption",
        "CauseEffectHypothesis", "MetricDefinition", "KpiTargetScenario", "KpiForecast",
        "PeerGroup", "PeerGroupMember", "Benchmark", "BudgetLine",
        // Workflow, Notifications & Reports
        "WorkflowInstance", "WorkflowActionLog", "WorkflowDefinition", "WorkflowStepDefinition",
        "WorkflowTransition", "ApprovalMatrix", "EscalationRule", "Delegation",
        "Notification", "NotificationPreference", "Announcement", "CollaborationComment",
        "FormTemplate", "FormSubmission", "ReportDefinition", "ReportExportJob",
        "ReportSubscription", "SavedView", "DashboardWidgetConfig",
        // Governance & Quality
        "DataQualityResult", "ValidationRule", "DataLoadBatch", "ValidationResult",
        "CompletenessGateResult", "WaiveRequest", "PeriodCloseRun", "FinalizationBatch",
        "Currency", "ExchangeRate", "Permission", "DataClassification", "Translation"
    };

    /// <summary>True when the entity may be read by a user holding <paramref name="roles"/> (deny-by-default).</summary>
    public static bool CanReadEntity(string entityType, IReadOnlyCollection<string> roles)
    {
        bool Has(string r) => roles.Contains(r, StringComparer.OrdinalIgnoreCase);
        if (Has("SystemAdmin")) return true;
        if (AdminOnlyEntities.Contains(entityType)) return false;
        if (AuditOnlyEntities.Contains(entityType)) return Has("Auditor") || Has("DirectorGeneral");
        if (CompensationEntities.Contains(entityType)) return Has("HrOfficer") || Has("PlanningDirector");
        if (PeopleSensitiveEntities.Contains(entityType)) return Has("HrOfficer") || Has("PlanningDirector") || Has("DirectorGeneral");
        if (IntegrationEntities.Contains(entityType)) return Has("HrOfficer");
        return StandardReadableEntities.Contains(entityType);
    }

    /// <summary>Entities whose rows are scoped to the caller's org subtree / own employee record.</summary>
    public static readonly IReadOnlySet<string> EmployeeScopedEntities = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        "CompetencyAssessment", "CheckIn", "FeedbackEntry", "ImprovementPlan", "ImprovementPlanAction",
        "ProbationReview", "RecognitionAward", "TalentReview", "AttritionPrediction", "CompensationReview",
        "IndividualDevelopmentPlan", "DevelopmentGoal", "LearningAssignment", "CertificationRecord", "OkrCheckIn",
        "EmployeeAssignment"
    };

    /// <summary>Entities with a SubjectId (UNIT/EMPLOYEE) scoping dimension.</summary>
    public static readonly IReadOnlySet<string> SubjectScopedEntities = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        "PerformanceActual", "ScorecardSnapshot", "SnapshotKpiLine",
        "KpiContribution", "KpiPeriodTarget", "CompletenessGateResult", "WaiveRequest"
    };

    /// <summary>Roles representing supervisory hierarchy tiers (unit-subtree scoped).</summary>
    public static bool IsSupervisoryRole(IReadOnlyCollection<string> roles)
        => roles.Any(r => r.Equals("DeputyDG", StringComparison.OrdinalIgnoreCase)
                       || r.Equals("BranchManager", StringComparison.OrdinalIgnoreCase)
                       || r.Equals("Director", StringComparison.OrdinalIgnoreCase)
                       || r.Equals("DepartmentHead", StringComparison.OrdinalIgnoreCase)
                       || r.Equals("TeamLeader", StringComparison.OrdinalIgnoreCase)
                       || r.Equals("Manager", StringComparison.OrdinalIgnoreCase));

    /// <summary>Roles that bypass org-subtree scoping for reads (still audited).</summary>
    public static bool IsScopeExempt(IReadOnlyCollection<string> roles)
        => roles.Contains("SystemAdmin", StringComparer.OrdinalIgnoreCase)
           || roles.Contains("Auditor", StringComparer.OrdinalIgnoreCase)
           || roles.Contains("DirectorGeneral", StringComparison.OrdinalIgnoreCase)
           || roles.Contains("PlanningDirector", StringComparison.OrdinalIgnoreCase)
           || roles.Contains("HrOfficer", StringComparer.OrdinalIgnoreCase);
}

