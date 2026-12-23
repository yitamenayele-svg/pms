namespace EPMS.Domain;

/// <summary>Canonical string codes persisted in VARCHAR status/type columns (Spec §10, §14). Kept as constants
/// so generated entities stay plain POCOs matching the §14 schema exactly.</summary>
public static class ScoringCodes
{
    // KPI types
    public const string HigherIsBetter = "HIGHER_IS_BETTER";
    public const string LowerIsBetter = "LOWER_IS_BETTER";
    public const string ExactTarget = "EXACT_TARGET";
    public const string MilestoneBased = "MILESTONE_BASED";
    public const string BinaryCompletion = "BINARY_COMPLETION";
    public const string QualitativeRubric = "QUALITATIVE_RUBRIC";

    // Accumulation methods
    public const string CumulativeSum = "CUMULATIVE_SUM";
    public const string PointInTime = "POINT_IN_TIME";
    public const string WeightedAverage = "WEIGHTED_AVERAGE";
    public const string PeriodRate = "PERIOD_RATE";

    // Actual / KPI line states
    public const string Reported = "REPORTED";
    public const string NotReported = "NOT_REPORTED";
    public const string Inactive = "INACTIVE";
    public const string DeferredMidcycle = "DEFERRED_MIDCYCLE";
    public const string NotApplicable = "NOT_APPLICABLE";
    public const string Draft = "DRAFT";
    public const string Submitted = "SUBMITTED";
    public const string Verified = "VERIFIED";
    public const string Returned = "RETURNED";
    public const string Rejected = "REJECTED";
    public const string Finalized = "FINALIZED";
    public const string Restated = "RESTATED";

    // Subject types
    public const string SubjectUnit = "UNIT";
    public const string SubjectEmployee = "EMPLOYEE";

    // Cascade modes
    public const string CascadeAllocatedVolume = "ALLOCATED_VOLUME";
    public const string CascadeScoreContribution = "SCORE_CONTRIBUTION";
    public const string CascadeSharedJoint = "SHARED_JOINT";

    // Roles (seeded Identity roles, Spec §3.2/§8 + Phase 1 7-tier hierarchy roles)
    public const string RoleSystemAdmin = "SystemAdmin";
    public const string RoleDirectorGeneral = "DirectorGeneral";
    public const string RoleDeputyDirectorGeneral = "DeputyDG";
    public const string RolePlanningDirector = "PlanningDirector";
    public const string RoleBranchManager = "BranchManager";
    public const string RoleDirector = "Director";
    public const string RoleDepartmentHead = "DepartmentHead";
    public const string RoleTeamLeader = "TeamLeader";
    public const string RoleManager = "Manager";
    public const string RoleEmployee = "Employee";
    public const string RoleAuditor = "Auditor";
    public const string RoleHrOfficer = "HrOfficer";

    // Configurable Organizational Unit Tiers (never assume all branches have identical depth)
    public const string TierCompany = "COMPANY";
    public const string TierDgOffice = "DG_OFFICE";
    public const string TierDdgSector = "DDG_SECTOR";
    public const string TierBranch = "BRANCH";
    public const string TierDirectorate = "DIRECTORATE";
    public const string TierDepartment = "DEPARTMENT";
    public const string TierTeam = "TEAM";
    public const string TierIndividual = "INDIVIDUAL";

    // Assignment lifecycle types
    public const string AssignmentPrimary = "PRIMARY";
    public const string AssignmentSecondary = "SECONDARY";
    public const string AssignmentActing = "ACTING";
    public const string AssignmentTemporary = "TEMPORARY";

    // Phase 2 planning cycle & governance statuses
    public const string CycleDraft = "DRAFT";
    public const string CycleSubmitted = "SUBMITTED";
    public const string CycleUnderReview = "UNDER_REVIEW";
    public const string CycleApproved = "APPROVED";
    public const string CycleReturned = "RETURNED";
    public const string CycleActive = "ACTIVE";
    public const string CycleClosed = "CLOSED";

    // Period generation frequencies
    public const string FreqMonthly = "MONTHLY";
    public const string FreqQuarterly = "QUARTERLY";
    public const string FreqSemiAnnual = "SEMI_ANNUAL";
    public const string FreqAnnual = "ANNUAL";

    // Phase 5 calibration session statuses
    public const string CalibrationOpen = "OPEN";
    public const string CalibrationUnderReview = "UNDER_REVIEW";
    public const string CalibrationLocked = "LOCKED";

    // Phase 6 PIP lifecycle statuses & trigger types
    public const string PipOpen = "OPEN";
    public const string PipInProgress = "IN_PROGRESS";
    public const string PipUnderReview = "UNDER_REVIEW";
    public const string PipClosed = "CLOSED";
    public const string PipCancelled = "CANCELLED";

    public const string PipOutcomeRemediated = "REMEDIATED";
    public const string PipOutcomeExtended = "EXTENDED";
    public const string PipOutcomeEscalated = "ESCALATED";
    public const string PipOutcomeWithdrawn = "WITHDRAWN";

    public const string PipActionOpen = "OPEN";
    public const string PipActionInProgress = "IN_PROGRESS";
    public const string PipActionCompleted = "COMPLETED";
    public const string PipActionCancelled = "CANCELLED";

    public const string AlertSeverityInfo = "INFO";
    public const string AlertSeverityWarning = "WARNING";
    public const string AlertSeverityCritical = "CRITICAL";
}

