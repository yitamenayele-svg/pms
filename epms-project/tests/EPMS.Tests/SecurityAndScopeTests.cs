using EPMS.Application.Security;
using Xunit;

namespace EPMS.Tests;

public sealed class SecurityAndScopeTests
{
    [Fact]
    public void DataAccessRules_DenyByDefaultForAdminAndAuditEntities()
    {
        Assert.False(DataAccessRules.CanReadEntity("SystemPolicy", new[] { "Employee" }));
        Assert.False(DataAccessRules.CanReadEntity("RolePermission", new[] { "HrOfficer" }));
        Assert.False(DataAccessRules.CanReadEntity("ScoreAuditTrail", new[] { "Manager" }));
        Assert.True(DataAccessRules.CanReadEntity("ScoreAuditTrail", new[] { "Auditor" }));
        Assert.True(DataAccessRules.CanReadEntity("SystemPolicy", new[] { "SystemAdmin" }));
    }

    [Fact]
    public void DataAccessRules_CompensationAndPeopleEntities_EnforceRoleAllowlist()
    {
        Assert.False(DataAccessRules.CanReadEntity("CompensationReview", new[] { "Employee" }));
        Assert.True(DataAccessRules.CanReadEntity("CompensationReview", new[] { "HrOfficer" }));
        Assert.False(DataAccessRules.CanReadEntity("DsarRequest", new[] { "BranchManager" }));
        Assert.True(DataAccessRules.CanReadEntity("DsarRequest", new[] { "DirectorGeneral" }));
    }

    [Fact]
    public void DataAccessRules_IsScopeExempt_GrantsOrgWideReadOnlyToPrivilegedRoles()
    {
        Assert.True(DataAccessRules.IsScopeExempt(new[] { "SystemAdmin" }));
        Assert.True(DataAccessRules.IsScopeExempt(new[] { "Auditor" }));
        Assert.True(DataAccessRules.IsScopeExempt(new[] { "DirectorGeneral" }));
        Assert.True(DataAccessRules.IsScopeExempt(new[] { "PlanningDirector" }));
        Assert.False(DataAccessRules.IsScopeExempt(new[] { "BranchManager" }));
        Assert.False(DataAccessRules.IsScopeExempt(new[] { "Employee" }));
    }
}
