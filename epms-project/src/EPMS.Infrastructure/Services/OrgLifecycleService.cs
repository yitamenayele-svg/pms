using System.Text.Json;
using EPMS.Application;
using EPMS.Application.Security;
using EPMS.Domain;
using EPMS.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace EPMS.Infrastructure.Services;

/// <summary>
/// Authoritative Phase 1 transactional service for Organizational Setup, HQ &amp; Multi-Branch
/// management, Directorate/Department/Team hierarchy, Job Positions, Employee lifecycle
/// (registration, transfer, promotion, acting/temporary assignments), cycle prevention,
/// hierarchy integrity diagnostics, and audit/history preservation (8,000+ employee scale).
/// </summary>
public sealed class OrgLifecycleService
{
    private readonly EpmsDbContext _db;
    private readonly IAuditService _audit;
    private readonly OrgClosureService _orgClosure;

    public OrgLifecycleService(EpmsDbContext db, IAuditService audit, OrgClosureService orgClosure)
    {
        _db = db;
        _audit = audit;
        _orgClosure = orgClosure;
    }

    // ---- Requests ----
    public sealed class CompanySetupRequest
    {
        public string EntityCode { get; set; } = "";
        public string NameEn { get; set; } = "";
        public string? CountryCode { get; set; }
        public string BaseCurrencyCode { get; set; } = "ETB";
        public string? ReportingCurrencyCode { get; set; }
        public byte? FiscalYearStartMonth { get; set; } = 1;
        public string CalendarType { get; set; } = "GC";
        public string? DefaultTimeZoneId { get; set; } = "Africa/Addis_Ababa";
        public string? RegistrationNo { get; set; }
        public string? TaxId { get; set; }
        public Guid? HeadquartersUnitId { get; set; }
        public Guid? ChiefExecutiveEmployeeId { get; set; }
        public string? Description { get; set; }
    }

    public sealed class BranchUpsertRequest
    {
        public string BranchCode { get; set; } = "";
        public string NameEn { get; set; } = "";
        public string? NameAm { get; set; }
        public string? RegionCode { get; set; }
        public Guid? RegionId { get; set; }
        public Guid? LegalEntityId { get; set; }
        public Guid? ParentBranchId { get; set; }
        public string? CostCenterCode { get; set; }
        public string? Address { get; set; }
        public string? TimeZoneId { get; set; }
        public Guid? ManagerEmployeeId { get; set; }
        public Guid? ExecutiveEmployeeId { get; set; }
        public string BranchType { get; set; } = "REGIONAL";
        public bool CreateLinkedOrgUnit { get; set; } = true;
    }

    public sealed class UnitUpsertRequest
    {
        public string UnitCode { get; set; } = "";
        public string NameEn { get; set; } = "";
        public string? NameAm { get; set; }
        public Guid? ParentUnitId { get; set; }
        public string? UnitTier { get; set; }
        public byte LevelStage { get; set; }
        public string UnitType { get; set; } = "DEPARTMENT";
        public Guid? BranchId { get; set; }
        public Guid? LegalEntityId { get; set; }
        public Guid? ManagerEmployeeId { get; set; }
        public string? RegionCode { get; set; }
        public string? CostCenterCode { get; set; }
        public string? Reason { get; set; }
    }

    public sealed class PositionUpsertRequest
    {
        public string PositionCode { get; set; } = "";
        public string TitleEn { get; set; } = "";
        public string? TitleAm { get; set; }
        public Guid? JobFamilyId { get; set; }
        public string? TierCode { get; set; }
        public byte? TierRank { get; set; }
        public Guid? ReportsToPositionId { get; set; }
        public int? MaxHeadcount { get; set; }
        public string? Responsibilities { get; set; }
        public bool IsManagerial { get; set; }
        public decimal DefaultCompetencyWeightPct { get; set; } = 20m;
        public bool IsActive { get; set; } = true;
    }

    public sealed class RegisterEmployeeRequest
    {
        public string HrExternalId { get; set; } = "";
        public string FullNameEn { get; set; } = "";
        public string? FullNameAm { get; set; }
        public string? Email { get; set; }
        public Guid PrimaryUnitId { get; set; }
        public Guid? BranchId { get; set; }
        public Guid? LegalEntityId { get; set; }
        public Guid? JobPositionId { get; set; }
        public Guid? JobGradeId { get; set; }
        public string? GradeCode { get; set; }
        public Guid? SupervisorEmployeeId { get; set; }
        public string EmploymentStatus { get; set; } = "ACTIVE";
        public string EmploymentType { get; set; } = "PERMANENT";
        public string? CostCenterCode { get; set; }
        public string? WorkLocation { get; set; }
        public decimal FtePct { get; set; } = 100m;
        public DateTime? HireDate { get; set; }
        public string PreferredCalendar { get; set; } = "GC";
        public string PreferredLanguage { get; set; } = "en";
        public string? AssignmentReason { get; set; }
    }

    public sealed class TransferPromoteRequest
    {
        public Guid NewUnitId { get; set; }
        public Guid? NewBranchId { get; set; }
        public Guid? NewJobPositionId { get; set; }
        public string? NewGradeCode { get; set; }
        public Guid? NewSupervisorEmployeeId { get; set; }
        public string ChangeType { get; set; } = "TRANSFER"; // TRANSFER|PROMOTION|REASSIGNMENT
        public DateTime EffectiveFrom { get; set; } = DateTime.Today;
        public string Reason { get; set; } = "";
    }

    public sealed class ActingAssignmentRequest
    {
        public Guid UnitId { get; set; }
        public Guid? JobPositionId { get; set; }
        public Guid? SupervisorId { get; set; }
        public string AssignmentType { get; set; } = "ACTING"; // ACTING|TEMPORARY|SECONDARY
        public decimal AllocationPct { get; set; } = 100m;
        public DateTime EffectiveFrom { get; set; } = DateTime.Today;
        public DateTime? EffectiveTo { get; set; }
        public bool IsPrimaryScorecard { get; set; }
        public string Reason { get; set; } = "";
    }

    // ---- Helper logging ----
    private void RecordChange(Guid? unitId, Guid? employeeId, string changeType, string? oldVal, string? newVal, string? reason, string actor, DateTimeOffset? effectiveAt = null)
    {
        _db.OrganizationalChangeEvents.Add(new OrganizationalChangeEvent
        {
            EventId = Guid.NewGuid(),
            UnitId = unitId,
            EmployeeId = employeeId,
            ChangeType = changeType,
            OldValue = oldVal,
            NewValue = newVal,
            Reason = reason,
            EffectiveAtUtc = effectiveAt ?? DateTimeOffset.UtcNow,
            ActorUserId = actor,
            CreatedAtUtc = DateTimeOffset.UtcNow
        });
    }

    private async Task<List<Guid>> RebuildUnitSubtreePathsAsync(OrganizationalUnit root, CancellationToken ct)
    {
        var allUnits = await _db.OrganizationalUnits.Where(u => u.EffectiveTo == null).ToListAsync(ct);
        var byParent = allUnits
            .Where(u => u.ParentUnitId.HasValue)
            .GroupBy(u => u.ParentUnitId!.Value)
            .ToDictionary(g => g.Key, g => g.ToList());

        var visited = new HashSet<Guid> { root.UnitId };
        var queue = new Queue<OrganizationalUnit>();
        queue.Enqueue(root);
        var touched = new List<Guid> { root.UnitId };

        while (queue.Count > 0)
        {
            var cur = queue.Dequeue();
            if (!byParent.TryGetValue(cur.UnitId, out var children)) continue;
            foreach (var child in children)
            {
                if (!visited.Add(child.UnitId)) continue;
                child.HierarchyPathText = OrgHierarchyValidator.NormalizeHierarchyPath(cur.HierarchyPathText, child.UnitCode);
                if (child.LevelStage <= cur.LevelStage)
                    child.LevelStage = (byte)Math.Min(7, cur.LevelStage + 1);
                touched.Add(child.UnitId);
                queue.Enqueue(child);
            }
        }
        return touched;
    }

    private async Task UpdateUnitManagerHistoryAsync(Guid unitId, Guid? oldManagerId, Guid? newManagerId, string actor, string? reason, CancellationToken ct)
    {
        if (oldManagerId == newManagerId) return;
        var today = DateTime.Today;
        var openHistory = await _db.UnitManagerHistorys
            .Where(h => h.UnitId == unitId && h.EffectiveTo == null)
            .ToListAsync(ct);
        foreach (var h in openHistory)
            h.EffectiveTo = today.AddDays(-1) < h.EffectiveFrom ? h.EffectiveFrom : today.AddDays(-1);

        if (newManagerId is Guid mgr && mgr != Guid.Empty)
        {
            _db.UnitManagerHistorys.Add(new UnitManagerHistory
            {
                HistoryId = Guid.NewGuid(),
                UnitId = unitId,
                ManagerEmployeeId = mgr,
                EffectiveFrom = today,
                AppointedBy = actor,
                Reason = reason ?? "Manager assignment updated",
                CreatedAtUtc = DateTimeOffset.UtcNow
            });
        }
    }

    // ---- 1. Company Setup ----
    public async Task<LegalEntity> UpsertCompanyAsync(CompanySetupRequest req, string actor, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(req.EntityCode) || string.IsNullOrWhiteSpace(req.NameEn))
            throw new InvalidOperationException("EntityCode and NameEn are required.");
        if (!OrgHierarchyValidator.IsValidCalendarType(req.CalendarType))
            throw new InvalidOperationException($"Unsupported CalendarType '{req.CalendarType}'. Use GC or ET.");
        if (req.FiscalYearStartMonth is < 1 or > 12)
            throw new InvalidOperationException("FiscalYearStartMonth must be between 1 and 12.");

        if (req.ChiefExecutiveEmployeeId is Guid ceoId && ceoId != Guid.Empty)
        {
            bool ceoExists = await _db.Employees.AsNoTracking().AnyAsync(e => e.EmployeeId == ceoId, ct);
            if (!ceoExists) throw new InvalidOperationException("Selected Chief Executive employee does not exist.");
        }

        var entity = await _db.LegalEntitys
            .OrderByDescending(l => l.IsActive)
            .ThenBy(l => l.EntityCode)
            .FirstOrDefaultAsync(ct);

        string? oldJson = entity is null ? null : JsonSerializer.Serialize(new { entity.EntityCode, entity.NameEn, entity.CalendarType, entity.FiscalYearStartMonth });
        bool created = entity is null;

        if (entity is null)
        {
            entity = new LegalEntity
            {
                LegalEntityId = Guid.NewGuid(),
                EntityType = "Holding",
                ValidFrom = DateTime.Today,
                IsActive = true
            };
            _db.LegalEntitys.Add(entity);
        }

        entity.EntityCode = req.EntityCode.Trim().ToUpperInvariant();
        entity.NameEn = req.NameEn.Trim();
        entity.CountryCode = req.CountryCode?.Trim().ToUpperInvariant();
        entity.BaseCurrencyCode = string.IsNullOrWhiteSpace(req.BaseCurrencyCode) ? "ETB" : req.BaseCurrencyCode.Trim().ToUpperInvariant();
        entity.ReportingCurrencyCode = string.IsNullOrWhiteSpace(req.ReportingCurrencyCode) ? entity.BaseCurrencyCode : req.ReportingCurrencyCode.Trim().ToUpperInvariant();
        entity.FiscalYearStartMonth = req.FiscalYearStartMonth ?? 1;
        entity.CalendarType = req.CalendarType.Trim().ToUpperInvariant();
        entity.DefaultTimeZoneId = req.DefaultTimeZoneId?.Trim();
        entity.RegistrationNo = req.RegistrationNo?.Trim();
        entity.TaxId = req.TaxId?.Trim();
        entity.ChiefExecutiveEmployeeId = req.ChiefExecutiveEmployeeId;
        entity.Description = req.Description?.Trim();

        // Ensure root HQ OrganizationalUnit exists if none is specified
        if (req.HeadquartersUnitId is Guid hqId && hqId != Guid.Empty)
        {
            var hq = await _db.OrganizationalUnits.FirstOrDefaultAsync(u => u.UnitId == hqId, ct)
                ?? throw new InvalidOperationException("Selected Headquarters Unit does not exist.");
            hq.LegalEntityId = entity.LegalEntityId;
            entity.HeadquartersUnitId = hq.UnitId;
        }
        else if (entity.HeadquartersUnitId is null)
        {
            var existingRoot = await _db.OrganizationalUnits.FirstOrDefaultAsync(u => u.ParentUnitId == null && u.EffectiveTo == null, ct);
            if (existingRoot is null)
            {
                existingRoot = new OrganizationalUnit
                {
                    UnitId = Guid.NewGuid(),
                    UnitCode = entity.EntityCode,
                    NameEn = entity.NameEn,
                    LevelStage = 1,
                    UnitType = "ENTERPRISE",
                    UnitTier = ScoringCodes.TierCompany,
                    LegalEntityId = entity.LegalEntityId,
                    ManagerEmployeeId = req.ChiefExecutiveEmployeeId,
                    HierarchyPathText = OrgHierarchyValidator.NormalizeHierarchyPath(null, entity.EntityCode),
                    HierarchyPath = "",
                    EffectiveFrom = DateTime.Today,
                    IsActive = true,
                    CreatedAtUtc = DateTimeOffset.UtcNow,
                    CreatedBy = actor
                };
                _db.OrganizationalUnits.Add(existingRoot);
            }
            entity.HeadquartersUnitId = existingRoot.UnitId;
        }

        var newJson = JsonSerializer.Serialize(new { entity.EntityCode, entity.NameEn, entity.CalendarType, entity.FiscalYearStartMonth, entity.HeadquartersUnitId });
        RecordChange(entity.HeadquartersUnitId, entity.ChiefExecutiveEmployeeId, created ? "COMPANY_CREATED" : "COMPANY_UPDATED", oldJson, newJson, "Company setup updated", actor);
        await _db.SaveChangesAsync(ct);
        await _orgClosure.RebuildAsync(ct);
        await _audit.AppendAsync("LegalEntity", entity.LegalEntityId, created ? "COMPANY_CREATED" : "COMPANY_UPDATED", actor, oldJson, newJson, null, ct: ct);
        return entity;
    }

    // ---- 2. Multi-Branch Setup ----
    public async Task<Branch> CreateBranchAsync(BranchUpsertRequest req, string actor, CancellationToken ct = default)
    {
        var code = (req.BranchCode ?? "").Trim().ToUpperInvariant();
        if (string.IsNullOrWhiteSpace(code) || string.IsNullOrWhiteSpace(req.NameEn))
            throw new InvalidOperationException("BranchCode and NameEn are required.");
        if (!OrgHierarchyValidator.IsValidBranchType(req.BranchType))
            throw new InvalidOperationException("BranchType must be HQ, REGIONAL, or SATELLITE.");
        if (await _db.Branchs.AnyAsync(b => b.BranchCode == code, ct))
            throw new InvalidOperationException($"ERR_DUPLICATE_BRANCH: Branch code '{code}' already exists.");
        if (req.ManagerEmployeeId is Guid mgr && !await _db.Employees.AsNoTracking().AnyAsync(e => e.EmployeeId == mgr, ct))
            throw new InvalidOperationException("Assigned Branch Manager does not exist.");

        var company = await _db.LegalEntitys.AsNoTracking().OrderByDescending(l => l.IsActive).FirstOrDefaultAsync(ct);
        var branch = new Branch
        {
            BranchId = Guid.NewGuid(),
            BranchCode = code,
            NameEn = req.NameEn.Trim(),
            NameAm = req.NameAm?.Trim(),
            RegionCode = req.RegionCode?.Trim().ToUpperInvariant(),
            RegionId = req.RegionId,
            LegalEntityId = req.LegalEntityId ?? company?.LegalEntityId,
            ParentBranchId = req.ParentBranchId,
            CostCenterCode = req.CostCenterCode?.Trim(),
            Address = req.Address?.Trim(),
            TimeZoneId = req.TimeZoneId?.Trim() ?? company?.DefaultTimeZoneId ?? "Africa/Addis_Ababa",
            ManagerEmployeeId = req.ManagerEmployeeId,
            ExecutiveEmployeeId = req.ExecutiveEmployeeId,
            BranchType = string.IsNullOrWhiteSpace(req.BranchType) ? "REGIONAL" : req.BranchType.Trim().ToUpperInvariant(),
            ValidFrom = DateTime.Today,
            IsActive = true,
            CreatedAtUtc = DateTimeOffset.UtcNow,
            CreatedBy = actor
        };
        _db.Branchs.Add(branch);

        Guid? linkedUnitId = null;
        if (req.CreateLinkedOrgUnit)
        {
            var existingUnit = await _db.OrganizationalUnits.FirstOrDefaultAsync(u => u.UnitCode == code && u.EffectiveTo == null, ct);
            if (existingUnit is null)
            {
                var root = await _db.OrganizationalUnits.AsNoTracking()
                    .FirstOrDefaultAsync(u => u.UnitId == (company != null && company.HeadquartersUnitId.HasValue ? company.HeadquartersUnitId.Value : Guid.Empty), ct)
                    ?? await _db.OrganizationalUnits.AsNoTracking().FirstOrDefaultAsync(u => u.ParentUnitId == null && u.EffectiveTo == null, ct);

                var unit = new OrganizationalUnit
                {
                    UnitId = Guid.NewGuid(),
                    ParentUnitId = root?.UnitId,
                    UnitCode = code,
                    NameEn = branch.NameEn,
                    NameAm = branch.NameAm,
                    LevelStage = (byte)(root is null ? 1 : Math.Min(7, root.LevelStage + 1)),
                    UnitType = "BRANCH",
                    UnitTier = ScoringCodes.TierBranch,
                    BranchId = branch.BranchId,
                    LegalEntityId = branch.LegalEntityId,
                    ManagerEmployeeId = branch.ManagerEmployeeId,
                    RegionCode = branch.RegionCode,
                    RegionId = branch.RegionId,
                    CostCenterCode = branch.CostCenterCode,
                    HierarchyPathText = OrgHierarchyValidator.NormalizeHierarchyPath(root?.HierarchyPathText, code),
                    HierarchyPath = "",
                    EffectiveFrom = DateTime.Today,
                    IsActive = true,
                    CreatedAtUtc = DateTimeOffset.UtcNow,
                    CreatedBy = actor
                };
                _db.OrganizationalUnits.Add(unit);
                linkedUnitId = unit.UnitId;
                await UpdateUnitManagerHistoryAsync(unit.UnitId, null, branch.ManagerEmployeeId, actor, "Branch created", ct);
            }
            else
            {
                existingUnit.BranchId = branch.BranchId;
                linkedUnitId = existingUnit.UnitId;
            }
        }

        RecordChange(linkedUnitId, branch.ManagerEmployeeId, "BRANCH_CREATED", null, JsonSerializer.Serialize(new { branch.BranchCode, branch.NameEn, branch.BranchType }), "Branch setup", actor);
        await _db.SaveChangesAsync(ct);
        await _orgClosure.RebuildAsync(ct);
        await _audit.AppendAsync("Branch", branch.BranchId, "CREATED", actor, null, branch.BranchCode, null, ct: ct);
        return branch;
    }

    public async Task<Branch> UpdateBranchAsync(Guid branchId, BranchUpsertRequest req, string actor, CancellationToken ct = default)
    {
        var branch = await _db.Branchs.FirstOrDefaultAsync(b => b.BranchId == branchId, ct)
            ?? throw new KeyNotFoundException($"Branch {branchId} not found.");
        if (!OrgHierarchyValidator.IsValidBranchType(req.BranchType))
            throw new InvalidOperationException("BranchType must be HQ, REGIONAL, or SATELLITE.");
        if (req.ParentBranchId == branchId)
            throw new InvalidOperationException("ERR_BRANCH_CYCLE: A branch cannot be its own parent.");

        var oldMgr = branch.ManagerEmployeeId;
        var oldJson = JsonSerializer.Serialize(new { branch.NameEn, branch.RegionCode, branch.ManagerEmployeeId, branch.BranchType });

        branch.NameEn = string.IsNullOrWhiteSpace(req.NameEn) ? branch.NameEn : req.NameEn.Trim();
        branch.NameAm = req.NameAm?.Trim();
        branch.RegionCode = req.RegionCode?.Trim().ToUpperInvariant();
        branch.RegionId = req.RegionId;
        branch.ParentBranchId = req.ParentBranchId;
        branch.CostCenterCode = req.CostCenterCode?.Trim();
        branch.Address = req.Address?.Trim();
        branch.TimeZoneId = req.TimeZoneId?.Trim() ?? branch.TimeZoneId;
        branch.ManagerEmployeeId = req.ManagerEmployeeId;
        branch.ExecutiveEmployeeId = req.ExecutiveEmployeeId;
        branch.BranchType = string.IsNullOrWhiteSpace(req.BranchType) ? branch.BranchType : req.BranchType.Trim().ToUpperInvariant();

        var linkedUnit = await _db.OrganizationalUnits.FirstOrDefaultAsync(u => u.BranchId == branchId && u.UnitType == "BRANCH" && u.EffectiveTo == null, ct);
        if (linkedUnit is not null)
        {
            linkedUnit.NameEn = branch.NameEn;
            linkedUnit.RegionCode = branch.RegionCode;
            linkedUnit.CostCenterCode = branch.CostCenterCode;
            if (oldMgr != branch.ManagerEmployeeId)
            {
                linkedUnit.ManagerEmployeeId = branch.ManagerEmployeeId;
                await UpdateUnitManagerHistoryAsync(linkedUnit.UnitId, oldMgr, branch.ManagerEmployeeId, actor, "Branch manager updated", ct);
            }
        }

        var newJson = JsonSerializer.Serialize(new { branch.NameEn, branch.RegionCode, branch.ManagerEmployeeId, branch.BranchType });
        RecordChange(linkedUnit?.UnitId, branch.ManagerEmployeeId, "BRANCH_UPDATED", oldJson, newJson, "Branch details updated", actor);
        await _db.SaveChangesAsync(ct);
        await _audit.AppendAsync("Branch", branch.BranchId, "UPDATED", actor, oldJson, newJson, null, ct: ct);
        return branch;
    }

    // ---- 3. Organizational Units (Cycle-Safe Hierarchy) ----
    public async Task<OrganizationalUnit> CreateUnitAsync(UnitUpsertRequest req, string actor, CancellationToken ct = default)
    {
        var code = (req.UnitCode ?? "").Trim().ToUpperInvariant();
        if (string.IsNullOrWhiteSpace(code) || string.IsNullOrWhiteSpace(req.NameEn))
            throw new InvalidOperationException("UnitCode and NameEn are required.");
        if (await _db.OrganizationalUnits.AnyAsync(u => u.UnitCode == code && u.EffectiveTo == null, ct))
            throw new InvalidOperationException($"ERR_DUPLICATE_UNIT: Active unit code '{code}' already exists.");

        string? parentPath = null;
        byte stage = req.LevelStage == 0 ? (byte)1 : req.LevelStage;
        Guid? inheritedBranchId = req.BranchId;
        Guid? inheritedEntityId = req.LegalEntityId;

        if (req.ParentUnitId is Guid pid && pid != Guid.Empty)
        {
            var parent = await _db.OrganizationalUnits.AsNoTracking().FirstOrDefaultAsync(u => u.UnitId == pid && u.EffectiveTo == null, ct)
                ?? throw new InvalidOperationException("Selected Parent Unit does not exist or is archived.");
            parentPath = parent.HierarchyPathText;
            if (req.LevelStage == 0) stage = (byte)Math.Min(7, parent.LevelStage + 1);
            inheritedBranchId ??= parent.BranchId;
            inheritedEntityId ??= parent.LegalEntityId;
        }

        var tier = string.IsNullOrWhiteSpace(req.UnitTier)
            ? (req.ParentUnitId is null ? ScoringCodes.TierCompany : (req.UnitType ?? "").ToUpperInvariant() switch
            {
                "ENTERPRISE" or "COMPANY" => ScoringCodes.TierCompany,
                "BRANCH" => ScoringCodes.TierBranch,
                "DIRECTORATE" or "DIVISION" => ScoringCodes.TierDirectorate,
                "TEAM" => ScoringCodes.TierTeam,
                _ => ScoringCodes.TierDepartment
            })
            : req.UnitTier.Trim().ToUpperInvariant();

        if (!OrgHierarchyValidator.IsValidTierCode(tier))
            throw new InvalidOperationException($"Unsupported UnitTier '{tier}'.");

        if (req.ManagerEmployeeId is Guid mgr && !await _db.Employees.AsNoTracking().AnyAsync(e => e.EmployeeId == mgr, ct))
            throw new InvalidOperationException("Selected Unit Manager does not exist.");

        var unit = new OrganizationalUnit
        {
            UnitId = Guid.NewGuid(),
            ParentUnitId = req.ParentUnitId is Guid p && p != Guid.Empty ? p : null,
            UnitCode = code,
            NameEn = req.NameEn.Trim(),
            NameAm = req.NameAm?.Trim(),
            UnitType = string.IsNullOrWhiteSpace(req.UnitType) ? tier : req.UnitType.Trim().ToUpperInvariant(),
            UnitTier = tier,
            LevelStage = req.LevelStage == 0 ? OrgHierarchyValidator.DefaultRankForTier(tier) : stage,
            BranchId = inheritedBranchId,
            LegalEntityId = inheritedEntityId,
            ManagerEmployeeId = req.ManagerEmployeeId,
            RegionCode = req.RegionCode?.Trim().ToUpperInvariant(),
            CostCenterCode = req.CostCenterCode?.Trim(),
            HierarchyPathText = OrgHierarchyValidator.NormalizeHierarchyPath(parentPath, code),
            HierarchyPath = "",
            EffectiveFrom = DateTime.Today,
            IsActive = true,
            CreatedAtUtc = DateTimeOffset.UtcNow,
            CreatedBy = actor
        };

        _db.OrganizationalUnits.Add(unit);
        await UpdateUnitManagerHistoryAsync(unit.UnitId, null, unit.ManagerEmployeeId, actor, req.Reason ?? "Unit created", ct);
        RecordChange(unit.UnitId, unit.ManagerEmployeeId, "UNIT_CREATED", null, JsonSerializer.Serialize(new { unit.UnitCode, unit.NameEn, unit.UnitTier, unit.ParentUnitId }), req.Reason, actor);
        await _db.SaveChangesAsync(ct);
        await _orgClosure.RebuildAsync(ct);
        await _audit.AppendAsync("OrganizationalUnit", unit.UnitId, "CREATED", actor, null, unit.UnitCode, null, ct: ct);
        return unit;
    }

    public async Task<OrganizationalUnit> UpdateUnitAsync(Guid unitId, UnitUpsertRequest req, string actor, CancellationToken ct = default)
    {
        var unit = await _db.OrganizationalUnits.FirstOrDefaultAsync(u => u.UnitId == unitId, ct)
            ?? throw new KeyNotFoundException($"Unit {unitId} not found.");
        if (!string.IsNullOrWhiteSpace(req.UnitTier) && !OrgHierarchyValidator.IsValidTierCode(req.UnitTier))
            throw new InvalidOperationException($"Unsupported UnitTier '{req.UnitTier}'.");

        var oldMgr = unit.ManagerEmployeeId;
        var oldJson = JsonSerializer.Serialize(new { unit.NameEn, unit.UnitTier, unit.UnitType, unit.ManagerEmployeeId, unit.BranchId });

        unit.NameEn = string.IsNullOrWhiteSpace(req.NameEn) ? unit.NameEn : req.NameEn.Trim();
        unit.NameAm = req.NameAm?.Trim();
        if (!string.IsNullOrWhiteSpace(req.UnitTier)) unit.UnitTier = req.UnitTier.Trim().ToUpperInvariant();
        if (!string.IsNullOrWhiteSpace(req.UnitType)) unit.UnitType = req.UnitType.Trim().ToUpperInvariant();
        if (req.LevelStage > 0) unit.LevelStage = req.LevelStage;
        unit.RegionCode = req.RegionCode?.Trim().ToUpperInvariant();
        unit.CostCenterCode = req.CostCenterCode?.Trim();
        if (req.BranchId.HasValue) unit.BranchId = req.BranchId;
        unit.ManagerEmployeeId = req.ManagerEmployeeId;
        unit.ModifiedAtUtc = DateTimeOffset.UtcNow;
        unit.ModifiedBy = actor;

        await UpdateUnitManagerHistoryAsync(unit.UnitId, oldMgr, unit.ManagerEmployeeId, actor, req.Reason ?? "Unit updated", ct);
        var newJson = JsonSerializer.Serialize(new { unit.NameEn, unit.UnitTier, unit.UnitType, unit.ManagerEmployeeId, unit.BranchId });
        RecordChange(unit.UnitId, unit.ManagerEmployeeId, "UNIT_UPDATED", oldJson, newJson, req.Reason, actor);
        await _db.SaveChangesAsync(ct);
        await _audit.AppendAsync("OrganizationalUnit", unit.UnitId, "UPDATED", actor, oldJson, newJson, null, ct: ct);
        return unit;
    }

    public async Task<OrganizationalUnit> ReparentUnitAsync(Guid unitId, Guid? newParentUnitId, string? reason, string actor, CancellationToken ct = default)
    {
        var unit = await _db.OrganizationalUnits.FirstOrDefaultAsync(u => u.UnitId == unitId && u.EffectiveTo == null, ct)
            ?? throw new KeyNotFoundException($"Active unit {unitId} not found.");

        var allEdges = await _db.OrganizationalUnits.AsNoTracking()
            .Where(u => u.EffectiveTo == null)
            .Select(u => new { u.UnitId, u.ParentUnitId })
            .ToListAsync(ct);

        Guid? targetParentId = newParentUnitId is Guid np && np != Guid.Empty ? np : null;
        if (OrgHierarchyValidator.WouldCreateUnitCycle(allEdges.Select(e => (e.UnitId, e.ParentUnitId)), unitId, targetParentId))
            throw new InvalidOperationException("ERR_UNIT_CYCLE: Moving this unit under the selected parent would create a circular organizational hierarchy.");

        OrganizationalUnit? newParent = null;
        if (targetParentId.HasValue)
        {
            newParent = await _db.OrganizationalUnits.AsNoTracking().FirstOrDefaultAsync(u => u.UnitId == targetParentId.Value && u.EffectiveTo == null, ct)
                ?? throw new InvalidOperationException("Target Parent Unit does not exist or is archived.");
        }

        var oldState = JsonSerializer.Serialize(new { unit.ParentUnitId, unit.HierarchyPathText });
        unit.ParentUnitId = targetParentId;
        unit.HierarchyPathText = OrgHierarchyValidator.NormalizeHierarchyPath(newParent?.HierarchyPathText, unit.UnitCode);
        unit.LevelStage = newParent is null ? (byte)1 : (byte)Math.Min(7, newParent.LevelStage + 1);
        unit.ModifiedAtUtc = DateTimeOffset.UtcNow;
        unit.ModifiedBy = actor;

        await RebuildUnitSubtreePathsAsync(unit, ct);
        var newState = JsonSerializer.Serialize(new { unit.ParentUnitId, unit.HierarchyPathText });
        RecordChange(unit.UnitId, null, "UNIT_REPARENTED", oldState, newState, reason ?? "Organizational restructuring", actor);
        await _db.SaveChangesAsync(ct);
        await _orgClosure.RebuildAsync(ct);
        await _audit.AppendAsync("OrganizationalUnit", unit.UnitId, "REPARENTED", actor, oldState, newState, null, ct: ct);
        return unit;
    }

    public async Task<OrganizationalUnit> ArchiveUnitAsync(Guid unitId, string? reason, string actor, CancellationToken ct = default)
    {
        var unit = await _db.OrganizationalUnits.FirstOrDefaultAsync(u => u.UnitId == unitId && u.EffectiveTo == null, ct)
            ?? throw new KeyNotFoundException($"Active unit {unitId} not found.");
        if (await _db.OrganizationalUnits.AnyAsync(u => u.ParentUnitId == unitId && u.EffectiveTo == null && u.IsActive, ct))
            throw new InvalidOperationException("ERR_UNIT_HAS_CHILDREN: Reparent or archive child units first.");
        if (await _db.Employees.AnyAsync(e => e.PrimaryUnitId == unitId && e.EmploymentStatus == "ACTIVE", ct))
            throw new InvalidOperationException("ERR_UNIT_HAS_EMPLOYEES: Transfer active employees out of this unit before archiving.");

        unit.IsActive = false;
        unit.EffectiveTo = DateTime.Today;
        unit.ArchivedAtUtc = DateTimeOffset.UtcNow;
        unit.ModifiedAtUtc = DateTimeOffset.UtcNow;
        unit.ModifiedBy = actor;
        RecordChange(unit.UnitId, null, "UNIT_ARCHIVED", unit.UnitCode, "ARCHIVED", reason ?? "Unit archived", actor);
        await _db.SaveChangesAsync(ct);
        await _orgClosure.RebuildAsync(ct);
        await _audit.AppendAsync("OrganizationalUnit", unit.UnitId, "ARCHIVED", actor, unit.UnitCode, "ARCHIVED", null, ct: ct);
        return unit;
    }

    // ---- 4. Positions & Reporting Structure ----
    public async Task<JobPosition> UpsertPositionAsync(Guid? positionId, PositionUpsertRequest req, string actor, CancellationToken ct = default)
    {
        var code = (req.PositionCode ?? "").Trim().ToUpperInvariant();
        if (string.IsNullOrWhiteSpace(code) || string.IsNullOrWhiteSpace(req.TitleEn))
            throw new InvalidOperationException("PositionCode and TitleEn are required.");
        if (!string.IsNullOrWhiteSpace(req.TierCode) && !OrgHierarchyValidator.IsValidTierCode(req.TierCode))
            throw new InvalidOperationException($"Unsupported TierCode '{req.TierCode}'.");

        var allPos = await _db.JobPositions.AsNoTracking()
            .Select(p => new { p.JobPositionId, p.ReportsToPositionId })
            .ToListAsync(ct);

        Guid currentId = positionId ?? Guid.NewGuid();
        if (OrgHierarchyValidator.WouldCreatePositionCycle(allPos.Select(p => (p.JobPositionId, p.ReportsToPositionId)), currentId, req.ReportsToPositionId))
            throw new InvalidOperationException("ERR_POSITION_CYCLE: Reporting line would create a circular position hierarchy.");

        JobPosition? pos;
        bool isNew = positionId is null || positionId == Guid.Empty;
        if (isNew)
        {
            if (await _db.JobPositions.AnyAsync(p => p.PositionCode == code, ct))
                throw new InvalidOperationException($"ERR_DUPLICATE_POSITION: Position code '{code}' already exists.");
            pos = new JobPosition { JobPositionId = currentId };
            _db.JobPositions.Add(pos);
        }
        else
        {
            pos = await _db.JobPositions.FirstOrDefaultAsync(p => p.JobPositionId == positionId!.Value, ct)
                ?? throw new KeyNotFoundException($"Position {positionId} not found.");
        }

        pos.PositionCode = code;
        pos.TitleEn = req.TitleEn.Trim();
        pos.TitleAm = req.TitleAm?.Trim();
        pos.JobFamilyId = req.JobFamilyId;
        pos.TierCode = string.IsNullOrWhiteSpace(req.TierCode) ? null : req.TierCode.Trim().ToUpperInvariant();
        pos.TierRank = req.TierRank ?? (pos.TierCode is null ? null : OrgHierarchyValidator.DefaultRankForTier(pos.TierCode));
        pos.ReportsToPositionId = req.ReportsToPositionId is Guid rtp && rtp != Guid.Empty ? rtp : null;
        pos.MaxHeadcount = req.MaxHeadcount;
        pos.Responsibilities = req.Responsibilities?.Trim();
        pos.IsManagerial = req.IsManagerial;
        pos.DefaultCompetencyWeightPct = Math.Clamp(req.DefaultCompetencyWeightPct, 0, 100);
        pos.IsActive = req.IsActive;

        await _db.SaveChangesAsync(ct);
        await _audit.AppendAsync("JobPosition", pos.JobPositionId, isNew ? "CREATED" : "UPDATED", actor, null, pos.PositionCode, null, ct: ct);
        return pos;
    }

    // ---- 5. Employee Registration & Lifecycle (Transfer, Promotion, Acting) ----
    public async Task<Employee> RegisterEmployeeAsync(RegisterEmployeeRequest req, string actor, CancellationToken ct = default)
    {
        var extId = (req.HrExternalId ?? "").Trim().ToUpperInvariant();
        if (string.IsNullOrWhiteSpace(extId) || string.IsNullOrWhiteSpace(req.FullNameEn))
            throw new InvalidOperationException("HrExternalId and FullNameEn are required.");
        if (!OrgHierarchyValidator.IsValidEmploymentStatus(req.EmploymentStatus))
            throw new InvalidOperationException($"Invalid EmploymentStatus '{req.EmploymentStatus}'.");
        if (await _db.Employees.AnyAsync(e => e.HrExternalId == extId, ct))
            throw new InvalidOperationException($"ERR_DUPLICATE_EMPLOYEE: HR External ID '{extId}' already exists.");

        var unit = await _db.OrganizationalUnits.AsNoTracking().FirstOrDefaultAsync(u => u.UnitId == req.PrimaryUnitId && u.IsActive && u.EffectiveTo == null, ct)
            ?? throw new InvalidOperationException("PrimaryUnitId must refer to an active organizational unit.");

        if (req.SupervisorEmployeeId is Guid supId && supId != Guid.Empty)
        {
            if (!await _db.Employees.AsNoTracking().AnyAsync(e => e.EmployeeId == supId && e.EmploymentStatus == "ACTIVE", ct))
                throw new InvalidOperationException("Assigned supervisor must be an active employee.");
        }

        if (req.JobPositionId is Guid posId && posId != Guid.Empty)
        {
            if (!await _db.JobPositions.AsNoTracking().AnyAsync(p => p.JobPositionId == posId && p.IsActive, ct))
                throw new InvalidOperationException("Assigned job position does not exist or is inactive.");
        }

        var useTx = _db.Database.IsRelational();
        await using var tx = useTx ? await _db.Database.BeginTransactionAsync(ct) : null;

        var emp = new Employee
        {
            EmployeeId = Guid.NewGuid(),
            HrExternalId = extId,
            FullNameEn = req.FullNameEn.Trim(),
            FullNameAm = req.FullNameAm?.Trim(),
            Email = req.Email?.Trim().ToLowerInvariant(),
            PrimaryUnitId = unit.UnitId,
            BranchId = req.BranchId ?? unit.BranchId,
            LegalEntityId = req.LegalEntityId ?? unit.LegalEntityId,
            JobPositionId = req.JobPositionId,
            JobGradeId = req.JobGradeId,
            GradeCode = req.GradeCode?.Trim().ToUpperInvariant(),
            SupervisorEmployeeId = req.SupervisorEmployeeId is Guid s && s != Guid.Empty ? s : null,
            EmploymentStatus = req.EmploymentStatus.Trim().ToUpperInvariant(),
            EmploymentType = string.IsNullOrWhiteSpace(req.EmploymentType) ? "PERMANENT" : req.EmploymentType.Trim().ToUpperInvariant(),
            CostCenterCode = req.CostCenterCode?.Trim() ?? unit.CostCenterCode,
            WorkLocation = req.WorkLocation?.Trim(),
            FtePct = Math.Clamp(req.FtePct <= 0 ? 100m : req.FtePct, 1m, 100m),
            HireDate = req.HireDate ?? DateTime.Today,
            PreferredCalendar = string.IsNullOrWhiteSpace(req.PreferredCalendar) ? "GC" : req.PreferredCalendar.Trim().ToUpperInvariant(),
            PreferredLanguage = string.IsNullOrWhiteSpace(req.PreferredLanguage) ? "en" : req.PreferredLanguage.Trim().ToLowerInvariant(),
            ValidFrom = req.HireDate ?? DateTime.Today,
            CreatedAtUtc = DateTimeOffset.UtcNow
        };
        _db.Employees.Add(emp);

        _db.EmployeeAssignments.Add(new EmployeeAssignment
        {
            AssignmentId = Guid.NewGuid(),
            EmployeeId = emp.EmployeeId,
            UnitId = unit.UnitId,
            JobPositionId = emp.JobPositionId,
            SupervisorId = emp.SupervisorEmployeeId,
            AssignmentType = ScoringCodes.AssignmentPrimary,
            IsActing = false,
            AllocationPct = 100m,
            IsPrimaryScorecard = true,
            EffectiveFrom = emp.HireDate ?? DateTime.Today,
            AssignmentReason = req.AssignmentReason ?? "Initial registration",
            CreatedAtUtc = DateTimeOffset.UtcNow,
            CreatedBy = actor
        });

        RecordChange(unit.UnitId, emp.EmployeeId, "EMPLOYEE_REGISTERED", null,
            JsonSerializer.Serialize(new { emp.HrExternalId, emp.FullNameEn, emp.PrimaryUnitId, emp.JobPositionId, emp.SupervisorEmployeeId }),
            req.AssignmentReason ?? "Initial onboarding", actor);

        await _db.SaveChangesAsync(ct);
        if (tx is not null) await tx.CommitAsync(ct);
        await _audit.AppendAsync("Employee", emp.EmployeeId, "REGISTERED", actor, null, emp.HrExternalId, null, ct: ct);
        return emp;
    }

    public async Task<EmployeeAssignment> TransferOrPromoteAsync(Guid employeeId, TransferPromoteRequest req, string actor, CancellationToken ct = default)
    {
        var emp = await _db.Employees.FirstOrDefaultAsync(e => e.EmployeeId == employeeId, ct)
            ?? throw new KeyNotFoundException($"Employee {employeeId} not found.");
        var targetUnit = await _db.OrganizationalUnits.AsNoTracking()
            .FirstOrDefaultAsync(u => u.UnitId == req.NewUnitId && u.IsActive && u.EffectiveTo == null, ct)
            ?? throw new InvalidOperationException("Target unit must exist and be active.");

        if (req.NewSupervisorEmployeeId is Guid newSup && newSup != Guid.Empty)
        {
            if (newSup == employeeId)
                throw new InvalidOperationException("ERR_SELF_SUPERVISOR: An employee cannot report to themselves.");
            var allEdges = await _db.Employees.AsNoTracking()
                .Where(e => e.EmploymentStatus == "ACTIVE")
                .Select(e => new { e.EmployeeId, e.SupervisorEmployeeId })
                .ToListAsync(ct);
            if (OrgHierarchyValidator.WouldCreateSupervisorCycle(allEdges.Select(e => (e.EmployeeId, e.SupervisorEmployeeId)), employeeId, newSup))
                throw new InvalidOperationException("ERR_SUPERVISOR_CYCLE: Assigning this supervisor would create a circular reporting line.");
            if (!allEdges.Any(e => e.EmployeeId == newSup))
                throw new InvalidOperationException("Selected supervisor must be an active employee.");
        }

        if (req.NewJobPositionId is Guid newPos && newPos != Guid.Empty)
        {
            if (!await _db.JobPositions.AsNoTracking().AnyAsync(p => p.JobPositionId == newPos && p.IsActive, ct))
                throw new InvalidOperationException("Selected position does not exist or is inactive.");
        }

        var useTx = _db.Database.IsRelational();
        await using var tx = useTx ? await _db.Database.BeginTransactionAsync(ct) : null;

        var effectiveDate = req.EffectiveFrom == default ? DateTime.Today : req.EffectiveFrom.Date;
        var closeDate = effectiveDate.AddDays(-1);
        var oldJson = JsonSerializer.Serialize(new { emp.PrimaryUnitId, emp.BranchId, emp.JobPositionId, emp.GradeCode, emp.SupervisorEmployeeId });

        // Preserve historical assignments: close active PRIMARY rows cleanly instead of overwriting
        var activePrimaries = await _db.EmployeeAssignments
            .Where(a => a.EmployeeId == employeeId && a.AssignmentType == ScoringCodes.AssignmentPrimary && a.EffectiveTo == null)
            .ToListAsync(ct);
        foreach (var prev in activePrimaries)
        {
            prev.EffectiveTo = closeDate < prev.EffectiveFrom ? prev.EffectiveFrom : closeDate;
            prev.EndedReason = string.IsNullOrWhiteSpace(req.Reason) ? req.ChangeType.ToUpperInvariant() : req.Reason.Trim();
        }

        // Update current Employee snapshot fields
        emp.PrimaryUnitId = targetUnit.UnitId;
        emp.BranchId = req.NewBranchId ?? targetUnit.BranchId ?? emp.BranchId;
        emp.JobPositionId = req.NewJobPositionId ?? emp.JobPositionId;
        emp.GradeCode = string.IsNullOrWhiteSpace(req.NewGradeCode) ? emp.GradeCode : req.NewGradeCode.Trim().ToUpperInvariant();
        emp.SupervisorEmployeeId = req.NewSupervisorEmployeeId is Guid ns && ns != Guid.Empty ? ns : null;
        emp.ModifiedAtUtc = DateTimeOffset.UtcNow;

        var nextAssignment = new EmployeeAssignment
        {
            AssignmentId = Guid.NewGuid(),
            EmployeeId = emp.EmployeeId,
            UnitId = targetUnit.UnitId,
            JobPositionId = emp.JobPositionId,
            SupervisorId = emp.SupervisorEmployeeId,
            AssignmentType = ScoringCodes.AssignmentPrimary,
            IsActing = false,
            AllocationPct = 100m,
            IsPrimaryScorecard = true,
            EffectiveFrom = effectiveDate,
            AssignmentReason = $"{req.ChangeType.ToUpperInvariant()}: {req.Reason}".Trim(),
            CreatedAtUtc = DateTimeOffset.UtcNow,
            CreatedBy = actor
        };
        _db.EmployeeAssignments.Add(nextAssignment);

        var newJson = JsonSerializer.Serialize(new { emp.PrimaryUnitId, emp.BranchId, emp.JobPositionId, emp.GradeCode, emp.SupervisorEmployeeId });
        RecordChange(targetUnit.UnitId, emp.EmployeeId, $"EMPLOYEE_{req.ChangeType.ToUpperInvariant()}", oldJson, newJson, req.Reason, actor, new DateTimeOffset(effectiveDate, TimeSpan.Zero));
        await _db.SaveChangesAsync(ct);
        if (tx is not null) await tx.CommitAsync(ct);
        await _audit.AppendAsync("Employee", emp.EmployeeId, req.ChangeType.ToUpperInvariant(), actor, oldJson, newJson, null, ct: ct);
        return nextAssignment;
    }

    public async Task<EmployeeAssignment> CreateActingOrSecondaryAssignmentAsync(Guid employeeId, ActingAssignmentRequest req, string actor, CancellationToken ct = default)
    {
        var type = (req.AssignmentType ?? "ACTING").Trim().ToUpperInvariant();
        var errors = OrgHierarchyValidator.ValidateAssignment(type, req.EffectiveFrom, req.EffectiveTo, req.AllocationPct, employeeId, req.UnitId, req.SupervisorId);
        if (errors.Count > 0) throw new InvalidOperationException(string.Join(" ", errors));
        if (type == ScoringCodes.AssignmentPrimary)
            throw new InvalidOperationException("Use the Transfer/Promote workflow to change a PRIMARY assignment while preserving history.");

        if (!await _db.Employees.AsNoTracking().AnyAsync(e => e.EmployeeId == employeeId, ct))
            throw new KeyNotFoundException($"Employee {employeeId} not found.");
        if (!await _db.OrganizationalUnits.AsNoTracking().AnyAsync(u => u.UnitId == req.UnitId && u.IsActive && u.EffectiveTo == null, ct))
            throw new InvalidOperationException("Selected unit does not exist or is inactive.");

        if (req.SupervisorId is Guid supId && supId != Guid.Empty)
        {
            var allEdges = await _db.Employees.AsNoTracking()
                .Where(e => e.EmploymentStatus == "ACTIVE")
                .Select(e => new { e.EmployeeId, e.SupervisorEmployeeId })
                .ToListAsync(ct);
            if (OrgHierarchyValidator.WouldCreateSupervisorCycle(allEdges.Select(e => (e.EmployeeId, e.SupervisorEmployeeId)), employeeId, supId))
                throw new InvalidOperationException("ERR_SUPERVISOR_CYCLE: Supervisor link would introduce a circular reporting loop.");
        }

        var assignment = new EmployeeAssignment
        {
            AssignmentId = Guid.NewGuid(),
            EmployeeId = employeeId,
            UnitId = req.UnitId,
            JobPositionId = req.JobPositionId,
            SupervisorId = req.SupervisorId is Guid s && s != Guid.Empty ? s : null,
            AssignmentType = type,
            IsActing = type is "ACTING" or "TEMPORARY",
            AllocationPct = req.AllocationPct,
            IsPrimaryScorecard = req.IsPrimaryScorecard,
            EffectiveFrom = req.EffectiveFrom.Date,
            EffectiveTo = req.EffectiveTo?.Date,
            AssignmentReason = req.Reason?.Trim(),
            CreatedAtUtc = DateTimeOffset.UtcNow,
            CreatedBy = actor
        };
        _db.EmployeeAssignments.Add(assignment);
        RecordChange(req.UnitId, employeeId, $"ASSIGNMENT_{type}_STARTED", null,
            JsonSerializer.Serialize(new { assignment.UnitId, assignment.JobPositionId, assignment.SupervisorId, assignment.EffectiveFrom, assignment.EffectiveTo }),
            req.Reason, actor);
        await _db.SaveChangesAsync(ct);
        await _audit.AppendAsync("EmployeeAssignment", assignment.AssignmentId, $"CREATED_{type}", actor, null, $"{employeeId}@{req.UnitId}", null, ct: ct);
        return assignment;
    }

    public async Task<EmployeeAssignment> EndAssignmentAsync(Guid assignmentId, DateTime effectiveTo, string? reason, string actor, CancellationToken ct = default)
    {
        var a = await _db.EmployeeAssignments.FirstOrDefaultAsync(x => x.AssignmentId == assignmentId, ct)
            ?? throw new KeyNotFoundException($"Assignment {assignmentId} not found.");
        if (effectiveTo.Date < a.EffectiveFrom.Date)
            throw new InvalidOperationException("EffectiveTo cannot be earlier than EffectiveFrom.");
        a.EffectiveTo = effectiveTo.Date;
        a.EndedReason = string.IsNullOrWhiteSpace(reason) ? "Ended by administrator" : reason.Trim();
        RecordChange(a.UnitId, a.EmployeeId, "ASSIGNMENT_ENDED", a.AssignmentType, effectiveTo.ToString("yyyy-MM-dd"), a.EndedReason, actor);
        await _db.SaveChangesAsync(ct);
        await _audit.AppendAsync("EmployeeAssignment", a.AssignmentId, "ENDED", actor, a.AssignmentType, a.EndedReason, null, ct: ct);
        return a;
    }

    // ---- 6. Readiness & Integrity Diagnostics ----
    public sealed record IntegrityReport(
        int UnitCycleCount,
        IReadOnlyList<Guid> CyclicUnitIds,
        int SupervisorCycleCount,
        IReadOnlyList<Guid> CyclicEmployeeIds,
        int PositionCycleCount,
        IReadOnlyList<Guid> CyclicPositionIds,
        int ActiveEmployeesMissingPrimaryAssignment,
        int OrphanedEmployeesCount,
        int ExpiredActiveActingAssignments,
        int VacantManagerialUnitsCount,
        OrgHierarchyValidator.SetupReadinessSummary Readiness);

    public async Task<IntegrityReport> ValidateHierarchyIntegrityAsync(CancellationToken ct = default)
    {
        var hasCompany = await _db.LegalEntitys.AsNoTracking().AnyAsync(l => l.IsActive, ct);
        var branchCount = await _db.Branchs.AsNoTracking().CountAsync(b => b.IsActive, ct);
        var units = await _db.OrganizationalUnits.AsNoTracking()
            .Where(u => u.EffectiveTo == null && u.IsActive)
            .Select(u => new { u.UnitId, u.ParentUnitId, u.UnitTier, u.ManagerEmployeeId })
            .ToListAsync(ct);
        var unitIds = units.Select(u => u.UnitId).ToHashSet();

        var positions = await _db.JobPositions.AsNoTracking()
            .Where(p => p.IsActive)
            .Select(p => new { p.JobPositionId, p.ReportsToPositionId })
            .ToListAsync(ct);

        var activeEmps = await _db.Employees.AsNoTracking()
            .Where(e => e.EmploymentStatus == "ACTIVE")
            .Select(e => new { e.EmployeeId, e.PrimaryUnitId, e.SupervisorEmployeeId })
            .ToListAsync(ct);

        var activePrimaryEmpIds = (await _db.EmployeeAssignments.AsNoTracking()
            .Where(a => a.AssignmentType == ScoringCodes.AssignmentPrimary && a.EffectiveTo == null)
            .Select(a => a.EmployeeId)
            .Distinct()
            .ToListAsync(ct)).ToHashSet();

        var today = DateTime.Today;
        var expiredActing = await _db.EmployeeAssignments.AsNoTracking()
            .CountAsync(a => a.IsActing && a.EffectiveTo != null && a.EffectiveTo < today, ct);

        var unitCycles = OrgHierarchyValidator.FindCycles(units.Select(u => (u.UnitId, u.ParentUnitId)));
        var supCycles = OrgHierarchyValidator.FindCycles(activeEmps.Select(e => (e.EmployeeId, e.SupervisorEmployeeId)));
        var posCycles = OrgHierarchyValidator.FindCycles(positions.Select(p => (p.JobPositionId, p.ReportsToPositionId)));

        int withPrimary = activeEmps.Count(e => activePrimaryEmpIds.Contains(e.EmployeeId));
        int orphaned = activeEmps.Count(e => e.PrimaryUnitId is null || !unitIds.Contains(e.PrimaryUnitId.Value));
        int vacantMgrs = units.Count(u => u.ManagerEmployeeId is null && u.UnitTier is not null and not "COMPANY");
        bool hasCycle = await _db.PlanningCycles.AsNoTracking().AnyAsync(c => c.Status == "ACTIVE" || c.Status == "APPROVED", ct);

        var readiness = OrgHierarchyValidator.EvaluateSetupReadiness(new OrgHierarchyValidator.SetupReadinessInput(
            HasCompanyProfile: hasCompany,
            BranchCount: branchCount,
            ActiveUnitCount: units.Count,
            PositionCount: positions.Count,
            ActiveEmployeeCount: activeEmps.Count,
            EmployeesWithPrimaryAssignment: withPrimary,
            UnitCycleCount: unitCycles.Count,
            SupervisorCycleCount: supCycles.Count,
            PositionCycleCount: posCycles.Count,
            HasActiveOrReadyCycle: hasCycle));

        return new IntegrityReport(
            unitCycles.Count, unitCycles,
            supCycles.Count, supCycles,
            posCycles.Count, posCycles,
            activeEmps.Count - withPrimary,
            orphaned,
            expiredActing,
            vacantMgrs,
            readiness);
    }
}
