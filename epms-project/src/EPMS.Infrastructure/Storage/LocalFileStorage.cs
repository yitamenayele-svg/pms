using System.Security.Cryptography;
using EPMS.Application;
using Microsoft.Extensions.Configuration;

namespace EPMS.Infrastructure.Storage;

/// <summary>Local-disk evidence blob store (Spec §7.5). Swap for S3/Azure behind IFileStorage in production.</summary>
public sealed class LocalFileStorage : IFileStorage
{
    private readonly string _root;

    public LocalFileStorage(IConfiguration config)
    {
        _root = config["Epms:EvidenceRoot"] ?? Path.Combine(AppContext.BaseDirectory, "evidence");
        Directory.CreateDirectory(_root);
    }

    private string FullPath(string storageUri) => Path.Combine(_root, Path.GetFileName(storageUri));

    public async Task<string> SaveAsync(Stream content, string storedFileName, CancellationToken ct = default)
    {
        var safe = Path.GetFileName(storedFileName);
        await using var fs = new FileStream(FullPath(safe), FileMode.Create, FileAccess.Write, FileShare.None, 81920, useAsync: true);
        await content.CopyToAsync(fs, ct);
        return safe;
    }

    public Task<Stream> OpenReadAsync(string storageUri, CancellationToken ct = default)
        => Task.FromResult<Stream>(new FileStream(FullPath(storageUri), FileMode.Open, FileAccess.Read, FileShare.Read, 81920, useAsync: true));

    public async Task<string> ComputeSha256Async(string storageUri, CancellationToken ct = default)
    {
        await using var fs = new FileStream(FullPath(storageUri), FileMode.Open, FileAccess.Read, FileShare.Read, 81920, useAsync: true);
        return Convert.ToHexString(await SHA256.HashDataAsync(fs, ct)).ToLowerInvariant();
    }
}
