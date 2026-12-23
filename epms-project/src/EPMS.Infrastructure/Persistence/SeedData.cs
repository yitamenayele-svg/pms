using System.Security.Cryptography;
using EPMS.Domain;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace EPMS.Infrastructure.Persistence;

/// <summary>
/// Idempotent first-run seed (Spec §16): roles, admin + demo users, ENT→branch org skeleton, job catalog,
/// one planning cycle with monthly + formal periods, the four BSC perspectives, sample objectives/KPIs,
/// system policies, Ethiopian holidays and a welcome announcement. Safe to run on every start.
/// </summary>
public static class SeedData
{
    public static async Task SeedAsync(EpmsDbContext db, UserManager<IdentityUser> users, RoleManager<IdentityRole> roles, IConfiguration config, CancellationToken ct = default)
    {
        foreach (var role in new[] {
                     ScoringCodes.RoleSystemAdmin, ScoringCodes.RoleDirectorGeneral, ScoringCodes.RoleDeputyDirectorGeneral,
                     ScoringCodes.RolePlanningDirector, ScoringCodes.RoleBranchManager, ScoringCodes.RoleDirector,
                     ScoringCodes.RoleDepartmentHead, ScoringCodes.RoleTeamLeader, ScoringCodes.RoleManager,
                     ScoringCodes.RoleEmployee, ScoringCodes.RoleAuditor, ScoringCodes.RoleHrOfficer })
            if (!await roles.RoleExistsAsync(role)) await roles.CreateAsync(new IdentityRole(role));

        var now = DateTimeOffset.UtcNow;
        // --- Org skeleton: ENT root + Hawassa & Addis Ababa branches (HR sync is authoritative in production, Spec §16.2) ---
        if (!await db.OrganizationalUnits.AnyAsync(ct))
        {
            var ent = new OrganizationalUnit { UnitCode = "ENT", NameEn = "Ethiopian Pharmaceutical Supply Service", LevelStage = 1, UnitType = "ENTERPRISE", UnitTier = ScoringCodes.TierCompany, HierarchyPathText = "ENT/", EffectiveFrom = now.Date, CreatedAtUtc = now, CreatedBy = "seed" };
            var haw = new OrganizationalUnit { UnitCode = "HAW", NameEn = "Hawassa Branch", LevelStage = 2, UnitType = "BRANCH", UnitTier = ScoringCodes.TierBranch, ParentUnitId = ent.UnitId, HierarchyPathText = "ENT.HAW/", RegionCode = "SIDAMA", EffectiveFrom = now.Date, CreatedAtUtc = now, CreatedBy = "seed" };
            var add = new OrganizationalUnit { UnitCode = "ADD", NameEn = "Addis Ababa Central Hub", LevelStage = 2, UnitType = "BRANCH", UnitTier = ScoringCodes.TierBranch, ParentUnitId = ent.UnitId, HierarchyPathText = "ENT.ADD/", RegionCode = "ADDIS", EffectiveFrom = now.Date, CreatedAtUtc = now, CreatedBy = "seed" };
            db.OrganizationalUnits.AddRange(ent, haw, add);
            await db.SaveChangesAsync(ct);
        }
        var entUnit = await db.OrganizationalUnits.FirstAsync(u => u.UnitCode == "ENT", ct);
        var hawUnit = await db.OrganizationalUnits.FirstAsync(u => u.UnitCode == "HAW", ct);
        var addUnit = await db.OrganizationalUnits.FirstOrDefaultAsync(u => u.UnitCode == "ADD", ct) ?? hawUnit;
        if (string.IsNullOrWhiteSpace(entUnit.UnitTier)) { entUnit.UnitTier = ScoringCodes.TierCompany; }
        if (string.IsNullOrWhiteSpace(hawUnit.UnitTier)) { hawUnit.UnitTier = ScoringCodes.TierBranch; }
        if (string.IsNullOrWhiteSpace(addUnit.UnitTier)) { addUnit.UnitTier = ScoringCodes.TierBranch; }

        if (!await db.LegalEntitys.AnyAsync(ct))
        {
            var company = new LegalEntity
            {
                EntityCode = "EPSS", NameEn = entUnit.NameEn, CountryCode = "ET",
                BaseCurrencyCode = "ETB", ReportingCurrencyCode = "ETB", EntityType = "Holding",
                FiscalYearStartMonth = 1, CalendarType = "GC", DefaultTimeZoneId = "Africa/Addis_Ababa",
                HeadquartersUnitId = entUnit.UnitId, ValidFrom = now.Date, IsActive = true
            };
            db.LegalEntitys.Add(company);
            await db.SaveChangesAsync(ct);
            entUnit.LegalEntityId ??= company.LegalEntityId;
        }
        var primaryCompany = await db.LegalEntitys.FirstAsync(ct);
        if (!await db.Branchs.AnyAsync(ct))
        {
            var hqBranch = new Branch { BranchCode = "HQ", NameEn = "Headquarters", RegionCode = "ADDIS", LegalEntityId = primaryCompany.LegalEntityId, BranchType = "HQ", TimeZoneId = "Africa/Addis_Ababa", ValidFrom = now.Date, IsActive = true, CreatedAtUtc = now, CreatedBy = "seed" };
            var hawBranch = new Branch { BranchCode = "HAW", NameEn = hawUnit.NameEn, RegionCode = "SIDAMA", LegalEntityId = primaryCompany.LegalEntityId, BranchType = "REGIONAL", TimeZoneId = "Africa/Addis_Ababa", ValidFrom = now.Date, IsActive = true, CreatedAtUtc = now, CreatedBy = "seed" };
            var addBranch = new Branch { BranchCode = "ADD", NameEn = addUnit.NameEn, RegionCode = "ADDIS", LegalEntityId = primaryCompany.LegalEntityId, BranchType = "REGIONAL", TimeZoneId = "Africa/Addis_Ababa", ValidFrom = now.Date, IsActive = true, CreatedAtUtc = now, CreatedBy = "seed" };
            db.Branchs.AddRange(hqBranch, hawBranch, addBranch);
            await db.SaveChangesAsync(ct);
            hawUnit.BranchId ??= hawBranch.BranchId;
            addUnit.BranchId ??= addBranch.BranchId;
        }
        await db.SaveChangesAsync(ct);

        // --- Job catalog ---
        if (!await db.JobFamilies.AnyAsync(ct))
        {
            db.JobFamilies.Add(new JobFamily { FamilyCode = "OPS", NameEn = "Operational / Individual Contributor", BetaResultsPct = 80, BetaCompetencyPct = 20, BetaMultiRaterPct = 0, IsActive = true });
            db.JobFamilies.Add(new JobFamily { FamilyCode = "MGR", NameEn = "Supervisory / Managerial", BetaResultsPct = 70, BetaCompetencyPct = 20, BetaMultiRaterPct = 10, IsActive = true });
            await db.SaveChangesAsync(ct);
        }
        var opsFamily = await db.JobFamilies.FirstAsync(f => f.FamilyCode == "OPS", ct);
        if (!await db.JobPositions.AnyAsync(ct))
        {
            db.JobPositions.Add(new JobPosition { PositionCode = "STO-01", TitleEn = "Storekeeper", JobFamilyId = opsFamily.JobFamilyId, IsManagerial = false, DefaultCompetencyWeightPct = 20, IsActive = true });
            db.JobPositions.Add(new JobPosition { PositionCode = "BRM-01", TitleEn = "Branch Manager", JobFamilyId = opsFamily.JobFamilyId, IsManagerial = true, DefaultCompetencyWeightPct = 20, IsActive = true });
            await db.SaveChangesAsync(ct);
        }

        // --- Demo employees (manager + employee) ---
        Employee Emp(string ext, string name, string email, Guid unit, Guid? sup) => new()
        {
            HrExternalId = ext, FullNameEn = name, Email = email, EmploymentStatus = "ACTIVE",
            PrimaryUnitId = unit, SupervisorEmployeeId = sup, PreferredCalendar = "GC", PreferredLanguage = "en", CreatedAtUtc = now
        };
        if (!await db.Employees.AnyAsync(ct))
        {
            var mgr = Emp("EPSS-9001", "Selam Tesfaye (Demo Manager)", "manager@epss.local", hawUnit.UnitId, null);
            var emp = Emp("EPSS-9002", "Dawit Bekele (Demo Employee)", "employee@epss.local", hawUnit.UnitId, mgr.EmployeeId);
            var adminEmp = Emp("EPSS-9000", "System Administrator", "admin@epss.local", entUnit.UnitId, null);
            db.Employees.AddRange(adminEmp, mgr, emp);
            await db.SaveChangesAsync(ct);
            db.EmployeeAssignments.AddRange(
                new EmployeeAssignment { EmployeeId = adminEmp.EmployeeId, UnitId = entUnit.UnitId, AssignmentType = "PRIMARY", AllocationPct = 100, IsPrimaryScorecard = true, EffectiveFrom = now.Date, CreatedAtUtc = now, CreatedBy = "seed" },
                new EmployeeAssignment { EmployeeId = mgr.EmployeeId, UnitId = hawUnit.UnitId, AssignmentType = "PRIMARY", AllocationPct = 100, IsPrimaryScorecard = true, EffectiveFrom = now.Date, CreatedAtUtc = now, CreatedBy = "seed" },
                new EmployeeAssignment { EmployeeId = emp.EmployeeId, UnitId = hawUnit.UnitId, SupervisorId = mgr.EmployeeId, AssignmentType = "PRIMARY", AllocationPct = 100, IsPrimaryScorecard = true, EffectiveFrom = now.Date, CreatedAtUtc = now, CreatedBy = "seed" });
            await db.SaveChangesAsync(ct);
        }
        var adminEmployee = await db.Employees.FirstAsync(e => e.HrExternalId == "EPSS-9000", ct);
        var mgrEmp = await db.Employees.FirstAsync(e => e.HrExternalId == "EPSS-9001", ct);
        var demoEmp = await db.Employees.FirstAsync(e => e.HrExternalId == "EPSS-9002", ct);

        // --- Identity users: admin (SystemAdmin), manager, employee demo accounts ---
        async Task EnsureUser(string email, string password, string role, Guid? employeeId, string pathPrefix)
        {
            var user = await users.FindByEmailAsync(email);
            if (user is null)
            {
                user = new IdentityUser { UserName = email, Email = email, EmailConfirmed = true };
                var created = await users.CreateAsync(user, password);
                if (!created.Succeeded) throw new InvalidOperationException($"Seed user {email} failed: {string.Join(';', created.Errors.Select(e => e.Description))}");
                await users.AddToRoleAsync(user, role);
            }
            if (!await db.AspNetUserLinks.AnyAsync(l => l.UserId == user.Id, ct))
            {
                db.AspNetUserLinks.Add(new AspNetUserLink { UserId = user.Id, EmployeeId = employeeId, AuthorizedOrgPathPrefix = pathPrefix, ScopeLevelStageMax = 7, IsDelegationContext = false });
                await db.SaveChangesAsync(ct);
            }
            if (!await db.RoleScopeAssignments.AnyAsync(r => r.UserId == user.Id, ct))
            {
                db.RoleScopeAssignments.Add(new RoleScopeAssignment { UserId = user.Id, RoleName = role, ScopeUnitId = hawUnit.UnitId, ScopePathPrefix = pathPrefix, EffectiveFrom = now.DateTime, GrantedBy = "seed" });
                await db.SaveChangesAsync(ct);
            }
        }
        bool allowDefaults = bool.TryParse(config["Epms:AllowDefaultSeedPasswords"], out var ad) && ad;
        var generated = new List<string>();
        string ResolvePassword(string? configured, string devDefault, string label)
        {
            if (!string.IsNullOrWhiteSpace(configured) && !string.Equals(configured, devDefault, StringComparison.Ordinal))
                return configured!;
            if (allowDefaults) return devDefault;
            string random = GeneratePassword();
            generated.Add($"{label} = {random}");
            return random;
        }
        string adminPw = ResolvePassword(config["Epms:SeedAdminPassword"], "Admin@123", "admin@epss.local");
        string demoPw = ResolvePassword(config["Epms:SeedDemoPassword"], "Demo@123", "manager@epss.local / employee@epss.local");
        await EnsureUser("admin@epss.local", adminPw, ScoringCodes.RoleSystemAdmin, adminEmployee.EmployeeId, "ENT/");
        await EnsureUser("manager@epss.local", demoPw, ScoringCodes.RoleManager, mgrEmp.EmployeeId, "ENT.HAW/");
        await EnsureUser("employee@epss.local", demoPw, ScoringCodes.RoleEmployee, demoEmp.EmployeeId, "ENT.HAW/");
        if (generated.Count > 0)
        {
            try
            {
                string dir = Path.Combine(AppContext.BaseDirectory, "App_Data");
                Directory.CreateDirectory(dir);
                string file = Path.Combine(dir, "initial-seed-passwords.txt");
                await File.AppendAllTextAsync(file,
                    $"EPMS first-run credentials generated {DateTimeOffset.UtcNow:o} — sign in and change these passwords immediately, then DELETE this file:{Environment.NewLine}{string.Join(Environment.NewLine, generated)}{Environment.NewLine}",
                    ct);
            }
            catch { }
        }

        static string GeneratePassword()
        {
            const string alphabet = "ABCDEFGHJKLMNPQRSTUVWXYZabcdefghijkmnpqrstuvwxyz23456789";
            var bytes = RandomNumberGenerator.GetBytes(16);
            var sb = new System.Text.StringBuilder("Aa1!");
            foreach (var b in bytes) sb.Append(alphabet[b % alphabet.Length]);
            return sb.ToString();
        }

        // --- Planning cycle + periods (months M01-M12, quarters, semiannual, 9M, annual) ---
        PlanningCycle cycle;
        var year = DateTime.UtcNow.Year;
        if (!await db.PlanningCycles.AnyAsync(ct))
        {
            cycle = new PlanningCycle
            {
                FiscalYearLabel = year.ToString(), CalendarType = "GC",
                PlanCode = $"STRAT-{year}", PlanType = "STRATEGIC_PLAN", OwnerUnitId = entUnit.UnitId,
                Description = $"Enterprise Strategic Balanced Scorecard Plan for FY {year}",
                VersionNo = 1, ActivatedAtUtc = now,
                StartDateUtc = new DateTimeOffset(new DateTime(year, 1, 1, 0, 0, 0, DateTimeKind.Utc)),
                EndDateUtc = new DateTimeOffset(new DateTime(year, 12, 31, 0, 0, 0, DateTimeKind.Utc)),
                Status = "ACTIVE", CapPolicyDefaultPct = 120, WeightTolerancePct = 0.01m,
                FinalizationCompletenessGatePct = 100, PipTriggerThresholdPct = 70, AdvisoryWarningThresholdPct = 80
            };
            db.PlanningCycles.Add(cycle);
            await db.SaveChangesAsync(ct);
            var start = new DateTime(year, 1, 1, 0, 0, 0, DateTimeKind.Utc);
            for (int m = 1; m <= 12; m++)
                db.FiscalPeriods.Add(new FiscalPeriod
                {
                    CycleId = cycle.CycleId, PeriodCode = $"M{m:D2}", PeriodType = "MONTHLY", SequenceNo = (byte)m,
                    LabelEn = start.AddMonths(m - 1).ToString("MMMM yyyy"), StartDateUtc = new DateTimeOffset(start.AddMonths(m - 1)),
                    EndDateUtc = new DateTimeOffset(start.AddMonths(m).AddDays(-1)), MonthsFrom = (byte)m, MonthsTo = (byte)m
                });
            foreach (var (code, type, from, to) in new[] { ("Q1", "QUARTERLY", 1, 3), ("Q2", "QUARTERLY", 4, 6), ("Q3", "QUARTERLY", 7, 9), ("Q4", "QUARTERLY", 10, 12), ("S1", "SEMESTER", 1, 6), ("S2", "SEMESTER", 7, 12), ("N1", "NINE_MONTH", 1, 9), ("ANN", "ANNUAL", 1, 12) })
                db.FiscalPeriods.Add(new FiscalPeriod
                {
                    CycleId = cycle.CycleId, PeriodCode = code, PeriodType = type, SequenceNo = (byte)(12 + from),
                    LabelEn = code, StartDateUtc = new DateTimeOffset(start.AddMonths(from - 1)),
                    EndDateUtc = new DateTimeOffset(start.AddMonths(to).AddDays(-1)), MonthsFrom = (byte)from, MonthsTo = (byte)to
                });
            await db.SaveChangesAsync(ct);
        }
        else cycle = await db.PlanningCycles.FirstAsync(ct);

        // --- Perspectives (Spec §16.1 defaults) ---
        if (!await db.Perspectives.AnyAsync(p => p.CycleId == cycle.CycleId, ct))
        {
            db.Perspectives.AddRange(
                new Perspective { CycleId = cycle.CycleId, PerspectiveCode = "FIN", NameEn = "Financial", WeightPct = 25, DisplayOrder = 1, IsActive = true },
                new Perspective { CycleId = cycle.CycleId, PerspectiveCode = "CUS", NameEn = "Customer", WeightPct = 25, DisplayOrder = 2, IsActive = true },
                new Perspective { CycleId = cycle.CycleId, PerspectiveCode = "INT", NameEn = "Internal Process", WeightPct = 25, DisplayOrder = 3, IsActive = true },
                new Perspective { CycleId = cycle.CycleId, PerspectiveCode = "LRN", NameEn = "Learning & Growth", WeightPct = 25, DisplayOrder = 4, IsActive = true });
            await db.SaveChangesAsync(ct);
        }

        // --- Strategic Theme ---
        if (!await db.StrategicThemes.AnyAsync(t => t.CycleId == cycle.CycleId, ct))
        {
            db.StrategicThemes.AddRange(
                new StrategicTheme { CycleId = cycle.CycleId, ThemeCode = "THM-SUPPLY", NameEn = "Resilient Health Supply Chain", Description = "Ensure uninterrupted essential medicine availability and financial sustainability across hubs.", OwnerEmployeeId = mgrEmp.EmployeeId, DisplayOrder = 1, Status = "ACTIVE", CreatedAtUtc = now },
                new StrategicTheme { CycleId = cycle.CycleId, ThemeCode = "THM-DIGITAL", NameEn = "Digital Operations & Workforce Capability", Description = "Modernize cold-chain telemetry, warehouse automation, and staff competencies.", OwnerEmployeeId = adminEmployee.EmployeeId, DisplayOrder = 2, Status = "ACTIVE", CreatedAtUtc = now });
            await db.SaveChangesAsync(ct);
        }
        var mainTheme = await db.StrategicThemes.FirstAsync(t => t.CycleId == cycle.CycleId, ct);

        // --- Sample objectives + KPIs across all 4 BSC perspectives ---
        if (!await db.StrategicObjectives.AnyAsync(o => o.CycleId == cycle.CycleId, ct))
        {
            var fin = await db.Perspectives.FirstAsync(p => p.CycleId == cycle.CycleId && p.PerspectiveCode == "FIN", ct);
            var cus = await db.Perspectives.FirstAsync(p => p.CycleId == cycle.CycleId && p.PerspectiveCode == "CUS", ct);
            var intl = await db.Perspectives.FirstAsync(p => p.CycleId == cycle.CycleId && p.PerspectiveCode == "INT", ct);
            var lrn = await db.Perspectives.FirstAsync(p => p.CycleId == cycle.CycleId && p.PerspectiveCode == "LRN", ct);

            var objFin = new StrategicObjective { CycleId = cycle.CycleId, PerspectiveId = fin.PerspectiveId, OwnerUnitId = hawUnit.UnitId, OwnerEmployeeId = mgrEmp.EmployeeId, ThemeId = mainTheme.ThemeId, ObjectiveCode = "OBJ-FIN-01", TitleEn = "Grow ETB revenue collected through Hawassa Branch", WeightPct = 100, ApprovalStatus = "APPROVED", VersionNo = 1, CreatedAtUtc = now };
            var objCus = new StrategicObjective { CycleId = cycle.CycleId, PerspectiveId = cus.PerspectiveId, OwnerUnitId = hawUnit.UnitId, OwnerEmployeeId = mgrEmp.EmployeeId, ThemeId = mainTheme.ThemeId, ObjectiveCode = "OBJ-CUS-01", TitleEn = "Deliver medicines on time to served facilities", WeightPct = 100, ApprovalStatus = "APPROVED", VersionNo = 1, CreatedAtUtc = now };
            var objInt = new StrategicObjective { CycleId = cycle.CycleId, PerspectiveId = intl.PerspectiveId, OwnerUnitId = addUnit.UnitId, OwnerEmployeeId = mgrEmp.EmployeeId, ThemeId = mainTheme.ThemeId, ObjectiveCode = "OBJ-INT-01", TitleEn = "Strengthen warehouse fulfillment & cold-chain compliance", WeightPct = 100, ApprovalStatus = "APPROVED", VersionNo = 1, CreatedAtUtc = now };
            var objLrn = new StrategicObjective { CycleId = cycle.CycleId, PerspectiveId = lrn.PerspectiveId, OwnerUnitId = entUnit.UnitId, OwnerEmployeeId = adminEmployee.EmployeeId, ThemeId = mainTheme.ThemeId, ObjectiveCode = "OBJ-LRN-01", TitleEn = "Build supply chain analytics and GMP workforce capability", WeightPct = 100, ApprovalStatus = "APPROVED", VersionNo = 1, CreatedAtUtc = now };
            db.StrategicObjectives.AddRange(objFin, objCus, objInt, objLrn);
            await db.SaveChangesAsync(ct);

            db.KPIs.AddRange(
                new KPI { ObjectiveId = objFin.ObjectiveId, PerspectiveId = fin.PerspectiveId, KpiCode = "KPI-ETB-01", NameEn = "ETB revenue collected (cumulative)", Category = "FINANCIAL", KpiType = ScoringCodes.HigherIsBetter, Direction = "HIGHER_IS_BETTER", AccumulationMethod = ScoringCodes.CumulativeSum, UnitOfMeasure = "ETB", AnnualTargetValue = 1200000m, WeightPct = 60, FloorPct = 0, CapPct = 120, EvidenceRequired = "MANDATORY", MinVerificationLevel = "MANAGER", OwnerUnitId = hawUnit.UnitId, OwnerEmployeeId = mgrEmp.EmployeeId, Status = "ACTIVE", CreatedAtUtc = now },
                new KPI { ObjectiveId = objFin.ObjectiveId, PerspectiveId = fin.PerspectiveId, KpiCode = "KPI-DEF-01", NameEn = "Expired-stock write-offs (zero target)", Category = "FINANCIAL", KpiType = ScoringCodes.LowerIsBetter, Direction = "LOWER_IS_BETTER", AccumulationMethod = ScoringCodes.CumulativeSum, UnitOfMeasure = "ETB", AnnualTargetValue = 0m, ZeroTargetPenaltyScale = 50000m, WeightPct = 40, FloorPct = 0, CapPct = 100, EvidenceRequired = "MANDATORY", MinVerificationLevel = "MANAGER", OwnerUnitId = hawUnit.UnitId, OwnerEmployeeId = demoEmp.EmployeeId, Status = "ACTIVE", CreatedAtUtc = now },
                new KPI { ObjectiveId = objCus.ObjectiveId, PerspectiveId = cus.PerspectiveId, KpiCode = "KPI-OTD-01", NameEn = "On-time delivery rate", Category = "CUSTOMER", KpiType = ScoringCodes.HigherIsBetter, Direction = "HIGHER_IS_BETTER", AccumulationMethod = ScoringCodes.PeriodRate, UnitOfMeasure = "%", AnnualTargetValue = 95m, WeightPct = 60, FloorPct = 0, CapPct = 120, EvidenceRequired = "OPTIONAL", OwnerUnitId = hawUnit.UnitId, OwnerEmployeeId = demoEmp.EmployeeId, Status = "ACTIVE", CreatedAtUtc = now },
                new KPI { ObjectiveId = objCus.ObjectiveId, PerspectiveId = cus.PerspectiveId, KpiCode = "KPI-FILL-01", NameEn = "Essential medicine order fill rate", Category = "CUSTOMER", IsLeadingIndicator = true, KpiType = ScoringCodes.HigherIsBetter, Direction = "HIGHER_IS_BETTER", AccumulationMethod = ScoringCodes.PeriodRate, UnitOfMeasure = "%", AnnualTargetValue = 92m, WeightPct = 40, FloorPct = 0, CapPct = 120, EvidenceRequired = "OPTIONAL", OwnerUnitId = addUnit.UnitId, OwnerEmployeeId = mgrEmp.EmployeeId, Status = "ACTIVE", CreatedAtUtc = now },
                new KPI { ObjectiveId = objInt.ObjectiveId, PerspectiveId = intl.PerspectiveId, KpiCode = "KPI-COLD-01", NameEn = "Cold-chain temperature compliance rate", Category = "PROCESS", IsLeadingIndicator = true, KpiType = ScoringCodes.HigherIsBetter, Direction = "HIGHER_IS_BETTER", AccumulationMethod = ScoringCodes.PeriodRate, UnitOfMeasure = "%", AnnualTargetValue = 99m, WeightPct = 100, FloorPct = 0, CapPct = 110, EvidenceRequired = "MANDATORY", MinVerificationLevel = "MANAGER", OwnerUnitId = addUnit.UnitId, OwnerEmployeeId = demoEmp.EmployeeId, Status = "ACTIVE", CreatedAtUtc = now },
                new KPI { ObjectiveId = objLrn.ObjectiveId, PerspectiveId = lrn.PerspectiveId, KpiCode = "KPI-TRN-01", NameEn = "Supply chain certification completion rate", Category = "LEARNING", IsLeadingIndicator = true, KpiType = ScoringCodes.HigherIsBetter, Direction = "HIGHER_IS_BETTER", AccumulationMethod = ScoringCodes.PeriodRate, UnitOfMeasure = "%", AnnualTargetValue = 90m, WeightPct = 100, FloorPct = 0, CapPct = 120, EvidenceRequired = "OPTIONAL", OwnerUnitId = entUnit.UnitId, OwnerEmployeeId = adminEmployee.EmployeeId, Status = "ACTIVE", CreatedAtUtc = now });
            await db.SaveChangesAsync(ct);
        }

        // --- Sample verified actuals for Executive & Unit dashboards ---
        if (!await db.PerformanceActuals.AnyAsync(ct))
        {
            var periods = await db.FiscalPeriods.Where(p => p.CycleId == cycle.CycleId).ToDictionaryAsync(p => p.PeriodCode, ct);
            var kpis = await db.KPIs.ToDictionaryAsync(k => k.KpiCode, ct);
            void AddActual(string kpiCode, string periodCode, Guid unitId, decimal target, decimal actual, decimal achPct)
            {
                if (!kpis.TryGetValue(kpiCode, out var kpi) || !periods.TryGetValue(periodCode, out var per)) return;
                db.PerformanceActuals.Add(new PerformanceActual
                {
                    KpiId = kpi.KpiId, PeriodId = per.PeriodId, SubjectType = ScoringCodes.SubjectUnit, SubjectId = unitId,
                    TargetValue = target, RawActualValue = actual, AchievementPct = achPct, Status = "VERIFIED",
                    VerificationLevel = "MANAGER", VerificationStatus = "VERIFIED",
                    SubmittedBy = "seed", SubmittedAtUtc = now.AddDays(-5), VerifiedBy = "seed", VerifiedAtUtc = now.AddDays(-2)
                });
            }
            foreach (var (pCode, etbA, etbPct, otdA, otdPct, coldA, coldPct, trnA, trnPct) in new[]
            {
                ("M01", 95000m, 95m, 91m, 95.8m, 98.2m, 99.2m, 76m, 84.4m),
                ("M02", 104000m, 104m, 93m, 97.9m, 99.1m, 100.1m, 81m, 90.0m),
                ("M03", 108000m, 108m, 89m, 93.7m, 96.5m, 97.5m, 85m, 94.4m),
                ("Q1", 307000m, 102.3m, 91m, 95.8m, 97.9m, 98.9m, 82m, 91.1m)
            })
            {
                AddActual("KPI-ETB-01", pCode, hawUnit.UnitId, 100000m, etbA, etbPct);
                AddActual("KPI-OTD-01", pCode, hawUnit.UnitId, 95m, otdA, otdPct);
                AddActual("KPI-COLD-01", pCode, addUnit.UnitId, 99m, coldA, coldPct);
                AddActual("KPI-TRN-01", pCode, entUnit.UnitId, 90m, trnA, trnPct);
            }
            AddActual("KPI-DEF-01", "Q1", hawUnit.UnitId, 0m, 4500m, 91.0m);
            AddActual("KPI-FILL-01", "Q1", addUnit.UnitId, 92m, 84m, 91.3m);
            await db.SaveChangesAsync(ct);
        }

        // --- Subordinate child plan + clone lineage example ---
        string childLabel = $"{year}-HAW";
        if (!await db.PlanningCycles.AnyAsync(c => c.FiscalYearLabel == childLabel, ct))
        {
            var hawCycle = new PlanningCycle
            {
                FiscalYearLabel = childLabel, CalendarType = "GC",
                PlanCode = $"SUB-HAW-{year}", PlanType = "SUBORDINATE_PLAN",
                ParentCycleId = cycle.CycleId, SourceCycleId = cycle.CycleId, OwnerUnitId = hawUnit.UnitId,
                Description = $"Cascaded Hawassa Branch Annual Plan derived from FY {year} Strategic Plan",
                VersionNo = 1, ActivatedAtUtc = now,
                StartDateUtc = cycle.StartDateUtc, EndDateUtc = cycle.EndDateUtc, Status = "ACTIVE",
                CapPolicyDefaultPct = 120, WeightTolerancePct = 0.01m,
                FinalizationCompletenessGatePct = 100, PipTriggerThresholdPct = 70, AdvisoryWarningThresholdPct = 80
            };
            db.PlanningCycles.Add(hawCycle);
            await db.SaveChangesAsync(ct);

            var rootPersps = await db.Perspectives.AsNoTracking().Where(p => p.CycleId == cycle.CycleId).ToListAsync(ct);
            foreach (var rp in rootPersps)
            {
                db.Perspectives.Add(new Perspective
                {
                    CycleId = hawCycle.CycleId, PerspectiveCode = rp.PerspectiveCode, NameEn = rp.NameEn, NameAm = rp.NameAm,
                    WeightPct = rp.WeightPct, DisplayOrder = rp.DisplayOrder, IsActive = true,
                    SourcePerspectiveId = rp.PerspectiveId, IsInheritedConfig = true, IsLocallyOverridden = false
                });
            }
            db.StrategicPlanCloneLogs.Add(new StrategicPlanCloneLog
            {
                SourceCycleId = cycle.CycleId, TargetCycleId = hawCycle.CycleId, CloneMode = "SUBORDINATE_CHILD",
                ClonedPerspectivesCount = rootPersps.Count, ClonedObjectivesCount = 0, ClonedKpisCount = 0,
                PreserveWeights = true, TargetAdjustmentPct = 0m,
                SelectionSummaryJson = "{\"note\":\"Initial Hawassa Branch subordinate plan scaffold\"}",
                ActorUserId = "seed", CreatedAtUtc = now
            });
            await db.SaveChangesAsync(ct);
        }

        // --- Initiatives, Milestones & Action Plans ---
        if (!await db.StrategicInitiatives.AnyAsync(ct))
        {
            var init1 = new StrategicInitiative
            {
                ThemeId = mainTheme.ThemeId, CycleId = cycle.CycleId, InitiativeCode = "INIT-CC-01",
                NameEn = "Cold-Chain Telemetry & Solar Backup Rollout", Description = "Deploy automated temperature sensors across regional hubs.",
                OwnerUnitId = addUnit.UnitId, SponsorEmployeeId = adminEmployee.EmployeeId, OwnerEmployeeId = mgrEmp.EmployeeId,
                Status = "ACTIVE", Priority = "HIGH", HealthStatus = "ON_TRACK", ProgressPct = 65,
                StartDateUtc = now.AddMonths(-2), EndDateUtc = now.AddMonths(4), BudgetAmount = 850000m, CurrencyCode = "ETB", CreatedAtUtc = now, CreatedBy = "seed"
            };
            var init2 = new StrategicInitiative
            {
                ThemeId = mainTheme.ThemeId, CycleId = cycle.CycleId, InitiativeCode = "INIT-REV-02",
                NameEn = "Hospital Credit Collection Acceleration", Description = "Digitize receivables reconciliation with regional health bureaus.",
                OwnerUnitId = hawUnit.UnitId, SponsorEmployeeId = mgrEmp.EmployeeId, OwnerEmployeeId = demoEmp.EmployeeId,
                Status = "ACTIVE", Priority = "CRITICAL", HealthStatus = "AT_RISK", ProgressPct = 42,
                StartDateUtc = now.AddMonths(-1), EndDateUtc = now.AddMonths(5), BudgetAmount = 320000m, CurrencyCode = "ETB", CreatedAtUtc = now, CreatedBy = "seed"
            };
            db.StrategicInitiatives.AddRange(init1, init2);
            await db.SaveChangesAsync(ct);

            db.InitiativeMilestones.AddRange(
                new InitiativeMilestone { InitiativeId = init1.InitiativeId, TitleEn = "Install IoT gateways in Addis & Hawassa", DueDateUtc = now.AddDays(-10), CompletionPct = 100, Status = "COMPLETED", CompletedAtUtc = now.AddDays(-12) },
                new InitiativeMilestone { InitiativeId = init1.InitiativeId, TitleEn = "Commission automated SMS excursion alerts", DueDateUtc = now.AddDays(25), CompletionPct = 30, Status = "IN_PROGRESS" },
                new InitiativeMilestone { InitiativeId = init2.InitiativeId, TitleEn = "Reconcile overdue facility invoices", DueDateUtc = now.AddDays(-3), CompletionPct = 42, Status = "IN_PROGRESS" });

            var ap = new ActionPlan
            {
                InitiativeId = init1.InitiativeId, TitleEn = "Q1 Cold-Chain Calibration & Preventive Maintenance",
                OwnerEmployeeId = mgrEmp.EmployeeId, UnitId = hawUnit.UnitId, Status = "ACTIVE", ProgressPct = 50,
                StartDateUtc = now.AddDays(-20), EndDateUtc = now.AddDays(30), CreatedAtUtc = now
            };
            db.ActionPlans.Add(ap);
            await db.SaveChangesAsync(ct);
            db.ActionPlanItems.AddRange(
                new ActionPlanItem { ActionPlanId = ap.ActionPlanId, TitleEn = "Calibrate 12 vaccine cold rooms", AssignedToEmployeeId = demoEmp.EmployeeId, DueDateUtc = now.AddDays(-5), CompletionPct = 100, Status = "COMPLETED", CompletedAtUtc = now.AddDays(-6) },
                new ActionPlanItem { ActionPlanId = ap.ActionPlanId, TitleEn = "Replace backup generator transfer switch", AssignedToEmployeeId = demoEmp.EmployeeId, DueDateUtc = now.AddDays(-2), CompletionPct = 40, Status = "IN_PROGRESS" });
            await db.SaveChangesAsync(ct);
        }

        // --- Strategic Risks & Risk-KPI links ---
        if (!await db.StrategicRisks.AnyAsync(ct))
        {
            var firstObj = await db.StrategicObjectives.FirstOrDefaultAsync(o => o.CycleId == cycle.CycleId, ct);
            var r1 = new StrategicRisk { CycleId = cycle.CycleId, ThemeId = mainTheme.ThemeId, ObjectiveId = firstObj?.ObjectiveId, OwnerUnitId = hawUnit.UnitId, OwnerEmployeeId = mgrEmp.EmployeeId, RiskCode = "RSK-FIN-01", Category = "FINANCIAL", DescriptionEn = "Delayed receivables settlement from regional hospitals impacting working capital.", Likelihood = 4, Impact = 4, ExposureScore = 16, MitigationPlan = "Weekly credit-bureau reconciliation and milestone payment schedules.", Status = "MITIGATING", ReviewDateUtc = now.AddDays(14), CreatedAtUtc = now };
            var r2 = new StrategicRisk { CycleId = cycle.CycleId, ThemeId = mainTheme.ThemeId, OwnerUnitId = addUnit.UnitId, OwnerEmployeeId = demoEmp.EmployeeId, RiskCode = "RSK-OPS-02", Category = "OPERATIONAL", DescriptionEn = "Power grid instability threatening cold-chain storage compliance.", Likelihood = 3, Impact = 5, ExposureScore = 15, MitigationPlan = "Dual solar-diesel backup commissioning and 24/7 telemetry alerts.", Status = "OPEN", ReviewDateUtc = now.AddDays(7), CreatedAtUtc = now };
            var r3 = new StrategicRisk { CycleId = cycle.CycleId, ThemeId = mainTheme.ThemeId, OwnerUnitId = hawUnit.UnitId, OwnerEmployeeId = mgrEmp.EmployeeId, RiskCode = "RSK-SUP-03", Category = "STRATEGIC", DescriptionEn = "Global lead-time volatility for critical pharmaceutical APIs.", Likelihood = 3, Impact = 3, ExposureScore = 9, MitigationPlan = "Establish 90-day buffer stock on essential Class-A SKUs.", Status = "OPEN", ReviewDateUtc = now.AddDays(30), CreatedAtUtc = now };
            var r4 = new StrategicRisk { CycleId = cycle.CycleId, ThemeId = mainTheme.ThemeId, OwnerUnitId = entUnit.UnitId, OwnerEmployeeId = adminEmployee.EmployeeId, RiskCode = "RSK-CMP-04", Category = "COMPLIANCE", DescriptionEn = "Incomplete GMP audit trail documentation at regional distribution stores.", Likelihood = 2, Impact = 2, ExposureScore = 4, MitigationPlan = "Mandatory digital evidence verification before period close.", Status = "MITIGATING", ReviewDateUtc = now.AddDays(45), CreatedAtUtc = now };
            db.StrategicRisks.AddRange(r1, r2, r3, r4);
            await db.SaveChangesAsync(ct);

            var kpiEtb = await db.KPIs.FirstOrDefaultAsync(k => k.KpiCode == "KPI-ETB-01", ct);
            var kpiCold = await db.KPIs.FirstOrDefaultAsync(k => k.KpiCode == "KPI-COLD-01", ct);
            var kpiOtd = await db.KPIs.FirstOrDefaultAsync(k => k.KpiCode == "KPI-OTD-01", ct);
            if (kpiEtb is not null) db.RiskKpiLinks.Add(new RiskKpiLink { RiskId = r1.RiskId, KpiId = kpiEtb.KpiId, ImpactSeverity = "CRITICAL", MitigationNote = "Directly affects quarterly cash collection KPI.", CreatedAtUtc = now });
            if (kpiCold is not null) db.RiskKpiLinks.Add(new RiskKpiLink { RiskId = r2.RiskId, KpiId = kpiCold.KpiId, ImpactSeverity = "CRITICAL", MitigationNote = "Excursions trigger immediate compliance failure.", CreatedAtUtc = now });
            if (kpiOtd is not null) db.RiskKpiLinks.Add(new RiskKpiLink { RiskId = r3.RiskId, KpiId = kpiOtd.KpiId, ImpactSeverity = "MODERATE", MitigationNote = "Stockouts delay facility deliveries.", CreatedAtUtc = now });
            await db.SaveChangesAsync(ct);
        }

        // --- Sample Operational Tasks (including overdue item for alert testing) ---
        if (!await db.OperationalTasks.AnyAsync(ct))
        {
            var kpiOtd = await db.KPIs.FirstOrDefaultAsync(k => k.KpiCode == "KPI-OTD-01", ct);
            db.OperationalTasks.AddRange(
                new OperationalTask { UnitId = hawUnit.UnitId, LinkedKpiId = kpiOtd?.KpiId, Title = "Verify Sidama Zone Q1 distribution manifests", Description = "Upload signed delivery receipts for facility dispatches.", IsUnplanned = false, AssignedToEmployeeId = demoEmp.EmployeeId, AssignedByManagerId = mgrEmp.EmployeeId, DueDateUtc = now.AddDays(-2), Status = "IN_PROGRESS", Priority = "HIGH" },
                new OperationalTask { UnitId = hawUnit.UnitId, LinkedKpiId = kpiOtd?.KpiId, Title = "Conduct monthly FEFO expiry stock audit", Description = "Check near-expiry batches before month close.", IsUnplanned = false, AssignedToEmployeeId = demoEmp.EmployeeId, AssignedByManagerId = mgrEmp.EmployeeId, DueDateUtc = now.AddDays(5), Status = "OPEN", Priority = "MEDIUM" });
            await db.SaveChangesAsync(ct);
        }

        // --- System policies (Spec §16/DEC defaults) ---
        var policies = new Dictionary<string, string>
        {
            ["RubricMap.Default"] = "{\"1\":40,\"2\":70,\"3\":90,\"4\":100,\"5\":115}",
            ["Betas.JobFamily.OPS"] = "{\"results\":80,\"competency\":20,\"multiRater360\":0}",
            ["Betas.JobFamily.MGR"] = "{\"results\":70,\"competency\":20,\"multiRater360\":10}",
            ["ManagerOwnWeightPct.Default"] = "40",
            ["Accumulation.AllowPartial"] = "false",
            ["Evidence.MaxFileSizeBytes"] = "10485760"
        };
        foreach (var (key, value) in policies)
            if (!await db.SystemPolicies.AnyAsync(p => p.PolicyKey == key, ct))
                db.SystemPolicies.Add(new SystemPolicy { PolicyKey = key, PolicyValueJson = value, ValueType = value.StartsWith("{") ? "JSON" : "NUMBER", VersionNo = 1, ModifiedBy = "seed", ModifiedAtUtc = now });
        await db.SaveChangesAsync(ct);

        // --- Ethiopian holidays (sample fixed feasts; admin maintains full calendar) ---
        if (!await db.EthiopianHolidays.AnyAsync(ct))
        {
            var y = DateTime.UtcNow.Year;
            db.EthiopianHolidays.AddRange(
                new EthiopianHoliday { HolidayDate = new DateTime(y, 1, 7), NameEn = "Ethiopian Christmas (Genna)", IsRecurringAnnual = true },
                new EthiopianHoliday { HolidayDate = new DateTime(y, 1, 19), NameEn = "Timkat", IsRecurringAnnual = true },
                new EthiopianHoliday { HolidayDate = new DateTime(y, 3, 2), NameEn = "Victory of Adwa", IsRecurringAnnual = true },
                new EthiopianHoliday { HolidayDate = new DateTime(y, 5, 1), NameEn = "Labour Day", IsRecurringAnnual = true },
                new EthiopianHoliday { HolidayDate = new DateTime(y, 5, 28), NameEn = "National Day", IsRecurringAnnual = true });
            await db.SaveChangesAsync(ct);
        }

        if (!await db.Announcements.AnyAsync(ct))
        {
            db.Announcements.Add(new Announcement { Title = "Welcome to EPMS BSC", Body = "Strategic Balanced Scorecard system for EPSS. Open My Dashboard for your current period, or use the Planning menus to cascade and clone strategic plans.", Severity = "INFO", ShowsFromUtc = now, IsDismissible = true });
            await db.SaveChangesAsync(ct);
        }

        // --- Schema v4.0 Reference & Enterprise Seed Data ---
        if (!await db.Currencies.AnyAsync(ct))
        {
            db.Currencies.AddRange(
                new Currency { CurrencyCode = "ETB", CurrencyName = "Ethiopian Birr", Symbol = "Br", IsBaseCurrency = true, IsActive = true },
                new Currency { CurrencyCode = "USD", CurrencyName = "US Dollar", Symbol = "$", IsBaseCurrency = false, IsActive = true },
                new Currency { CurrencyCode = "EUR", CurrencyName = "Euro", Symbol = "€", IsBaseCurrency = false, IsActive = true });
            await db.SaveChangesAsync(ct);
        }
        var etbCur = await db.Currencies.FirstAsync(c => c.CurrencyCode == "ETB", ct);
        var usdCur = await db.Currencies.FirstAsync(c => c.CurrencyCode == "USD", ct);
        var eurCur = await db.Currencies.FirstAsync(c => c.CurrencyCode == "EUR", ct);

        if (!await db.ExchangeRates.AnyAsync(ct))
        {
            db.ExchangeRates.AddRange(
                new ExchangeRate { FromCurrency = "USD", ToCurrency = "ETB", FromCurrencyId = usdCur.CurrencyId, ToCurrencyId = etbCur.CurrencyId, RateDate = new DateTime(year, 1, 1), Rate = 126.50m, Source = "NBE Official Reference" },
                new ExchangeRate { FromCurrency = "EUR", ToCurrency = "ETB", FromCurrencyId = eurCur.CurrencyId, ToCurrencyId = etbCur.CurrencyId, RateDate = new DateTime(year, 1, 1), Rate = 136.80m, Source = "NBE Official Reference" });
            await db.SaveChangesAsync(ct);
        }

        if (!await db.LegalEntitys.AnyAsync(ct))
        {
            var holding = new LegalEntity { EntityCode = "LE-EPSS-HQ", NameEn = "EPSS Corporate Holding", CountryCode = "ET", BaseCurrencyCode = "ETB", EntityType = "Holding", ReportingCurrencyId = etbCur.CurrencyId, DefaultTimeZoneId = "Africa/Addis_Ababa", ValidFrom = new DateTime(year, 1, 1), IsActive = true };
            var regSub = new LegalEntity { EntityCode = "LE-EPSS-REG", NameEn = "EPSS Regional Distribution Network", CountryCode = "ET", BaseCurrencyCode = "ETB", ParentLegalEntityId = holding.LegalEntityId, EntityType = "Subsidiary", ReportingCurrencyId = etbCur.CurrencyId, DefaultTimeZoneId = "Africa/Addis_Ababa", ValidFrom = new DateTime(year, 1, 1), IsActive = true };
            db.LegalEntitys.AddRange(holding, regSub);
            await db.SaveChangesAsync(ct);
        }
        var hqEntity = await db.LegalEntitys.FirstAsync(ct);

        if (!await db.Regions.AnyAsync(ct))
        {
            db.Regions.AddRange(
                new Region { RegionCode = "REG-ADDIS", RegionName = "Addis Ababa & Central Hub", LegalEntityId = hqEntity.LegalEntityId, IsActive = true, ValidFrom = new DateTime(year, 1, 1) },
                new Region { RegionCode = "REG-SIDAMA", RegionName = "Sidama & Southern Corridor", LegalEntityId = hqEntity.LegalEntityId, IsActive = true, ValidFrom = new DateTime(year, 1, 1) });
            await db.SaveChangesAsync(ct);
        }

        if (!await db.JobGrades.AnyAsync(ct))
        {
            db.JobGrades.AddRange(
                new JobGrade { JobGradeCode = "JG-10", JobGradeName = "Associate Specialist", GradeLevel = 10, IsActive = true },
                new JobGrade { JobGradeCode = "JG-14", JobGradeName = "Branch / Unit Manager", GradeLevel = 14, IsActive = true },
                new JobGrade { JobGradeCode = "JG-17", JobGradeName = "Executive Director", GradeLevel = 17, IsActive = true });
            await db.SaveChangesAsync(ct);
        }

        if (!await db.FiscalCalendars.AnyAsync(ct))
        {
            db.FiscalCalendars.Add(new FiscalCalendar { LegalEntityId = hqEntity.LegalEntityId, CalendarName = "EPSS Standard Gregorian Fiscal Calendar", CalendarType = "GC", FiscalYearStartMonth = 1, IsDefault = true });
            await db.SaveChangesAsync(ct);
        }

        if (!await db.EmployeeReportingLines.AnyAsync(ct))
        {
            db.EmployeeReportingLines.AddRange(
                new EmployeeReportingLine { EmployeeId = demoEmp.EmployeeId, ManagerEmployeeId = mgrEmp.EmployeeId, RelationshipType = "Administrative", Weight = 70m, ValidFrom = new DateTime(year, 1, 1), IsActive = true },
                new EmployeeReportingLine { EmployeeId = demoEmp.EmployeeId, ManagerEmployeeId = adminEmployee.EmployeeId, RelationshipType = "Project", Weight = 30m, ValidFrom = new DateTime(year, 1, 1), IsActive = true });
            await db.SaveChangesAsync(ct);
        }

        // Build transitive closure table for OrganizationalUnits if empty
        if (!await db.OrgClosureNodes.AnyAsync(ct))
        {
            var allUnits = await db.OrganizationalUnits.AsNoTracking().ToListAsync(ct);
            var byId = allUnits.ToDictionary(u => u.UnitId);
            foreach (var u in allUnits)
            {
                db.OrgClosureNodes.Add(new OrgClosureNode { AncestorUnitId = u.UnitId, DescendantUnitId = u.UnitId, Depth = 0, RebuiltAtUtc = now });
                var cur = u.ParentUnitId;
                int depth = 1;
                var seen = new HashSet<Guid> { u.UnitId };
                while (cur is Guid pid && seen.Add(pid) && byId.TryGetValue(pid, out var parent))
                {
                    db.OrgClosureNodes.Add(new OrgClosureNode { AncestorUnitId = parent.UnitId, DescendantUnitId = u.UnitId, Depth = depth++, RebuiltAtUtc = now });
                    cur = parent.ParentUnitId;
                }
            }
            await db.SaveChangesAsync(ct);
        }

        if (!await db.ScoringBands.AnyAsync(ct))
        {
            db.ScoringBands.AddRange(
                new ScoringBand { BandName = "Critical Underperformance", MinValue = 0m, MaxValue = 69.9999m, Score = 45m, ColorCode = "#DC2626", RagCode = "Red" },
                new ScoringBand { BandName = "Developing / Watch", MinValue = 70m, MaxValue = 89.9999m, Score = 78m, ColorCode = "#D97706", RagCode = "Amber" },
                new ScoringBand { BandName = "On Target", MinValue = 90m, MaxValue = 104.9999m, Score = 96m, ColorCode = "#059669", RagCode = "Green" },
                new ScoringBand { BandName = "Stretch Excellence", MinValue = 105m, MaxValue = 200m, Score = 115m, ColorCode = "#2563EB", RagCode = "Green" });
            await db.SaveChangesAsync(ct);
        }

        if (!await db.CascadeMaps.AnyAsync(ct))
        {
            var kEtb = await db.KPIs.FirstOrDefaultAsync(k => k.KpiCode == "KPI-ETB-01", ct);
            var kOtd = await db.KPIs.FirstOrDefaultAsync(k => k.KpiCode == "KPI-OTD-01", ct);
            var kFill = await db.KPIs.FirstOrDefaultAsync(k => k.KpiCode == "KPI-FILL-01", ct);
            if (kOtd is not null && kFill is not null)
            {
                var cmap = new CascadeMap
                {
                    SourceKpiId = kOtd.KpiId, TargetKpiId = kFill.KpiId,
                    CascadeType = "Formula", AllocationMethod = "WEIGHTED",
                    FormulaExpression = "SOURCE * 0.96", PreserveManualAdjustments = true,
                    ValidFrom = new DateTime(year, 1, 1), IsActive = true
                };
                db.CascadeMaps.Add(cmap);
                await db.SaveChangesAsync(ct);
                db.CascadeAllocationRules.AddRange(
                    new CascadeAllocationRule { CascadeMapId = cmap.CascadeMapId, OrgUnitId = hawUnit.UnitId, FactorValue = 0.55m, IsActive = true },
                    new CascadeAllocationRule { CascadeMapId = cmap.CascadeMapId, OrgUnitId = addUnit.UnitId, FactorValue = 0.45m, IsActive = true });
                await db.SaveChangesAsync(ct);
            }
            if (kEtb is not null && kOtd is not null)
            {
                db.WeightingRules.Add(new WeightingRule { ScopeType = "KPI", ScopeId = kEtb.KpiId, OrgUnitId = hawUnit.UnitId, Weight = 60m, ValidFrom = new DateTime(year, 1, 1) });
                await db.SaveChangesAsync(ct);
            }
        }

        if (!await db.ValidationRules.AnyAsync(ct))
        {
            db.ValidationRules.AddRange(
                new ValidationRule { RuleCode = "DQ-NON-NEG", RuleType = "NonNegative", Expression = "ActualValue >= 0", Severity = "Error", IsActive = true },
                new ValidationRule { RuleCode = "DQ-PCT-CAP", RuleType = "Range", Expression = "AchievementPct BETWEEN 0 AND 200", Severity = "Warning", IsActive = true },
                new ValidationRule { RuleCode = "DQ-TARGET-REQ", RuleType = "RequiredTarget", Expression = "TargetValue IS NOT NULL", Severity = "Error", IsActive = true });
            await db.SaveChangesAsync(ct);
        }

        if (!await db.PeerGroups.AnyAsync(ct))
        {
            var pg = new PeerGroup { PeerGroupCode = "PG-HUB-T1", PeerGroupName = "Tier-1 Regional Pharmaceutical Hubs", Description = "Primary regional distribution hubs benchmarked on OTIF and cold-chain compliance.", IsActive = true };
            db.PeerGroups.Add(pg);
            await db.SaveChangesAsync(ct);
            db.PeerGroupMembers.AddRange(
                new PeerGroupMember { PeerGroupId = pg.PeerGroupId, OrgUnitId = hawUnit.UnitId, JoinedAtUtc = now },
                new PeerGroupMember { PeerGroupId = pg.PeerGroupId, OrgUnitId = addUnit.UnitId, JoinedAtUtc = now });

            var q1 = await db.FiscalPeriods.FirstOrDefaultAsync(p => p.CycleId == cycle.CycleId && p.PeriodCode == "Q1", ct);
            var kOtd = await db.KPIs.FirstOrDefaultAsync(k => k.KpiCode == "KPI-OTD-01", ct);
            var kCold = await db.KPIs.FirstOrDefaultAsync(k => k.KpiCode == "KPI-COLD-01", ct);
            if (q1 is not null)
            {
                if (kOtd is not null) db.Benchmarks.Add(new Benchmark { KpiId = kOtd.KpiId, PeerGroupId = pg.PeerGroupId, PeriodId = q1.PeriodId, BenchmarkValue = 94.0m, Source = "Industry", Percentile = 75m, ComparisonType = "Percentile" });
                if (kCold is not null) db.Benchmarks.Add(new Benchmark { KpiId = kCold.KpiId, PeerGroupId = pg.PeerGroupId, PeriodId = q1.PeriodId, BenchmarkValue = 98.5m, Source = "Internal", Percentile = 80m, ComparisonType = "Absolute" });
            }
            await db.SaveChangesAsync(ct);
        }

        if (!await db.AlertRules.AnyAsync(ct))
        {
            db.AlertRules.AddRange(
                new AlertRule { RuleName = "Red RAG Escalation", EntityType = "Scorecard", ConditionExpression = "OverallScore < 70", Severity = "Critical", IsActive = true },
                new AlertRule { RuleName = "Data Quality Anomaly Alert", EntityType = "KPI", ConditionExpression = "ValidationResult.Severity == 'Error'", Severity = "Warning", IsActive = true });
            await db.SaveChangesAsync(ct);
        }

        if (!await db.StrategyMapVersions.AnyAsync(ct))
        {
            db.StrategyMapVersions.Add(new StrategyMapVersion { CycleId = cycle.CycleId, VersionName = $"FY {year} Approved Baseline Layout", VersionNumber = 1, LegalEntityId = hqEntity.LegalEntityId, EffectiveFrom = new DateTime(year, 1, 1), CreatedBy = "seed", CreatedAtUtc = now });
            await db.SaveChangesAsync(ct);
        }

        if (!await db.UserOrgAccesses.AnyAsync(ct))
        {
            var adminUser = await users.FindByEmailAsync("admin@epss.local");
            var mgrUser = await users.FindByEmailAsync("manager@epss.local");
            if (adminUser is not null) db.UserOrgAccesses.Add(new UserOrgAccess { UserId = adminUser.Id, OrgUnitId = entUnit.UnitId, AccessLevel = "Admin", GrantedBy = "seed", GrantedAtUtc = now });
            if (mgrUser is not null) db.UserOrgAccesses.Add(new UserOrgAccess { UserId = mgrUser.Id, OrgUnitId = hawUnit.UnitId, AccessLevel = "Approve", GrantedBy = "seed", GrantedAtUtc = now });
            await db.SaveChangesAsync(ct);
        }

        if (!await db.Permissions.AnyAsync(ct))
        {
            var catalog = new[]
            {
                new Permission { PermissionCode = "org.view", NameEn = "View Organization & Directory", Module = "Organization", Description = "Read organizational hierarchy, units, and employee profiles", DataClassification = "INTERNAL" },
                new Permission { PermissionCode = "org.manage", NameEn = "Manage Units, Employees & Positions", Module = "Organization", Description = "Create, edit, and deactivate units, employees, assignments, and job positions", DataClassification = "CONFIDENTIAL" },
                new Permission { PermissionCode = "planning.view", NameEn = "View Strategic Plans & Scorecards", Module = "Strategic Planning", Description = "Inspect strategic plans, perspectives, objectives, and KPI catalog", DataClassification = "INTERNAL" },
                new Permission { PermissionCode = "planning.configure", NameEn = "Configure Plans, Objectives & KPIs", Module = "Strategic Planning", Description = "Create, modify, clone, and delete cycles, perspectives, objectives, and KPIs", DataClassification = "CONFIDENTIAL" },
                new Permission { PermissionCode = "cascading.allocate", NameEn = "Cascade & Allocate Targets", Module = "Cascading", Description = "Execute cascading runs, reconcile weights, and approve allocations", DataClassification = "CONFIDENTIAL" },
                new Permission { PermissionCode = "actuals.enter", NameEn = "Enter Performance Actuals & Tasks", Module = "Execution", Description = "Record KPI actuals, operational tasks, and upload supporting evidence", DataClassification = "INTERNAL" },
                new Permission { PermissionCode = "evidence.verify", NameEn = "Verify Evidence & Approve Actuals", Module = "Execution", Description = "Approve or return submitted actuals and verify SHA-256 evidence artifacts", DataClassification = "CONFIDENTIAL" },
                new Permission { PermissionCode = "scoring.finalize", NameEn = "Lock Periods & Finalize Scorecards", Module = "Scoring & Close", Description = "Execute consolidated scoring runs, seal snapshots, and close fiscal periods", DataClassification = "RESTRICTED" },
                new Permission { PermissionCode = "calibration.moderate", NameEn = "Moderate Calibration & Restatements", Module = "Scoring & Close", Description = "Review, calibrate, and approve score restatements within policy tolerance", DataClassification = "RESTRICTED" },
                new Permission { PermissionCode = "people.manage", NameEn = "Manage Talent, PIPs & Competency", Module = "People & Growth", Description = "Conduct 9-box talent reviews, manage PIPs, succession plans, and assessments", DataClassification = "CONFIDENTIAL" },
                new Permission { PermissionCode = "compensation.manage", NameEn = "Manage Compensation & Pay Equity", Module = "Compensation", Description = "Configure salary bands, run merit/bonus calculations, and approve payouts", DataClassification = "RESTRICTED" },
                new Permission { PermissionCode = "reports.export", NameEn = "Export Governed Reports & Analytics", Module = "Reporting", Description = "Generate RPT-01..12 governed reports, subscriptions, and ad-hoc queries", DataClassification = "INTERNAL" },
                new Permission { PermissionCode = "audit.view", NameEn = "Inspect Audit Trail & Legal Holds", Module = "Audit & Compliance", Description = "Inspect immutable audit logs, custody chains, and place/release legal holds", DataClassification = "RESTRICTED" },
                new Permission { PermissionCode = "integrations.sync", NameEn = "Manage Integrations & HR/ERP Sync", Module = "Administration", Description = "Configure HRIS/ERP/SSO connectors and execute manual data sync batches", DataClassification = "RESTRICTED" },
                new Permission { PermissionCode = "roles.manage", NameEn = "Manage Roles, Permissions & RLS", Module = "Administration", Description = "Create roles, modify capability matrix, assign user roles, and grant RLS scope", DataClassification = "RESTRICTED" },
                new Permission { PermissionCode = "policies.manage", NameEn = "Manage System Policies & Settings", Module = "Administration", Description = "Modify global governance thresholds, holidays, workflows, and security policies", DataClassification = "RESTRICTED" }
            };
            db.Permissions.AddRange(catalog);
            await db.SaveChangesAsync(ct);
        }

        if (!await db.RolePermissions.AnyAsync(ct))
        {
            var defaultGrants = new Dictionary<string, string[]>
            {
                [ScoringCodes.RoleSystemAdmin] = new[]
                {
                    "org.view", "org.manage", "planning.view", "planning.configure", "cascading.allocate",
                    "actuals.enter", "evidence.verify", "scoring.finalize", "calibration.moderate",
                    "people.manage", "compensation.manage", "reports.export", "audit.view",
                    "integrations.sync", "roles.manage", "policies.manage"
                },
                [ScoringCodes.RoleDirectorGeneral] = new[]
                {
                    "org.view", "planning.view", "scoring.finalize", "calibration.moderate",
                    "people.manage", "reports.export", "audit.view"
                },
                [ScoringCodes.RolePlanningDirector] = new[]
                {
                    "org.view", "planning.view", "planning.configure", "cascading.allocate",
                    "evidence.verify", "scoring.finalize", "calibration.moderate",
                    "people.manage", "compensation.manage", "reports.export"
                },
                [ScoringCodes.RoleBranchManager] = new[]
                {
                    "org.view", "planning.view", "cascading.allocate", "actuals.enter",
                    "evidence.verify", "calibration.moderate", "people.manage", "reports.export"
                },
                [ScoringCodes.RoleManager] = new[]
                {
                    "org.view", "planning.view", "actuals.enter", "evidence.verify",
                    "people.manage", "reports.export"
                },
                [ScoringCodes.RoleEmployee] = new[]
                {
                    "org.view", "planning.view", "actuals.enter", "reports.export"
                },
                [ScoringCodes.RoleAuditor] = new[]
                {
                    "org.view", "planning.view", "evidence.verify", "reports.export", "audit.view"
                },
                [ScoringCodes.RoleHrOfficer] = new[]
                {
                    "org.view", "org.manage", "planning.view", "people.manage",
                    "compensation.manage", "integrations.sync", "reports.export"
                }
            };

            foreach (var (roleName, codes) in defaultGrants)
            {
                foreach (var code in codes)
                {
                    db.RolePermissions.Add(new RolePermission
                    {
                        RoleName = roleName,
                        PermissionCode = code,
                        ScopeType = roleName is ScoringCodes.RoleBranchManager or ScoringCodes.RoleManager ? "ORG_SUBTREE" : "GLOBAL",
                        ScopeValue = roleName is ScoringCodes.RoleBranchManager or ScoringCodes.RoleManager ? "ASSIGNED_UNIT" : "*",
                        GrantedBy = "seed",
                        GrantedAtUtc = now
                    });
                }
            }
            await db.SaveChangesAsync(ct);
        }

        if (!await db.FieldAccessPolicys.AnyAsync(ct))
        {
            db.FieldAccessPolicys.AddRange(
                new FieldAccessPolicy { EntityName = "CompensationReview", FieldName = "CurrentSalary", RoleName = ScoringCodes.RoleManager, AccessLevel = "MASKED", DataClassification = "RESTRICTED" },
                new FieldAccessPolicy { EntityName = "CompensationReview", FieldName = "RecommendedBonus", RoleName = ScoringCodes.RoleHrOfficer, AccessLevel = "WRITE", DataClassification = "RESTRICTED" },
                new FieldAccessPolicy { EntityName = "Employee", FieldName = "CostCenterCode", RoleName = ScoringCodes.RoleEmployee, AccessLevel = "HIDDEN", DataClassification = "CONFIDENTIAL" },
                new FieldAccessPolicy { EntityName = "Employee", FieldName = "Email", RoleName = ScoringCodes.RoleAuditor, AccessLevel = "READ", DataClassification = "INTERNAL" }
            );
            await db.SaveChangesAsync(ct);
        }

        // --- 6-Tier Hierarchical Goal Alignment Org Units & Cascaded Scorecard (Company -> DG -> DDG -> ICT -> Network Team -> Individual) ---
        async Task<OrganizationalUnit> EnsureUnit(string code, string name, byte stage, string type, Guid parentId, string path)
        {
            var existing = await db.OrganizationalUnits.FirstOrDefaultAsync(u => u.UnitCode == code, ct);
            if (existing is not null) return existing;
            var u = new OrganizationalUnit
            {
                UnitCode = code, NameEn = name, LevelStage = stage, UnitType = type,
                ParentUnitId = parentId, HierarchyPathText = path,
                EffectiveFrom = now.Date, IsActive = true, CreatedAtUtc = now, CreatedBy = "seed"
            };
            db.OrganizationalUnits.Add(u);
            await db.SaveChangesAsync(ct);
            return u;
        }
        var dgUnit = await EnsureUnit("DG", "Office of the Director General", 2, "DIRECTORATE", entUnit.UnitId, "ENT.DG/");
        var ddgUnit = await EnsureUnit("DDG", "Deputy Director General — Operations & Tech", 3, "DIRECTORATE", dgUnit.UnitId, "ENT.DG.DDG/");
        var ictUnit = await EnsureUnit("ICT", "ICT Department", 4, "DIRECTORATE", ddgUnit.UnitId, "ENT.DG.DDG.ICT/");
        var netUnit = await EnsureUnit("NET", "Network Infrastructure Team", 5, "TEAM", ictUnit.UnitId, "ENT.DG.DDG.ICT.NET/");

        if (!await db.Employees.AnyAsync(e => e.HrExternalId == "EPSS-9003", ct))
        {
            var netEng = Emp("EPSS-9003", "Abel Teshome (Network Engineer)", "network.engineer@epss.local", netUnit.UnitId, mgrEmp.EmployeeId);
            db.Employees.Add(netEng);
            await db.SaveChangesAsync(ct);
            db.EmployeeAssignments.Add(new EmployeeAssignment
            {
                EmployeeId = netEng.EmployeeId, UnitId = netUnit.UnitId, SupervisorId = mgrEmp.EmployeeId,
                AssignmentType = "PRIMARY", AllocationPct = 100, IsPrimaryScorecard = true,
                EffectiveFrom = now.Date, CreatedAtUtc = now, CreatedBy = "seed"
            });
            await db.SaveChangesAsync(ct);
        }
        var netEngineer = await db.Employees.FirstAsync(e => e.HrExternalId == "EPSS-9003", ct);

        if (!await db.PlanningCycles.AnyAsync(c => c.PlanCode == "IT-BSC-ALIGN", ct))
        {
            var alignCycle = new PlanningCycle
            {
                FiscalYearLabel = $"{year}-IT-ALIGN", CalendarType = "GC",
                PlanCode = "IT-BSC-ALIGN", PlanType = "STRATEGIC_PLAN", OwnerUnitId = entUnit.UnitId,
                Description = "Hierarchical Goal Alignment Plan: Company -> DG -> DDG -> ICT Department -> Network Team -> Individual",
                VersionNo = 1, ActivatedAtUtc = now,
                StartDateUtc = cycle.StartDateUtc, EndDateUtc = cycle.EndDateUtc,
                Status = "ACTIVE", CapPolicyDefaultPct = 120, WeightTolerancePct = 0.01m,
                FinalizationCompletenessGatePct = 100, PipTriggerThresholdPct = 70, AdvisoryWarningThresholdPct = 80
            };
            db.PlanningCycles.Add(alignCycle);
            await db.SaveChangesAsync(ct);

            var pFin = new Perspective { CycleId = alignCycle.CycleId, PerspectiveCode = "FIN", NameEn = "Finance", WeightPct = 25, DisplayOrder = 1, IsActive = true };
            var pCus = new Perspective { CycleId = alignCycle.CycleId, PerspectiveCode = "CUS", NameEn = "Customer", WeightPct = 35, DisplayOrder = 2, IsActive = true };
            var pInt = new Perspective { CycleId = alignCycle.CycleId, PerspectiveCode = "INT", NameEn = "Internal Business Processes", WeightPct = 15, DisplayOrder = 3, IsActive = true };
            var pLrn = new Perspective { CycleId = alignCycle.CycleId, PerspectiveCode = "LRN", NameEn = "Learning & Growth", WeightPct = 25, DisplayOrder = 4, IsActive = true };
            db.Perspectives.AddRange(pFin, pCus, pInt, pLrn);
            await db.SaveChangesAsync(ct);

            var objMap = new Dictionary<string, StrategicObjective>();
            var kpiMap = new Dictionary<string, KPI>();

            string CategoryFor(Guid pid) =>
                pid == pFin.PerspectiveId ? "FINANCIAL" :
                pid == pCus.PerspectiveId ? "CUSTOMER" :
                pid == pInt.PerspectiveId ? "PROCESS" :
                "LEARNING";

            StrategicObjective AddGoal(string code, string title, string desc, Guid perspId, Guid unitId, Guid? empId, decimal weight, decimal target, string unitMeasure, string kpiCode)
            {
                var obj = new StrategicObjective
                {
                    CycleId = alignCycle.CycleId, PerspectiveId = perspId, OwnerUnitId = unitId, OwnerEmployeeId = empId,
                    ObjectiveCode = code, TitleEn = title, Description = desc,
                    WeightPct = weight, ApprovalStatus = "APPROVED", VersionNo = 1, CreatedAtUtc = now
                };
                db.StrategicObjectives.Add(obj);
                objMap[code] = obj;
                var kpi = new KPI
                {
                    ObjectiveId = obj.ObjectiveId, PerspectiveId = perspId, KpiCode = kpiCode, NameEn = title, Description = desc,
                    Category = CategoryFor(perspId),
                    KpiType = ScoringCodes.HigherIsBetter, Direction = "HIGHER_IS_BETTER",
                    AccumulationMethod = ScoringCodes.PeriodRate, UnitOfMeasure = unitMeasure,
                    AnnualTargetValue = target, WeightPct = 100, FloorPct = 0, CapPct = 120,
                    EvidenceRequired = "OPTIONAL", MinVerificationLevel = "MANAGER",
                    OwnerUnitId = unitId, OwnerEmployeeId = empId, Status = "ACTIVE", CreatedAtUtc = now
                };
                db.KPIs.Add(kpi);
                kpiMap[code] = kpi;
                return obj;
            }

            // 1. Company Level
            AddGoal("CO-F1", "Measure and increase ROI", "Company Finance target: 91", pFin.PerspectiveId, entUnit.UnitId, adminEmployee.EmployeeId, 12m, 91m, "Score", "KPI-CO-F1");
            AddGoal("CO-F2", "Cost efficiency of purchasing operations", "Company Finance target: 85", pFin.PerspectiveId, entUnit.UnitId, adminEmployee.EmployeeId, 13m, 85m, "Score", "KPI-CO-F2");
            AddGoal("CO-C1", "Improve Response Time", "Company Customer target: 90", pCus.PerspectiveId, entUnit.UnitId, adminEmployee.EmployeeId, 12m, 90m, "Score", "KPI-CO-C1");
            AddGoal("CO-C2", "Improve Support Quality", "Company Customer target: 86", pCus.PerspectiveId, entUnit.UnitId, adminEmployee.EmployeeId, 11m, 86m, "Score", "KPI-CO-C2");
            AddGoal("CO-C3", "Improve On-time delivery", "Company Customer target: 93", pCus.PerspectiveId, entUnit.UnitId, adminEmployee.EmployeeId, 12m, 93m, "Score", "KPI-CO-C3");
            AddGoal("CO-P1", "Increase Use of electronic commerce", "Company Internal Business Processes target: 92", pInt.PerspectiveId, entUnit.UnitId, adminEmployee.EmployeeId, 15m, 92m, "Score", "KPI-CO-P1");
            AddGoal("CO-L1", "Improve Access to strategic information", "Company Learning & Growth target: 92", pLrn.PerspectiveId, entUnit.UnitId, adminEmployee.EmployeeId, 13m, 92m, "Score", "KPI-CO-L1");
            AddGoal("CO-L2", "Improve Employee Satisfaction", "Company Learning & Growth target: 94", pLrn.PerspectiveId, entUnit.UnitId, adminEmployee.EmployeeId, 12m, 94m, "Score", "KPI-CO-L2");

            // 2. DG Level
            AddGoal("DG-F1", "Drive overall company ROI improvement through operational efficiency", "Cascaded from Company ROI & Cost Efficiency", pFin.PerspectiveId, dgUnit.UnitId, adminEmployee.EmployeeId, 25m, 91m, "%", "KPI-DG-F1");
            AddGoal("DG-C1", "Ensure customer response time and support quality targets are met across all departments", "Cascaded from Company Customer targets", pCus.PerspectiveId, dgUnit.UnitId, adminEmployee.EmployeeId, 30m, 90m, "%", "KPI-DG-C1");
            AddGoal("DG-P1", "Champion digital transformation (electronic commerce & strategic information access)", "Cascaded from Company e-commerce & strategic info", pInt.PerspectiveId, dgUnit.UnitId, adminEmployee.EmployeeId, 25m, 92m, "%", "KPI-DG-P1");
            AddGoal("DG-L1", "Maintain high employee satisfaction across the organization", "Cascaded from Company Employee Satisfaction", pLrn.PerspectiveId, dgUnit.UnitId, adminEmployee.EmployeeId, 20m, 94m, "%", "KPI-DG-L1");

            // 3. DDG Level
            AddGoal("DDG-F1", "Oversee ICT contribution to company ROI and cost efficiency", "Cascaded from DG Finance", pFin.PerspectiveId, ddgUnit.UnitId, mgrEmp.EmployeeId, 20m, 91m, "%", "KPI-DDG-F1");
            AddGoal("DDG-C1", "Ensure ICT systems support fast response time and high support quality", "Cascaded from DG Customer", pCus.PerspectiveId, ddgUnit.UnitId, mgrEmp.EmployeeId, 25m, 90m, "%", "KPI-DDG-C1");
            AddGoal("DDG-P1", "Accelerate adoption of electronic commerce platforms", "Cascaded from DG Digital Transformation", pInt.PerspectiveId, ddgUnit.UnitId, mgrEmp.EmployeeId, 20m, 92m, "%", "KPI-DDG-P1");
            AddGoal("DDG-L1", "Guarantee reliable access to strategic information for decision makers", "Cascaded from DG Strategic Information", pLrn.PerspectiveId, ddgUnit.UnitId, mgrEmp.EmployeeId, 20m, 92m, "%", "KPI-DDG-L1");
            AddGoal("DDG-L2", "Monitor employee satisfaction within technical teams", "Cascaded from DG Employee Satisfaction", pLrn.PerspectiveId, ddgUnit.UnitId, mgrEmp.EmployeeId, 15m, 94m, "%", "KPI-DDG-L2");

            // 4. ICT Department Level
            AddGoal("ICT-C1", "Reduce average system response time", "Linked Company Measure: Response Time", pCus.PerspectiveId, ictUnit.UnitId, mgrEmp.EmployeeId, 20m, 90m, "%", "KPI-ICT-C1");
            AddGoal("ICT-C2", "Improve first-contact resolution & support quality", "Linked Company Measure: Support Quality", pCus.PerspectiveId, ictUnit.UnitId, mgrEmp.EmployeeId, 15m, 86m, "%", "KPI-ICT-C2");
            AddGoal("ICT-P1", "Increase reliability and usage of e-commerce platforms", "Linked Company Measure: Use of electronic commerce", pInt.PerspectiveId, ictUnit.UnitId, mgrEmp.EmployeeId, 20m, 92m, "%", "KPI-ICT-P1");
            AddGoal("ICT-L1", "Ensure uninterrupted access to strategic information systems", "Linked Company Measure: Access to strategic information", pLrn.PerspectiveId, ictUnit.UnitId, mgrEmp.EmployeeId, 15m, 92m, "%", "KPI-ICT-L1");
            AddGoal("ICT-L2", "Improve ICT staff satisfaction and engagement", "Linked Company Measure: Employee Satisfaction", pLrn.PerspectiveId, ictUnit.UnitId, mgrEmp.EmployeeId, 15m, 94m, "%", "KPI-ICT-L2");
            AddGoal("ICT-F1", "Optimize ICT operational costs contributing to ROI", "Linked Company Measure: Measure and increase ROI", pFin.PerspectiveId, ictUnit.UnitId, mgrEmp.EmployeeId, 15m, 91m, "%", "KPI-ICT-F1");

            // 5. Network Team Level
            AddGoal("NET-C1", "Maintain network uptime >= 99.5%", "Supports Response Time & On-time delivery", pCus.PerspectiveId, netUnit.UnitId, mgrEmp.EmployeeId, 20m, 99.5m, "%", "KPI-NET-C1");
            AddGoal("NET-C2", "Reduce average network latency / response time", "Directly impacts Response Time", pCus.PerspectiveId, netUnit.UnitId, mgrEmp.EmployeeId, 20m, 95m, "%", "KPI-NET-C2");
            AddGoal("NET-P1", "Ensure stable connectivity for e-commerce platforms", "Supports Use of electronic commerce", pInt.PerspectiveId, netUnit.UnitId, mgrEmp.EmployeeId, 20m, 99.8m, "%", "KPI-NET-P1");
            AddGoal("NET-L1", "Provide reliable access to strategic information systems", "Supports Access to strategic information", pLrn.PerspectiveId, netUnit.UnitId, mgrEmp.EmployeeId, 15m, 99.5m, "%", "KPI-NET-L1");
            AddGoal("NET-C3", "Achieve high internal customer (user) satisfaction scores", "Supports Support Quality & Employee Satisfaction", pCus.PerspectiveId, netUnit.UnitId, mgrEmp.EmployeeId, 15m, 90m, "%", "KPI-NET-C3");
            AddGoal("NET-F1", "Optimize network infrastructure costs", "Contributes to Cost efficiency & ROI", pFin.PerspectiveId, netUnit.UnitId, mgrEmp.EmployeeId, 10m, 90m, "%", "KPI-NET-F1");

            // 6. Individual Level (Network Engineer / Technician)
            AddGoal("IND-01", "Achieve personal network uptime contribution of >= 99.7%", "Network Engineer daily execution", pCus.PerspectiveId, netUnit.UnitId, netEngineer.EmployeeId, 20m, 99.7m, "%", "KPI-IND-01");
            AddGoal("IND-02", "Resolve network-related incidents within SLA (Critical <= 1 hour)", "Network Engineer incident SLA", pCus.PerspectiveId, netUnit.UnitId, netEngineer.EmployeeId, 20m, 95m, "%", "KPI-IND-02");
            AddGoal("IND-03", "Reduce average ticket resolution time by 15%", "Network Engineer MTTR improvement", pCus.PerspectiveId, netUnit.UnitId, netEngineer.EmployeeId, 15m, 15m, "%", "KPI-IND-03");
            AddGoal("IND-04", "Complete monthly proactive network health checks and documentation", "Proactive preventive audits", pFin.PerspectiveId, netUnit.UnitId, netEngineer.EmployeeId, 10m, 12m, "Checks", "KPI-IND-04");
            AddGoal("IND-05", "Support zero critical downtime on e-commerce / strategic systems", "Zero critical outage target", pInt.PerspectiveId, netUnit.UnitId, netEngineer.EmployeeId, 15m, 100m, "%", "KPI-IND-05");
            AddGoal("IND-06", "Maintain personal customer satisfaction rating >= 90%", "Individual user CSAT", pCus.PerspectiveId, netUnit.UnitId, netEngineer.EmployeeId, 10m, 90m, "%", "KPI-IND-06");
            AddGoal("IND-07", "Complete assigned training / certifications related to network optimization", "Individual technical upskilling", pLrn.PerspectiveId, netUnit.UnitId, netEngineer.EmployeeId, 10m, 100m, "%", "KPI-IND-07");

            await db.SaveChangesAsync(ct);

            void LinkCascade(string parentCode, string childCode, decimal weight, string status = "APPROVED")
            {
                if (!objMap.TryGetValue(parentCode, out var po) || !objMap.TryGetValue(childCode, out var co)) return;
                if (po.PerspectiveId != co.PerspectiveId) return;
                kpiMap.TryGetValue(parentCode, out var pk);
                kpiMap.TryGetValue(childCode, out var ck);
                db.ObjectiveCascadingLinks.Add(new ObjectiveCascadingLink
                {
                    CycleId = alignCycle.CycleId,
                    PerspectiveId = po.PerspectiveId,
                    ParentObjectiveId = po.ObjectiveId,
                    ChildObjectiveId = co.ObjectiveId,
                    ParentKpiId = pk?.KpiId,
                    ChildKpiId = ck?.KpiId,
                    CascadeMode = ScoringCodes.CascadeScoreContribution,
                    ContributionWeightPct = weight,
                    AllocatedTargetValue = ck?.AnnualTargetValue,
                    AllocationSharePct = weight,
                    ApprovalStatus = status,
                    EffectiveFrom = now.Date
                });
            }

            foreach (var (p, c, w) in new[]
            {
                ("CO-F1", "DG-F1", 50m), ("CO-F2", "DG-F1", 50m),
                ("CO-C1", "DG-C1", 40m), ("CO-C2", "DG-C1", 30m), ("CO-C3", "DG-C1", 30m),
                ("CO-P1", "DG-P1", 100m),
                ("CO-L1", "DG-L1", 50m), ("CO-L2", "DG-L1", 50m),
                ("DG-F1", "DDG-F1", 100m), ("DG-C1", "DDG-C1", 100m),
                ("DG-P1", "DDG-P1", 100m), ("DG-L1", "DDG-L1", 50m), ("DG-L1", "DDG-L2", 50m),
                ("DDG-C1", "ICT-C1", 55m), ("DDG-C1", "ICT-C2", 45m),
                ("DDG-P1", "ICT-P1", 100m), ("DDG-L1", "ICT-L1", 100m), ("DDG-L2", "ICT-L2", 100m), ("DDG-F1", "ICT-F1", 100m),
                ("ICT-C1", "NET-C1", 50m), ("ICT-C1", "NET-C2", 50m),
                ("ICT-P1", "NET-P1", 100m), ("ICT-L1", "NET-L1", 100m),
                ("ICT-C2", "NET-C3", 100m), ("ICT-F1", "NET-F1", 100m),
                ("NET-C1", "IND-01", 50m), ("NET-C1", "IND-02", 50m), ("NET-C2", "IND-03", 100m),
                ("NET-F1", "IND-04", 100m), ("NET-P1", "IND-05", 100m),
                ("NET-C3", "IND-06", 100m), ("NET-L1", "IND-07", 100m)
            })
            {
                LinkCascade(p, c, w);
            }
            await db.SaveChangesAsync(ct);
        }

        // --- Rich 6-Tier EPSS Seed Data: Units, Employees, FiscalPeriods, Multi-Quarter Actuals, Variance Notes & Alert Outbox ---
        var procUnit = await EnsureUnit("PROC", "Supply & Procurement Directorate", 4, "DIRECTORATE", ddgUnit.UnitId, "ENT.DG.DDG.PROC/");
        var coldUnit = await EnsureUnit("COLD", "Cold-Chain & Fleet Operations Team", 5, "TEAM", procUnit.UnitId, "ENT.DG.DDG.PROC.COLD/");
        var bdrUnit = await EnsureUnit("BDR", "Bahir Dar Regional Hub", 4, "BRANCH", ddgUnit.UnitId, "ENT.DG.DDG.BDR/");
        var mklUnit = await EnsureUnit("MKL", "Mekelle Regional Hub", 4, "BRANCH", ddgUnit.UnitId, "ENT.DG.DDG.MKL/");

        async Task<Employee> EnsureEmp(string ext, string name, string email, Guid unitId, Guid? supId)
        {
            var existing = await db.Employees.FirstOrDefaultAsync(e => e.HrExternalId == ext, ct);
            if (existing is not null) return existing;
            var e = Emp(ext, name, email, unitId, supId);
            db.Employees.Add(e);
            await db.SaveChangesAsync(ct);
            db.EmployeeAssignments.Add(new EmployeeAssignment
            {
                EmployeeId = e.EmployeeId, UnitId = unitId, SupervisorId = supId,
                AssignmentType = "PRIMARY", AllocationPct = 100, IsPrimaryScorecard = true,
                EffectiveFrom = now.Date, CreatedAtUtc = now, CreatedBy = "seed"
            });
            await db.SaveChangesAsync(ct);
            return e;
        }

        var dgEmp = await EnsureEmp("EPSS-1001", "Dr. Solomon Kebede (Director General)", "dg@epss.local", dgUnit.UnitId, null);
        var ddgEmp = await EnsureEmp("EPSS-1002", "Dr. Rahel Girma (Deputy DG - Operations)", "ddg@epss.local", ddgUnit.UnitId, dgEmp.EmployeeId);
        var ictDir = await EnsureEmp("EPSS-2001", "Yitamen Ayele (ICT Director)", "yitamen.ayele@epss.gov.et", ictUnit.UnitId, ddgEmp.EmployeeId);
        var procDir = await EnsureEmp("EPSS-2002", "Dr. Selamawit Tesfaye (Procurement Director)", "s.tesfaye@epss.gov.et", procUnit.UnitId, ddgEmp.EmployeeId);
        var netLead = await EnsureEmp("EPSS-3001", "Mekdes Tadesse (Network Team Lead)", "m.tadesse@epss.local", netUnit.UnitId, ictDir.EmployeeId);
        var coldLead = await EnsureEmp("EPSS-3002", "Tewodros Alemu (Cold-Chain Lead)", "t.alemu@epss.gov.et", coldUnit.UnitId, procDir.EmployeeId);
        var sysEng = await EnsureEmp("EPSS-3003", "Biniam Kassahun (Systems Engineer)", "b.kassahun@epss.local", netUnit.UnitId, netLead.EmployeeId);
        var fleetSup = await EnsureEmp("EPSS-3004", "Hanna Alemu (Fleet Supervisor)", "h.alemu@epss.local", coldUnit.UnitId, coldLead.EmployeeId);
        var bdrMgr = await EnsureEmp("EPSS-3005", "Girma Wolde (Bahir Dar Hub Manager)", "g.wolde@epss.local", bdrUnit.UnitId, ddgEmp.EmployeeId);
        var mklMgr = await EnsureEmp("EPSS-3006", "Tigist Haile (Mekelle Hub Manager)", "t.haile@epss.local", mklUnit.UnitId, ddgEmp.EmployeeId);

        // Ensure IT-BSC-ALIGN cycle has monthly & quarterly fiscal periods so roll-up engine can evaluate it directly
        var alignCycleRef = await db.PlanningCycles.FirstOrDefaultAsync(c => c.PlanCode == "IT-BSC-ALIGN", ct);
        if (alignCycleRef is not null && !await db.FiscalPeriods.AnyAsync(p => p.CycleId == alignCycleRef.CycleId, ct))
        {
            var startDt = new DateTime(year, 1, 1, 0, 0, 0, DateTimeKind.Utc);
            for (int m = 1; m <= 12; m++)
                db.FiscalPeriods.Add(new FiscalPeriod
                {
                    CycleId = alignCycleRef.CycleId, PeriodCode = $"M{m:D2}", PeriodType = "MONTHLY", SequenceNo = (byte)m,
                    LabelEn = startDt.AddMonths(m - 1).ToString("MMMM yyyy"),
                    StartDateUtc = new DateTimeOffset(startDt.AddMonths(m - 1)),
                    EndDateUtc = new DateTimeOffset(startDt.AddMonths(m).AddDays(-1)),
                    MonthsFrom = (byte)m, MonthsTo = (byte)m
                });
            foreach (var (code, type, from, to) in new[] { ("Q1", "QUARTERLY", 1, 3), ("Q2", "QUARTERLY", 4, 6), ("Q3", "QUARTERLY", 7, 9), ("Q4", "QUARTERLY", 10, 12), ("ANN", "ANNUAL", 1, 12) })
                db.FiscalPeriods.Add(new FiscalPeriod
                {
                    CycleId = alignCycleRef.CycleId, PeriodCode = code, PeriodType = type, SequenceNo = (byte)(12 + from),
                    LabelEn = code,
                    StartDateUtc = new DateTimeOffset(startDt.AddMonths(from - 1)),
                    EndDateUtc = new DateTimeOffset(startDt.AddMonths(to).AddDays(-1)),
                    MonthsFrom = (byte)from, MonthsTo = (byte)to
                });
            await db.SaveChangesAsync(ct);
        }

        // Seed multi-quarter Q1-Q4 actuals on main cycle KPIs (plus individual employee actuals for live bottom-up roll-up)
        if (!await db.PerformanceActuals.AnyAsync(a => a.SourceSystem == "EPSS_RICH_SEED", ct))
        {
            var mainPeriods = await db.FiscalPeriods.Where(p => p.CycleId == cycle.CycleId).ToDictionaryAsync(p => p.PeriodCode, ct);
            var allKpisByCode = (await db.KPIs.AsNoTracking().ToListAsync(ct)).GroupBy(k => k.KpiCode).ToDictionary(g => g.Key, g => g.First());

            void SeedAct(string kpiCode, string periodCode, string subjectType, Guid subjectId, decimal target, decimal actual, decimal achPct, int daysAgo)
            {
                if (!allKpisByCode.TryGetValue(kpiCode, out var kpi) || !mainPeriods.TryGetValue(periodCode, out var per)) return;
                if (db.PerformanceActuals.Local.Any(x => x.KpiId == kpi.KpiId && x.PeriodId == per.PeriodId && x.SubjectId == subjectId)) return;
                db.PerformanceActuals.Add(new PerformanceActual
                {
                    ActualId = Guid.NewGuid(),
                    KpiId = kpi.KpiId,
                    PeriodId = per.PeriodId,
                    SubjectType = subjectType,
                    SubjectId = subjectId,
                    TargetValue = target,
                    RawActualValue = actual,
                    AchievementPct = achPct,
                    Status = "VERIFIED",
                    VerificationLevel = "MANAGER",
                    VerificationStatus = "VERIFIED",
                    SubmittedBy = "seed-epss",
                    SubmittedAtUtc = now.AddDays(-daysAgo),
                    VerifiedBy = "s.tesfaye@epss.gov.et",
                    VerifiedAtUtc = now.AddDays(-Math.Max(1, daysAgo - 1)),
                    ServerReceivedAtUtc = now.AddDays(-daysAgo),
                    SourceSystem = "EPSS_RICH_SEED"
                });
            }

            // Main cycle multi-quarter progression (Q2, Q3, Q4 to complement Q1 already seeded)
            foreach (var (pCode, days, etb, otd, fill, cold, defVal, trn) in new[]
            {
                ("Q2", 180, 96.4m, 92.8m, 88.2m, 96.4m, 14500m, 78.5m),
                ("Q3", 90, 101.2m, 95.1m, 91.5m, 98.1m, 9800m, 72.0m),
                ("Q4", 12, 104.8m, 97.4m, 94.3m, 99.0m, 17200m, 68.5m)
            })
            {
                SeedAct("KPI-ETB-01", pCode, ScoringCodes.SubjectUnit, hawUnit.UnitId, 300000m, 300000m * etb / 100m, etb, days);
                SeedAct("KPI-OTD-01", pCode, ScoringCodes.SubjectUnit, hawUnit.UnitId, 95m, 95m * otd / 100m, otd, days);
                SeedAct("KPI-FILL-01", pCode, ScoringCodes.SubjectUnit, addUnit.UnitId, 92m, 92m * fill / 100m, fill, days);
                SeedAct("KPI-COLD-01", pCode, ScoringCodes.SubjectUnit, addUnit.UnitId, 99m, 99m * cold / 100m, cold, days);
                SeedAct("KPI-DEF-01", pCode, ScoringCodes.SubjectUnit, hawUnit.UnitId, 0m, defVal, Math.Round(Math.Max(0m, 100m - defVal / 500m), 1), days);
                SeedAct("KPI-TRN-01", pCode, ScoringCodes.SubjectUnit, entUnit.UnitId, 90m, 90m * trn / 100m, trn, days);
            }

            // Monthly employee-level actuals across 6-tier units so EmployeeRollupPct computes live
            SeedAct("KPI-OTD-01", "M03", "EMPLOYEE", demoEmp.EmployeeId, 95m, 91.5m, 96.3m, 18);
            SeedAct("KPI-ETB-01", "M03", "EMPLOYEE", mgrEmp.EmployeeId, 100000m, 97800m, 97.8m, 16);
            SeedAct("KPI-COLD-01", "M03", "EMPLOYEE", coldLead.EmployeeId, 99m, 97.4m, 98.4m, 14);
            SeedAct("KPI-COLD-01", "M03", "EMPLOYEE", fleetSup.EmployeeId, 99m, 91.8m, 92.7m, 14);
            SeedAct("KPI-FILL-01", "M03", "EMPLOYEE", bdrMgr.EmployeeId, 92m, 84.6m, 92.0m, 12);
            SeedAct("KPI-FILL-01", "M03", "EMPLOYEE", mklMgr.EmployeeId, 92m, 71.2m, 77.4m, 12);
            SeedAct("KPI-TRN-01", "M03", "EMPLOYEE", netEngineer.EmployeeId, 90m, 86.4m, 96.0m, 10);
            SeedAct("KPI-TRN-01", "M03", "EMPLOYEE", sysEng.EmployeeId, 90m, 79.0m, 87.8m, 10);
            SeedAct("KPI-TRN-01", "M03", "EMPLOYEE", ictDir.EmployeeId, 90m, 88.2m, 98.0m, 10);
            SeedAct("KPI-OTD-01", "M03", "EMPLOYEE", procDir.EmployeeId, 95m, 89.5m, 94.2m, 10);

            // IT-BSC-ALIGN actuals across all 6 tiers (Company -> DG -> DDG -> ICT -> NET -> Individual)
            if (alignCycleRef is not null)
            {
                var aPeriods = await db.FiscalPeriods.Where(p => p.CycleId == alignCycleRef.CycleId).ToDictionaryAsync(p => p.PeriodCode, ct);
                void SeedAlignAct(string kpiCode, string pCode, string sType, Guid sId, decimal target, decimal achPct, int daysAgo)
                {
                    if (!allKpisByCode.TryGetValue(kpiCode, out var kpi) || !aPeriods.TryGetValue(pCode, out var per)) return;
                    db.PerformanceActuals.Add(new PerformanceActual
                    {
                        ActualId = Guid.NewGuid(),
                        KpiId = kpi.KpiId, PeriodId = per.PeriodId,
                        SubjectType = sType, SubjectId = sId,
                        TargetValue = target, RawActualValue = Math.Round(target * achPct / 100m, 2),
                        AchievementPct = achPct, Status = "VERIFIED",
                        VerificationLevel = "MANAGER", VerificationStatus = "VERIFIED",
                        SubmittedBy = "yitamen.ayele@epss.gov.et", SubmittedAtUtc = now.AddDays(-daysAgo),
                        VerifiedBy = "dg@epss.local", VerifiedAtUtc = now.AddDays(-Math.Max(1, daysAgo - 1)),
                        ServerReceivedAtUtc = now.AddDays(-daysAgo), SourceSystem = "EPSS_RICH_SEED"
                    });
                }

                SeedAlignAct("KPI-CO-F1", "Q4", ScoringCodes.SubjectUnit, entUnit.UnitId, 91m, 96.4m, 10);
                SeedAlignAct("KPI-CO-C1", "Q4", ScoringCodes.SubjectUnit, entUnit.UnitId, 90m, 94.8m, 10);
                SeedAlignAct("KPI-CO-P1", "Q4", ScoringCodes.SubjectUnit, entUnit.UnitId, 92m, 91.2m, 10);
                SeedAlignAct("KPI-CO-L1", "Q4", ScoringCodes.SubjectUnit, entUnit.UnitId, 92m, 95.1m, 10);
                SeedAlignAct("KPI-DG-F1", "Q4", ScoringCodes.SubjectUnit, dgUnit.UnitId, 91m, 95.0m, 9);
                SeedAlignAct("KPI-DG-C1", "Q4", ScoringCodes.SubjectUnit, dgUnit.UnitId, 90m, 96.2m, 9);
                SeedAlignAct("KPI-DDG-C1", "Q4", ScoringCodes.SubjectUnit, ddgUnit.UnitId, 90m, 94.5m, 8);
                SeedAlignAct("KPI-DDG-P1", "Q4", ScoringCodes.SubjectUnit, ddgUnit.UnitId, 92m, 89.4m, 8);
                SeedAlignAct("KPI-ICT-C1", "Q4", ScoringCodes.SubjectUnit, ictUnit.UnitId, 90m, 97.1m, 7);
                SeedAlignAct("KPI-ICT-P1", "Q4", ScoringCodes.SubjectUnit, ictUnit.UnitId, 92m, 86.8m, 7);
                SeedAlignAct("KPI-NET-C1", "Q4", ScoringCodes.SubjectUnit, netUnit.UnitId, 99.5m, 99.8m, 6);
                SeedAlignAct("KPI-NET-C2", "Q4", ScoringCodes.SubjectUnit, netUnit.UnitId, 95m, 93.4m, 6);
                SeedAlignAct("KPI-IND-01", "M03", "EMPLOYEE", netEngineer.EmployeeId, 99.7m, 100.1m, 5);
                SeedAlignAct("KPI-IND-02", "M03", "EMPLOYEE", netEngineer.EmployeeId, 95m, 96.8m, 5);
                SeedAlignAct("KPI-IND-07", "M03", "EMPLOYEE", netEngineer.EmployeeId, 100m, 68.5m, 5);
                SeedAlignAct("KPI-IND-01", "M03", "EMPLOYEE", sysEng.EmployeeId, 99.7m, 94.2m, 5);
                SeedAlignAct("KPI-IND-05", "M03", "EMPLOYEE", sysEng.EmployeeId, 100m, 98.0m, 5);
            }

            await db.SaveChangesAsync(ct);
        }

        // Seed persisted KPI variance notes (stored in CollaborationComments with EntityType = "KPI_VARIANCE")
        if (!await db.CollaborationComments.AnyAsync(c => c.EntityType == "KPI_VARIANCE", ct))
        {
            var kpiLookup = (await db.KPIs.AsNoTracking().ToListAsync(ct)).GroupBy(k => k.KpiCode).ToDictionary(g => g.Key, g => g.First());
            void SeedNote(string kpiCode, string category, string author, string note, string actionPlan, int daysAgo)
            {
                if (!kpiLookup.TryGetValue(kpiCode, out var kpi)) return;
                db.CollaborationComments.Add(new CollaborationComment
                {
                    CommentId = Guid.NewGuid(),
                    EntityType = "KPI_VARIANCE",
                    EntityId = kpi.KpiId,
                    AuthorUserId = "seed-epss",
                    Body = System.Text.Json.JsonSerializer.Serialize(new { category, note, actionPlan, authorName = author }),
                    CreatedAtUtc = now.AddDays(-daysAgo)
                });
            }
            SeedNote("KPI-ETB-01", "VERIFIED", "Dr. Selamawit Tesfaye", "Hawassa Branch exceeded quarterly RDF revenue target following accelerated hospital credit reconciliation.", "Maintain automated monthly receivables aging review.", 10);
            SeedNote("KPI-DEF-01", "VARIANCE", "Tewodros Alemu", "Short-dated batch transfers from regional hubs pushed Q4 write-off exposure above watch threshold.", "Activate FEFO redistribution alert 120 days prior to expiry across all hubs.", 8);
            SeedNote("KPI-TRN-01", "ROOT_CAUSE", "Yitamen Ayele", "Certification completion dropped to 68.5% due to delayed GMP trainer scheduling for Mekelle and Bahir Dar cohorts.", "Shift cohort 3 to blended e-learning with supervisor sign-off before Q1 close.", 5);
            SeedNote("KPI-COLD-01", "VERIFIED", "Dr. Rahel Girma", "99.0% temperature compliance achieved after solar-backup retrofit on central cold rooms.", "Expand IoT excursion sensors to remaining regional hubs.", 4);
            SeedNote("KPI-OTD-01", "ACTION_PLAN", "Selam Tesfaye", "Fleet dispatch turnaround improved by 2.3 points with GPS route batching.", "Add contingency carrier SLA for peak rainy-season routes.", 6);
            await db.SaveChangesAsync(ct);
        }

        // Seed initial persisted KPI threshold alert dispatch record if outbox is empty
        if (!await db.Notifications.AnyAsync(n => n.TemplateCode == "KPI_TOLERANCE_BREACH", ct))
        {
            var alertNotif = new Notification
            {
                NotificationId = Guid.NewGuid(),
                UserId = "yitamen.ayele@epss.gov.et",
                Category = "RISK",
                Title = "[CRITICAL] KPI-TRN-01 Threshold Breach (68.5%)",
                Body = "Supply chain certification completion rate fell below the 70.0% critical tolerance floor (QoQ -3.5 pts). Escalated to accountable owner with executive CC.",
                LinkUrl = "/Dashboard/Executive",
                Channel = "INAPP",
                TemplateCode = "KPI_TOLERANCE_BREACH",
                Priority = 3,
                CreatedAtUtc = now.AddDays(-2),
                CorrelationId = Guid.NewGuid()
            };
            db.Notifications.Add(alertNotif);
            db.NotificationDispatchs.Add(new NotificationDispatch
            {
                DispatchId = Guid.NewGuid(),
                NotificationId = alertNotif.NotificationId,
                Channel = "EMAIL",
                Recipient = "admin@epss.local; CC:yitamen.ayele@epss.gov.et",
                Status = "SENT",
                AttemptCount = 1,
                SentAtUtc = now.AddDays(-2),
                CreatedAtUtc = now.AddDays(-2)
            });
            db.TransactionalOutboxes.Add(new TransactionalOutbox
            {
                OutboxId = Guid.NewGuid(),
                EventType = "EMAIL_KPI_THRESHOLD_ALERT",
                AggregateType = "Notification",
                AggregateId = alertNotif.NotificationId,
                PayloadJson = System.Text.Json.JsonSerializer.Serialize(new { kpiCode = "KPI-TRN-01", severity = "CRITICAL", scorePct = 68.5, recipient = "admin@epss.local; CC:yitamen.ayele@epss.gov.et" }),
                OccurredAtUtc = now.AddDays(-2),
                DispatchStatus = "DISPATCHED",
                Attempts = 1,
                DispatchedAtUtc = now.AddDays(-2)
            });
            await db.SaveChangesAsync(ct);
        }

        // --- Idempotent Perspective Classification Backfill for existing records ---
        var missingKpis = await db.KPIs.Where(k => k.PerspectiveId == null || string.IsNullOrEmpty(k.Category)).ToListAsync(ct);
        var missingLinks = await db.ObjectiveCascadingLinks.Where(l => l.PerspectiveId == null).ToListAsync(ct);
        if (missingKpis.Count > 0 || missingLinks.Count > 0)
        {
            var objPerspLookup = await db.StrategicObjectives.AsNoTracking()
                .ToDictionaryAsync(o => o.ObjectiveId, o => o.PerspectiveId, ct);
            var perspCodeLookup = await db.Perspectives.AsNoTracking()
                .ToDictionaryAsync(p => p.PerspectiveId, p => p.PerspectiveCode, ct);
            static string ToCanonicalCategory(string? code) => (code ?? "").ToUpperInvariant() switch
            {
                "FIN" or "FINANCIAL" => "FINANCIAL",
                "CUS" or "CUSTOMER" => "CUSTOMER",
                "INT" or "PROC" or "PROCESS" => "PROCESS",
                "LRN" or "LEARNING" => "LEARNING",
                _ => "PROCESS"
            };
            var touched = false;
            foreach (var k in missingKpis)
            {
                if (objPerspLookup.TryGetValue(k.ObjectiveId, out var pid))
                {
                    if (k.PerspectiveId == null) { k.PerspectiveId = pid; touched = true; }
                    if (string.IsNullOrEmpty(k.Category) && perspCodeLookup.TryGetValue(pid, out var pcode))
                    {
                        k.Category = ToCanonicalCategory(pcode);
                        touched = true;
                    }
                }
            }
            foreach (var l in missingLinks)
            {
                if (objPerspLookup.TryGetValue(l.ParentObjectiveId, out var pid))
                {
                    l.PerspectiveId = pid;
                    touched = true;
                }
            }
            if (touched) await db.SaveChangesAsync(ct);
        }
    }
}
