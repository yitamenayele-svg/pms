using System.Security.Claims;
using EPMS.Application;
using EPMS.Domain;
using EPMS.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace EPMS.Web.Services;

/// <summary>OrgScope-aware current principal (Spec §8): identity + AspNetUserLink scope cache, re-checked server-side.</summary>
public sealed class CurrentUser : ICurrentUser
{
    private readonly IHttpContextAccessor _http;
    private readonly EpmsDbContext _db;
    private AspNetUserLink? _link;
    private bool _loaded;

    public CurrentUser(IHttpContextAccessor http, EpmsDbContext db) { _http = http; _db = db; }

    private ClaimsPrincipal? Principal => _http.HttpContext?.User;

    public string? UserId => Principal?.FindFirstValue(ClaimTypes.NameIdentifier);

    public string? DisplayName => Principal?.FindFirstValue(ClaimTypes.Name) ?? Principal?.Identity?.Name;

    public IReadOnlyList<string> Roles => Principal?.FindAll(ClaimTypes.Role).Select(c => c.Value).ToList() ?? new List<string>();

    private async Task<AspNetUserLink?> LoadLinkAsync()
    {
        if (_loaded) return _link;
        _loaded = true;
        if (UserId is null) return null;
        _link = await _db.AspNetUserLinks.AsNoTracking().FirstOrDefaultAsync(l => l.UserId == UserId);
        return _link;
    }

    public Guid? EmployeeId
    {
        get { LoadLinkAsync().GetAwaiter().GetResult(); return _link?.EmployeeId; }
    }

    public string? OrgPathPrefix
    {
        get { LoadLinkAsync().GetAwaiter().GetResult(); return _link?.AuthorizedOrgPathPrefix; }
    }

    public bool IsInScope(string? unitHierarchyPathText)
    {
        if (Roles.Contains("SystemAdmin")) return true;
        var prefix = OrgPathPrefix;
        if (string.IsNullOrEmpty(prefix) || string.IsNullOrEmpty(unitHierarchyPathText)) return true; // unscoped rows visible to staff
        return unitHierarchyPathText.StartsWith(prefix, StringComparison.OrdinalIgnoreCase);
    }
}
