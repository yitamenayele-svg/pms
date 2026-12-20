namespace EPMS.Application;

/// <summary>Single-writer hash-chained audit append (Spec §7.3/§11.8). Genesis Prev = 64 zeros.</summary>
public interface IAuditService
{
    Task AppendAsync(string entityType, Guid? entityId, string eventType, string? actorUserId,
        string? beforeJson, string? afterJson, decimal? scoreDelta, Guid? formulaVersionId = null, CancellationToken ct = default);
    Task<bool> VerifyChainAsync(CancellationToken ct = default);
}

/// <summary>Blob storage port for evidence files (Spec §7.5). Local-disk implementation ships; S3 via options swap.</summary>
public interface IFileStorage
{
    Task<string> SaveAsync(Stream content, string storedFileName, CancellationToken ct = default);
    Task<Stream> OpenReadAsync(string storageUri, CancellationToken ct = default);
    Task<string> ComputeSha256Async(string storageUri, CancellationToken ct = default);
}

/// <summary>Current principal + OrgScope (Spec §8).</summary>
public interface ICurrentUser
{
    string? UserId { get; }
    Guid? EmployeeId { get; }
    string? DisplayName { get; }
    IReadOnlyList<string> Roles { get; }
    string? OrgPathPrefix { get; }
    bool IsInScope(string? unitHierarchyPathText);
}
