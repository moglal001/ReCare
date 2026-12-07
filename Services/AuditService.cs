using UsedMedicalDevicesMarketplace.Data;
using UsedMedicalDevicesMarketplace.Models;

namespace UsedMedicalDevicesMarketplace.Services;

public interface IAuditService
{
    Task LogAsync(int actorUserId, string action, string entityType, int entityId,
        string? previousStatus, string? newStatus, string? additionalInfo);
}

/// <summary>Audit log (BRD §31): records admin/reviewer actions with previous/new status.</summary>
public class AuditService : IAuditService
{
    private readonly AppDbContext _db;

    public AuditService(AppDbContext db) => _db = db;

    public async Task LogAsync(int actorUserId, string action, string entityType, int entityId,
        string? previousStatus, string? newStatus, string? additionalInfo)
    {
        _db.AuditLogs.Add(new AuditLog
        {
            ActorUserId = actorUserId,
            Action = action,
            EntityType = entityType,
            EntityId = entityId,
            PreviousStatus = previousStatus,
            NewStatus = newStatus,
            AdditionalInfo = additionalInfo,
            CreatedAt = DateTime.UtcNow
        });
        await _db.SaveChangesAsync();
    }
}
