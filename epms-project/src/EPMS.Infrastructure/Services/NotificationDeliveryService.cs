using System.Net;
using System.Net.Mail;
using System.Text;
using System.Text.Json;
using EPMS.Domain;
using EPMS.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace EPMS.Infrastructure.Services;

/// <summary>One outbound message routed to in-app/email/SMS/webhook channels (v2.0 Phase 0 #5).</summary>
public sealed record OutboundMessage(
    string? UserId, string? Email, string? Phone, string Title, string Body,
    string Category = "ALL", string? LinkUrl = null, string? WebhookUrl = null, bool ForceExternalChannels = false);

/// <summary>Per-channel delivery outcome; an error string per failed channel.</summary>
public sealed record DeliveryOutcome(bool InAppDelivered, string? EmailStatus, string? SmsStatus, string? WebhookStatus, IReadOnlyList<string> Errors)
{
    public bool AnyDelivered => InAppDelivered
        || string.Equals(EmailStatus, "SENT", StringComparison.OrdinalIgnoreCase)
        || string.Equals(SmsStatus, "SENT", StringComparison.OrdinalIgnoreCase)
        || string.Equals(WebhookStatus, "SENT", StringComparison.OrdinalIgnoreCase);
}

/// <summary>
/// Real notification transport (v2.0 Phase 0 #5): persists in-app notifications, sends SMTP email,
/// POSTs SMS gateway + webhook JSON over HTTP, and respects per-user NotificationPreference rows
/// plus the Notifications.* catalog switches. Used by the JOB-07 outbox dispatcher and by the
/// admin channel-test endpoint (which now performs a genuine send).
/// </summary>
public sealed class NotificationDeliveryService(
    EpmsDbContext db, IHttpClientFactory httpFactory, ILogger<NotificationDeliveryService> logger)
{
    private SettingsResolver Settings => new(db);

    public async Task<DeliveryOutcome> SendAsync(OutboundMessage msg, CancellationToken ct = default)
    {
        var errors = new List<string>();
        bool inApp = false;
        string? emailStatus = null, smsStatus = null, webhookStatus = null;

        var pref = (msg.UserId is null || msg.UserId == "") ? null
            : await db.NotificationPreferences.AsNoTracking().FirstOrDefaultAsync(p =>
                p.UserId == msg.UserId && (p.Category == msg.Category || p.Category == "ALL"), ct);
        bool prefInApp = pref?.InAppEnabled ?? true;
        bool prefEmail = pref?.EmailEnabled ?? true;
        bool prefSms = pref?.SmsEnabled ?? false;

        bool catalogInApp = await Settings.GetBoolAsync("Notifications.InAppEnabled", ct);
        bool catalogEmail = msg.ForceExternalChannels || await Settings.GetBoolAsync("Notifications.EmailEnabled", ct);
        bool catalogSms = msg.ForceExternalChannels || await Settings.GetBoolAsync("Notifications.SmsEnabled", ct);

        if (!string.IsNullOrEmpty(msg.UserId) && prefInApp && catalogInApp)
        {
            db.Notifications.Add(new Notification
            {
                NotificationId = Guid.NewGuid(), UserId = msg.UserId, Category = msg.Category,
                Title = msg.Title, Body = msg.Body, LinkUrl = msg.LinkUrl, IsRead = false,
                CreatedAtUtc = DateTimeOffset.UtcNow, CorrelationId = Guid.NewGuid()
            });
            await db.SaveChangesAsync(ct);
            inApp = true;
        }

        if (!string.IsNullOrWhiteSpace(msg.Email) && prefEmail && catalogEmail)
        {
            emailStatus = await SendEmailAsync(msg.Email, msg.Title, msg.Body, errors, ct);
        }
        else if (!string.IsNullOrWhiteSpace(msg.Email) && !catalogEmail) emailStatus = "DISABLED_BY_SETTING";
        else if (!string.IsNullOrWhiteSpace(msg.Email) && !prefEmail) emailStatus = "DISABLED_BY_PREFERENCE";

        if (!string.IsNullOrWhiteSpace(msg.Phone) && prefSms && catalogSms)
        {
            smsStatus = await SendSmsAsync(msg.Phone, $"{msg.Title}: {msg.Body}", errors, ct);
        }
        else if (!string.IsNullOrWhiteSpace(msg.Phone) && !catalogSms) smsStatus = "DISABLED_BY_SETTING";
        else if (!string.IsNullOrWhiteSpace(msg.Phone) && !prefSms) smsStatus = "DISABLED_BY_PREFERENCE";

        string? webhookUrl = msg.WebhookUrl ?? await Settings.GetPolicyRawAsync("Notifications.WebhookUrl", ct);
        if (!string.IsNullOrWhiteSpace(webhookUrl))
        {
            webhookStatus = await SendWebhookAsync(webhookUrl, msg, errors, ct);
        }

        if (!inApp && emailStatus is null or "DISABLED_BY_SETTING" or "DISABLED_BY_PREFERENCE"
            && smsStatus is null or "DISABLED_BY_SETTING" or "DISABLED_BY_PREFERENCE"
            && webhookStatus is null)
        {
            errors.Add("No delivery channel available (in-app disabled or missing, no reachable email/SMS/webhook route).");
        }

        return new DeliveryOutcome(inApp, emailStatus, smsStatus, webhookStatus, errors);
    }

    /// <summary>Dispatch one transactional-outbox row; returns true only when a channel genuinely accepted the message.</summary>
    public async Task<DeliveryOutcome> DispatchOutboxAsync(TransactionalOutbox row, CancellationToken ct = default)
    {
        JsonElement payload = default;
        bool parsed = false;
        try { payload = JsonSerializer.Deserialize<JsonElement>(row.PayloadJson); parsed = true; } catch { /* fall through */ }

        string? Str(string name) => parsed && payload.ValueKind == JsonValueKind.Object && payload.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;
        string? userId = Str("userId") ?? Str("toUserId") ?? Str("recipientUserId");
        var userIds = new List<string>();
        if (parsed && payload.ValueKind == JsonValueKind.Object && payload.TryGetProperty("userIds", out var arr) && arr.ValueKind == JsonValueKind.Array)
            userIds.AddRange(arr.EnumerateArray().Where(x => x.ValueKind == JsonValueKind.String).Select(x => x.GetString()!).Where(s => !string.IsNullOrEmpty(s)));
        if (userId is not null && !userIds.Contains(userId)) userIds.Insert(0, userId);

        string title = Str("title") ?? row.EventType;
        string body = Str("body") ?? Str("message") ?? row.PayloadJson;
        string? email = Str("email") ?? Str("toEmail");
        string? phone = Str("phone") ?? Str("mobile");
        string? link = Str("linkUrl") ?? Str("url");
        string? webhook = Str("webhookUrl");
        string category = Str("category") ?? row.EventType;

        if (userIds.Count == 0) userIds.Add(""); // external-only delivery
        var allErrors = new List<string>();
        bool any = false;
        foreach (var uid in userIds)
        {
            var outcome = await SendAsync(new OutboundMessage(
                string.IsNullOrEmpty(uid) ? null : uid,
                userIds.Count == 1 ? email : null, userIds.Count == 1 ? phone : null,
                title, body, category, link, userIds.Count == 1 ? webhook : null), ct);
            any |= outcome.AnyDelivered;
            allErrors.AddRange(outcome.Errors);
            if (userIds.Count > 1) break; // first recipient carries external channels; in-app rows created per user below
        }
        if (userIds.Count > 1)
        {
            foreach (var uid in userIds.Skip(1))
            {
                var o = await SendAsync(new OutboundMessage(uid, null, null, title, body, category, link), ct);
                any |= o.AnyDelivered; allErrors.AddRange(o.Errors);
            }
        }
        return new DeliveryOutcome(any, null, null, null, allErrors);
    }

    /// <summary>Genuine channel test send (admin endpoint). Returns SENT or the failure detail.</summary>
    public async Task<string> TestChannelAsync(string channel, string target, string message, CancellationToken ct = default)
    {
        var errors = new List<string>();
        return channel.Equals("SMS", StringComparison.OrdinalIgnoreCase)
            ? await SendSmsAsync(target, message, errors, ct)
            : await SendEmailAsync(target, "EPMS notification channel test", message, errors, ct)
              is var s && s == "SENT" ? "SENT" : $"FAILED: {string.Join("; ", errors)}";
    }

    private async Task<string> SendEmailAsync(string to, string subject, string body, List<string> errors, CancellationToken ct)
    {
        var host = await Settings.GetPolicyRawAsync("Notify.Email.SmtpHost", ct);
        if (string.IsNullOrWhiteSpace(host)) { errors.Add("SMTP host not configured (SystemPolicy Notify.Email.SmtpHost)."); return "NOT_CONFIGURED"; }
        int port = int.TryParse(await Settings.GetPolicyRawAsync("Notify.Email.SmtpPort", ct), out var p) ? p : 587;
        string? user = await Settings.GetPolicyRawAsync("Notify.Email.SmtpUser", ct);
        string? pass = await Settings.GetPolicyRawAsync("Notify.Email.SmtpPassword", ct);
        string from = await Settings.GetPolicyRawAsync("Notify.Email.FromAddress", ct) ?? "no-reply@epms.local";
        bool ssl = !string.Equals(await Settings.GetPolicyRawAsync("Notify.Email.UseSsl", ct), "false", StringComparison.OrdinalIgnoreCase);
        try
        {
            using var client = new SmtpClient(host, port) { EnableSsl = ssl, DeliveryMethod = SmtpDeliveryMethod.Network, Timeout = 30000 };
            if (!string.IsNullOrEmpty(user)) client.Credentials = new NetworkCredential(user, pass ?? "");
            using var mail = new MailMessage(from, to, subject, body);
            await client.SendMailAsync(mail, ct);
            return "SENT";
        }
        catch (Exception ex) { logger.LogWarning(ex, "SMTP send failed to {To}", to); errors.Add($"Email failed: {ex.Message}"); return "FAILED"; }
    }

    private async Task<string> SendSmsAsync(string phone, string message, List<string> errors, CancellationToken ct)
    {
        var gateway = await Settings.GetPolicyRawAsync("Notify.Sms.GatewayUrl", ct);
        if (string.IsNullOrWhiteSpace(gateway)) { errors.Add("SMS gateway not configured (SystemPolicy Notify.Sms.GatewayUrl)."); return "NOT_CONFIGURED"; }
        try
        {
            using var req = new HttpRequestMessage(HttpMethod.Post, gateway);
            req.Content = new StringContent(JsonSerializer.Serialize(new { to = phone, message }), Encoding.UTF8, "application/json");
            string? apiKey = await Settings.GetPolicyRawAsync("Notify.Sms.ApiKey", ct);
            if (!string.IsNullOrEmpty(apiKey)) req.Headers.Add("X-Api-Key", apiKey);
            using var resp = await httpFactory.CreateClient("EpmsIntegrations").SendAsync(req, ct);
            if (resp.IsSuccessStatusCode) return "SENT";
            errors.Add($"SMS gateway returned {(int)resp.StatusCode}.");
            return "FAILED";
        }
        catch (Exception ex) { logger.LogWarning(ex, "SMS send failed to {Phone}", phone); errors.Add($"SMS failed: {ex.Message}"); return "FAILED"; }
    }

    private async Task<string> SendWebhookAsync(string url, OutboundMessage msg, List<string> errors, CancellationToken ct)
    {
        try
        {
            using var req = new HttpRequestMessage(HttpMethod.Post, url);
            req.Content = new StringContent(JsonSerializer.Serialize(new
            {
                channel = "WEBHOOK", userId = msg.UserId, title = msg.Title, body = msg.Body,
                category = msg.Category, linkUrl = msg.LinkUrl, occurredAtUtc = DateTimeOffset.UtcNow
            }), Encoding.UTF8, "application/json");
            string? secret = await Settings.GetPolicyRawAsync("Notifications.WebhookSecret", ct);
            if (!string.IsNullOrEmpty(secret)) req.Headers.Add("X-Epms-Signature", Convert.ToHexString(
                System.Security.Cryptography.HMACSHA256.HashData(Encoding.UTF8.GetBytes(secret),
                Encoding.UTF8.GetBytes(req.Content.ReadAsStringAsync(ct).GetAwaiter().GetResult()))).ToLowerInvariant());
            using var resp = await httpFactory.CreateClient("EpmsIntegrations").SendAsync(req, ct);
            if (resp.IsSuccessStatusCode) return "SENT";
            errors.Add($"Webhook returned {(int)resp.StatusCode}.");
            return "FAILED";
        }
        catch (Exception ex) { logger.LogWarning(ex, "Webhook POST failed"); errors.Add($"Webhook failed: {ex.Message}"); return "FAILED"; }
    }
}
