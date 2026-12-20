using Microsoft.AspNetCore.SignalR;

namespace EPMS.Web.Hubs;

/// <summary>Realtime notifications / consolidation progress (Spec §7, JOB-01/02/07 events).</summary>
public sealed class EpmsHub : Hub
{
    public async Task NotifyUser(string userId, string title, string body)
        => await Clients.User(userId).SendAsync("ReceiveNotification", title, body);
}
