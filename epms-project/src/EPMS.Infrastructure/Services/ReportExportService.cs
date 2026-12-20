using System.Text;
using System.Text.Json;
using EPMS.Application;
using EPMS.Domain;
using EPMS.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace EPMS.Infrastructure.Services;

/// <summary>
/// Async governed-report execution (v2.0 Phase 1 #12): builds a ReportTable via ReportDataService,
/// renders CSV/XLSX/HTML artifacts (PDF-format requests fall back to the print-ready HTML rendering
/// and are labelled text/html — true PDF remains the DevExpress XtraReport path for RPT-01/02/12),
/// stores the artifact through IFileStorage, and completes the ReportExportJob row.
/// Shared by the HTTP export endpoints and JOB-09 subscriptions.
/// </summary>
public sealed class ReportExportService(EpmsDbContext db, ReportDataService reports, IFileStorage storage)
{
    public async Task<ReportExportJob> ExecuteAsync(string code, string format, string? parametersJson, string requestedBy, Guid? existingJobId = null, CancellationToken ct = default)
    {
        format = (format ?? "CSV").ToUpperInvariant();
        if (format is not ("CSV" or "XLSX" or "PDF" or "HTML")) format = "CSV";

        ReportExportJob job;
        if (existingJobId is Guid jid && await db.ReportExportJobs.FirstOrDefaultAsync(j => j.ExportId == jid, ct) is { } found)
        {
            job = found;
        }
        else
        {
            job = new ReportExportJob
            {
                ExportId = Guid.NewGuid(), ReportCode = code.ToUpperInvariant(), Format = format,
                ParametersJson = parametersJson, Status = "QUEUED", RequestedBy = requestedBy,
                CreatedAtUtc = DateTimeOffset.UtcNow, ExpiresAtUtc = DateTimeOffset.UtcNow.AddDays(30)
            };
            db.ReportExportJobs.Add(job);
            await db.SaveChangesAsync(ct);
        }

        try
        {
            job.Status = "RUNNING";
            await db.SaveChangesAsync(ct);

            var parameters = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);
            if (!string.IsNullOrWhiteSpace(parametersJson))
            {
                try
                {
                    using var doc = JsonDocument.Parse(parametersJson);
                    if (doc.RootElement.ValueKind == JsonValueKind.Object)
                        foreach (var prop in doc.RootElement.EnumerateObject())
                            parameters[prop.Name] = prop.Value.ValueKind is JsonValueKind.String ? prop.Value.GetString()
                                : prop.Value.ValueKind is JsonValueKind.Number or JsonValueKind.True or JsonValueKind.False ? prop.Value.GetRawText() : null;
                }
                catch { /* malformed params → defaults */ }
            }

            var table = await reports.BuildAsync(job.ReportCode, parameters, ct);
            byte[] bytes;
            string ext, contentType;
            switch (format)
            {
                case "XLSX": bytes = ReportArtifactWriter.ToXlsx(table); ext = "xlsx"; contentType = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet"; break;
                case "HTML":
                case "PDF": bytes = ReportArtifactWriter.ToHtml(table); ext = "html"; contentType = "text/html"; break;
                default: bytes = ReportArtifactWriter.ToCsv(table); ext = "csv"; contentType = "text/csv"; break;
            }

            string fileName = $"report-{job.ReportCode.ToLowerInvariant()}-{job.ExportId}.{ext}";
            using var ms = new MemoryStream(bytes);
            job.ArtifactBlobUri = await storage.SaveAsync(ms, fileName, ct);
            job.ContentType = contentType;
            job.ArtifactSizeBytes = bytes.Length;
            job.Status = "COMPLETED";
            job.CompletedAtUtc = DateTimeOffset.UtcNow;
            await db.SaveChangesAsync(ct);
            return job;
        }
        catch (Exception ex)
        {
            job.Status = "FAILED";
            job.Error = ex.Message;
            job.CompletedAtUtc = DateTimeOffset.UtcNow;
            await db.SaveChangesAsync(ct);
            return job;
        }
    }

    public static string ParametersToJson(IReadOnlyDictionary<string, string?> parameters)
        => JsonSerializer.Serialize(parameters);
}
