using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Swashbuckle.AspNetCore.Annotations;
using UsedMedicalDevicesMarketplace.Data;
using UsedMedicalDevicesMarketplace.DTOs;
using UsedMedicalDevicesMarketplace.Models;
using UsedMedicalDevicesMarketplace.Services;

namespace UsedMedicalDevicesMarketplace.Controllers;

/// <summary>Donations (BRD §27): a beneficiary requests an Available Donation
/// device (identity + medical documents), a Medical case is opened for the
/// Reviewer, and the Admin approves only when BOTH identity and medical
/// verification are Verified. Fulfilment marks the device Donated.</summary>
[ApiController]
[Route("api/[controller]")]
public class DonationsController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly INotificationService _notifications;

    public DonationsController(AppDbContext db, INotificationService notifications)
    {
        _db = db;
        _notifications = notifications;
    }

    /// <summary>Lists Available Donation devices (public).</summary>
    [HttpGet("available")]
    [SwaggerOperation(Summary = "List Available devices offered as donations")]
    [ProducesResponseType(typeof(ApiResponse<PagedResult<DeviceDto>>), StatusCodes.Status200OK)]
    public async Task<ActionResult<ApiResponse<PagedResult<DeviceDto>>>> Available(
        [FromQuery] int page = 1, [FromQuery] int pageSize = 20)
    {
        var query = _db.Devices
            .Include(d => d.Owner).ThenInclude(o => o!.Governorate)
            .Include(d => d.Owner).ThenInclude(o => o!.City)
            .Include(d => d.Media)
            .Where(d => d.Status == Statuses.Device.Available
                && d.ListingType == Statuses.ListingType.Donation)
            .OrderByDescending(d => d.CreatedAt);
        var result = await Pagination.ToPagedResultAsync(query, page, pageSize, Mapping.ToDeviceDto);
        return Ok(ApiResponse<PagedResult<DeviceDto>>.Ok(result));
    }

    /// <summary>Creates a donation request for an Available Donation device.
/// Attaches the NationalId + MedicalReport documents and opens a Medical case
/// for Reviewer assessment. Reviewers are notified.</summary>
    [Authorize]
    [HttpPost("{deviceId:int}/requests")]
    [SwaggerOperation(Summary = "Request a donated device")]
    [ProducesResponseType(typeof(ApiResponse<DonationRequestDto>), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<ApiResponse<DonationRequestDto>>> CreateRequest(
        int deviceId, CreateDonationRequestRequest request)
    {
        var device = await _db.Devices.FindAsync(deviceId);
        if (device is null) throw new KeyNotFoundException("Device not found.");
        if (device.Status != Statuses.Device.Available
            || device.ListingType != Statuses.ListingType.Donation)
            throw new InvalidOperationException("This device is not available for donation requests.");

        var userId = User.GetUserId();
        if (device.OwnerId == userId)
            throw new InvalidOperationException("You cannot request your own donated device.");

        var donationRequest = new DonationRequest
        {
            DeviceId = device.Id,
            BeneficiaryId = userId,
            RequiredDeviceDesc = request.RequiredDeviceDesc,
            RequiredMedicalUse = request.RequiredMedicalUse,
            IdentityStatus = Statuses.Verification.Pending,
            MedicalStatus = Statuses.Verification.Pending,
            Status = Statuses.DonationRequest.Pending,
            CreatedAt = DateTime.UtcNow
        };
        _db.DonationRequests.Add(donationRequest);

        _db.DonationDocuments.AddRange(
            new DonationDocument
            {
                DonationRequest = donationRequest, DocumentType = "NationalId",
                FileUrl = request.IdentityDocumentUrl, UploadedAt = DateTime.UtcNow
            },
            new DonationDocument
            {
                DonationRequest = donationRequest, DocumentType = "MedicalReport",
                FileUrl = request.MedicalDocumentUrl, UploadedAt = DateTime.UtcNow
            });

        // Medical case: a Reviewer assesses the beneficiary's medical eligibility.
        _db.Cases.Add(new Case
        {
            CaseType = Statuses.CaseType.Medical,
            DonationRequest = donationRequest,
            SubmittedByUserId = userId,
            Status = Statuses.Case.Pending,
            CreatedAt = DateTime.UtcNow
        });

        // Identity proof (BR-10 gate): create an identity verification for the
        // beneficiary from the submitted NationalId document, so an Admin can
        // verify it. Only one open/verified row per user — repeat requests reuse
        // it. If the user's identity is already Verified, the new request
        // inherits Verified (identity belongs to the user, not the request).
        var existingVerification = await _db.IdentityVerifications
            .Where(v => v.UserId == userId &&
                (v.Status == Statuses.Verification.Pending
                    || v.Status == Statuses.Verification.Verified))
            .OrderByDescending(v => v.SubmittedAt)
            .FirstOrDefaultAsync();
        if (existingVerification is null)
        {
            _db.IdentityVerifications.Add(new IdentityVerification
            {
                UserId = userId,
                DocumentType = "NationalId",
                DocumentUrl = request.IdentityDocumentUrl,
                Status = Statuses.Verification.Pending,
                SubmittedAt = DateTime.UtcNow
            });
        }
        else if (existingVerification.Status == Statuses.Verification.Verified)
        {
            donationRequest.IdentityStatus = Statuses.Verification.Verified;
        }

        await _db.SaveChangesAsync();
        await _notifications.NotifyRoleAsync(Statuses.Role.Reviewer, "CaseAssigned",
            "New medical case awaiting review",
            $"A donation request for '{device.Name}' needs a medical eligibility review.");

        var created = await LoadRequestAsync(donationRequest.Id);
        return StatusCode(StatusCodes.Status201Created,
            ApiResponse<DonationRequestDto>.Ok(Mapping.ToDonationRequestDto(created!),
                "Donation request submitted. A reviewer will assess your medical case."));
    }

    /// <summary>Lists my donation requests (as beneficiary), newest first.</summary>
    [Authorize]
    [HttpGet("requests")]
    [SwaggerOperation(Summary = "List my donation requests")]
    [ProducesResponseType(typeof(ApiResponse<PagedResult<DonationRequestDto>>), StatusCodes.Status200OK)]
    public async Task<ActionResult<ApiResponse<PagedResult<DonationRequestDto>>>> GetMyRequests(
        [FromQuery] int page = 1, [FromQuery] int pageSize = 20)
    {
        var userId = User.GetUserId();
        var query = _db.DonationRequests
            .Include(r => r.Device).ThenInclude(d => d!.Owner)
            .Include(r => r.Beneficiary)
            .Include(r => r.Documents)
            .Where(r => r.BeneficiaryId == userId)
            .OrderByDescending(r => r.CreatedAt);
        var result = await Pagination.ToPagedResultAsync(query, page, pageSize, Mapping.ToDonationRequestDto);
        return Ok(ApiResponse<PagedResult<DonationRequestDto>>.Ok(result));
    }

    /// <summary>Returns one donation request (beneficiary, donor, or Admin).</summary>
    [Authorize]
    [HttpGet("requests/{id:int}")]
    [SwaggerOperation(Summary = "Get a donation request by id")]
    [ProducesResponseType(typeof(ApiResponse<DonationRequestDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ApiResponse<DonationRequestDto>>> GetRequestById(int id)
    {
        var request = await LoadRequestAsync(id);
        if (request is null) throw new KeyNotFoundException("Donation request not found.");

        var userId = User.GetUserId();
        var isDonor = request.Device?.OwnerId == userId;
        if (request.BeneficiaryId != userId && !isDonor && !User.IsInRole(Statuses.Role.Admin))
            return Forbid();

        return Ok(ApiResponse<DonationRequestDto>.Ok(Mapping.ToDonationRequestDto(request)));
    }

    private Task<DonationRequest?> LoadRequestAsync(int id) => _db.DonationRequests
        .Include(r => r.Device).ThenInclude(d => d!.Owner)
        .Include(r => r.Beneficiary)
        .Include(r => r.Documents)
        .Include(r => r.Cases)
        .FirstOrDefaultAsync(r => r.Id == id);
}
