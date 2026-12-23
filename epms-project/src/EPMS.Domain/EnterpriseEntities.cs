namespace EPMS.Domain;

/// <summary>
/// Enterprise Phase 1–3 extension entities (v2.0): strategic themes/initiatives/action plans,
/// risks & assumptions, governed metric definitions, target scenarios & forecasts, data-quality
/// results, report export jobs & subscriptions, collaboration, workflow definitions, form
/// submissions, development plans/learning/certifications, surveys invitations, compensation
/// cycles & pay equity, notification preferences, saved views/dashboard widgets, legal entities,
/// cost centres and exchange rates. All follow the §14 conventions (Guid PK, audit stamps,
/// RowVersion where mutable). FKs are plain Guid columns (enforced in database/schema.sql).
/// </summary>

// ---------- Strategy execution portfolio ----------

public class StrategicTheme
{
    public Guid ThemeId { get; set; } = Guid.NewGuid();
    public Guid CycleId { get; set; }
    public string ThemeCode { get; set; } = string.Empty;
    public string NameEn { get; set; } = string.Empty;
    public string? NameAm { get; set; }
    public string? Description { get; set; }
    public Guid OwnerEmployeeId { get; set; }
    public int DisplayOrder { get; set; }
    public string Status { get; set; } = "ACTIVE";
    public DateTimeOffset CreatedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = Array.Empty<byte>();
}

public class StrategicInitiative
{
    public Guid InitiativeId { get; set; } = Guid.NewGuid();
    public Guid? ThemeId { get; set; }
    public Guid? CycleId { get; set; }
    public string InitiativeCode { get; set; } = string.Empty;
    public string NameEn { get; set; } = string.Empty;
    public string? NameAm { get; set; }
    public string? Description { get; set; }
    public Guid OwnerUnitId { get; set; }
    public Guid SponsorEmployeeId { get; set; }
    public Guid OwnerEmployeeId { get; set; }
    public string Status { get; set; } = "DRAFT"; // DRAFT|APPROVED|ACTIVE|ON_HOLD|COMPLETED|CANCELLED
    public string Priority { get; set; } = "NORMAL"; // CRITICAL|HIGH|NORMAL|LOW
    public string HealthStatus { get; set; } = "ON_TRACK"; // ON_TRACK|AT_RISK|OFF_TRACK
    public DateTimeOffset? StartDateUtc { get; set; }
    public DateTimeOffset? EndDateUtc { get; set; }
    public decimal BudgetAmount { get; set; }
    public decimal ActualCostAmount { get; set; }
    public decimal? ExpectedBenefitAmount { get; set; }
    public decimal BenefitRealizedAmount { get; set; }
    public string? RiskLevel { get; set; } // LOW|MEDIUM|HIGH|CRITICAL
    public decimal ProgressPct { get; set; }
    public string? CurrencyCode { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public string? CreatedBy { get; set; }
    public byte[] RowVersion { get; set; } = Array.Empty<byte>();
}

public class InitiativeMilestone
{
    public Guid MilestoneId { get; set; } = Guid.NewGuid();
    public Guid InitiativeId { get; set; }
    public string TitleEn { get; set; } = string.Empty;
    public string? TitleAm { get; set; }
    public DateTimeOffset DueDateUtc { get; set; }
    public decimal CompletionPct { get; set; }
    public string Status { get; set; } = "OPEN"; // OPEN|IN_PROGRESS|COMPLETED|BLOCKED|CANCELLED
    public DateTimeOffset? CompletedAtUtc { get; set; }
    public Guid? EvidenceDocumentId { get; set; }
    public string? Note { get; set; }
    public byte[] RowVersion { get; set; } = Array.Empty<byte>();
}

public class InitiativeObjectiveLink
{
    public Guid LinkId { get; set; } = Guid.NewGuid();
    public Guid InitiativeId { get; set; }
    public Guid ObjectiveId { get; set; }
    public Guid? KpiId { get; set; }
    public decimal ContributionPct { get; set; }
    public string LinkType { get; set; } = "SUPPORTS"; // SUPPORTS|DRIVES|MEASURES
    public DateTimeOffset CreatedAtUtc { get; set; }
}

public class ActionPlan
{
    public Guid ActionPlanId { get; set; } = Guid.NewGuid();
    public Guid? InitiativeId { get; set; }
    public Guid? ObjectiveId { get; set; }
    public Guid? KpiId { get; set; }
    public string TitleEn { get; set; } = string.Empty;
    public string? Description { get; set; }
    public Guid OwnerEmployeeId { get; set; }
    public Guid? UnitId { get; set; }
    public DateTimeOffset? StartDateUtc { get; set; }
    public DateTimeOffset? EndDateUtc { get; set; }
    public decimal BudgetAmount { get; set; }
    public decimal ActualCostAmount { get; set; }
    public string Status { get; set; } = "ACTIVE"; // DRAFT|ACTIVE|COMPLETED|CANCELLED
    public decimal ProgressPct { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = Array.Empty<byte>();
}

public class ActionPlanItem
{
    public Guid ItemId { get; set; } = Guid.NewGuid();
    public Guid ActionPlanId { get; set; }
    public string TitleEn { get; set; } = string.Empty;
    public Guid? AssignedToEmployeeId { get; set; }
    public DateTimeOffset? DueDateUtc { get; set; }
    public decimal CompletionPct { get; set; }
    public string Status { get; set; } = "OPEN"; // OPEN|IN_PROGRESS|COMPLETED|BLOCKED
    public DateTimeOffset? CompletedAtUtc { get; set; }
    public string? Note { get; set; }
    public byte[] RowVersion { get; set; } = Array.Empty<byte>();
}

public class StrategicRisk
{
    public Guid RiskId { get; set; } = Guid.NewGuid();
    public Guid? CycleId { get; set; }
    public Guid? ThemeId { get; set; }
    public Guid? InitiativeId { get; set; }
    public Guid? ObjectiveId { get; set; }
    public Guid? OwnerUnitId { get; set; }
    public string RiskCode { get; set; } = string.Empty;
    public string Category { get; set; } = string.Empty; // STRATEGIC|OPERATIONAL|FINANCIAL|COMPLIANCE|PEOPLE|TECHNOLOGY
    public string DescriptionEn { get; set; } = string.Empty;
    public int Likelihood { get; set; } = 3; // 1..5
    public int Impact { get; set; } = 3; // 1..5
    public int ExposureScore { get; set; } // Likelihood*Impact, maintained on save
    public string? MitigationPlan { get; set; }
    public Guid? OwnerEmployeeId { get; set; }
    public string Status { get; set; } = "OPEN"; // OPEN|MITIGATING|REALIZED|CLOSED
    public DateTimeOffset? ReviewDateUtc { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = Array.Empty<byte>();
}

public class RiskKpiLink
{
    public Guid LinkId { get; set; } = Guid.NewGuid();
    public Guid RiskId { get; set; }
    public Guid KpiId { get; set; }
    public string ImpactSeverity { get; set; } = "MODERATE"; // LOW|MODERATE|HIGH|CRITICAL
    public string? MitigationNote { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
}

public class StrategicPlanCloneLog
{
    public Guid CloneId { get; set; } = Guid.NewGuid();
    public Guid SourceCycleId { get; set; }
    public Guid TargetCycleId { get; set; }
    public string CloneMode { get; set; } = "SELECTIVE"; // FULL|SELECTIVE|SUBORDINATE_CHILD
    public int ClonedPerspectivesCount { get; set; }
    public int ClonedObjectivesCount { get; set; }
    public int ClonedKpisCount { get; set; }
    public bool PreserveWeights { get; set; } = true;
    public decimal TargetAdjustmentPct { get; set; }
    public string? SelectionSummaryJson { get; set; }
    public string ActorUserId { get; set; } = string.Empty;
    public DateTimeOffset CreatedAtUtc { get; set; }
}

public class StrategicAssumption
{
    public Guid AssumptionId { get; set; } = Guid.NewGuid();
    public Guid? ThemeId { get; set; }
    public Guid? ObjectiveId { get; set; }
    public string StatementEn { get; set; } = string.Empty;
    public string? Basis { get; set; }
    public string ValidationStatus { get; set; } = "UNTESTED"; // UNTESTED|VALIDATED|INVALIDATED|MONITORING
    public Guid? OwnerEmployeeId { get; set; }
    public DateTimeOffset? ReviewDateUtc { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = Array.Empty<byte>();
}

public class CauseEffectHypothesis
{
    public Guid HypothesisId { get; set; } = Guid.NewGuid();
    public Guid ParentObjectiveId { get; set; }
    public Guid ChildObjectiveId { get; set; }
    public string StatementEn { get; set; } = string.Empty;
    public string? AssumptionText { get; set; }
    public decimal ConfidencePct { get; set; } = 50m;
    public string EvidenceStatus { get; set; } = "UNTESTED"; // UNTESTED|SUPPORTED|CONTRADICTED|INCONCLUSIVE
    public DateTimeOffset? ReviewDateUtc { get; set; }
    public Guid? CreatedByEmployeeId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = Array.Empty<byte>();
}

// ---------- Governed metrics ----------

public class MetricDefinition
{
    public Guid MetricDefinitionId { get; set; } = Guid.NewGuid();
    public Guid KpiId { get; set; }
    public string BusinessDefinitionEn { get; set; } = string.Empty;
    public string? BusinessDefinitionAm { get; set; }
    public Guid? OwnerEmployeeId { get; set; }
    public Guid? StewardEmployeeId { get; set; }
    public string? SourceSystem { get; set; }
    public string? SourceField { get; set; }
    public string RefreshCadence { get; set; } = "MONTHLY"; // DAILY|WEEKLY|MONTHLY|QUARTERLY|ON_DEMAND
    public int RefreshSlaHours { get; set; } = 24;
    public string Classification { get; set; } = "OUTCOME"; // LEADING|LAGNING|OUTCOME|DRIVER
    public string? QualityRulesJson { get; set; }
    public string? LineageJson { get; set; }
    public string? UnitConversionJson { get; set; }
    public bool IsCertified { get; set; }
    public string? CertifiedBy { get; set; }
    public DateTimeOffset? CertifiedAtUtc { get; set; }
    public DateTimeOffset? ReviewDateUtc { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = Array.Empty<byte>();
}

public class KpiTargetScenario
{
    public Guid ScenarioId { get; set; } = Guid.NewGuid();
    public Guid KpiId { get; set; }
    public Guid? PeriodId { get; set; }
    public string ScenarioType { get; set; } = "COMMIT"; // COMMIT|STRETCH|FORECAST_BASE|FORECAST_ROLLING|ACTUAL_BASELINE
    public decimal TargetValue { get; set; }
    public decimal? ConfidencePct { get; set; }
    public string? Assumption { get; set; }
    public bool IsApproved { get; set; }
    public string? ApprovedBy { get; set; }
    public DateTimeOffset? ApprovedAtUtc { get; set; }
    public string CreatedBy { get; set; } = string.Empty;
    public DateTimeOffset CreatedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = Array.Empty<byte>();
}

public class KpiForecast
{
    public Guid ForecastId { get; set; } = Guid.NewGuid();
    public Guid KpiId { get; set; }
    public Guid PeriodId { get; set; }
    public decimal ForecastValue { get; set; }
    public decimal? ConfidencePct { get; set; }
    public string Method { get; set; } = "LINEAR_TREND"; // LINEAR_TREND|NAIVE_LAST|MOVING_AVERAGE
    public decimal? BacktestErrorPct { get; set; }
    public string? DetailJson { get; set; }
    public string CreatedBy { get; set; } = "system";
    public DateTimeOffset GeneratedAtUtc { get; set; }
}

public class DataQualityResult
{
    public Guid ResultId { get; set; } = Guid.NewGuid();
    public Guid? KpiId { get; set; }
    public string RuleName { get; set; } = string.Empty;
    public string Status { get; set; } = "PASS"; // PASS|FAIL|WARN
    public string? Detail { get; set; }
    public Guid? ActualId { get; set; }
    public DateTimeOffset CheckedAtUtc { get; set; }
}

// ---------- Reporting pipeline ----------

public class ReportExportJob
{
    public Guid ExportId { get; set; } = Guid.NewGuid();
    public string ReportCode { get; set; } = string.Empty;
    public string Format { get; set; } = "PDF"; // PDF|CSV|XLSX|HTML
    public string? ParametersJson { get; set; }
    public string Status { get; set; } = "QUEUED"; // QUEUED|RUNNING|COMPLETED|FAILED
    public string? ArtifactBlobUri { get; set; }
    public string? ContentType { get; set; }
    public long ArtifactSizeBytes { get; set; }
    public string? Error { get; set; }
    public string RequestedBy { get; set; } = string.Empty;
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset? CompletedAtUtc { get; set; }
    public DateTimeOffset? ExpiresAtUtc { get; set; }
}

public class ReportSubscription
{
    public Guid SubscriptionId { get; set; } = Guid.NewGuid();
    public string ReportCode { get; set; } = string.Empty;
    public string Format { get; set; } = "PDF";
    public string? ParametersJson { get; set; }
    public string ScheduleCron { get; set; } = "0 0 8 * * ?"; // Quartz cron
    public string RecipientsJson { get; set; } = "[]"; // [{userId,email,phone}]
    public bool IsActive { get; set; } = true;
    public Guid? LastExportId { get; set; }
    public DateTimeOffset? LastRunAtUtc { get; set; }
    public DateTimeOffset? NextRunAtUtc { get; set; }
    public string OwnerUserId { get; set; } = string.Empty;
    public DateTimeOffset CreatedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = Array.Empty<byte>();
}

// ---------- Collaboration / workflow / forms ----------

public class CollaborationComment
{
    public Guid CommentId { get; set; } = Guid.NewGuid();
    public string EntityType { get; set; } = string.Empty;
    public Guid EntityId { get; set; }
    public Guid? ParentCommentId { get; set; }
    public string AuthorUserId { get; set; } = string.Empty;
    public string Body { get; set; } = string.Empty;
    public string? MentionUserIdsJson { get; set; }
    public bool IsResolved { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = Array.Empty<byte>();
}

public class WorkflowDefinition
{
    public Guid DefinitionId { get; set; } = Guid.NewGuid();
    public string Code { get; set; } = string.Empty;
    public string NameEn { get; set; } = string.Empty;
    public int VersionNo { get; set; } = 1;
    public bool IsActive { get; set; } = true;
    /// <summary>Ordered steps JSON: [{code,label,roles:[],quorum,slaHours,escalateToRole}].</summary>
    public string DefinitionJson { get; set; } = "[]";
    public DateTimeOffset? EffectiveFromUtc { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public string? CreatedBy { get; set; }
    public byte[] RowVersion { get; set; } = Array.Empty<byte>();
}

public class FormSubmission
{
    public Guid SubmissionId { get; set; } = Guid.NewGuid();
    public Guid FormTemplateId { get; set; }
    public string EntityType { get; set; } = string.Empty;
    public Guid EntityId { get; set; }
    public string SubmittedByUserId { get; set; } = string.Empty;
    public string ValuesJson { get; set; } = "{}";
    public string Status { get; set; } = "SUBMITTED"; // DRAFT|SUBMITTED|VALIDATED|REJECTED
    public string? ValidationErrorsJson { get; set; }
    public DateTimeOffset SubmittedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = Array.Empty<byte>();
}

// ---------- People development ----------

public class IndividualDevelopmentPlan
{
    public Guid PlanId { get; set; } = Guid.NewGuid();
    public Guid EmployeeId { get; set; }
    public Guid? PeriodId { get; set; }
    public string TitleEn { get; set; } = string.Empty;
    public string Status { get; set; } = "ACTIVE"; // DRAFT|ACTIVE|COMPLETED|CANCELLED
    public decimal ProgressPct { get; set; }
    public Guid? ManagerEmployeeId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = Array.Empty<byte>();
}

public class DevelopmentGoal
{
    public Guid GoalId { get; set; } = Guid.NewGuid();
    public Guid PlanId { get; set; }
    public string TitleEn { get; set; } = string.Empty;
    public Guid? CompetencyItemId { get; set; }
    public string GoalType { get; set; } = "SKILL"; // SKILL|CERTIFICATION|EXPERIENCE|MENTORING|EDUCATION
    public decimal TargetValue { get; set; }
    public decimal CurrentValue { get; set; }
    public decimal ProgressPct { get; set; }
    public DateTimeOffset? DueDateUtc { get; set; }
    public string Status { get; set; } = "OPEN";
    public byte[] RowVersion { get; set; } = Array.Empty<byte>();
}

public class LearningAssignment
{
    public Guid AssignmentId { get; set; } = Guid.NewGuid();
    public Guid EmployeeId { get; set; }
    public Guid? DevelopmentGoalId { get; set; }
    public string TitleEn { get; set; } = string.Empty;
    public string Provider { get; set; } = "INTERNAL"; // INTERNAL|LMS|EXTERNAL
    public string? ExternalCourseId { get; set; }
    public DateTimeOffset? DueDateUtc { get; set; }
    public DateTimeOffset? CompletedAtUtc { get; set; }
    public decimal CompletionPct { get; set; }
    public decimal? ScorePct { get; set; }
    public string Status { get; set; } = "ASSIGNED"; // ASSIGNED|IN_PROGRESS|COMPLETED|OVERDUE
    public byte[] RowVersion { get; set; } = Array.Empty<byte>();
}

public class CertificationRecord
{
    public Guid CertificationId { get; set; } = Guid.NewGuid();
    public Guid EmployeeId { get; set; }
    public string NameEn { get; set; } = string.Empty;
    public string Issuer { get; set; } = string.Empty;
    public DateTimeOffset IssuedAtUtc { get; set; }
    public DateTimeOffset? ExpiresAtUtc { get; set; }
    public string? CredentialRef { get; set; }
    public string Status { get; set; } = "ACTIVE"; // ACTIVE|EXPIRED|REVOKED|PENDING_RENEWAL
    public byte[] RowVersion { get; set; } = Array.Empty<byte>();
}

public class SurveyInvitation
{
    public Guid InvitationId { get; set; } = Guid.NewGuid();
    public Guid SurveyId { get; set; }
    public Guid EmployeeId { get; set; }
    public string ResponseTokenHash { get; set; } = string.Empty;
    public DateTimeOffset SentAtUtc { get; set; }
    public int ReminderCount { get; set; }
    public DateTimeOffset? RespondedAtUtc { get; set; }
    public string Status { get; set; } = "SENT"; // SENT|REMINDED|RESPONDED|EXPIRED
    public byte[] RowVersion { get; set; } = Array.Empty<byte>();
}

public class CompensationCycle
{
    public Guid CycleId { get; set; } = Guid.NewGuid();
    public Guid PeriodId { get; set; }
    public string NameEn { get; set; } = string.Empty;
    public decimal BudgetAmount { get; set; }
    public string CurrencyCode { get; set; } = "ETB";
    public string Status { get; set; } = "DRAFT"; // DRAFT|OPEN|APPROVED|PAID|CLOSED
    public string? ApprovedBy { get; set; }
    public DateTimeOffset? ApprovedAtUtc { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = Array.Empty<byte>();
}

public class PayEquityFinding
{
    public Guid FindingId { get; set; } = Guid.NewGuid();
    public Guid EmployeeId { get; set; }
    public string GradeCode { get; set; } = string.Empty;
    public decimal Salary { get; set; }
    public decimal GradeMedianSalary { get; set; }
    public decimal GapPct { get; set; }
    public string RiskBand { get; set; } = "WITHIN"; // WITHIN|REVIEW|HIGH
    public DateTimeOffset AnalyzedAtUtc { get; set; }
}

// ---------- Preferences / personalization / org finance ----------

public class NotificationPreference
{
    public Guid PreferenceId { get; set; } = Guid.NewGuid();
    public string UserId { get; set; } = string.Empty;
    public string Category { get; set; } = "ALL";
    public bool InAppEnabled { get; set; } = true;
    public bool EmailEnabled { get; set; } = true;
    public bool SmsEnabled { get; set; } = false;
    public byte[] RowVersion { get; set; } = Array.Empty<byte>();
}

public class SavedView
{
    public Guid ViewId { get; set; } = Guid.NewGuid();
    public string UserId { get; set; } = string.Empty;
    public string PageKey { get; set; } = string.Empty;
    public string NameEn { get; set; } = string.Empty;
    public string StateJson { get; set; } = "{}";
    public bool IsDefault { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = Array.Empty<byte>();
}

public class DashboardWidgetConfig
{
    public Guid ConfigId { get; set; } = Guid.NewGuid();
    public string UserId { get; set; } = string.Empty;
    public string WidgetCode { get; set; } = string.Empty;
    public string? SettingsJson { get; set; }
    public int DisplayOrder { get; set; }
    public bool IsVisible { get; set; } = true;
    public byte[] RowVersion { get; set; } = Array.Empty<byte>();
}

public class LegalEntity
{
    public Guid LegalEntityId { get; set; } = Guid.NewGuid();
    public string EntityCode { get; set; } = string.Empty;
    public string NameEn { get; set; } = string.Empty;
    public string? CountryCode { get; set; }
    public string BaseCurrencyCode { get; set; } = "ETB";
    public Guid? ParentLegalEntityId { get; set; }
    public string EntityType { get; set; } = "Subsidiary"; // Holding|Subsidiary|Branch|Division|JV
    public string? RegistrationNo { get; set; }
    public string? TaxId { get; set; }
    public Guid? ReportingCurrencyId { get; set; }
    public string? ReportingCurrencyCode { get; set; }
    public byte? FiscalYearStartMonth { get; set; }
    public string? CalendarType { get; set; } // GC|ET
    public Guid? HeadquartersUnitId { get; set; }
    public Guid? ChiefExecutiveEmployeeId { get; set; }
    public string? Description { get; set; }
    public string? DefaultTimeZoneId { get; set; }
    public DateTime? ValidFrom { get; set; }
    public DateTime? ValidTo { get; set; }
    public DateTimeOffset? ArchivedAtUtc { get; set; }
    public bool IsActive { get; set; } = true;
    public byte[] RowVersion { get; set; } = Array.Empty<byte>();
}

public class CostCenter
{
    public Guid CostCenterId { get; set; } = Guid.NewGuid();
    public string CostCenterCode { get; set; } = string.Empty;
    public string NameEn { get; set; } = string.Empty;
    public Guid? UnitId { get; set; }
    public Guid? LegalEntityId { get; set; }
    public Guid? BranchId { get; set; }
    public Guid? ParentCostCenterId { get; set; }
    public DateTime? ValidFrom { get; set; }
    public DateTime? ValidTo { get; set; }
    public DateTimeOffset? ArchivedAtUtc { get; set; }
    public bool IsActive { get; set; } = true;
    public byte[] RowVersion { get; set; } = Array.Empty<byte>();
}

public class ExchangeRate
{
    public Guid RateId { get; set; } = Guid.NewGuid();
    public string FromCurrency { get; set; } = string.Empty;
    public string ToCurrency { get; set; } = string.Empty;
    public Guid? FromCurrencyId { get; set; }
    public Guid? ToCurrencyId { get; set; }
    public DateTime RateDate { get; set; }
    public DateTime? EffectiveTo { get; set; }
    public decimal Rate { get; set; }
    public string? Source { get; set; }
}

public class JobRunLog
{
    public Guid RunId { get; set; } = Guid.NewGuid();
    public string JobCode { get; set; } = string.Empty;
    public Guid? BatchId { get; set; }
    public string Status { get; set; } = "RUNNING"; // RUNNING|COMPLETED|FAILED
    public string? Detail { get; set; }
    public DateTimeOffset StartedAtUtc { get; set; }
    public DateTimeOffset? CompletedAtUtc { get; set; }
}
