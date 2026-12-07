using Microsoft.EntityFrameworkCore;
using UsedMedicalDevicesMarketplace.Data;
using UsedMedicalDevicesMarketplace.Models;

namespace UsedMedicalDevicesMarketplace.Services;

public interface INotificationService
{
    Task NotifyAsync(int userId, string type, string title, string body, string channel = "InApp");
    Task NotifyRoleAsync(string role, string type, string title, string body, string channel = "InApp");
}

/// <summary>
/// In-app notifications (BRD §30). The Email/SMS channels are SIMULATED in this
/// academic build: they are recorded as Notification rows only — no real e-mail
/// or SMS is ever sent.
/// </summary>
public class NotificationService : INotificationService
{
    private readonly AppDbContext _db;

    public NotificationService(AppDbContext db) => _db = db;

    public async Task NotifyAsync(int userId, string type, string title, string body, string channel = "InApp")
    {
        _db.Notifications.Add(new Notification
        {
            UserId = userId,
            Type = type,
            Title = title,
            Body = body,
            Channel = channel,
            IsRead = false,
            CreatedAt = DateTime.UtcNow
        });
        await _db.SaveChangesAsync();
    }

    public async Task NotifyRoleAsync(string role, string type, string title, string body, string channel = "InApp")
    {
        var userIds = await _db.Users
            .Where(u => u.UserRoles.Any(ur => ur.Role != null && ur.Role.Name == role))
            .Select(u => u.Id)
            .ToListAsync();

        foreach (var userId in userIds)
        {
            _db.Notifications.Add(new Notification
            {
                UserId = userId,
                Type = type,
                Title = title,
                Body = body,
                Channel = channel,
                IsRead = false,
                CreatedAt = DateTime.UtcNow
            });
        }
        await _db.SaveChangesAsync();
    }
}
