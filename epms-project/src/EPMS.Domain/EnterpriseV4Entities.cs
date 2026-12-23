namespace EPMS.Domain;

/// <summary>
/// Enterprise Schema v4.0 Domain Entities:
/// Multi-entity Region/JobGrade/ReportingLine/OrgClosureNode, Multi-Currency &amp; FiscalCalendar,
/// StrategyMapVersion, ScoreCalculationRun/Scorecard/ScorecardLine/WeightingRule/ScoringBand,
/// CascadeMap/CascadeAllocationRule/CascadeRun/CascadeRunStep/CascadeLineage,
/// Data Quality (ValidationRule/DataLoadBatch/ValidationResult), InitiativeProgress,
/// Benchmarking (PeerGroup/PeerGroupMember/Benchmark), RBAC/RLS (UserOrgAccess/ApprovalRecord),
/// AlertRule, and Translation.
/// </summary>

public class Region
{
    public Guid RegionId { get; set; } = Guid.NewGuid();
    public string RegionCode { get; set; } = string.Empty;
    public string RegionName { get; set; } = string.Empty;
    public Guid? ParentRegionId { get; set; }
    public Guid? LegalEntityId { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime ValidFrom { get; set; } = DateTime.UtcNow.Date;
    public DateTime? ValidTo { get; set; }
    public DateTimeOffset? ArchivedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = Array.Empty<byte>();
}

public class JobGrade
{
    public Guid JobGradeId { get; set; } = Guid.NewGuid();
    public string JobGradeCode { get; set; } = string.Empty;
    public string JobGradeName { get; set; } = string.Empty;
    public int GradeLevel { get; set; }
    public bool IsActive { get; set; } = true;
    public byte[] RowVersion { get; set; } = Array.Empty<byte>();
}

public class EmployeeReportingLine
{
    public Guid ReportingLineId { get; set; } = Guid.NewGuid();
    public Guid EmployeeId { get; set; }
    public Guid ManagerEmployeeId { get; set; }
    public string RelationshipType { get; set; } = "Functional"; // Functional | Administrative | Project
    public decimal Weight { get; set; } = 100m;
    public DateTime ValidFrom { get; set; } = DateTime.UtcNow.Date;
    public DateTime? ValidTo { get; set; }
    public bool IsActive { get; set; } = true;
    public byte[] RowVersion { get; set; } = Array.Empty<byte>();
}

public class OrgClosureNode
{
    public Guid ClosureId { get; set; } = Guid.NewGuid();
    public Guid AncestorUnitId { get; set; }
    public Guid DescendantUnitId { get; set; }
    public int Depth { get; set; }
    public DateTimeOffset RebuiltAtUtc { get; set; } = DateTimeOffset.UtcNow;
}

public class Currency
{
    public Guid CurrencyId { get; set; } = Guid.NewGuid();
    public string CurrencyCode { get; set; } = string.Empty; // ISO 4217 e.g. ETB, USD, EUR
    public string CurrencyName { get; set; } = string.Empty;
    public string? Symbol { get; set; }
    public bool IsBaseCurrency { get; set; }
    public bool IsActive { get; set; } = true;
    public byte[] RowVersion { get; set; } = Array.Empty<byte>();
}

public class FiscalCalendar
{
    public Guid FiscalCalendarId { get; set; } = Guid.NewGuid();
    public Guid? LegalEntityId { get; set; }
    public string CalendarName { get; set; } = string.Empty;
    public string CalendarType { get; set; } = "GC"; // GC | EC
    public int FiscalYearStartMonth { get; set; } = 1;
    public bool IsDefault { get; set; } = true;
    public byte[] RowVersion { get; set; } = Array.Empty<byte>();
}

public class StrategyMapVersion
{
    public Guid StrategyMapVersionId { get; set; } = Guid.NewGuid();
    public Guid? CycleId { get; set; }
    public string VersionName { get; set; } = string.Empty;
    public int VersionNumber { get; set; } = 1;
    public Guid? LegalEntityId { get; set; }
    public string? LayoutJson { get; set; }
    public DateTime EffectiveFrom { get; set; } = DateTime.UtcNow.Date;
    public DateTime? EffectiveTo { get; set; }
    public string? CreatedBy { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public byte[] RowVersion { get; set; } = Array.Empty<byte>();
}

public class ScoreCalculationRun
{
    public Guid ScoreCalculationRunId { get; set; } = Guid.NewGuid();
    public string RunCode { get; set; } = string.Empty;
    public Guid CycleId { get; set; }
    public Guid PeriodId { get; set; }
    public Guid? OrgUnitId { get; set; }
    public Guid? LegalEntityId { get; set; }
    public int CalculationVersion { get; set; } = 1;
    public string Status { get; set; } = "Pending"; // Pending | Running | Completed | Failed | RolledBack
    public int LinesGenerated { get; set; }
    public DateTimeOffset? StartedAtUtc { get; set; }
    public DateTimeOffset? CompletedAtUtc { get; set; }
    public string? ErrorMessage { get; set; }
    public string? TriggeredBy { get; set; }
    public bool IsFinal { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public byte[] RowVersion { get; set; } = Array.Empty<byte>();
}

public class Scorecard
{
    public Guid ScorecardId { get; set; } = Guid.NewGuid();
    public Guid CycleId { get; set; }
    public Guid OrgUnitId { get; set; }
    public Guid PeriodId { get; set; }
    public string Status { get; set; } = "Draft"; // Draft | Submitted | Approved | Published | Rejected
    public string? PerspectiveWeightsJson { get; set; }
    public decimal? OverallScore { get; set; }
    public string? OverallRAG { get; set; }
    public Guid? LastCalculationRunId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public byte[] RowVersion { get; set; } = Array.Empty<byte>();
}

public class ScorecardLine
{
    public Guid ScorecardLineId { get; set; } = Guid.NewGuid();
    public Guid ScoreCalculationRunId { get; set; }
    public Guid? ScorecardId { get; set; }
    public Guid OrgUnitId { get; set; }
    public Guid? PerspectiveId { get; set; }
    public Guid? ObjectiveId { get; set; }
    public Guid? KpiId { get; set; }
    public string LineType { get; set; } = "KPI"; // KPI | Objective | Perspective | Scorecard
    public decimal? RawScore { get; set; }
    public decimal? WeightedScore { get; set; }
    public decimal? Weight { get; set; }
    public decimal? AchievementPct { get; set; }
    public string? RAGStatus { get; set; }
    public DateTimeOffset CalculatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
}

public class ScorecardComment
{
    public Guid CommentId { get; set; } = Guid.NewGuid();
    public Guid ScorecardId { get; set; }
    public Guid? PerspectiveId { get; set; }
    public Guid PeriodId { get; set; }
    public string CommentText { get; set; } = string.Empty;
    public Guid? AuthorEmployeeId { get; set; }
    public string? AuthorUserId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public byte[] RowVersion { get; set; } = Array.Empty<byte>();
}

public class WeightingRule
{
    public Guid WeightingRuleId { get; set; } = Guid.NewGuid();
    public string ScopeType { get; set; } = "KPI"; // Perspective | Objective | KPI
    public Guid ScopeId { get; set; }
    public Guid? OrgUnitId { get; set; }
    public Guid? PeriodId { get; set; }
    public decimal Weight { get; set; }
    public DateTime ValidFrom { get; set; } = DateTime.UtcNow.Date;
    public DateTime? ValidTo { get; set; }
    public byte[] RowVersion { get; set; } = Array.Empty<byte>();
}

public class ScoringBand
{
    public Guid ScoringBandId { get; set; } = Guid.NewGuid();
    public Guid? KpiId { get; set; }
    public string BandName { get; set; } = string.Empty;
    public decimal MinValue { get; set; }
    public decimal MaxValue { get; set; }
    public decimal Score { get; set; }
    public string ColorCode { get; set; } = "#2563EB";
    public string RagCode { get; set; } = "Amber"; // Green | Amber | Red
    public byte[] RowVersion { get; set; } = Array.Empty<byte>();
}

public class CascadeMap
{
    public Guid CascadeMapId { get; set; } = Guid.NewGuid();
    public Guid SourceKpiId { get; set; }
    public Guid TargetKpiId { get; set; }
    public string CascadeType { get; set; } = "Allocate"; // Copy | Allocate | Formula
    public string? AllocationMethod { get; set; }
    public string? FormulaExpression { get; set; }
    public bool PreserveManualAdjustments { get; set; } = true;
    public DateTime ValidFrom { get; set; } = DateTime.UtcNow.Date;
    public DateTime? ValidTo { get; set; }
    public bool IsActive { get; set; } = true;
    public byte[] RowVersion { get; set; } = Array.Empty<byte>();
}

public class CascadeAllocationRule
{
    public Guid AllocationRuleId { get; set; } = Guid.NewGuid();
    public Guid CascadeMapId { get; set; }
    public Guid OrgUnitId { get; set; }
    public decimal FactorValue { get; set; }
    public Guid? PeriodId { get; set; }
    public bool IsActive { get; set; } = true;
    public byte[] RowVersion { get; set; } = Array.Empty<byte>();
}

public class CascadeRun
{
    public Guid CascadeRunId { get; set; } = Guid.NewGuid();
    public string RunCode { get; set; } = string.Empty;
    public Guid CycleId { get; set; }
    public Guid PeriodId { get; set; }
    public string Status { get; set; } = "Pending"; // Pending | Running | Completed | Failed | Partial
    public int StepsSucceeded { get; set; }
    public int StepsSkipped { get; set; }
    public DateTimeOffset? StartedAtUtc { get; set; }
    public DateTimeOffset? CompletedAtUtc { get; set; }
    public string? ErrorMessage { get; set; }
    public string? TriggeredBy { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public byte[] RowVersion { get; set; } = Array.Empty<byte>();
}

public class CascadeRunStep
{
    public Guid CascadeRunStepId { get; set; } = Guid.NewGuid();
    public Guid CascadeRunId { get; set; }
    public Guid CascadeMapId { get; set; }
    public int StepOrder { get; set; }
    public string Status { get; set; } = "Pending"; // Pending | Completed | Skipped | Failed
    public string? ErrorMessage { get; set; }
    public DateTimeOffset? ProcessedAtUtc { get; set; }
}

public class CascadeLineage
{
    public Guid CascadeLineageId { get; set; } = Guid.NewGuid();
    public Guid? CascadeRunId { get; set; }
    public Guid ParentKpiId { get; set; }
    public Guid ChildKpiId { get; set; }
    public Guid OrgUnitId { get; set; }
    public Guid PeriodId { get; set; }
    public decimal ComputedValue { get; set; }
    public string? CascadeType { get; set; }
    public DateTimeOffset ComputedAtUtc { get; set; } = DateTimeOffset.UtcNow;
}

public class ValidationRule
{
    public Guid ValidationRuleId { get; set; } = Guid.NewGuid();
    public string RuleCode { get; set; } = string.Empty;
    public Guid? KpiId { get; set; }
    public string RuleType { get; set; } = "Range"; // Range | NonNegative | RequiredTarget | OutlierZScore
    public string Expression { get; set; } = string.Empty;
    public string Severity { get; set; } = "Error"; // Info | Warning | Error
    public bool IsActive { get; set; } = true;
    public byte[] RowVersion { get; set; } = Array.Empty<byte>();
}

public class DataLoadBatch
{
    public Guid DataLoadBatchId { get; set; } = Guid.NewGuid();
    public string BatchCode { get; set; } = string.Empty;
    public string SourceSystem { get; set; } = "MANUAL";
    public Guid? PeriodId { get; set; }
    public DateTimeOffset LoadedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public string? LoadedBy { get; set; }
    public int RowCount { get; set; }
    public int ErrorCount { get; set; }
    public string Status { get; set; } = "Pending"; // Pending | Validated | HasErrors | Completed
    public byte[] RowVersion { get; set; } = Array.Empty<byte>();
}

public class ValidationResult
{
    public Guid ValidationResultId { get; set; } = Guid.NewGuid();
    public Guid ValidationRuleId { get; set; }
    public Guid? DataLoadBatchId { get; set; }
    public Guid? ActualId { get; set; }
    public Guid? KpiId { get; set; }
    public string Severity { get; set; } = "Error";
    public string ErrorDescription { get; set; } = string.Empty;
    public string ResolutionStatus { get; set; } = "Open"; // Open | Resolved | Ignored
    public string? ResolutionNote { get; set; }
    public DateTimeOffset? ResolvedAtUtc { get; set; }
    public string? ResolvedBy { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public byte[] RowVersion { get; set; } = Array.Empty<byte>();
}

public class InitiativeProgress
{
    public Guid InitiativeProgressId { get; set; } = Guid.NewGuid();
    public Guid InitiativeId { get; set; }
    public Guid PeriodId { get; set; }
    public decimal ProgressPct { get; set; }
    public string? Comments { get; set; }
    public string? ReportedBy { get; set; }
    public DateTimeOffset ReportedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public byte[] RowVersion { get; set; } = Array.Empty<byte>();
}

public class PeerGroup
{
    public Guid PeerGroupId { get; set; } = Guid.NewGuid();
    public string PeerGroupCode { get; set; } = string.Empty;
    public string PeerGroupName { get; set; } = string.Empty;
    public string? Description { get; set; }
    public bool IsActive { get; set; } = true;
    public byte[] RowVersion { get; set; } = Array.Empty<byte>();
}

public class PeerGroupMember
{
    public Guid PeerGroupMemberId { get; set; } = Guid.NewGuid();
    public Guid PeerGroupId { get; set; }
    public Guid OrgUnitId { get; set; }
    public DateTimeOffset JoinedAtUtc { get; set; } = DateTimeOffset.UtcNow;
}

public class Benchmark
{
    public Guid BenchmarkId { get; set; } = Guid.NewGuid();
    public Guid KpiId { get; set; }
    public Guid? PeerGroupId { get; set; }
    public Guid PeriodId { get; set; }
    public decimal BenchmarkValue { get; set; }
    public string? Source { get; set; } // Internal | Industry | External
    public decimal? Percentile { get; set; }
    public string? ComparisonType { get; set; } // Absolute | Percentile | Trend
    public byte[] RowVersion { get; set; } = Array.Empty<byte>();
}

public class UserOrgAccess
{
    public Guid UserOrgAccessId { get; set; } = Guid.NewGuid();
    public string UserId { get; set; } = string.Empty;
    public Guid OrgUnitId { get; set; }
    public string AccessLevel { get; set; } = "Read"; // Read | Write | Approve | Admin
    public string? GrantedBy { get; set; }
    public DateTimeOffset GrantedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public byte[] RowVersion { get; set; } = Array.Empty<byte>();
}

public class ApprovalRecord
{
    public Guid ApprovalId { get; set; } = Guid.NewGuid();
    public Guid WorkflowInstanceId { get; set; }
    public string ApproverUserId { get; set; } = string.Empty;
    public string Decision { get; set; } = "Approved"; // Approved | Rejected
    public string? Comment { get; set; }
    public DateTimeOffset DecidedAtUtc { get; set; } = DateTimeOffset.UtcNow;
}

public class AlertRule
{
    public Guid AlertRuleId { get; set; } = Guid.NewGuid();
    public string RuleName { get; set; } = string.Empty;
    public string EntityType { get; set; } = "KPI"; // KPI | Scorecard | Initiative
    public string ConditionExpression { get; set; } = string.Empty;
    public string Severity { get; set; } = "Warning"; // Info | Warning | Critical
    public bool IsActive { get; set; } = true;
    public decimal? WatchFloorPct { get; set; }
    public decimal? CriticalFloorPct { get; set; }
    public decimal? MaxRegressionDropPts { get; set; }
    public DateTimeOffset? LastEvaluatedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = Array.Empty<byte>();
}

public class Translation
{
    public Guid TranslationId { get; set; } = Guid.NewGuid();
    public string EntityType { get; set; } = string.Empty;
    public Guid EntityId { get; set; }
    public string LanguageCode { get; set; } = "am"; // en | am
    public string FieldName { get; set; } = string.Empty;
    public string TranslatedText { get; set; } = string.Empty;
    public byte[] RowVersion { get; set; } = Array.Empty<byte>();
}
