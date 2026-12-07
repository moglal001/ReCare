using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Swashbuckle.AspNetCore.Annotations;
using UsedMedicalDevicesMarketplace.Data;
using UsedMedicalDevicesMarketplace.DTOs;
using UsedMedicalDevicesMarketplace.Models;
using UsedMedicalDevicesMarketplace.Services;

namespace UsedMedicalDevicesMarketplace.Controllers;

/// <summary>Device listings: public marketplace search, single listing,
/// the owner's own listings, and the Draft -&gt; PendingCheck submission flow
/// (BRD §10: Draft → Pending Check → Reviewer Technical Check → Admin Review
/// → Approved/Rejected → Available, with a Verified Device Badge).</summary>
[ApiController]
[Route("api/[controller]")]
public class DevicesController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly INotificationService _notifications;
    private readonly IAuditService _audit;

    public DevicesController(AppDbContext db, INotificationService notifications, IAuditService audit)
    {
        _db = db;
        _notifications = notifications;
        _audit = audit;
    }

    /// <summary>Searches the public marketplace. Only Available devices are
    /// listed. Location is filtered via the owner's profile (BR-01).</summary>
    [HttpGet]
    [SwaggerOperation(Summary = "Search Available devices (public marketplace)")]
    [ProducesResponseType(typeof(ApiResponse<PagedResult<DeviceDto>>), StatusCodes.Status200OK)]
    public async Task<ActionResult<ApiResponse<PagedResult<DeviceDto>>>> Search(
        [FromQuery] DeviceSearchQuery query)
    {
        // Only Available devices. Device location comes from the owner's profile
        // (Owner.GovernorateId / Owner.CityId) — never from the listing itself.
        var q = _db.Devices
            .Include(d => d.Owner).ThenInclude(o => o!.Governorate)
            .Include(d => d.Owner).ThenInclude(o => o!.City)
            .Include(d => d.Media)
            .Where(d => d.Status == Statuses.Device.Available);

        if (!string.IsNullOrWhiteSpace(query.Q))
            q = q.Where(d => d.Name.Contains(query.Q) || d.Brand.Contains(query.Q)
                || d.Model.Contains(query.Q)
                || (d.Description != null && d.Description.Contains(query.Q)));
        if (!string.IsNullOrWhiteSpace(query.Brand))
            q = q.Where(d => d.Brand.Contains(query.Brand));
        if (!string.IsNullOrWhiteSpace(query.ListingType))
            q = q.Where(d => d.ListingType == query.ListingType);
        if (query.MinPrice.HasValue)
            q = q.Where(d => d.ListingPrice >= query.MinPrice.Value);
        if (query.MaxPrice.HasValue)
            q = q.Where(d => d.ListingPrice <= query.MaxPrice.Value);
        if (!string.IsNullOrWhiteSpace(query.Condition))
            q = q.Where(d => d.Condition == query.Condition);
        if (query.GovernorateId.HasValue)
            q = q.Where(d => d.Owner != null && d.Owner.GovernorateId == query.GovernorateId.Value);
        if (query.CityId.HasValue)
            q = q.Where(d => d.Owner != null && d.Owner.CityId == query.CityId.Value);

        q = query.Sort switch
        {
            "price_asc" => q.OrderBy(d => d.ListingPrice),
            "price_desc" => q.OrderByDescending(d => d.ListingPrice),
            _ => q.OrderByDescending(d => d.CreatedAt) // "newest" and default
        };

        var result = await Pagination.ToPagedResultAsync(q, query.Page, query.PageSize, Mapping.ToDeviceDto);
        return Ok(ApiResponse<PagedResult<DeviceDto>>.Ok(result));
    }

    /// <summary>Returns one device. Non-Available listings are only visible
    /// to their owner or an Admin (otherwise 404).</summary>
    [HttpGet("{id:int}")]
    [SwaggerOperation(Summary = "Get a device by id")]
    [ProducesResponseType(typeof(ApiResponse<DeviceDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ApiResponse<DeviceDto>>> GetById(int id)
    {
        var device = await LoadDeviceAsync(id);
        if (device is null) throw new KeyNotFoundException("Device not found.");

        var userId = User.GetUserIdOrNull();
        var isOwnerOrAdmin = userId == device.OwnerId || User.IsInRole(Statuses.Role.Admin);
        if (device.Status != Statuses.Device.Available && !isOwnerOrAdmin)
            throw new KeyNotFoundException("Device not found.");

        return Ok(ApiResponse<DeviceDto>.Ok(Mapping.ToDeviceDto(device)));
    }

    /// <summary>Lists the signed-in user's own listings, newest first.</summary>
    [Authorize]
    [HttpGet("mine")]
    [SwaggerOperation(Summary = "List my listings")]
    [ProducesResponseType(typeof(ApiResponse<PagedResult<DeviceDto>>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<ApiResponse<PagedResult<DeviceDto>>>> GetMine(
        [FromQuery] int page = 1, [FromQuery] int pageSize = 20)
    {
        var userId = User.GetUserId();
        var query = _db.Devices
            .Include(d => d.Owner).ThenInclude(o => o!.Governorate)
            .Include(d => d.Owner).ThenInclude(o => o!.City)
            .Include(d => d.Media)
            .Where(d => d.OwnerId == userId)
            .OrderByDescending(d => d.CreatedAt);
        var result = await Pagination.ToPagedResultAsync(query, page, pageSize, Mapping.ToDeviceDto);
        return Ok(ApiResponse<PagedResult<DeviceDto>>.Ok(result));
    }

    /// <summary>Creates a listing as a Draft. Price 0 is allowed only for Donation.</summary>
    [Authorize]
    [HttpPost]
    [SwaggerOperation(Summary = "Create a device listing (Draft)")]
    [ProducesResponseType(typeof(ApiResponse<DeviceDto>), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<ApiResponse<DeviceDto>>> Create(CreateDeviceRequest request)
    {
        if (request.ListingType == Statuses.ListingType.Sale && request.ListingPrice <= 0)
            return BadRequest(ApiResponse<DeviceDto>.Fail("A sale listing must have a price greater than zero."));
        if (request.ListingType == Statuses.ListingType.Donation && request.ListingPrice != 0)
            return BadRequest(ApiResponse<DeviceDto>.Fail("A donation listing must have a price of zero."));

        var device = new Device
        {
            OwnerId = User.GetUserId(),
            Name = request.Name,
            Brand = request.Brand,
            Model = request.Model,
            YearOfPurchase = request.YearOfPurchase,
            UsageDuration = request.UsageDuration,
            OriginalPrice = request.OriginalPrice,
            ListingPrice = request.ListingPrice,
            Description = request.Description,
            ListingType = request.ListingType,
            Condition = request.Condition,
            Status = Statuses.Device.Draft,
            HasVerifiedBadge = false,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };
        _db.Devices.Add(device);

        if (!string.IsNullOrWhiteSpace(request.PhotoUrl))
            _db.DeviceMedia.Add(new DeviceMedia
            {
                Device = device, FileUrl = request.PhotoUrl, MediaType = "Photo", UploadedAt = DateTime.UtcNow
            });

        await _db.SaveChangesAsync();
        var created = await LoadDeviceAsync(device.Id);
        return StatusCode(StatusCodes.Status201Created,
            ApiResponse<DeviceDto>.Ok(Mapping.ToDeviceDto(created!),
                "Listing saved as a draft. Submit it for review when ready."));
    }

    /// <summary>Updates a listing. Only the owner, and only Draft or Rejected listings.</summary>
    [Authorize]
    [HttpPut("{id:int}")]
    [SwaggerOperation(Summary = "Update a Draft or Rejected listing")]
    [ProducesResponseType(typeof(ApiResponse<DeviceDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<ApiResponse<DeviceDto>>> Update(int id, UpdateDeviceRequest request)
    {
        var device = await _db.Devices.FindAsync(id);
        if (device is null) throw new KeyNotFoundException("Device not found.");
        if (device.OwnerId != User.GetUserId()) return Forbid();
        if (device.Status != Statuses.Device.Draft && device.Status != Statuses.Device.Rejected)
            throw new InvalidOperationException("Only Draft or Rejected listings can be edited.");
        if (request.ListingType == Statuses.ListingType.Sale && request.ListingPrice <= 0)
            return BadRequest(ApiResponse<DeviceDto>.Fail("A sale listing must have a price greater than zero."));

        device.Name = request.Name;
        device.Brand = request.Brand;
        device.Model = request.Model;
        device.YearOfPurchase = request.YearOfPurchase;
        device.UsageDuration = request.UsageDuration;
        device.OriginalPrice = request.OriginalPrice;
        device.ListingPrice = request.ListingPrice;
        device.Description = request.Description;
        device.ListingType = request.ListingType;
        device.Condition = request.Condition;
        device.UpdatedAt = DateTime.UtcNow;

        if (!string.IsNullOrWhiteSpace(request.PhotoUrl)
            && !await _db.DeviceMedia.AnyAsync(m => m.DeviceId == device.Id && m.FileUrl == request.PhotoUrl))
        {
            _db.DeviceMedia.Add(new DeviceMedia
            {
                DeviceId = device.Id, FileUrl = request.PhotoUrl, MediaType = "Photo", UploadedAt = DateTime.UtcNow
            });
        }

        await _db.SaveChangesAsync();
        var updated = await LoadDeviceAsync(device.Id);
        return Ok(ApiResponse<DeviceDto>.Ok(Mapping.ToDeviceDto(updated!), "Listing updated."));
    }

    /// <summary>Submits a Draft/Rejected listing for review: status becomes
    /// PendingCheck, a Technical case is opened if none is open, and Reviewers are notified.</summary>
    [Authorize]
    [HttpPost("{id:int}/submit-for-review")]
    [SwaggerOperation(Summary = "Submit a listing for technical review")]
    [ProducesResponseType(typeof(ApiResponse<DeviceDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<ApiResponse<DeviceDto>>> SubmitForReview(int id)
    {
        var userId = User.GetUserId();
        var device = await _db.Devices.FindAsync(id);
        if (device is null) throw new KeyNotFoundException("Device not found.");
        if (device.OwnerId != userId) return Forbid();
        if (device.Status != Statuses.Device.Draft && device.Status != Statuses.Device.Rejected)
            throw new InvalidOperationException("Only Draft or Rejected listings can be submitted for review.");

        var previousStatus = device.Status;
        device.Status = Statuses.Device.PendingCheck;
        device.UpdatedAt = DateTime.UtcNow;

        var hasOpenTechnicalCase = await _db.Cases.AnyAsync(c =>
            c.DeviceId == device.Id && c.CaseType == Statuses.CaseType.Technical
            && (c.Status == Statuses.Case.Pending || c.Status == Statuses.Case.UnderReview
                || c.Status == Statuses.Case.AdditionalInfoRequired));
        if (!hasOpenTechnicalCase)
        {
            _db.Cases.Add(new Case
            {
                CaseType = Statuses.CaseType.Technical,
                DeviceId = device.Id,
                SubmittedByUserId = userId,
                Status = Statuses.Case.Pending,
                CreatedAt = DateTime.UtcNow
            });
        }

        await _db.SaveChangesAsync();
        await _notifications.NotifyRoleAsync(Statuses.Role.Reviewer, "CaseAssigned",
            "New technical case awaiting review",
            $"Device '{device.Name}' was submitted for technical review.");
        await _audit.LogAsync(userId, "SubmitForReview", "Device", device.Id,
            previousStatus, Statuses.Device.PendingCheck, null);

        var updated = await LoadDeviceAsync(device.Id);
        return Ok(ApiResponse<DeviceDto>.Ok(Mapping.ToDeviceDto(updated!), "Listing submitted for review."));
    }

    private Task<Device?> LoadDeviceAsync(int id) => _db.Devices
        .Include(d => d.Owner).ThenInclude(o => o!.Governorate)
        .Include(d => d.Owner).ThenInclude(o => o!.City)
        .Include(d => d.Media)
        .FirstOrDefaultAsync(d => d.Id == id);
}
