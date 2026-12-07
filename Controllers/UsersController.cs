using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Swashbuckle.AspNetCore.Annotations;
using UsedMedicalDevicesMarketplace.Data;
using UsedMedicalDevicesMarketplace.DTOs;
using UsedMedicalDevicesMarketplace.Models;
using UsedMedicalDevicesMarketplace.Services;

namespace UsedMedicalDevicesMarketplace.Controllers;

/// <summary>User profiles: the signed-in user's own profile, a single user's
/// public profile (self or Admin), and the Admin user list.</summary>
[ApiController]
[Route("api/[controller]")]
[Authorize]
public class UsersController : ControllerBase
{
    private readonly AppDbContext _db;

    public UsersController(AppDbContext db) => _db = db;

    /// <summary>Returns the signed-in user's profile.</summary>
    [HttpGet("me")]
    [SwaggerOperation(Summary = "Get my profile")]
    [ProducesResponseType(typeof(ApiResponse<UserDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ApiResponse<UserDto>>> GetMe()
    {
        var user = await GetUserOr404Async(User.GetUserId());
        return Ok(ApiResponse<UserDto>.Ok(await Mapping.ToUserDtoAsync(_db, user)));
    }

    /// <summary>Updates the signed-in user's profile (name, phone, location).</summary>
    [HttpPut("me")]
    [SwaggerOperation(Summary = "Update my profile")]
    [ProducesResponseType(typeof(ApiResponse<UserDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ApiResponse<UserDto>>> UpdateMe(UpdateProfileRequest request)
    {
        var user = await GetUserOr404Async(User.GetUserId());
        await ValidateLocationAsync(request.GovernorateId, request.CityId);

        user.FullName = request.FullName;
        user.PhoneNumber = request.PhoneNumber;
        user.ProfilePictureUrl = request.ProfilePictureUrl;
        user.GovernorateId = request.GovernorateId;
        user.CityId = request.CityId;
        await _db.SaveChangesAsync();

        return Ok(ApiResponse<UserDto>.Ok(await Mapping.ToUserDtoAsync(_db, user),
            "Your profile was updated."));
    }

    /// <summary>Submits my identity proof (e.g. NationalId) for admin review.
    /// Identity verification is one of the two gates (BR-10) a donation request
    /// must pass before the Admin can approve it. A new submission is allowed
    /// only when there is no Pending one and the user is not already Verified;
    /// a Rejected submission can be replaced.</summary>
    [HttpPost("me/identity-verification")]
    [SwaggerOperation(Summary = "Submit my identity verification")]
    [ProducesResponseType(typeof(ApiResponse<IdentityVerificationDto>), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<ApiResponse<IdentityVerificationDto>>> SubmitIdentityVerification(
        SubmitIdentityVerificationRequest request)
    {
        var userId = User.GetUserId();
        var existing = await _db.IdentityVerifications
            .Where(v => v.UserId == userId)
            .OrderByDescending(v => v.SubmittedAt)
            .FirstOrDefaultAsync();
        if (existing is not null && existing.Status == Statuses.Verification.Pending)
            throw new InvalidOperationException("You already have a pending identity verification.");
        if (existing is not null && existing.Status == Statuses.Verification.Verified)
            throw new InvalidOperationException("Your identity is already verified.");

        var verification = new IdentityVerification
        {
            UserId = userId,
            DocumentType = request.DocumentType,
            DocumentUrl = request.DocumentUrl,
            Status = Statuses.Verification.Pending,
            SubmittedAt = DateTime.UtcNow
        };
        _db.IdentityVerifications.Add(verification);
        await _db.SaveChangesAsync();

        var created = await _db.IdentityVerifications
            .Include(v => v.User).Include(v => v.ReviewedByAdmin)
            .FirstAsync(v => v.Id == verification.Id);
        return StatusCode(StatusCodes.Status201Created,
            ApiResponse<IdentityVerificationDto>.Ok(Mapping.ToIdentityVerificationDto(created),
                "Identity verification submitted. An admin will review it."));
    }

    /// <summary>Returns my latest identity verification (if any).</summary>
    [HttpGet("me/identity-verification")]
    [SwaggerOperation(Summary = "Get my latest identity verification")]
    [ProducesResponseType(typeof(ApiResponse<IdentityVerificationDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ApiResponse<IdentityVerificationDto>>> GetMyIdentityVerification()
    {
        var userId = User.GetUserId();
        var verification = await _db.IdentityVerifications
            .Include(v => v.User).Include(v => v.ReviewedByAdmin)
            .Where(v => v.UserId == userId)
            .OrderByDescending(v => v.SubmittedAt)
            .FirstOrDefaultAsync();
        if (verification is null)
            throw new KeyNotFoundException("No identity verification submitted yet.");
        return Ok(ApiResponse<IdentityVerificationDto>.Ok(
            Mapping.ToIdentityVerificationDto(verification)));
    }

    /// <summary>Returns one user's profile. Only the user themselves or an Admin.</summary>
    [HttpGet("{id:int}")]
    [SwaggerOperation(Summary = "Get a user by id (self or Admin)")]
    [ProducesResponseType(typeof(ApiResponse<UserDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ApiResponse<UserDto>>> GetById(int id)
    {
        var userId = User.GetUserId();
        if (id != userId && !User.IsInRole(Statuses.Role.Admin))
            return Forbid();

        var user = await GetUserOr404Async(id);
        return Ok(ApiResponse<UserDto>.Ok(await Mapping.ToUserDtoAsync(_db, user)));
    }

    /// <summary>Lists all users (Admin only), newest first.</summary>
    [Authorize(Roles = "Admin")]
    [HttpGet]
    [SwaggerOperation(Summary = "List all users (Admin)")]
    [ProducesResponseType(typeof(ApiResponse<PagedResult<UserDto>>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<ApiResponse<PagedResult<UserDto>>>> GetAll(
        [FromQuery] int page = 1, [FromQuery] int pageSize = 20)
    {
        var query = _db.Users
            .Include(u => u.Governorate).Include(u => u.City)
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

    private async Task<User> GetUserOr404Async(int id)
    {
        var user = await _db.Users
            .Include(u => u.Governorate).Include(u => u.City)
            .FirstOrDefaultAsync(u => u.Id == id);
        return user ?? throw new KeyNotFoundException("User not found.");
    }

    private async Task ValidateLocationAsync(int governorateId, int cityId)
    {
        if (!await _db.Governorates.AnyAsync(g => g.Id == governorateId))
            throw new KeyNotFoundException("Governorate not found.");
        if (!await _db.Cities.AnyAsync(c => c.Id == cityId))
            throw new KeyNotFoundException("City not found.");
    }
}
