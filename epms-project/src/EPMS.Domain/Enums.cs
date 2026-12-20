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

    // Roles (seeded Identity roles, Spec §3.2/§8)
    public const string RoleSystemAdmin = "SystemAdmin";
    public const string RoleDirectorGeneral = "DirectorGeneral";
    public const string RolePlanningDirector = "PlanningDirector";
    public const string RoleBranchManager = "BranchManager";
    public const string RoleManager = "Manager";
    public const string RoleEmployee = "Employee";
    public const string RoleAuditor = "Auditor";
    public const string RoleHrOfficer = "HrOfficer";
}
