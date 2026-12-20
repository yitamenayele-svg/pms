namespace EPMS.Domain;

/// <summary>
/// Enterprise-suite gap-closure entities (v1.1 extension beyond Spec §14's 41 tables):
/// compensation, continuous feedback, engagement surveys, OKRs, talent/succession,
/// probation, recognition, form templates, governed AI drafts, attrition risk,
/// DSAR compliance and saved report definitions. All follow the §14 conventions:
/// Guid PKs (NewGuid), CreatedAtUtc audit stamps, RowVersion where mutable.
/// </summary>
public class CompensationBand
{
    public Guid BandId { get; set; } = Guid.NewGuid();
    public string GradeCode { get; set; } = string.Empty;
    public decimal MinSalary { get; set; }
    public decimal MidSalary { get; set; }
    public decimal MaxSalary { get; set; }
    public string Currency { get; set; } = "ETB";
    public bool IsActive { get; set; } = true;
    public byte[] RowVersion { get; set; } = Array.Empty<byte>();
}

public class CompensationReview
{
    public Guid CompensationId { get; set; } = Guid.NewGuid();
    public Guid EmployeeId { get; set; }
    public Guid PeriodId { get; set; }
    public Guid? SnapshotId { get; set; }
    public decimal FinalScore { get; set; }
    public int Rating { get; set; }
    public decimal MeritPct { get; set; }
    public decimal BonusPctOfSalary { get; set; }
    public decimal? CurrentSalary { get; set; }
    public decimal? RecommendedSalary { get; set; }
    public decimal BonusAmount { get; set; }
    public string Status { get; set; } = "CALCULATED";
    public string? CalculatedBy { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = Array.Empty<byte>();
}

public class FeedbackEntry
{
    public Guid FeedbackId { get; set; } = Guid.NewGuid();
    public Guid FromEmployeeId { get; set; }
    public Guid ToEmployeeId { get; set; }
    public string FeedbackType { get; set; } = "COACHING"; // PRAISE | COACHING | RECOGNITION
    public string Body { get; set; } = string.Empty;
    public bool IsAnonymous { get; set; }
    public Guid? PeriodId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
}

public class CheckIn
{
    public Guid CheckInId { get; set; } = Guid.NewGuid();
    public Guid EmployeeId { get; set; }
    public Guid ManagerEmployeeId { get; set; }
    public Guid? PeriodId { get; set; }
    public string Accomplishments { get; set; } = string.Empty;
    public string Blockers { get; set; } = string.Empty;
    public string PrioritiesNext { get; set; } = string.Empty;
    public int EnergyScore { get; set; } // 1..5 pulse
    public DateTimeOffset CreatedAtUtc { get; set; }
}

public class EngagementSurvey
{
    public Guid SurveyId { get; set; } = Guid.NewGuid();
    public string Title { get; set; } = string.Empty;
    public string? Description { get; set; }
    public bool IsAnonymous { get; set; } = true;
    public string Status { get; set; } = "DRAFT"; // DRAFT | OPEN | CLOSED
    public string? CreatedBy { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
}

public class SurveyQuestion
{
    public Guid QuestionId { get; set; } = Guid.NewGuid();
    public Guid SurveyId { get; set; }
    public string TextEn { get; set; } = string.Empty;
    public string? TextAm { get; set; }
    public string QuestionType { get; set; } = "RATING_1_5"; // RATING_1_5 | TEXT | NPS
    public int DisplayOrder { get; set; }
}

public class SurveyResponse
{
    public Guid ResponseId { get; set; } = Guid.NewGuid();
    public Guid SurveyId { get; set; }
    public Guid QuestionId { get; set; }
    public string? RespondentHash { get; set; } // SHA-256 of user id when anonymous; null otherwise
    public decimal? RatingValue { get; set; }
    public string? TextAnswer { get; set; }
    public DateTimeOffset SubmittedAtUtc { get; set; }
}

public class RecognitionAward
{
    public Guid AwardId { get; set; } = Guid.NewGuid();
    public Guid FromEmployeeId { get; set; }
    public Guid ToEmployeeId { get; set; }
    public string Reason { get; set; } = string.Empty;
    public int Points { get; set; } = 10;
    public DateTimeOffset CreatedAtUtc { get; set; }
}

public class Okr
{
    public Guid OkrId { get; set; } = Guid.NewGuid();
    public string Title { get; set; } = string.Empty;
    public Guid? OwnerEmployeeId { get; set; }
    public Guid? OwnerUnitId { get; set; }
    public Guid? ObjectiveId { get; set; }
    public string CycleLabel { get; set; } = string.Empty;
    public decimal ConfidencePct { get; set; } = 50;
    public string Status { get; set; } = "ACTIVE";
    public byte[] RowVersion { get; set; } = Array.Empty<byte>();
}

public class KeyResult
{
    public Guid KeyResultId { get; set; } = Guid.NewGuid();
    public Guid OkrId { get; set; }
    // v2.0 OKR↔BSC integration (Phase 2): optional linked KPI whose achievement drives KR progress.
    public Guid? LinkedKpiId { get; set; }
    public decimal WeightPct { get; set; } = 100m;
    public string Title { get; set; } = string.Empty;
    public decimal StartValue { get; set; }
    public decimal CurrentValue { get; set; }
    public decimal TargetValue { get; set; }
    public decimal ProgressPct { get; set; }
    public byte[] RowVersion { get; set; } = Array.Empty<byte>();
}

public class OkrCheckIn
{
    public Guid CheckInId { get; set; } = Guid.NewGuid();
    public Guid OkrId { get; set; }
    public decimal ConfidencePct { get; set; }
    public string? Note { get; set; }
    public string? CreatedBy { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
}

public class TalentReview
{
    public Guid TalentReviewId { get; set; } = Guid.NewGuid();
    public Guid EmployeeId { get; set; }
    public Guid PeriodId { get; set; }
    public decimal PerformanceScore { get; set; }
    public decimal PotentialScore { get; set; }
    public int NineBox { get; set; }
    public string NineBoxLabel { get; set; } = string.Empty;
    public string? RiskOfLoss { get; set; }
    public string? Notes { get; set; }
    public string? ReviewedBy { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
}

public class SuccessionPlan
{
    public Guid SuccessionId { get; set; } = Guid.NewGuid();
    public Guid? PositionId { get; set; }
    public Guid? UnitId { get; set; }
    public Guid IncumbentEmployeeId { get; set; }
    public Guid SuccessorEmployeeId { get; set; }
    public string Readiness { get; set; } = "EMERGING"; // READY_NOW | READY_1_2Y | EMERGING
    public string Criticality { get; set; } = "HIGH";
    public string? DevelopmentNotes { get; set; }
    public byte[] RowVersion { get; set; } = Array.Empty<byte>();
}

public class ProbationReview
{
    public Guid ProbationReviewId { get; set; } = Guid.NewGuid();
    public Guid EmployeeId { get; set; }
    public string ReviewStage { get; set; } = "DAY_90"; // DAY_90 | MONTH_6
    public DateTimeOffset DueDateUtc { get; set; }
    public decimal? Score { get; set; }
    public string Status { get; set; } = "OPEN"; // OPEN | COMPLETED
    public string? Outcome { get; set; } // PASS | EXTEND | FAIL
    public string? ManagerComment { get; set; }
    public byte[] RowVersion { get; set; } = Array.Empty<byte>();
}

public class FormTemplate
{
    public Guid FormTemplateId { get; set; } = Guid.NewGuid();
    public string Name { get; set; } = string.Empty;
    public string SubjectType { get; set; } = "EMPLOYEE"; // UNIT | EMPLOYEE
    public string DefinitionJson { get; set; } = "[]"; // [{name,label,type,required}]
    public int VersionNo { get; set; } = 1;
    public bool IsActive { get; set; } = true;
    public string? CreatedBy { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
}

public class AiDraft
{
    public Guid DraftId { get; set; } = Guid.NewGuid();
    public Guid? EmployeeId { get; set; }
    public Guid? PeriodId { get; set; }
    public string DraftType { get; set; } = "REVIEW_SUMMARY";
    public string GeneratedText { get; set; } = string.Empty;
    public string SourceContextJson { get; set; } = string.Empty;
    public string Status { get; set; } = "DRAFT"; // DRAFT only — humans must approve; NEVER writes scores (DEC-09)
    // v2.0 AI governance (Phase 3): provider/prompt version + human review outcome.
    public string? ModelProvider { get; set; }
    public string? PromptVersion { get; set; }
    public bool SourceContextRedacted { get; set; }
    public string? ApprovedBy { get; set; }
    public DateTimeOffset? ApprovedAtUtc { get; set; }
    public string? RejectedReason { get; set; }
    public string? CreatedBy { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
}

public class AttritionPrediction
{
    public Guid PredictionId { get; set; } = Guid.NewGuid();
    public Guid EmployeeId { get; set; }
    public int RiskScore { get; set; }
    public string RiskBand { get; set; } = "LOW";
    public string RiskFactorsJson { get; set; } = "[]";
    public DateTimeOffset PredictedAtUtc { get; set; }
}

public class DsarRequest
{
    public Guid DsarId { get; set; } = Guid.NewGuid();
    public Guid SubjectEmployeeId { get; set; }
    public string RequestType { get; set; } = "EXPORT"; // EXPORT | DELETE (anonymize)
    public string Status { get; set; } = "OPEN"; // OPEN | COMPLETED | REJECTED
    public string? RequestedBy { get; set; }
    public string? PayloadJson { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset? CompletedAtUtc { get; set; }
}

public class ReportDefinition
{
    public Guid ReportDefinitionId { get; set; } = Guid.NewGuid();
    public string Name { get; set; } = string.Empty;
    public string EntityName { get; set; } = string.Empty;
    public string ColumnsJson { get; set; } = "[]";
    public string? FiltersJson { get; set; }
    public string? OwnerUserId { get; set; }
    public bool IsShared { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
}
