using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using EPMS.Application;
using Microsoft.Extensions.Configuration;

namespace EPMS.Infrastructure.Storage;

/// <summary>
/// S3-compatible object storage (v2.0 Phase 3) behind IFileStorage: AWS Signature Version 4 signed
/// PUT/GET against any S3-compatible endpoint (AWS S3, MinIO, Ceph, Wasabi…). Selected in Program.cs
/// by Storage:Provider=S3 with Storage:S3:{ServiceUrl,Region,Bucket,AccessKey,SecretKey,PathStyle}.
/// URIs are returned as s3://{bucket}/{key}; LocalFileStorage remains the default/single-node option.
/// </summary>
public sealed class S3CompatibleFileStorage(IConfiguration config, IHttpClientFactory httpFactory) : IFileStorage
{
    private readonly string _serviceUrl = (config["Storage:S3:ServiceUrl"] ?? "https://s3.amazonaws.com").TrimEnd('/');
    private readonly string _region = config["Storage:S3:Region"] ?? "us-east-1";
    private readonly string _bucket = config["Storage:S3:Bucket"] ?? "epms-evidence";
    private readonly string _accessKey = config["Storage:S3:AccessKey"] ?? "";
    private readonly string _secretKey = config["Storage:S3:SecretKey"] ?? "";
    private readonly bool _pathStyle = !string.Equals(config["Storage:S3:PathStyle"], "false", StringComparison.OrdinalIgnoreCase);

    private Uri ObjectUri(string key)
    {
        string k = Uri.EscapeDataString(key).Replace("%2F", "/", StringComparison.OrdinalIgnoreCase);
        return _pathStyle
            ? new Uri($"{_serviceUrl}/{_bucket}/{k}")
            : new Uri($"{_serviceUrl.Split("://", 2)[0]}://{_bucket}.{_serviceUrl.Split("://", 2)[1]}/{k}");
    }

    private string KeyOf(string storageUri)
    {
        if (storageUri.StartsWith("s3://", StringComparison.OrdinalIgnoreCase))
        {
            var rest = storageUri[5..];
            int slash = rest.IndexOf('/');
            return slash >= 0 ? rest[(slash + 1)..] : rest;
        }
        return Path.GetFileName(storageUri);
    }

    private static byte[] HmacSha256(byte[] key, string data)
    {
        using var h = new HMACSHA256(key);
        return h.ComputeHash(Encoding.UTF8.GetBytes(data));
    }

    private void Sign(HttpRequestMessage req, byte[] payload, DateTimeOffset now)
    {
        string amzDate = now.UtcDateTime.ToString("yyyyMMddTHHmmssZ", System.Globalization.CultureInfo.InvariantCulture);
        string date = now.UtcDateTime.ToString("yyyyMMdd", System.Globalization.CultureInfo.InvariantCulture);
        string payloadHash = Convert.ToHexString(SHA256.HashData(payload)).ToLowerInvariant();
        string canonicalUri = req.RequestUri!.AbsolutePath;
        var headers = new SortedDictionary<string, string>(StringComparer.Ordinal)
        {
            ["host"] = req.RequestUri.Host,
            ["x-amz-content-sha256"] = payloadHash,
            ["x-amz-date"] = amzDate
        };
        string signedHeaders = string.Join(";", headers.Keys);
        string canonicalHeaders = string.Concat(headers.Select(h => $"{h.Key}:{h.Value}\n"));
        string canonicalRequest = string.Join("\n", req.Method.Method.ToUpperInvariant(), canonicalUri, "", canonicalHeaders, signedHeaders, payloadHash);
        string scope = $"{date}/{_region}/s3/aws4_request";
        string stringToSign = $"AWS4-HMAC-SHA256\n{amzDate}\n{scope}\n{Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(canonicalRequest))).ToLowerInvariant()}";
        byte[] kDate = HmacSha256(Encoding.UTF8.GetBytes("AWS4" + _secretKey), date);
        byte[] kRegion = HmacSha256(kDate, _region);
        byte[] kService = HmacSha256(kRegion, "s3");
        byte[] kSigning = HmacSha256(kService, "aws4_request");
        string signature = Convert.ToHexString(HmacSha256(kSigning, stringToSign)).ToLowerInvariant();
        req.Headers.Authorization = new AuthenticationHeaderValue("AWS4-HMAC-SHA256",
            $"Credential={_accessKey}/{scope}, SignedHeaders={signedHeaders}, Signature={signature}");
        req.Headers.Add("x-amz-date", amzDate);
        req.Headers.Add("x-amz-content-sha256", payloadHash);
    }

    public async Task<string> SaveAsync(Stream content, string storedFileName, CancellationToken ct = default)
    {
        using var ms = new MemoryStream();
        await content.CopyToAsync(ms, ct);
        byte[] payload = ms.ToArray();
        string key = Path.GetFileName(storedFileName);
        using var req = new HttpRequestMessage(HttpMethod.Put, ObjectUri(key));
        req.Content = new ByteArrayContent(payload);
        Sign(req, payload, DateTimeOffset.UtcNow);
        using var resp = await httpFactory.CreateClient("EpmsIntegrations").SendAsync(req, ct);
        resp.EnsureSuccessStatusCode();
        return $"s3://{_bucket}/{key}";
    }

    public async Task<Stream> OpenReadAsync(string storageUri, CancellationToken ct = default)
    {
        using var req = new HttpRequestMessage(HttpMethod.Get, ObjectUri(KeyOf(storageUri)));
        Sign(req, Array.Empty<byte>(), DateTimeOffset.UtcNow);
        var resp = await httpFactory.CreateClient("EpmsIntegrations").SendAsync(req, HttpCompletionOption.ResponseHeadersRead, ct);
        resp.EnsureSuccessStatusCode();
        var ms = new MemoryStream();
        await resp.Content.CopyToAsync(ms, ct);
        ms.Position = 0;
        return ms;
    }

    public async Task<string> ComputeSha256Async(string storageUri, CancellationToken ct = default)
    {
        await using var s = await OpenReadAsync(storageUri, ct);
        return Convert.ToHexString(await SHA256.HashDataAsync(s, ct)).ToLowerInvariant();
    }
}
