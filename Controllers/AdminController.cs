using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Swashbuckle.AspNetCore.Annotations;
using UsedMedicalDevicesMarketplace.Data;
using UsedMedicalDevicesMarketplace.DTOs;
using UsedMedicalDevicesMarketplace.Models;
using UsedMedicalDevicesMarketplace.Services;

namespace UsedMedicalDevicesMarketplace.Controllers;

/// <summary>Admin back-office: dashboard, users, identity verifications,
/// listing approval, orders, deliveries (manual updates — no delivery-agent
/// role), donations, payments, refunds, disputes, reports, audit log and
/// system settings.</summary>
[ApiController]
[Route("api/[controller]")]
[Authorize(Roles = "Admin")]
public class AdminController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly INotificationService _notifications;
    private readonly IAuditService _audit;
    private readonly IMockPaymentService _payments;

    public AdminController(AppDbContext db, INotificationService notifications,
        IAuditService audit, IMockPaymentService payments)
    {
        _db = db;
        _notifications = notifications;
        _audit = audit;
        _payments = payments;
    }

    /// <summary>Dashboard counts plus the 10 most recent orders and audit log entries.</summary>
    [HttpGet("dashboard")]
    [SwaggerOperation(Summary = "Get the admin dashboard")]
    [ProducesResponseType(typeof(ApiResponse<AdminDashboardDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<ApiResponse<AdminDashboardDto>>> Dashboard()
    {
        var recentOrders = await _db.Orders
            .Include(o => o.Device).Include(o => o.Buyer).Include(o => o.Seller)
            .Include(o => o.Payments).Include(o => o.Deliveries)
            .OrderByDescending(o => o.CreatedAt).Take(10).ToListAsync();
        var recentAudit = await _db.AuditLogs
            .Include(a => a.ActorUser)
            .OrderByDescending(a => a.CreatedAt).Take(10).ToListAsync();

        return Ok(ApiResponse<AdminDashboardDto>.Ok(new AdminDashboardDto
        {
            TotalUsers = await _db.Users.CountAsync(),
            TotalDevices = await _db.Devices.CountAsync(),
            AvailableDevices = await _db.Devices.CountAsync(d => d.Status == Statuses.Device.Available),
            SoldDevices = await _db.Devices.CountAsync(d => d.Status == Statuses.Device.Sold),
            DonatedDevices = await _db.Devices.CountAsync(d => d.Status == Statuses.Device.Donated),
            TotalOrders = await _db.Orders.CountAsync(),
            TotalDonationRequests = await _db.DonationRequests.CountAsync(),
            PendingRequests = await _db.DonationRequests.CountAsync(r =>
                r.Status == Statuses.DonationRequest.Pending || r.Status == Statuses.DonationRequest.UnderReview),
            PendingCases = await _db.Cases.CountAsync(c =>
                c.Status == Statuses.Case.Pending || c.Status == Statuses.Case.UnderReview
                || c.Status == Statuses.Case.AdditionalInfoRequired),
            OpenDisputes = await _db.Disputes.CountAsync(d => d.Status == Statuses.Dispute.Open),
            TotalPayments = await _db.Payments
                .Where(p => p.Status == Statuses.Payment.Paid || p.Status == Statuses.Payment.Held
                    || p.Status == Statuses.Payment.Settled)
                .SumAsync(p => (decimal?)p.Amount) ?? 0,
            TotalRefunds = await _db.Refunds
                .Where(r => r.Status == Statuses.Refund.Refunded)
                .SumAsync(r => (decimal?)r.Amount) ?? 0,
            RecentOrders = recentOrders.Select(Mapping.ToOrderDto).ToList(),
            RecentAuditLogs = recentAudit.Select(Mapping.ToAuditLogDto).ToList()
        }));
    }

    /// <summary>Lists all users, newest first.</summary>
    [HttpGet("users")]
    [SwaggerOperation(Summary = "List all users")]
    [ProducesResponseType(typeof(ApiResponse<PagedResult<UserDto>>), StatusCodes.Status200OK)]
    public async Task<ActionResult<ApiResponse<PagedResult<UserDto>>>> Users(
        [FromQuery] int page = 1, [FromQuery] int pageSize = 20)
    {
        var query = _db.Users
            .Include(u => u.UserRoles).ThenInclude(ur => ur.Role)
            .Include(u => u.Governorate)
            .Include(u => u.City)
            .OrderByDescending(u => u.CreatedAt);
        var (p, ps) = Pagination.Normalize(page, pageSize);
        var total = await query.CountAsync();
        var items = await query.Skip((p - 1) * ps).Take(ps).ToListAsync();
        var dtos = new List<UserDto>();
        foreach (var u in items) dtos.Add(await Mapping.ToUserDtoAsync(_db, u));
        return Ok(ApiResponse<PagedResult<UserDto>>.Ok(new PagedResult<UserDto>
        {
            Items = dtos, TotalCount = total, Page = p, PageSize = ps
        }));
    }

    /// <summary>Suspends a user (they can no longer log in).</summary>
    [HttpPost("users/{id:int}/suspend")]
    [SwaggerOperation(Summary = "Suspend a user")]
    [ProducesResponseType(typeof(ApiResponse<UserDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ApiResponse<UserDto>>> SuspendUser(int id)
    {
        var user = await _db.Users
            .Include(u => u.Governorate).Include(u => u.City)
            .FirstOrDefaultAsync(u => u.Id == id);
        if (user is null) throw new KeyNotFoundException("User not found.");
        user.IsSuspended = true;
        await _db.SaveChangesAsync();
        await _audit.LogAsync(User.GetUserId(), "SuspendUser", "User", id, "Active", "Suspended", null);
        return Ok(ApiResponse<UserDto>.Ok(await Mapping.ToUserDtoAsync(_db, user),
            $"{user.FullName} was suspended."));
    }

    /// <summary>Unsuspends a user.</summary>
    [HttpPost("users/{id:int}/unsuspend")]
    [SwaggerOperation(Summary = "Unsuspend a user")]
    [ProducesResponseType(typeof(ApiResponse<UserDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ApiResponse<UserDto>>> UnsuspendUser(int id)
    {
        var user = await _db.Users
            .Include(u => u.Governorate).Include(u => u.City)
            .FirstOrDefaultAsync(u => u.Id == id);
        if (user is null) throw new KeyNotFoundException("User not found.");
        user.IsSuspended = false;
        await _db.SaveChangesAsync();
        await _audit.LogAsync(User.GetUserId(), "UnsuspendUser", "User", id, "Suspended", "Active", null);
        return Ok(ApiResponse<UserDto>.Ok(await Mapping.ToUserDtoAsync(_db, user),
            $"{user.FullName} was unsuspended."));
    }

    /// <summary>Lists identity verifications, newest first.</summary>
    [HttpGet("identity-verifications")]
    [SwaggerOperation(Summary = "List identity verifications")]
    [ProducesResponseType(typeof(ApiResponse<PagedResult<IdentityVerificationDto>>), StatusCodes.Status200OK)]
    public async Task<ActionResult<ApiResponse<PagedResult<IdentityVerificationDto>>>> IdentityVerifications(
        [FromQuery] int page = 1, [FromQuery] int pageSize = 20)
    {
        var query = _db.IdentityVerifications
            .Include(v => v.User)
            .Include(v => v.ReviewedByAdmin)
            .OrderByDescending(v => v.SubmittedAt);
        var result = await Pagination.ToPagedResultAsync(query, page, pageSize, Mapping.ToIdentityVerificationDto);
        return Ok(ApiResponse<PagedResult<IdentityVerificationDto>>.Ok(result));
    }

    /// <summary>Approves or rejects an identity verification. Pending donation
    /// requests of that user have their IdentityStatus synced; approving when
    /// MedicalStatus is already Verified moves the request to UnderReview,
    /// rejecting rejects the request.</summary>
    [HttpPost("identity-verifications/{id:int}/verify")]
    [SwaggerOperation(Summary = "Approve or reject an identity verification")]
    [ProducesResponseType(typeof(ApiResponse<IdentityVerificationDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ApiResponse<IdentityVerificationDto>>> VerifyIdentity(
        int id, VerifyIdentityRequest request)
    {
        var adminId = User.GetUserId();
        var verification = await _db.IdentityVerifications.FindAsync(id);
        if (verification is null) throw new KeyNotFoundException("Identity verification not found.");

        var previousStatus = verification.Status;
        verification.Status = request.Approve ? Statuses.Verification.Verified : Statuses.Verification.Rejected;
        verification.ReviewedByAdminId = adminId;
        verification.ReviewNotes = request.Notes;
        verification.ReviewedAt = DateTime.UtcNow;

        // Keep donation requests in sync: identity verification is one of the two
        // gates (identity + medical) a donation request must pass (BR-10).
        var requests = await _db.DonationRequests
            .Where(r => r.BeneficiaryId == verification.UserId
                && r.IdentityStatus == Statuses.Verification.Pending)
            .ToListAsync();
        foreach (var donationRequest in requests)
        {
            donationRequest.IdentityStatus = verification.Status;
            if (request.Approve && donationRequest.MedicalStatus == Statuses.Verification.Verified)
                donationRequest.Status = Statuses.DonationRequest.UnderReview;
            if (!request.Approve)
            {
                donationRequest.Status = Statuses.DonationRequest.Rejected;
                donationRequest.DecisionReason = request.Notes;
            }
        }

        await _db.SaveChangesAsync();
        await _notifications.NotifyAsync(verification.UserId, "IdentityVerification",
            request.Approve ? "Identity verified" : "Identity verification rejected",
            request.Approve ? "Your identity verification was approved."
                : $"Your identity verification was rejected. {request.Notes}");
        await _audit.LogAsync(adminId, "VerifyIdentity", "IdentityVerification", id,
            previousStatus, verification.Status, request.Notes);

        var updated = await _db.IdentityVerifications
            .Include(v => v.User).Include(v => v.ReviewedByAdmin)
            .FirstAsync(v => v.Id == id);
        return Ok(ApiResponse<IdentityVerificationDto>.Ok(
            Mapping.ToIdentityVerificationDto(updated),
            request.Approve ? "Identity verified." : "Identity verification rejected."));
    }

    /// <summary>Lists listings awaiting review (PendingCheck), rejected ones, and Available ones.</summary>
    [HttpGet("listings")]
    [SwaggerOperation(Summary = "List listings awaiting admin review")]
    [ProducesResponseType(typeof(ApiResponse<PagedResult<DeviceDto>>), StatusCodes.Status200OK)]
    public async Task<ActionResult<ApiResponse<PagedResult<DeviceDto>>>> Listings(
        [FromQuery] int page = 1, [FromQuery] int pageSize = 20)
    {
        var query = _db.Devices
            .Include(d => d.Owner).ThenInclude(o => o!.Governorate)
            .Include(d => d.Owner).ThenInclude(o => o!.City)
            .Include(d => d.Media)
            .Where(d => d.Status == Statuses.Device.PendingCheck
                || d.Status == Statuses.Device.Rejected || d.Status == Statuses.Device.Available)
            .OrderByDescending(d => d.CreatedAt);
        var result = await Pagination.ToPagedResultAsync(query, page, pageSize, Mapping.ToDeviceDto);
        return Ok(ApiResponse<PagedResult<DeviceDto>>.Ok(result));
    }

    /// <summary>Approves a listing: requires PendingCheck and a Verified latest
    /// Technical case. The listing becomes Available with a verified badge.</summary>
    [HttpPost("listings/{id:int}/approve")]
    [SwaggerOperation(Summary = "Approve a listing")]
    [ProducesResponseType(typeof(ApiResponse<DeviceDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<ApiResponse<DeviceDto>>> ApproveListing(int id)
    {
        var adminId = User.GetUserId();
        var device = await _db.Devices.FindAsync(id);
        if (device is null) throw new KeyNotFoundException("Device not found.");

        var latestTechnicalCase = await _db.Cases
            .Where(c => c.DeviceId == id && c.CaseType == Statuses.CaseType.Technical)
            .OrderByDescending(c => c.CreatedAt)
            .FirstOrDefaultAsync();

        if (device.Status != Statuses.Device.PendingCheck
            || latestTechnicalCase is null || latestTechnicalCase.Status != Statuses.Case.Verified)
            throw new InvalidOperationException(
                "Listing can only be approved when it is PendingCheck and its latest technical case is Verified.");

        var previousStatus = device.Status;
        device.Status = Statuses.Device.Available;
        device.HasVerifiedBadge = true;
        device.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync();

        await _notifications.NotifyAsync(device.OwnerId, "ListingApproved",
            "Your listing was approved",
            $"'{device.Name}' is now Available on the marketplace with a verified device badge.");
        await _audit.LogAsync(adminId, "ApproveListing", "Device", id,
            previousStatus, Statuses.Device.Available, null);

        var approved = await LoadDeviceAsync(id);
        return Ok(ApiResponse<DeviceDto>.Ok(Mapping.ToDeviceDto(approved!),
            "Listing approved and published."));
    }

    /// <summary>Rejects a listing with a required reason.</summary>
    [HttpPost("listings/{id:int}/reject")]
    [SwaggerOperation(Summary = "Reject a listing")]
    [ProducesResponseType(typeof(ApiResponse<DeviceDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ApiResponse<DeviceDto>>> RejectListing(int id, RejectRequest request)
    {
        var adminId = User.GetUserId();
        var device = await _db.Devices.FindAsync(id);
        if (device is null) throw new KeyNotFoundException("Device not found.");

        var previousStatus = device.Status;
        device.Status = Statuses.Device.Rejected;
        device.RejectionReason = request.Reason;
        device.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync();

        await _notifications.NotifyAsync(device.OwnerId, "ListingRejected",
            "Your listing was rejected",
            $"'{device.Name}' was rejected. Reason: {request.Reason}");
        await _audit.LogAsync(adminId, "RejectListing", "Device", id,
            previousStatus, Statuses.Device.Rejected, request.Reason);

        var rejected = await LoadDeviceAsync(id);
        return Ok(ApiResponse<DeviceDto>.Ok(Mapping.ToDeviceDto(rejected!), "Listing rejected."));
    }

    /// <summary>Lists all orders, newest first.</summary>
    [HttpGet("orders")]
    [SwaggerOperation(Summary = "List all orders")]
    [ProducesResponseType(typeof(ApiResponse<PagedResult<OrderDto>>), StatusCodes.Status200OK)]
    public async Task<ActionResult<ApiResponse<PagedResult<OrderDto>>>> Orders(
        [FromQuery] int page = 1, [FromQuery] int pageSize = 20)
    {
        var query = _db.Orders
            .Include(o => o.Device).Include(o => o.Buyer).Include(o => o.Seller)
            .Include(o => o.Payments).Include(o => o.Deliveries)
            .Include(o => o.DeliveryGovernorate).Include(o => o.DeliveryCity)
            .OrderByDescending(o => o.CreatedAt);
        var result = await Pagination.ToPagedResultAsync(query, page, pageSize, Mapping.ToOrderDto);
        return Ok(ApiResponse<PagedResult<OrderDto>>.Ok(result));
    }

    /// <summary>Lists all deliveries, newest first.</summary>
    [HttpGet("deliveries")]
    [SwaggerOperation(Summary = "List all deliveries")]
    [ProducesResponseType(typeof(ApiResponse<PagedResult<DeliveryDto>>), StatusCodes.Status200OK)]
    public async Task<ActionResult<ApiResponse<PagedResult<DeliveryDto>>>> Deliveries(
        [FromQuery] string? status, [FromQuery] int page = 1, [FromQuery] int pageSize = 20)
    {
        var query = DeliveriesQuery();
        if (!string.IsNullOrWhiteSpace(status))
            query = query.Where(d => d.Status == status);
        query = query.OrderByDescending(d => d.CreatedAt);
        var result = await Pagination.ToPagedResultAsync(query, page, pageSize, Mapping.ToDeliveryDto);
        return Ok(ApiResponse<PagedResult<DeliveryDto>>.Ok(result));
    }

    /// <summary>Manually updates a delivery (status, tracking number, shipping
    /// provider). There is no delivery-agent role — the Admin updates it.
    /// On DeliveryAttempt the buyer/beneficiary is notified.</summary>
    [HttpPost("deliveries/{id:int}/update")]
    [SwaggerOperation(Summary = "Manually update a delivery")]
    [ProducesResponseType(typeof(ApiResponse<DeliveryDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ApiResponse<DeliveryDto>>> UpdateDelivery(
        int id, UpdateDeliveryRequest request)
    {
        var adminId = User.GetUserId();
        var delivery = await _db.Deliveries
            .Include(d => d.Order)
            .Include(d => d.DonationRequest)
            .FirstOrDefaultAsync(d => d.Id == id);
        if (delivery is null) throw new KeyNotFoundException("Delivery not found.");

        var previousStatus = delivery.Status;
        delivery.Status = request.Status;
        if (request.TrackingNumber is not null) delivery.TrackingNumber = request.TrackingNumber;
        if (request.ShippingProvider is not null) delivery.ShippingProvider = request.ShippingProvider;
        delivery.UpdatedByAdminId = adminId;
        delivery.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync();

        if (request.Status == Statuses.Delivery.DeliveryAttempt)
        {
            var buyerId = delivery.Order?.BuyerId ?? delivery.DonationRequest?.BeneficiaryId;
            if (buyerId.HasValue)
                await _notifications.NotifyAsync(buyerId.Value, "DeliveryAttempt",
                    "Your delivery is out for delivery",
                    "Your device is out for delivery. Please inspect it on arrival and accept or reject it.");
        }

        await _audit.LogAsync(adminId, "UpdateDelivery", "Delivery", id,
            previousStatus, request.Status, request.Note);

        var updated = await DeliveriesQuery().FirstAsync(d => d.Id == id);
        return Ok(ApiResponse<DeliveryDto>.Ok(Mapping.ToDeliveryDto(updated), "Delivery updated."));
    }

    /// <summary>Lists all donation requests, newest first.</summary>
    [HttpGet("donations")]
    [SwaggerOperation(Summary = "List all donation requests")]
    [ProducesResponseType(typeof(ApiResponse<PagedResult<DonationRequestDto>>), StatusCodes.Status200OK)]
    public async Task<ActionResult<ApiResponse<PagedResult<DonationRequestDto>>>> Donations(
        [FromQuery] int page = 1, [FromQuery] int pageSize = 20)
    {
        var query = _db.DonationRequests
            .Include(r => r.Device).ThenInclude(d => d!.Owner)
            .Include(r => r.Beneficiary)
            .Include(r => r.Documents)
            .OrderByDescending(r => r.CreatedAt);
        var result = await Pagination.ToPagedResultAsync(query, page, pageSize, Mapping.ToDonationRequestDto);
        return Ok(ApiResponse<PagedResult<DonationRequestDto>>.Ok(result));
    }

    /// <summary>Approves a donation request. Requires BOTH identity and medical
    /// verification to be Verified (BR-10).</summary>
    [HttpPost("donations/{id:int}/approve")]
    [SwaggerOperation(Summary = "Approve a donation request")]
    [ProducesResponseType(typeof(ApiResponse<DonationRequestDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<ApiResponse<DonationRequestDto>>> ApproveDonation(int id)
    {
        var adminId = User.GetUserId();
        var request = await _db.DonationRequests
            .Include(r => r.Device)
            .FirstOrDefaultAsync(r => r.Id == id);
        if (request is null) throw new KeyNotFoundException("Donation request not found.");

        if (request.IdentityStatus != Statuses.Verification.Verified
            || request.MedicalStatus != Statuses.Verification.Verified)
            throw new InvalidOperationException(
                "Donation can only be approved when both identity and medical verification are Verified.");

        var previousStatus = request.Status;
        request.Status = Statuses.DonationRequest.Approved;
        request.AdminId = adminId;
        request.DecidedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync();

        await _notifications.NotifyAsync(request.BeneficiaryId, "DonationApproved",
            "Your donation request was approved",
            $"Your request for '{request.Device?.Name}' was approved.");
        if (request.Device is not null)
            await _notifications.NotifyAsync(request.Device.OwnerId, "DonationApproved",
                "Your donated device was allocated",
                $"'{request.Device.Name}' was allocated to a beneficiary.");
        await _audit.LogAsync(adminId, "ApproveDonation", "DonationRequest", id,
            previousStatus, Statuses.DonationRequest.Approved, null);

        var approved = await LoadDonationRequestAsync(id);
        return Ok(ApiResponse<DonationRequestDto>.Ok(Mapping.ToDonationRequestDto(approved!),
            "Donation request approved."));
    }

    /// <summary>Rejects a donation request with a required reason.</summary>
    [HttpPost("donations/{id:int}/reject")]
    [SwaggerOperation(Summary = "Reject a donation request")]
    [ProducesResponseType(typeof(ApiResponse<DonationRequestDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ApiResponse<DonationRequestDto>>> RejectDonation(
        int id, RejectRequest request)
    {
        var adminId = User.GetUserId();
        var donationRequest = await _db.DonationRequests
            .Include(r => r.Device)
            .FirstOrDefaultAsync(r => r.Id == id);
        if (donationRequest is null) throw new KeyNotFoundException("Donation request not found.");

        var previousStatus = donationRequest.Status;
        donationRequest.Status = Statuses.DonationRequest.Rejected;
        donationRequest.DecisionReason = request.Reason;
        donationRequest.AdminId = adminId;
        donationRequest.DecidedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync();

        await _notifications.NotifyAsync(donationRequest.BeneficiaryId, "DonationRejected",
            "Your donation request was rejected",
            $"Your request for '{donationRequest.Device?.Name}' was rejected. Reason: {request.Reason}");
        await _audit.LogAsync(adminId, "RejectDonation", "DonationRequest", id,
            previousStatus, Statuses.DonationRequest.Rejected, request.Reason);

        var rejected = await LoadDonationRequestAsync(id);
        return Ok(ApiResponse<DonationRequestDto>.Ok(Mapping.ToDonationRequestDto(rejected!),
            "Donation request rejected."));
    }

    /// <summary>Fulfils an Approved donation request: the request becomes
    /// Fulfilled, the device becomes Donated, and a delivery is created.</summary>
    [HttpPost("donations/{id:int}/fulfill")]
    [SwaggerOperation(Summary = "Fulfil an approved donation request")]
    [ProducesResponseType(typeof(ApiResponse<DonationRequestDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<ApiResponse<DonationRequestDto>>> FulfillDonation(int id)
    {
        var adminId = User.GetUserId();
        var request = await _db.DonationRequests
            .Include(r => r.Device)
            .FirstOrDefaultAsync(r => r.Id == id);
        if (request is null) throw new KeyNotFoundException("Donation request not found.");
        if (request.Status != Statuses.DonationRequest.Approved)
            throw new InvalidOperationException("Only an Approved donation request can be fulfilled.");

        var previousStatus = request.Status;
        request.Status = Statuses.DonationRequest.Fulfilled;
        request.FulfilledAt = DateTime.UtcNow;
        if (request.Device is not null)
        {
            request.Device.Status = Statuses.Device.Donated;
            request.Device.UpdatedAt = DateTime.UtcNow;
        }
        _db.Deliveries.Add(new Delivery
        {
            DonationRequestId = request.Id,
            Status = Statuses.Delivery.Created,
            UpdatedByAdminId = adminId,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        });
        await _db.SaveChangesAsync();

        await _notifications.NotifyAsync(request.BeneficiaryId, "DonationFulfilled",
            "Your donation was fulfilled",
            $"The donated device '{request.Device?.Name}' is on its way to you.");
        if (request.Device is not null)
            await _notifications.NotifyAsync(request.Device.OwnerId, "DonationFulfilled",
                "Your donation was fulfilled",
                $"Your donated device '{request.Device.Name}' was delivered to the beneficiary.");
        await _audit.LogAsync(adminId, "FulfillDonation", "DonationRequest", id,
            previousStatus, Statuses.DonationRequest.Fulfilled, null);

        var fulfilled = await LoadDonationRequestAsync(id);
        return Ok(ApiResponse<DonationRequestDto>.Ok(Mapping.ToDonationRequestDto(fulfilled!),
            "Donation fulfilled."));
    }

    /// <summary>Lists all payments, newest first.</summary>
    [HttpGet("payments")]
    [SwaggerOperation(Summary = "List all payments")]
    [ProducesResponseType(typeof(ApiResponse<PagedResult<PaymentDto>>), StatusCodes.Status200OK)]
    public async Task<ActionResult<ApiResponse<PagedResult<PaymentDto>>>> Payments(
        [FromQuery] int page = 1, [FromQuery] int pageSize = 20)
    {
        var query = _db.Payments
            .Include(p => p.Order).ThenInclude(o => o!.Device)
            .Include(p => p.Order).ThenInclude(o => o!.Buyer)
            .OrderByDescending(p => p.CreatedAt);
        var result = await Pagination.ToPagedResultAsync(query, page, pageSize, Mapping.ToPaymentDto);
        return Ok(ApiResponse<PagedResult<PaymentDto>>.Ok(result));
    }

    /// <summary>Lists all refunds, newest first.</summary>
    [HttpGet("refunds")]
    [SwaggerOperation(Summary = "List all refunds")]
    [ProducesResponseType(typeof(ApiResponse<PagedResult<RefundDto>>), StatusCodes.Status200OK)]
    public async Task<ActionResult<ApiResponse<PagedResult<RefundDto>>>> Refunds(
        [FromQuery] int page = 1, [FromQuery] int pageSize = 20)
    {
        var query = _db.Refunds
            .Include(r => r.Payment).ThenInclude(p => p!.Order)
            .Include(r => r.Dispute)
            .OrderByDescending(r => r.CreatedAt);
        var result = await Pagination.ToPagedResultAsync(query, page, pageSize, Mapping.ToRefundDto);
        return Ok(ApiResponse<PagedResult<RefundDto>>.Ok(result));
    }

    /// <summary>Lists all disputes, newest first.</summary>
    [HttpGet("disputes")]
    [SwaggerOperation(Summary = "List all disputes")]
    [ProducesResponseType(typeof(ApiResponse<PagedResult<DisputeDto>>), StatusCodes.Status200OK)]
    public async Task<ActionResult<ApiResponse<PagedResult<DisputeDto>>>> Disputes(
        [FromQuery] int page = 1, [FromQuery] int pageSize = 20)
    {
        var query = _db.Disputes
            .Include(d => d.Order)
            .Include(d => d.OpenedByUser)
            .Include(d => d.Evidence).ThenInclude(e => e.UploadedBy)
            .OrderByDescending(d => d.CreatedAt);
        var result = await Pagination.ToPagedResultAsync(query, page, pageSize, Mapping.ToDisputeDto);
        return Ok(ApiResponse<PagedResult<DisputeDto>>.Ok(result));
    }

    /// <summary>Resolves an open dispute (Open → Resolved) with a free-text
    /// note and action. An optional refund is issued first via MockGateway
    /// (it sets the order to Refunded); the dispute outcome then leaves the
    /// order Resolved, per the simplified dispute flow. A refund also works
    /// on a Settled payment (the sale was already accepted): refunding it
    /// reverses the seller's settlement. If a refund was requested but the
    /// order has no refundable (Paid / Held / Settled) payment, the dispute
    /// is NOT resolved — a 409 is returned instead, so the refund is never
    /// silently skipped.</summary>
    [HttpPost("disputes/{id:int}/resolve")]
    [SwaggerOperation(Summary = "Resolve a dispute")]
    [ProducesResponseType(typeof(ApiResponse<DisputeDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<ApiResponse<DisputeDto>>> ResolveDispute(
        int id, ResolveDisputeRequest request)
    {
        var adminId = User.GetUserId();
        var dispute = await _db.Disputes
            .Include(d => d.Order).ThenInclude(o => o!.Payments)
            .FirstOrDefaultAsync(d => d.Id == id);
        if (dispute is null) throw new KeyNotFoundException("Dispute not found.");
        if (dispute.Status != Statuses.Dispute.Open)
            throw new InvalidOperationException("This dispute is already resolved.");

        // Refund first (it sets the order to Refunded); the dispute outcome
        // then leaves the order Resolved, per the simplified dispute flow.
        // Settled payments are refundable too: the buyer accepted the
        // delivery and the seller was already settled, so refunding reverses
        // that settlement (see MockPaymentService.RefundAsync).
        if (request.RefundAmount.HasValue && request.RefundAmount.Value > 0)
        {
            if (dispute.Order is null)
                throw new InvalidOperationException(
                    "This dispute has no order, so the requested refund cannot be issued.");
            var payment = dispute.Order.Payments
                .Where(p => p.Status == Statuses.Payment.Paid
                    || p.Status == Statuses.Payment.Held
                    || p.Status == Statuses.Payment.Settled)
                .OrderByDescending(p => p.CreatedAt)
                .FirstOrDefault();
            if (payment is null)
                throw new InvalidOperationException(
                    "No refundable payment found for this order, so the requested refund cannot be issued.");
            await _payments.RefundAsync(payment, request.RefundAmount.Value,
                $"Dispute #{dispute.Id} resolution: {request.Note}", dispute.Id);
        }

        dispute.Status = Statuses.Dispute.Resolved;
        dispute.ResolutionNote = request.Note;
        dispute.ResolutionAction = request.Action;
        dispute.ResolvedByAdminId = adminId;
        dispute.ResolvedAt = DateTime.UtcNow;
        if (dispute.Order is not null)
            dispute.Order.OrderStatus = Statuses.Order.Resolved;
        await _db.SaveChangesAsync();

        await _notifications.NotifyAsync(dispute.OpenedByUserId, "DisputeResolved",
            "Your dispute was resolved",
            $"Dispute #{dispute.Id} was resolved. {request.Note}");
        await _audit.LogAsync(adminId, "ResolveDispute", "Dispute", id,
            Statuses.Dispute.Open, Statuses.Dispute.Resolved, $"{request.Action} — {request.Note}");

        var resolved = await LoadDisputeAsync(id);
        return Ok(ApiResponse<DisputeDto>.Ok(Mapping.ToDisputeDto(resolved!), "Dispute resolved."));
    }

    /// <summary>Reports: totals filtered by governorate/city, listing type,
    /// device/order/payment status and a date range.</summary>
    [HttpGet("reports")]
    [SwaggerOperation(Summary = "Get filtered totals report")]
    [ProducesResponseType(typeof(ApiResponse<ReportResultDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<ApiResponse<ReportResultDto>>> Reports([FromQuery] ReportQuery filter)
    {
        var devicesQuery = _db.Devices.Include(d => d.Owner).AsQueryable();
        if (filter.GovernorateId.HasValue)
            devicesQuery = devicesQuery.Where(d => d.Owner != null && d.Owner.GovernorateId == filter.GovernorateId.Value);
        if (filter.CityId.HasValue)
            devicesQuery = devicesQuery.Where(d => d.Owner != null && d.Owner.CityId == filter.CityId.Value);
        if (!string.IsNullOrWhiteSpace(filter.ListingType))
            devicesQuery = devicesQuery.Where(d => d.ListingType == filter.ListingType);
        if (!string.IsNullOrWhiteSpace(filter.DeviceStatus))
            devicesQuery = devicesQuery.Where(d => d.Status == filter.DeviceStatus);

        var ordersQuery = _db.Orders.Include(o => o.Payments).AsQueryable();
        if (filter.GovernorateId.HasValue)
            ordersQuery = ordersQuery.Where(o => o.DeliveryGovernorateId == filter.GovernorateId.Value);
        if (filter.CityId.HasValue)
            ordersQuery = ordersQuery.Where(o => o.DeliveryCityId == filter.CityId.Value);
        if (!string.IsNullOrWhiteSpace(filter.OrderStatus))
            ordersQuery = ordersQuery.Where(o => o.OrderStatus == filter.OrderStatus);
        if (filter.From.HasValue)
            ordersQuery = ordersQuery.Where(o => o.CreatedAt >= filter.From.Value);
        if (filter.To.HasValue)
            ordersQuery = ordersQuery.Where(o => o.CreatedAt <= filter.To.Value);

        var paymentsQuery = ordersQuery.SelectMany(o => o.Payments);
        if (!string.IsNullOrWhiteSpace(filter.PaymentStatus))
            paymentsQuery = paymentsQuery.Where(p => p.Status == filter.PaymentStatus);

        return Ok(ApiResponse<ReportResultDto>.Ok(new ReportResultDto
        {
            TotalOrders = await ordersQuery.CountAsync(),
            TotalDevices = await devicesQuery.CountAsync(),
            SoldCount = await devicesQuery.CountAsync(d => d.Status == Statuses.Device.Sold),
            DonatedCount = await devicesQuery.CountAsync(d => d.Status == Statuses.Device.Donated),
            TotalPayments = await paymentsQuery.SumAsync(p => (decimal?)p.Amount) ?? 0,
            TotalRefunds = await _db.Refunds
                .Where(r => paymentsQuery.Select(p => p.Id).Contains(r.PaymentId))
                .SumAsync(r => (decimal?)r.Amount) ?? 0,
            OpenDisputes = await _db.Disputes.CountAsync(d => d.Status == Statuses.Dispute.Open)
        }));
    }

    /// <summary>Lists the audit log (latest 200 entries).</summary>
    [HttpGet("audit-log")]
    [SwaggerOperation(Summary = "List the audit log")]
    [ProducesResponseType(typeof(ApiResponse<List<AuditLogDto>>), StatusCodes.Status200OK)]
    public async Task<ActionResult<ApiResponse<List<AuditLogDto>>>> AuditLog()
    {
        var logs = await _db.AuditLogs
            .Include(a => a.ActorUser)
            .OrderByDescending(a => a.CreatedAt)
            .Take(200)
            .ToListAsync();
        return Ok(ApiResponse<List<AuditLogDto>>.Ok(logs.Select(Mapping.ToAuditLogDto).ToList()));
    }

    /// <summary>Lists all system settings.</summary>
    [HttpGet("settings")]
    [SwaggerOperation(Summary = "List system settings")]
    [ProducesResponseType(typeof(ApiResponse<List<SystemSettingDto>>), StatusCodes.Status200OK)]
    public async Task<ActionResult<ApiResponse<List<SystemSettingDto>>>> Settings()
    {
        var settings = await _db.SystemSettings.OrderBy(s => s.Key)
            .Select(s => new SystemSettingDto { Key = s.Key, Value = s.Value, UpdatedAt = s.UpdatedAt })
            .ToListAsync();
        return Ok(ApiResponse<List<SystemSettingDto>>.Ok(settings));
    }

    /// <summary>Creates or updates a system setting (e.g. PlatformCommissionPercent).</summary>
    [HttpPut("settings/{key}")]
    [SwaggerOperation(Summary = "Create or update a system setting")]
    [ProducesResponseType(typeof(ApiResponse<SystemSettingDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<ApiResponse<SystemSettingDto>>> UpdateSetting(
        string key, UpdateSettingRequest request)
    {
        var setting = await _db.SystemSettings.FindAsync(key);
        if (setting is null)
        {
            setting = new SystemSetting { Key = key, Value = request.Value };
            _db.SystemSettings.Add(setting);
        }
        else
        {
            setting.Value = request.Value;
            setting.UpdatedAt = DateTime.UtcNow;
        }
        await _db.SaveChangesAsync();

        await _audit.LogAsync(User.GetUserId(), "UpdateSetting", "SystemSetting", 0, null, null, $"{key} = {request.Value}");
        return Ok(ApiResponse<SystemSettingDto>.Ok(new SystemSettingDto
        {
            Key = setting.Key, Value = setting.Value, UpdatedAt = setting.UpdatedAt
        }, $"Setting '{key}' updated."));
    }

    private Task<Device?> LoadDeviceAsync(int id) => _db.Devices
        .Include(d => d.Owner).ThenInclude(o => o!.Governorate)
        .Include(d => d.Owner).ThenInclude(o => o!.City)
        .Include(d => d.Media)
        .FirstOrDefaultAsync(d => d.Id == id);

    private Task<DonationRequest?> LoadDonationRequestAsync(int id) => _db.DonationRequests
        .Include(r => r.Device).ThenInclude(d => d!.Owner)
        .Include(r => r.Beneficiary)
        .Include(r => r.Documents)
        .FirstOrDefaultAsync(r => r.Id == id);

    private Task<Dispute?> LoadDisputeAsync(int id) => _db.Disputes
        .Include(d => d.Order).ThenInclude(o => o!.Device)
        .Include(d => d.OpenedByUser)
        .Include(d => d.Evidence).ThenInclude(e => e.UploadedBy)
        .Include(d => d.ResolvedByAdmin)
        .FirstOrDefaultAsync(d => d.Id == id);

    private IQueryable<Delivery> DeliveriesQuery() => _db.Deliveries
        .Include(d => d.Order).ThenInclude(o => o!.Device)
        .Include(d => d.Order).ThenInclude(o => o!.Buyer)
        .Include(d => d.DonationRequest).ThenInclude(r => r!.Device)
        .Include(d => d.UpdatedByAdmin);
}
