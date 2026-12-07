using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Swashbuckle.AspNetCore.Annotations;
using UsedMedicalDevicesMarketplace.Data;
using UsedMedicalDevicesMarketplace.DTOs;
using UsedMedicalDevicesMarketplace.Models;
using UsedMedicalDevicesMarketplace.Services;

namespace UsedMedicalDevicesMarketplace.Controllers;

/// <summary>Reviewer work (merged Doctor + Technical Engineer, BRD §4.3):
/// verify/reject Technical cases (device condition) and Medical cases
/// (beneficiary eligibility), request additional information, and add notes.
/// The Reviewer does not perform general administrative approval.</summary>
[ApiController]
[Route("api/[controller]")]
[Authorize(Roles = "Reviewer")]
public class ReviewerController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly INotificationService _notifications;
    private readonly IAuditService _audit;

    public ReviewerController(AppDbContext db, INotificationService notifications, IAuditService audit)
    {
        _db = db;
        _notifications = notifications;
        _audit = audit;
    }

    /// <summary>Lists cases, optionally filtered by caseType (Medical/Technical) and status.</summary>
    [HttpGet("cases")]
    [SwaggerOperation(Summary = "List review cases")]
    [ProducesResponseType(typeof(ApiResponse<PagedResult<CaseDto>>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<ApiResponse<PagedResult<CaseDto>>>> GetCases(
        [FromQuery] string? caseType, [FromQuery] string? status,
        [FromQuery] int page = 1, [FromQuery] int pageSize = 20)
    {
        var query = _db.Cases
            .Include(c => c.Device)
            .Include(c => c.DonationRequest).ThenInclude(r => r!.Device)
            .Include(c => c.SubmittedByUser)
            .Include(c => c.Reviewer)
            .Include(c => c.Notes).ThenInclude(n => n.Author)
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(caseType))
            query = query.Where(c => c.CaseType == caseType);
        if (!string.IsNullOrWhiteSpace(status))
            query = query.Where(c => c.Status == status);

        query = query.OrderByDescending(c => c.CreatedAt);
        var result = await Pagination.ToPagedResultAsync(query, page, pageSize, Mapping.ToCaseDto);
        return Ok(ApiResponse<PagedResult<CaseDto>>.Ok(result));
    }

    /// <summary>Returns one case with its notes.</summary>
    [HttpGet("cases/{id:int}")]
    [SwaggerOperation(Summary = "Get a case by id")]
    [ProducesResponseType(typeof(ApiResponse<CaseDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ApiResponse<CaseDto>>> GetCase(int id)
    {
        var @case = await LoadCaseAsync(id);
        if (@case is null) throw new KeyNotFoundException("Case not found.");
        return Ok(ApiResponse<CaseDto>.Ok(Mapping.ToCaseDto(@case)));
    }

    /// <summary>Verifies a case. Technical: the case becomes Verified and the
    /// device stays PendingCheck (the Admin still approves the listing).
    /// Medical: the request's MedicalStatus becomes Verified; if IdentityStatus
    /// is also Verified the request moves to UnderReview.</summary>
    [HttpPost("cases/{id:int}/verify")]
    [SwaggerOperation(Summary = "Verify a case")]
    [ProducesResponseType(typeof(ApiResponse<CaseDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<ApiResponse<CaseDto>>> Verify(int id)
    {
        var userId = User.GetUserId();
        var @case = await _db.Cases
            .Include(c => c.Device)
            .Include(c => c.DonationRequest)
            .FirstOrDefaultAsync(c => c.Id == id);
        if (@case is null) throw new KeyNotFoundException("Case not found.");
        if (@case.Status == Statuses.Case.Verified || @case.Status == Statuses.Case.Rejected)
            throw new InvalidOperationException("This case is already closed.");

        var previousStatus = @case.Status;
        @case.Status = Statuses.Case.Verified;
        @case.ReviewerId = userId;
        @case.ClosedAt = DateTime.UtcNow;

        string message;
        if (@case.CaseType == Statuses.CaseType.Technical)
        {
            // Device stays PendingCheck — the Admin still has to approve the listing.
            await _db.SaveChangesAsync();
            if (@case.Device is not null)
                await _notifications.NotifyAsync(@case.Device.OwnerId, "CaseVerified",
                    "Technical check passed",
                    $"The technical check for '{(@case.Device.Name)}' passed. An admin will now review the listing.");
            await _notifications.NotifyRoleAsync(Statuses.Role.Admin, "CaseVerified",
                "Technical case verified",
                $"Technical case #{@case.Id} was verified and is awaiting admin listing approval.");
            await _audit.LogAsync(userId, "VerifyCase", "Case", @case.Id,
                previousStatus, Statuses.Case.Verified, "Technical case verified; device remains PendingCheck.");
            message = "Technical case verified. The listing now awaits admin approval.";
        }
        else // Medical
        {
            var request = @case.DonationRequest;
            if (request is not null)
            {
                request.MedicalStatus = Statuses.Verification.Verified;
                if (request.IdentityStatus == Statuses.Verification.Verified)
                    request.Status = Statuses.DonationRequest.UnderReview;
            }
            await _db.SaveChangesAsync();

            if (request is not null)
            {
                await _notifications.NotifyAsync(request.BeneficiaryId, "CaseVerified",
                    "Medical case verified",
                    "Your medical eligibility for the donation request was verified.");
                await _notifications.NotifyRoleAsync(Statuses.Role.Admin, "CaseVerified",
                    "Medical case verified",
                    $"Medical case #{@case.Id} was verified.");
            }
            await _audit.LogAsync(userId, "VerifyCase", "Case", @case.Id,
                previousStatus, Statuses.Case.Verified, "Medical case verified.");
            message = "Medical case verified.";
        }

        var verified = await LoadCaseAsync(id);
        return Ok(ApiResponse<CaseDto>.Ok(Mapping.ToCaseDto(verified!), message));
    }

    /// <summary>Rejects a case. Technical: the case is Rejected and the device
    /// is Rejected with the reason. Medical: the request's MedicalStatus is
    /// Rejected and the request is Rejected.</summary>
    [HttpPost("cases/{id:int}/reject")]
    [SwaggerOperation(Summary = "Reject a case")]
    [ProducesResponseType(typeof(ApiResponse<CaseDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<ApiResponse<CaseDto>>> Reject(int id, CaseDecisionRequest request)
    {
        var userId = User.GetUserId();
        var @case = await _db.Cases
            .Include(c => c.Device)
            .Include(c => c.DonationRequest)
            .FirstOrDefaultAsync(c => c.Id == id);
        if (@case is null) throw new KeyNotFoundException("Case not found.");
        if (@case.Status == Statuses.Case.Verified || @case.Status == Statuses.Case.Rejected)
            throw new InvalidOperationException("This case is already closed.");

        var previousStatus = @case.Status;
        @case.Status = Statuses.Case.Rejected;
        @case.ReviewerId = userId;
        @case.ClosedAt = DateTime.UtcNow;

        string message;
        if (@case.CaseType == Statuses.CaseType.Technical)
        {
            if (@case.Device is not null)
            {
                @case.Device.Status = Statuses.Device.Rejected;
                @case.Device.RejectionReason = request.Reason;
                @case.Device.UpdatedAt = DateTime.UtcNow;
            }
            await _db.SaveChangesAsync();
            if (@case.Device is not null)
                await _notifications.NotifyAsync(@case.Device.OwnerId, "CaseRejected",
                    "Technical check failed",
                    $"The technical check for '{(@case.Device.Name)}' was rejected. Reason: {request.Reason}");
            await _audit.LogAsync(userId, "RejectCase", "Case", @case.Id,
                previousStatus, Statuses.Case.Rejected, request.Reason);
            message = "Technical case rejected and the listing was rejected.";
        }
        else // Medical
        {
            var donationRequest = @case.DonationRequest;
            if (donationRequest is not null)
            {
                donationRequest.MedicalStatus = Statuses.Verification.Rejected;
                donationRequest.Status = Statuses.DonationRequest.Rejected;
                donationRequest.DecisionReason = request.Reason;
            }
            await _db.SaveChangesAsync();
            if (donationRequest is not null)
                await _notifications.NotifyAsync(donationRequest.BeneficiaryId, "CaseRejected",
                    "Medical case rejected",
                    $"Your medical eligibility was rejected. Reason: {request.Reason}");
            await _audit.LogAsync(userId, "RejectCase", "Case", @case.Id,
                previousStatus, Statuses.Case.Rejected, request.Reason);
            message = "Medical case rejected and the donation request was rejected.";
        }

        var rejected = await LoadCaseAsync(id);
        return Ok(ApiResponse<CaseDto>.Ok(Mapping.ToCaseDto(rejected!), message));
    }

    /// <summary>Requests additional information from the submitter (seller or
    /// beneficiary). The case moves to AdditionalInfoRequired and the note is
    /// recorded as an info-request case note.</summary>
    [HttpPost("cases/{id:int}/request-info")]
    [SwaggerOperation(Summary = "Request additional information on a case")]
    [ProducesResponseType(typeof(ApiResponse<CaseDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ApiResponse<CaseDto>>> RequestInfo(int id, CaseNoteRequest request)
    {
        var userId = User.GetUserId();
        var @case = await _db.Cases.FindAsync(id);
        if (@case is null) throw new KeyNotFoundException("Case not found.");

        var previousStatus = @case.Status;
        @case.Status = Statuses.Case.AdditionalInfoRequired;
        _db.CaseNotes.Add(new CaseNote
        {
            CaseId = @case.Id, AuthorId = userId, Note = request.Note, IsInfoRequest = true, CreatedAt = DateTime.UtcNow
        });
        await _db.SaveChangesAsync();

        await _notifications.NotifyAsync(@case.SubmittedByUserId, "InfoRequested",
            "Additional information requested",
            $"The reviewer requested additional information on case #{@case.Id}: {request.Note}");
        await _audit.LogAsync(userId, "RequestInfo", "Case", @case.Id,
            previousStatus, Statuses.Case.AdditionalInfoRequired, request.Note);

        var updated = await LoadCaseAsync(id);
        return Ok(ApiResponse<CaseDto>.Ok(Mapping.ToCaseDto(updated!), "Additional information requested."));
    }

    /// <summary>Adds a review note to a case.</summary>
    [HttpPost("cases/{id:int}/notes")]
    [SwaggerOperation(Summary = "Add a note to a case")]
    [ProducesResponseType(typeof(ApiResponse<CaseDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ApiResponse<CaseDto>>> AddNote(int id, CaseNoteRequest request)
    {
        var userId = User.GetUserId();
        var @case = await _db.Cases.FindAsync(id);
        if (@case is null) throw new KeyNotFoundException("Case not found.");

        _db.CaseNotes.Add(new CaseNote
        {
            CaseId = @case.Id, AuthorId = userId, Note = request.Note,
            IsInfoRequest = request.IsInfoRequest, CreatedAt = DateTime.UtcNow
        });
        await _db.SaveChangesAsync();

        var updated = await LoadCaseAsync(id);
        return Ok(ApiResponse<CaseDto>.Ok(Mapping.ToCaseDto(updated!), "Note added."));
    }

    private Task<Case?> LoadCaseAsync(int id) => _db.Cases
        .Include(c => c.Device).ThenInclude(d => d!.Owner)
        .Include(c => c.DonationRequest).ThenInclude(r => r!.Beneficiary)
        .Include(c => c.DonationRequest).ThenInclude(r => r!.Device)
        .Include(c => c.SubmittedByUser)
        .Include(c => c.Reviewer)
        .Include(c => c.Notes).ThenInclude(n => n.Author)
        .FirstOrDefaultAsync(c => c.Id == id);
}
