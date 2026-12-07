using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Swashbuckle.AspNetCore.Annotations;
using UsedMedicalDevicesMarketplace.Data;
using UsedMedicalDevicesMarketplace.DTOs;
using UsedMedicalDevicesMarketplace.Services;

namespace UsedMedicalDevicesMarketplace.Controllers;

/// <summary>In-app notifications (BRD §30). Email/SMS channels are simulated:
/// they are recorded as Notification rows only — no real e-mail or SMS is sent.</summary>
[ApiController]
[Route("api/[controller]")]
[Authorize]
public class NotificationsController : ControllerBase
{
    private readonly AppDbContext _db;

    public NotificationsController(AppDbContext db) => _db = db;

    /// <summary>Lists my notifications, newest first.</summary>
    [HttpGet]
    [SwaggerOperation(Summary = "List my notifications")]
    [ProducesResponseType(typeof(ApiResponse<PagedResult<NotificationDto>>), StatusCodes.Status200OK)]
    public async Task<ActionResult<ApiResponse<PagedResult<NotificationDto>>>> GetMine(
        [FromQuery] int page = 1, [FromQuery] int pageSize = 20)
    {
        var userId = User.GetUserId();
        var query = _db.Notifications
            .Where(n => n.UserId == userId)
            .OrderByDescending(n => n.CreatedAt);
        var result = await Pagination.ToPagedResultAsync(query, page, pageSize, Mapping.ToNotificationDto);
        return Ok(ApiResponse<PagedResult<NotificationDto>>.Ok(result));
    }

    /// <summary>Marks one notification as read.</summary>
    [HttpPost("{id:long}/read")]
    [SwaggerOperation(Summary = "Mark a notification as read")]
    [ProducesResponseType(typeof(ApiResponse<NotificationDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ApiResponse<NotificationDto>>> MarkRead(long id)
    {
        var notification = await _db.Notifications.FindAsync(id);
        if (notification is null) throw new KeyNotFoundException("Notification not found.");
        if (notification.UserId != User.GetUserId()) return Forbid();

        notification.IsRead = true;
        await _db.SaveChangesAsync();
        return Ok(ApiResponse<NotificationDto>.Ok(Mapping.ToNotificationDto(notification),
            "Notification marked as read."));
    }

    /// <summary>Marks all my notifications as read.</summary>
    [HttpPost("read-all")]
    [SwaggerOperation(Summary = "Mark all my notifications as read")]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status200OK)]
    public async Task<ActionResult<ApiResponse<object>>> MarkAllRead()
    {
        var userId = User.GetUserId();
        var unread = await _db.Notifications
            .Where(n => n.UserId == userId && !n.IsRead)
            .ToListAsync();
        foreach (var notification in unread) notification.IsRead = true;
        await _db.SaveChangesAsync();

        return Ok(ApiResponse<object>.Ok(null, "All notifications marked as read."));
    }
}
