using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using EPMS.Application;
using EPMS.Application.Security;
using EPMS.Domain;
using EPMS.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace EPMS.Web.Controllers.Api;

/// <summary>
/// Enterprise gap-closure APIs (v1.1): continuous feedback & check-ins, engagement surveys,
/// recognition, OKRs, 9-box talent, succession, probation, form templates, governed AI assist
/// (drafts/bias/summaries — never writes scores, DEC-09), attrition & DEI analytics, strategy map.
/// </summary>
[ApiController]
[Authorize]
[Route("api/v1")]
public sealed class ApiGrowthController : ControllerBase
{
    private readonly EpmsDbContext _db;
    private readonly IAuditService _audit;
    private readonly ICurrentUser _user;
    public ApiGrowthController(EpmsDbContext db, IAuditService audit, ICurrentUser user) { _db = db; _audit = audit; _user = user; }

    private Guid Me() => _user.EmployeeId ?? Guid.Empty;

    // ---- v2.0 authorization helpers ----
    private bool Exempt => DataAccessRules.IsScopeExempt(_user.Roles);
    private bool IsPeoplePrivileged => _user.Roles.Any(r => r is "SystemAdmin" or "HrOfficer" or "PlanningDirector" or "DirectorGeneral");

    private async Task<bool> IsManagerOfAsync(Guid employeeId)
    {
        if (IsPeoplePrivileged) return true;
        if (Me() == Guid.Empty) return false;
        return await _db.EmployeeAssignments.AsNoTracking()
            .AnyAsync(a => a.EmployeeId == employeeId && a.SupervisorId == Me());
    }

    private async Task<bool> CanAccessEmployeeAsync(Guid employeeId)
    {
        if (Exempt || Me() == employeeId) return true;
        if (await IsManagerOfAsync(employeeId)) return true;
        string? prefix = _user.OrgPathPrefix;
        if (string.IsNullOrWhiteSpace(prefix)) return false;
        var empUnitPath = await (from e in _db.Employees.AsNoTracking()
                                 join u in _db.OrganizationalUnits.AsNoTracking() on e.PrimaryUnitId equals u.UnitId
                                 where e.EmployeeId == employeeId
                                 select u.HierarchyPathText).FirstOrDefaultAsync();
        return empUnitPath is not null && empUnitPath.StartsWith(prefix!);
    }

    private IActionResult ScopeForbidden() => StatusCode(StatusCodes.Status403Forbidden, new { error = "This record is outside your data scope." });

    private bool CanSurveyAdminister()
        => _user.Roles.Any(r => r is "SystemAdmin" or "HrOfficer" or "PlanningDirector" or "Manager" or "BranchManager");

    // ---- Continuous feedback & 1:1 check-ins ----
    public sealed class FeedbackRequest { public Guid ToEmployeeId { get; set; } public string FeedbackType { get; set; } = "COACHING"; public string Body { get; set; } = ""; public bool IsAnonymous { get; set; } public Guid? PeriodId { get; set; } }

    [HttpPost("feedback")]
    public async Task<IActionResult> GiveFeedback(FeedbackRequest req)
    {
        if (string.IsNullOrWhiteSpace(req.Body)) return BadRequest(new { error = "Body is required." });
        var f = new FeedbackEntry { FromEmployeeId = Me(), ToEmployeeId = req.ToEmployeeId, FeedbackType = req.FeedbackType.ToUpperInvariant(), Body = req.Body, IsAnonymous = req.IsAnonymous, PeriodId = req.PeriodId, CreatedAtUtc = DateTimeOffset.UtcNow };
        _db.FeedbackEntries.Add(f);
        await _db.SaveChangesAsync();
        _db.Notifications.Add(new Notification { NotificationId = Guid.NewGuid(), UserId = await UserIdOfAsync(req.ToEmployeeId), Category = "FEEDBACK", Title = "New feedback received", Body = req.Body.Length > 120 ? req.Body[..120] : req.Body, LinkUrl = "/Growth/Feedback", CreatedAtUtc = DateTimeOffset.UtcNow, CorrelationId = Guid.NewGuid() });
        await _db.SaveChangesAsync();
        return Created($"/api/v1/feedback/{f.FeedbackId}", f);
    }

    [HttpGet("feedback")]
    public async Task<IActionResult> ListFeedback(Guid? employeeId, bool mine = true, int page = 1, int pageSize = 50)
    {
        var target = employeeId ?? (mine ? Me() : Guid.Empty);
        if (target != Guid.Empty && !await CanAccessEmployeeAsync(target)) return ScopeForbidden();
        var q = _db.FeedbackEntries.AsNoTracking().AsQueryable();
        if (target != Guid.Empty) q = q.Where(f => f.ToEmployeeId == target || f.FromEmployeeId == target);
        var total = await q.CountAsync();
        var items = await q.OrderByDescending(f => f.CreatedAtUtc).Skip((page - 1) * pageSize).Take(pageSize).ToListAsync();
        return Ok(new { items, total });
    }

    private async Task<string> UserIdOfAsync(Guid employeeId)
        => (await _db.AspNetUserLinks.AsNoTracking().FirstOrDefaultAsync(l => l.EmployeeId == employeeId))?.UserId ?? string.Empty;

    public sealed class CheckInRequest { public Guid? PeriodId { get; set; } public string Accomplishments { get; set; } = ""; public string Blockers { get; set; } = ""; public string PrioritiesNext { get; set; } = ""; public int EnergyScore { get; set; } = 3; }

    [HttpPost("checkins")]
    public async Task<IActionResult> CreateCheckIn(CheckInRequest req)
    {
        var emp = await _db.Employees.AsNoTracking().FirstOrDefaultAsync(e => e.EmployeeId == Me());
        var c = new CheckIn
        {
            EmployeeId = Me(), ManagerEmployeeId = emp?.SupervisorEmployeeId ?? Guid.Empty, PeriodId = req.PeriodId,
            Accomplishments = req.Accomplishments, Blockers = req.Blockers, PrioritiesNext = req.PrioritiesNext,
            EnergyScore = Math.Clamp(req.EnergyScore, 1, 5), CreatedAtUtc = DateTimeOffset.UtcNow
        };
        _db.CheckIns.Add(c);
        await _db.SaveChangesAsync();
        return Created($"/api/v1/checkins/{c.CheckInId}", c);
    }

    [HttpGet("checkins/mine")]
    public async Task<IActionResult> MyCheckIns(int page = 1, int pageSize = 50)
    {
        var q = _db.CheckIns.AsNoTracking().Where(c => c.EmployeeId == Me());
        return Ok(await q.OrderByDescending(c => c.CreatedAtUtc).Skip((page - 1) * pageSize).Take(pageSize).ToListAsync());
    }

    [HttpGet("checkins/team")]
    public async Task<IActionResult> TeamCheckIns(int pageSize = 100)
        => Ok(await _db.CheckIns.AsNoTracking().Where(c => c.ManagerEmployeeId == Me()).OrderByDescending(c => c.CreatedAtUtc).Take(pageSize).ToListAsync());

    // ---- Engagement surveys ----
    public sealed class SurveyCreateRequest { public string Title { get; set; } = ""; public string? Description { get; set; } public bool IsAnonymous { get; set; } = true; public List<QuestionItem> Questions { get; set; } = new(); public sealed class QuestionItem { public string TextEn { get; set; } = ""; public string? TextAm { get; set; } public string QuestionType { get; set; } = "RATING_1_5"; } }

    [HttpPost("surveys")]
    public async Task<IActionResult> CreateSurvey(SurveyCreateRequest req)
    {
        if (!CanSurveyAdminister()) return StatusCode(StatusCodes.Status403Forbidden, new { error = "Creating surveys requires HR, planning or management roles." });
        var s = new EngagementSurvey { Title = req.Title, Description = req.Description, IsAnonymous = req.IsAnonymous, Status = "OPEN", CreatedBy = _user.UserId, CreatedAtUtc = DateTimeOffset.UtcNow };
        _db.EngagementSurveys.Add(s);
        await _db.SaveChangesAsync();
        int order = 1;
        foreach (var q in req.Questions)
            _db.SurveyQuestions.Add(new SurveyQuestion { SurveyId = s.SurveyId, TextEn = q.TextEn, TextAm = q.TextAm, QuestionType = q.QuestionType, DisplayOrder = order++ });
        await _db.SaveChangesAsync();
        return Created($"/api/v1/surveys/{s.SurveyId}", s);
    }

    [HttpGet("surveys/{surveyId:guid}")]
    public async Task<IActionResult> GetSurvey(Guid surveyId)
    {
        var s = await _db.EngagementSurveys.AsNoTracking().FirstOrDefaultAsync(x => x.SurveyId == surveyId);
        if (s is null) return NotFound();
        var qs = await _db.SurveyQuestions.AsNoTracking().Where(q => q.SurveyId == surveyId).OrderBy(q => q.DisplayOrder).ToListAsync();
        return Ok(new { survey = s, questions = qs });
    }

    public sealed class SurveyAnswerRequest { public List<AnswerItem> Answers { get; set; } = new(); public sealed class AnswerItem { public Guid QuestionId { get; set; } public decimal? RatingValue { get; set; } public string? TextAnswer { get; set; } } }

    [HttpPost("surveys/{surveyId:guid}/responses")]
    public async Task<IActionResult> SubmitSurvey(Guid surveyId, SurveyAnswerRequest req)
    {
        var s = await _db.EngagementSurveys.FirstOrDefaultAsync(x => x.SurveyId == surveyId);
        if (s is null || s.Status != "OPEN") return BadRequest(new { error = "Survey is not open." });
        string? hash = s.IsAnonymous && _user.UserId is not null
            ? Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(_user.UserId))).ToLowerInvariant() : _user.UserId;
        foreach (var a in req.Answers)
            _db.SurveyResponses.Add(new SurveyResponse { SurveyId = surveyId, QuestionId = a.QuestionId, RespondentHash = hash, RatingValue = a.RatingValue, TextAnswer = a.TextAnswer, SubmittedAtUtc = DateTimeOffset.UtcNow });
        await _db.SaveChangesAsync();
        return Ok(new { accepted = req.Answers.Count });
    }

    [HttpGet("surveys/{surveyId:guid}/results")]
    public async Task<IActionResult> SurveyResults(Guid surveyId)
    {
        var surveyRow = await _db.EngagementSurveys.AsNoTracking().FirstOrDefaultAsync(x => x.SurveyId == surveyId);
        if (surveyRow is null) return NotFound();
        bool isCreator = surveyRow.CreatedBy == _user.UserId;
        if (!CanSurveyAdminister() && !isCreator && !Exempt) return ScopeForbidden();
        var qs = await _db.SurveyQuestions.AsNoTracking().Where(q => q.SurveyId == surveyId).OrderBy(q => q.DisplayOrder).ToListAsync();
        var resp = await _db.SurveyResponses.AsNoTracking().Where(r => r.SurveyId == surveyId).ToListAsync();
        var results = qs.Select(q =>
        {
            var forQ = resp.Where(r => r.QuestionId == q.QuestionId).ToList();
            return new
            {
                q.QuestionId, q.TextEn, q.QuestionType, responses = forQ.Count,
                average = forQ.Where(r => r.RatingValue.HasValue).Select(r => r.RatingValue!.Value).DefaultIfEmpty(0).Average(),
                texts = forQ.Where(r => !string.IsNullOrWhiteSpace(r.TextAnswer)).Select(r => r.TextAnswer).Take(20).ToList()
            };
        }).ToList();
        return Ok(new { surveyId, respondents = resp.Select(r => r.RespondentHash).Distinct().Count(), results });
    }

    [HttpPost("surveys/{surveyId:guid}/close")]
    public async Task<IActionResult> CloseSurvey(Guid surveyId)
    {
        if (!CanSurveyAdminister()) return StatusCode(StatusCodes.Status403Forbidden, new { error = "Closing surveys requires HR, planning or management roles." });
        var s = await _db.EngagementSurveys.FirstOrDefaultAsync(x => x.SurveyId == surveyId);
        if (s is null) return NotFound();
        s.Status = "CLOSED";
        await _db.SaveChangesAsync();
        return Ok(s);
    }

    // ---- Recognition ----
    public sealed class RecognitionRequest { public Guid ToEmployeeId { get; set; } public string Reason { get; set; } = ""; public int Points { get; set; } = 10; }

    [HttpPost("recognition")]
    public async Task<IActionResult> GiveRecognition(RecognitionRequest req)
    {
        var a = new RecognitionAward { FromEmployeeId = Me(), ToEmployeeId = req.ToEmployeeId, Reason = req.Reason, Points = Math.Clamp(req.Points, 1, 100), CreatedAtUtc = DateTimeOffset.UtcNow };
        _db.RecognitionAwards.Add(a);
        await _db.SaveChangesAsync();
        return Created($"/api/v1/recognition/{a.AwardId}", a);
    }

    [HttpGet("recognition/leaderboard")]
    public async Task<IActionResult> Leaderboard(int take = 20)
    {
        var board = await _db.RecognitionAwards.AsNoTracking().GroupBy(a => a.ToEmployeeId)
            .Select(g => new { EmployeeId = g.Key, Points = g.Sum(x => x.Points), Awards = g.Count() })
            .OrderByDescending(x => x.Points).Take(take).ToListAsync();
        return Ok(board);
    }

    // ---- OKRs ----
    public sealed class OkrCreateRequest { public string Title { get; set; } = ""; public Guid? OwnerEmployeeId { get; set; } public Guid? OwnerUnitId { get; set; } public Guid? ObjectiveId { get; set; } public string CycleLabel { get; set; } = ""; public List<KeyResultItem> KeyResults { get; set; } = new(); public sealed class KeyResultItem { public string Title { get; set; } = ""; public decimal StartValue { get; set; } public decimal TargetValue { get; set; } public decimal CurrentValue { get; set; } public Guid? LinkedKpiId { get; set; } public decimal WeightPct { get; set; } = 0m; } }

    private static decimal KrProgress(OkrCreateRequest.KeyResultItem i) => i.TargetValue == i.StartValue ? 0m : Math.Clamp((i.CurrentValue - i.StartValue) / (i.TargetValue - i.StartValue) * 100m, 0m, 100m);

    [HttpPost("okrs")]
    public async Task<IActionResult> CreateOkr(OkrCreateRequest req)
    {
        var owner = req.OwnerEmployeeId ?? (Me() == Guid.Empty ? null : Me());
        if (owner is Guid oid && oid != Me() && !await IsManagerOfAsync(oid))
            return StatusCode(StatusCodes.Status403Forbidden, new { error = "You can only create OKRs for yourself or your direct reports." });
        var okr = new Okr { Title = req.Title, OwnerEmployeeId = req.OwnerEmployeeId ?? (Me() == Guid.Empty ? null : Me()), OwnerUnitId = req.OwnerUnitId, ObjectiveId = req.ObjectiveId, CycleLabel = req.CycleLabel, ConfidencePct = 50, Status = "ACTIVE" };
        _db.Okrs.Add(okr);
        await _db.SaveChangesAsync();
        foreach (var kr in req.KeyResults)
            _db.KeyResults.Add(new KeyResult { OkrId = okr.OkrId, Title = kr.Title, StartValue = kr.StartValue, CurrentValue = kr.CurrentValue, TargetValue = kr.TargetValue, ProgressPct = KrProgress(kr), LinkedKpiId = kr.LinkedKpiId, WeightPct = kr.WeightPct });
        await _db.SaveChangesAsync();
        return Created($"/api/v1/okrs/{okr.OkrId}", okr);
    }

    public sealed class OkrCheckInRequest { public decimal ConfidencePct { get; set; } public string? Note { get; set; } public List<KrUpdate> KeyResults { get; set; } = new(); public sealed class KrUpdate { public Guid KeyResultId { get; set; } public decimal CurrentValue { get; set; } } }

    [HttpPost("okrs/{okrId:guid}/checkin")]
    public async Task<IActionResult> OkrCheckIn(Guid okrId, OkrCheckInRequest req)
    {
        var okr = await _db.Okrs.FirstOrDefaultAsync(o => o.OkrId == okrId);
        if (okr is null) return NotFound();
        bool isOwner = okr.OwnerEmployeeId != null && okr.OwnerEmployeeId.Value == Me();
        if (!isOwner && !await IsManagerOfAsync(okr.OwnerEmployeeId ?? Guid.Empty) && !Exempt)
            return StatusCode(StatusCodes.Status403Forbidden, new { error = "Only the OKR owner or their manager may check in." });
        okr.ConfidencePct = Math.Clamp(req.ConfidencePct, 0, 100);
        _db.OkrCheckIns.Add(new OkrCheckIn { OkrId = okrId, ConfidencePct = okr.ConfidencePct, Note = req.Note, CreatedBy = _user.UserId, CreatedAtUtc = DateTimeOffset.UtcNow });
        foreach (var u in req.KeyResults)
        {
            var kr = await _db.KeyResults.FirstOrDefaultAsync(k => k.KeyResultId == u.KeyResultId && k.OkrId == okrId);
            if (kr is not null)
            {
                kr.CurrentValue = u.CurrentValue;
                kr.ProgressPct = kr.TargetValue == kr.StartValue ? 0m : Math.Clamp((kr.CurrentValue - kr.StartValue) / (kr.TargetValue - kr.StartValue) * 100m, 0m, 100m);
                // v2.0 Phase 2: linked-KPI actuals feed the KR when no manual value update was supplied.
                if (kr.LinkedKpiId is Guid linkedKpi && u.CurrentValue == 0m)
                {
                    var latestActual = await _db.PerformanceActuals.AsNoTracking()
                        .Where(a => a.KpiId == linkedKpi && a.RawActualValue != null)
                        .OrderByDescending(a => a.ServerReceivedAtUtc).Select(a => a.RawActualValue).FirstOrDefaultAsync();
                    if (latestActual.HasValue)
                    {
                        kr.CurrentValue = latestActual.Value;
                        kr.ProgressPct = kr.TargetValue == kr.StartValue ? 0m : Math.Clamp((kr.CurrentValue - kr.StartValue) / (kr.TargetValue - kr.StartValue) * 100m, 0m, 100m);
                    }
                }
            }
        }
        await _db.SaveChangesAsync();
        return Ok(okr);
    }

    [HttpGet("okrs/{okrId:guid}")]
    public async Task<IActionResult> GetOkr(Guid okrId)
    {
        var okr = await _db.Okrs.AsNoTracking().FirstOrDefaultAsync(o => o.OkrId == okrId);
        if (okr is null) return NotFound();
        var krs = await _db.KeyResults.AsNoTracking().Where(k => k.OkrId == okrId).ToListAsync();
        var history = await _db.OkrCheckIns.AsNoTracking().Where(c => c.OkrId == okrId).OrderByDescending(c => c.CreatedAtUtc).Take(20).ToListAsync();
        return Ok(new { okr, keyResults = krs, checkIns = history });
    }

    // ---- 9-box talent & succession ----
    public static (int Box, string Label) NineBoxOf(decimal performance, decimal potential)
    {
        int p = performance >= 90m ? 3 : performance >= 70m ? 2 : 1;
        int t = potential >= 80m ? 3 : potential >= 55m ? 2 : 1;
        int box = (t - 1) * 3 + p;
        string label = (p, t) switch
        {
            (3, 3) => "Future Leader", (2, 3) => "Emerging Leader", (1, 3) => "Enigma",
            (3, 2) => "High Performer", (2, 2) => "Core Talent", (1, 2) => "Question Mark",
            (3, 1) => "Expert", (2, 1) => "Steady Contributor", _ => "Underperformer"
        };
        return (box, label);
    }

    public sealed class TalentRequest { public Guid EmployeeId { get; set; } public Guid PeriodId { get; set; } public decimal PerformanceScore { get; set; } public decimal PotentialScore { get; set; } public string? RiskOfLoss { get; set; } public string? Notes { get; set; } }

    [HttpPost("talent/reviews")]
    [Authorize(Policy = EpmsPolicies.PeopleManage)]
    public async Task<IActionResult> CreateTalentReview(TalentRequest req)
    {
        var (box, label) = NineBoxOf(req.PerformanceScore, req.PotentialScore);
        var r = new TalentReview { EmployeeId = req.EmployeeId, PeriodId = req.PeriodId, PerformanceScore = req.PerformanceScore, PotentialScore = req.PotentialScore, NineBox = box, NineBoxLabel = label, RiskOfLoss = req.RiskOfLoss, Notes = req.Notes, ReviewedBy = _user.UserId, CreatedAtUtc = DateTimeOffset.UtcNow };
        _db.TalentReviews.Add(r);
        await _db.SaveChangesAsync();
        return Created($"/api/v1/talent/reviews/{r.TalentReviewId}", r);
    }

    [HttpGet("talent/nine-box")]
    [Authorize(Policy = EpmsPolicies.PeopleManage)]
    public async Task<IActionResult> NineBox(Guid periodId)
    {
        var rows = await _db.TalentReviews.AsNoTracking()
            .Where(r => r.PeriodId == periodId)
            .Select(r => new { r.NineBox, r.NineBoxLabel, r.EmployeeId })
            .ToListAsync();
        return Ok(rows.GroupBy(r => r.NineBox)
            .Select(g => new { Box = g.Key, Label = g.First().NineBoxLabel, Count = g.Count(), Employees = g.Select(x => x.EmployeeId).Take(10).ToList() })
            .ToList());
    }

    public sealed class SuccessionRequest { public Guid? PositionId { get; set; } public Guid? UnitId { get; set; } public Guid IncumbentEmployeeId { get; set; } public Guid SuccessorEmployeeId { get; set; } public string Readiness { get; set; } = "EMERGING"; public string Criticality { get; set; } = "HIGH"; public string? DevelopmentNotes { get; set; } }

    [HttpPost("talent/succession")]
    [Authorize(Policy = EpmsPolicies.PeopleManage)]
    public async Task<IActionResult> CreateSuccession(SuccessionRequest req)
    {
        var s = new SuccessionPlan { PositionId = req.PositionId, UnitId = req.UnitId, IncumbentEmployeeId = req.IncumbentEmployeeId, SuccessorEmployeeId = req.SuccessorEmployeeId, Readiness = req.Readiness, Criticality = req.Criticality, DevelopmentNotes = req.DevelopmentNotes };
        _db.SuccessionPlans.Add(s);
        await _db.SaveChangesAsync();
        return Created($"/api/v1/talent/succession/{s.SuccessionId}", s);
    }

    // ---- Probation reviews ----
    public sealed class ProbationGenerateRequest { public int MinimumDaysSinceHire { get; set; } = 85; }

    [HttpPost("probation/generate")]
    [Authorize(Policy = EpmsPolicies.PeopleManage)]
    public async Task<IActionResult> GenerateProbationReviews(ProbationGenerateRequest req)
    {
        var cutoff = DateTime.Today.AddDays(-Math.Max(0, req.MinimumDaysSinceHire));
        var employees = await _db.Employees.AsNoTracking()
            .Where(e => e.EmploymentStatus == "ACTIVE" && e.HireDate.HasValue && e.HireDate.Value <= cutoff).ToListAsync();
        int created = 0;
        foreach (var e in employees)
        {
            bool exists = await _db.ProbationReviews.AnyAsync(p => p.EmployeeId == e.EmployeeId && p.Status == "OPEN");
            if (exists) continue;
            int days = (DateTime.Today - e.HireDate!.Value).Days;
            _db.ProbationReviews.Add(new ProbationReview
            {
                EmployeeId = e.EmployeeId, ReviewStage = days >= 170 ? "MONTH_6" : "DAY_90",
                DueDateUtc = DateTimeOffset.UtcNow.AddDays(14), Status = "OPEN"
            });
            created++;
        }
        await _db.SaveChangesAsync();
        return Ok(new { considered = employees.Count, created });
    }

    public sealed class ProbationCompleteRequest { public decimal Score { get; set; } public string Outcome { get; set; } = "PASS"; public string? ManagerComment { get; set; } }

    [HttpPost("probation/{reviewId:guid}/complete")]
    public async Task<IActionResult> CompleteProbation(Guid reviewId, ProbationCompleteRequest req)
    {
        var r = await _db.ProbationReviews.FirstOrDefaultAsync(x => x.ProbationReviewId == reviewId);
        if (r is null) return NotFound();
        if (!await IsManagerOfAsync(r.EmployeeId)) return ScopeForbidden();
        r.Score = req.Score; r.Outcome = req.Outcome.ToUpperInvariant(); r.ManagerComment = req.ManagerComment; r.Status = "COMPLETED";
        await _db.SaveChangesAsync();
        return Ok(r);
    }

    // ---- Form templates (designer) ----
    public sealed class FormTemplateRequest { public string Name { get; set; } = ""; public string SubjectType { get; set; } = "EMPLOYEE"; public string DefinitionJson { get; set; } = "[]"; }

    [HttpPost("form-templates")]
    [Authorize(Policy = EpmsPolicies.PlanningConfigure)]
    public async Task<IActionResult> CreateForm(FormTemplateRequest req)
    {
        int next = (await _db.FormTemplates.Where(f => f.Name == req.Name).MaxAsync(f => (int?)f.VersionNo) ?? 0) + 1;
        var f = new FormTemplate { Name = req.Name, SubjectType = req.SubjectType, DefinitionJson = req.DefinitionJson, VersionNo = next, IsActive = true, CreatedBy = _user.UserId, CreatedAtUtc = DateTimeOffset.UtcNow };
        _db.FormTemplates.Add(f);
        await _db.SaveChangesAsync();
        return Created($"/api/v1/form-templates/{f.FormTemplateId}", f);
    }

    [HttpGet("form-templates/{formTemplateId:guid}/preview")]
    public async Task<IActionResult> FormPreview(Guid formTemplateId)
    {
        var f = await _db.FormTemplates.AsNoTracking().FirstOrDefaultAsync(x => x.FormTemplateId == formTemplateId);
        if (f is null) return NotFound();
        JsonElement fields;
        using (var doc = JsonDocument.Parse(f.DefinitionJson)) fields = doc.RootElement.Clone();
        return Ok(new { f.FormTemplateId, f.Name, f.SubjectType, f.VersionNo, fields });
    }

    // ---- Governed AI assist (drafts only — DEC-09: never writes scores) ----
    private static readonly string[] BiasLexicon = { "always late", "never delivers", "lazy", "useless", "hate", "stupid", "incompetent", "always fails", "chronic underperformer", "bad attitude" };

    public sealed class AiDraftRequest { public Guid EmployeeId { get; set; } public Guid PeriodId { get; set; } }

    [HttpPost("ai-assist/draft-review")]
    public async Task<IActionResult> DraftReview(AiDraftRequest req)
    {
        var snapshot = await _db.ScorecardSnapshots.LatestForSubjectAsync(req.EmployeeId, req.PeriodId);
        var emp = await _db.Employees.AsNoTracking().FirstOrDefaultAsync(e => e.EmployeeId == req.EmployeeId);
        var tasks = await _db.OperationalTasks.AsNoTracking().Where(t => t.AssignedToEmployeeId == req.EmployeeId).ToListAsync();
        var feedback = await _db.FeedbackEntries.AsNoTracking().Where(x => x.ToEmployeeId == req.EmployeeId).OrderByDescending(x => x.CreatedAtUtc).Take(5).ToListAsync();
        string scoreText = snapshot is null ? "No finalized score exists for this period yet." : $"Final score {snapshot.FinalScore:0.00}% (rating {snapshot.FinalRating}/5, completeness {snapshot.CompletenessPct:0}% ).";
        var sb = new StringBuilder();
        sb.AppendLine($"Performance summary draft for {emp?.FullNameEn ?? req.EmployeeId.ToString()} (AI-generated draft — manager review required before use).");
        sb.AppendLine($"Results: {scoreText}");
        sb.AppendLine($"Tasks: {tasks.Count(t => t.Status == "COMPLETED")} completed of {tasks.Count} assigned.");
        sb.AppendLine($"Recent feedback ({feedback.Count}): " + string.Join(" | ", feedback.Select(x => x.Body)));
        sb.AppendLine("Strengths (verify): evidence-linked KPIs and timely actuals where reported.");
        sb.AppendLine("Development focus (verify): address NOT_REPORTED KPIs and overdue actions from the PIP register.");
        var draft = new AiDraft
        {
            EmployeeId = req.EmployeeId, PeriodId = req.PeriodId, DraftType = "REVIEW_SUMMARY", GeneratedText = sb.ToString(),
            SourceContextJson = JsonSerializer.Serialize(new { snapshotId = snapshot?.SnapshotId, tasks = tasks.Count, feedback = feedback.Count }),
            Status = "DRAFT", CreatedBy = _user.UserId, CreatedAtUtc = DateTimeOffset.UtcNow,
            // v2.0 DEC-09 governance: provider + prompt version + redacted-context flag recorded (no generative score writes).
            ModelProvider = "in-app-template-v1", PromptVersion = "review-summary/1.0", SourceContextRedacted = true
        };
        _db.AiDrafts.Add(draft);
        await _db.SaveChangesAsync();
        return Ok(new { draft.DraftId, draft.Status, draft.GeneratedText, warning = "Draft only. A human manager must review and edit; AI never writes scores (DEC-09)." });
    }

    public sealed class TextRequest { public string Text { get; set; } = ""; }

    [HttpPost("ai-assist/bias-check")]
    public IActionResult BiasCheck(TextRequest req)
    {
        string lower = req.Text.ToLowerInvariant();
        var flags = BiasLexicon.Where(w => lower.Contains(w)).Select(w => new { phrase = w, suggestion = "Replace absolute/loaded language with observable evidence (dates, outputs, impact)." }).ToList();
        return Ok(new { flags, clean = flags.Count == 0 });
    }

    [HttpPost("ai-assist/summarize")]
    public IActionResult Summarize(TextRequest req)
    {
        var sentences = req.Text.Split('.', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        return Ok(new { summary = string.Join(". ", sentences.Take(3)) + (sentences.Length > 3 ? "." : ""), sentences = sentences.Length });
    }

    // ---- Analytics: attrition risk (rule-based, transparent) + DEI/equity ----
    [HttpPost("analytics/attrition/run")]
    [Authorize(Policy = EpmsPolicies.PeopleManage)]
    public async Task<IActionResult> RunAttrition()
    {
        var empIds = await _db.Employees.AsNoTracking()
            .Where(e => e.EmploymentStatus == "ACTIVE")
            .Select(e => e.EmployeeId)
            .Take(2000).ToListAsync();
        var now = DateTimeOffset.UtcNow;
        if (empIds.Count == 0) return Ok(new { evaluated = 0, flagged = 0 });

        var cutoff90d = now.AddDays(-90);
        var snaps = await _db.ScorecardSnapshots.AsNoTracking()
            .Where(s => empIds.Contains(s.SubjectId))
            .Select(s => new { s.SubjectId, s.FinalScore, s.FinalizedAtUtc })
            .ToListAsync();
        var latestScores = snaps.GroupBy(s => s.SubjectId)
            .ToDictionary(g => g.Key, g => g.OrderByDescending(s => s.FinalizedAtUtc).First().FinalScore);

        var overdueCounts = await _db.OperationalTasks.AsNoTracking()
            .Where(t => t.AssignedToEmployeeId != null && empIds.Contains(t.AssignedToEmployeeId.Value) && t.Status != "COMPLETED" && t.DueDateUtc < now)
            .GroupBy(t => t.AssignedToEmployeeId!.Value)
            .Select(g => new { EmployeeId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.EmployeeId, x => x.Count);

        var recentCheckInEmps = (await _db.CheckIns.AsNoTracking()
            .Where(c => empIds.Contains(c.EmployeeId) && c.CreatedAtUtc > cutoff90d)
            .Select(c => c.EmployeeId).Distinct().ToListAsync()).ToHashSet();

        var openPipEmps = (await _db.ImprovementPlans.AsNoTracking()
            .Where(p => empIds.Contains(p.EmployeeId) && p.Status == "OPEN")
            .Select(p => p.EmployeeId).Distinct().ToListAsync()).ToHashSet();

        int flagged = 0;
        foreach (var empId in empIds)
        {
            var factors = new List<string>();
            int risk = 0;
            if (latestScores.TryGetValue(empId, out var finalScore) && finalScore < 70m) { risk += 30; factors.Add("LOW_SCORE"); }
            int overdue = overdueCounts.TryGetValue(empId, out var ov) ? ov : 0;
            if (overdue >= 3) { risk += 20; factors.Add($"OVERDUE_TASKS_{overdue}"); }
            if (!recentCheckInEmps.Contains(empId)) { risk += 20; factors.Add("NO_CHECKIN_90D"); }
            if (openPipEmps.Contains(empId)) { risk += 30; factors.Add("OPEN_PIP"); }
            if (risk >= 40)
            {
                _db.AttritionPredictions.Add(new AttritionPrediction
                {
                    EmployeeId = empId, RiskScore = risk, RiskBand = risk >= 70 ? "HIGH" : "MEDIUM",
                    RiskFactorsJson = JsonSerializer.Serialize(factors), PredictedAtUtc = now
                });
                flagged++;
            }
        }
        await _db.SaveChangesAsync();
        return Ok(new { evaluated = empIds.Count, flagged });
    }

    [HttpGet("analytics/dei")]
    [Authorize(Policy = EpmsPolicies.PeopleManage)]
    public async Task<IActionResult> DeiAnalytics(Guid? periodId)
    {
        var snaps = await _db.ScorecardSnapshots.AsNoTracking().Where(s => s.SubjectType == ScoringCodes.SubjectEmployee).ToListAsync();
        if (periodId is Guid pid) snaps = snaps.Where(s => s.PeriodId == pid).ToList();
        var employeeUnits = await _db.Employees.AsNoTracking().Select(e => new { e.EmployeeId, e.EmploymentStatus, UnitId = e.PrimaryUnitId }).ToListAsync();
        var byStatus = snaps.Join(employeeUnits, s => s.SubjectId, e => e.EmployeeId, (s, e) => new { s.FinalScore, e.EmploymentStatus })
            .GroupBy(x => x.EmploymentStatus).Select(g => new { group = g.Key, count = g.Count(), avgScore = g.Average(x => x.FinalScore) }).ToList();
        var bands = new[] { (0m, 60m, "<60"), (60m, 70m, "60-69"), (70m, 80m, "70-79"), (80m, 90m, "80-89"), (90m, 100m, "90-99"), (100m, 110m, "100-109"), (110m, 1000m, "110+") }
            .Select(b => new { bucket = b.Item3, count = snaps.Count(s => s.FinalScore >= b.Item1 && s.FinalScore < b.Item2) }).ToList();
        decimal overall = snaps.Count == 0 ? 0 : snaps.Average(s => s.FinalScore);
        return Ok(new { overallAverage = overall, evaluated = snaps.Count, byEmploymentStatus = byStatus, distribution = bands });
    }

    [HttpGet("calibration/distribution")]
    public async Task<IActionResult> CalibrationDistribution(Guid periodId)
    {
        var snaps = await _db.ScorecardSnapshots.AsNoTracking().Where(s => s.PeriodId == periodId).ToListAsync();
        var bands = new[] { (0m, 60m, "<60"), (60m, 70m, "60–69"), (70m, 80m, "70–79"), (80m, 90m, "80–89"), (90m, 100m, "90–99"), (100m, 110m, "100–109"), (110m, 1000m, "110+") }
            .Select(b => new { band = b.Item3, count = snaps.Count(s => s.FinalScore >= b.Item1 && s.FinalScore < b.Item2) }).ToList();
        return Ok(new { periodId, total = snaps.Count, bands });
    }

    // ---- Visual strategy map data (perspectives → objectives → cascading links) ----
    [HttpGet("strategy-map")]
    public async Task<IActionResult> StrategyMap(Guid cycleId)
    {
        var perspectives = await _db.Perspectives.AsNoTracking().Where(p => p.CycleId == cycleId).OrderBy(p => p.DisplayOrder).ToListAsync();
        var objectives = await _db.StrategicObjectives.AsNoTracking().Where(o => o.CycleId == cycleId).ToListAsync();
        var links = await _db.ObjectiveCascadingLinks.AsNoTracking().Where(l => l.CycleId == cycleId).ToListAsync();
        return Ok(new
        {
            perspectives = perspectives.Select(p => new { p.PerspectiveId, p.PerspectiveCode, p.NameEn, p.WeightPct }),
            objectives = objectives.Select(o => new { o.ObjectiveId, o.ObjectiveCode, o.TitleEn, o.PerspectiveId, o.OwnerUnitId, o.WeightPct, o.ApprovalStatus }),
            links = links.Select(l => new { l.LinkId, l.ParentObjectiveId, l.ChildObjectiveId, l.CascadeMode, l.ApprovalStatus })
        });
    }
}

/// <summary>Small EF helper used by growth/analytics endpoints (latest snapshot for a subject).</summary>
internal static class SnapshotQueryExtensions
{
    public static async Task<ScorecardSnapshot?> LatestForSubjectAsync(this Microsoft.EntityFrameworkCore.DbSet<ScorecardSnapshot> set, Guid subjectId, Guid periodId)
        => await set.AsNoTracking().Where(s => s.SubjectId == subjectId && (periodId == Guid.Empty || s.PeriodId == periodId))
            .OrderByDescending(s => s.FinalizedAtUtc).FirstOrDefaultAsync();
}
