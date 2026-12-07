using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Swashbuckle.AspNetCore.Annotations;
using UsedMedicalDevicesMarketplace.Data;
using UsedMedicalDevicesMarketplace.DTOs;
using UsedMedicalDevicesMarketplace.Models;
using UsedMedicalDevicesMarketplace.Services;

namespace UsedMedicalDevicesMarketplace.Controllers;

/// <summary>Disputes (simplified, BRD §32): Open → Resolved only, with a
/// free-text outcome + action. Opening a dispute marks the order Disputed
/// and notifies Admins. Admin resolution lives in AdminController.</summary>
[ApiController]
[Route("api/[controller]")]
[Authorize]
public class DisputesController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly INotificationService _notifications;
    private readonly IAuditService _audit;

    public DisputesController(AppDbContext db, INotificationService notifications, IAuditService audit)
    {
        _db = db;
        _notifications = notifications;
        _audit = audit;
    }

    /// <summary>Opens a dispute on an order (buyer or seller). The order becomes Disputed.</summary>
    [HttpPost]
    [SwaggerOperation(Summary = "Open a dispute on an order")]
    [ProducesResponseType(typeof(ApiResponse<DisputeDto>), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<ApiResponse<DisputeDto>>> Create(CreateDisputeRequest request)
    {
        var userId = User.GetUserId();
        var order = await _db.Orders.FindAsync(request.OrderId);
        if (order is null) throw new KeyNotFoundException("Order not found.");
        if (order.BuyerId != userId && order.SellerId != userId) return Forbid();

        if (await _db.Disputes.AnyAsync(d => d.OrderId == order.Id && d.Status == Statuses.Dispute.Open))
            throw new InvalidOperationException("This order already has an open dispute.");

        var dispute = new Dispute
        {
            OrderId = order.Id,
            DisputeType = request.DisputeType,
            OpenedByUserId = userId,
            Description = request.Description,
            Status = Statuses.Dispute.Open,
            CreatedAt = DateTime.UtcNow
        };
        _db.Disputes.Add(dispute);

        if (!string.IsNullOrWhiteSpace(request.EvidenceFileUrl)
            || !string.IsNullOrWhiteSpace(request.EvidenceNote))
        {
            _db.DisputeEvidence.Add(new DisputeEvidence
            {
                Dispute = dispute,
                UploadedById = userId,
                FileUrl = string.IsNullOrWhiteSpace(request.EvidenceFileUrl)
                    ? request.EvidenceNote! : request.EvidenceFileUrl,
                Note = request.EvidenceNote,
                UploadedAt = DateTime.UtcNow
            });
        }

        order.OrderStatus = Statuses.Order.Disputed;
        await _db.SaveChangesAsync();

        await _notifications.NotifyRoleAsync(Statuses.Role.Admin, "DisputeOpened",
            "New dispute opened",
            $"Dispute #{dispute.Id} was opened on order #{order.Id}: {request.DisputeType}.");
        await _audit.LogAsync(userId, "OpenDispute", "Dispute", dispute.Id, null,
            Statuses.Dispute.Open, $"Order #{order.Id}: {request.DisputeType}");

        var created = await LoadDisputeAsync(dispute.Id);
        return StatusCode(StatusCodes.Status201Created,
            ApiResponse<DisputeDto>.Ok(Mapping.ToDisputeDto(created!),
                "Dispute opened. An admin will review it."));
    }

    /// <summary>Lists my disputes (opened by me, or on orders where I am the seller).</summary>
    [HttpGet("mine")]
    [SwaggerOperation(Summary = "List my disputes")]
    [ProducesResponseType(typeof(ApiResponse<PagedResult<DisputeDto>>), StatusCodes.Status200OK)]
    public async Task<ActionResult<ApiResponse<PagedResult<DisputeDto>>>> GetMine(
        [FromQuery] int page = 1, [FromQuery] int pageSize = 20)
    {
        var userId = User.GetUserId();
        var query = _db.Disputes
            .Include(d => d.Order).ThenInclude(o => o!.Device)
            .Include(d => d.OpenedByUser)
            .Include(d => d.Evidence).ThenInclude(e => e.UploadedBy)
            .Where(d => d.OpenedByUserId == userId
                || (d.Order != null && d.Order.SellerId == userId))
            .OrderByDescending(d => d.CreatedAt);
        var result = await Pagination.ToPagedResultAsync(query, page, pageSize, Mapping.ToDisputeDto);
        return Ok(ApiResponse<PagedResult<DisputeDto>>.Ok(result));
    }

    /// <summary>Returns one dispute (opener, seller, or Admin).</summary>
    [HttpGet("{id:int}")]
    [SwaggerOperation(Summary = "Get a dispute by id")]
    [ProducesResponseType(typeof(ApiResponse<DisputeDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ApiResponse<DisputeDto>>> GetById(int id)
    {
        var dispute = await LoadDisputeAsync(id);
        if (dispute is null) throw new KeyNotFoundException("Dispute not found.");

        var userId = User.GetUserId();
        var isSeller = dispute.Order?.SellerId == userId;
        if (dispute.OpenedByUserId != userId && !isSeller && !User.IsInRole(Statuses.Role.Admin))
            return Forbid();

        return Ok(ApiResponse<DisputeDto>.Ok(Mapping.ToDisputeDto(dispute)));
    }

    /// <summary>Adds evidence (a file URL and/or a note) to a dispute.</summary>
    [HttpPost("{id:int}/evidence")]
    [SwaggerOperation(Summary = "Add evidence to a dispute")]
    [ProducesResponseType(typeof(ApiResponse<DisputeDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ApiResponse<DisputeDto>>> AddEvidence(int id, AddEvidenceRequest request)
    {
        var userId = User.GetUserId();
        var dispute = await _db.Disputes
            .Include(d => d.Order)
            .FirstOrDefaultAsync(d => d.Id == id);
        if (dispute is null) throw new KeyNotFoundException("Dispute not found.");

        var isSeller = dispute.Order?.SellerId == userId;
        if (dispute.OpenedByUserId != userId && !isSeller && !User.IsInRole(Statuses.Role.Admin))
            return Forbid();
        if (string.IsNullOrWhiteSpace(request.FileUrl) && string.IsNullOrWhiteSpace(request.Note))
            return BadRequest(ApiResponse<DisputeDto>.Fail("Provide a file URL or a note."));

        _db.DisputeEvidence.Add(new DisputeEvidence
        {
            DisputeId = id,
            UploadedById = userId,
            FileUrl = string.IsNullOrWhiteSpace(request.FileUrl) ? request.Note! : request.FileUrl,
            Note = request.Note,
            UploadedAt = DateTime.UtcNow
        });
        await _db.SaveChangesAsync();

        var updated = await LoadDisputeAsync(id);
        return Ok(ApiResponse<DisputeDto>.Ok(Mapping.ToDisputeDto(updated!), "Evidence added."));
    }

    private Task<Dispute?> LoadDisputeAsync(int id) => _db.Disputes
        .Include(d => d.Order).ThenInclude(o => o!.Device)
        .Include(d => d.Order).ThenInclude(o => o!.Seller)
        .Include(d => d.OpenedByUser)
        .Include(d => d.Evidence).ThenInclude(e => e.UploadedBy)
        .Include(d => d.ResolvedByAdmin)
        .FirstOrDefaultAsync(d => d.Id == id);
}
