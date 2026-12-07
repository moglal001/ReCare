using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Swashbuckle.AspNetCore.Annotations;
using UsedMedicalDevicesMarketplace.Data;
using UsedMedicalDevicesMarketplace.DTOs;
using UsedMedicalDevicesMarketplace.Models;
using UsedMedicalDevicesMarketplace.Services;

namespace UsedMedicalDevicesMarketplace.Controllers;

/// <summary>Authentication: register, login (JWT bearer), logout (stateless),
/// simulated forgot/reset password, and the current user profile.</summary>
[ApiController]
[Route("api/[controller]")]
public class AuthController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly IJwtTokenService _jwt;

    public AuthController(AppDbContext db, IJwtTokenService jwt)
    {
        _db = db;
        _jwt = jwt;
    }

    /// <summary>Registers a new account (role: User) and returns a JWT.</summary>
    [HttpPost("register")]
    [SwaggerOperation(Summary = "Register a new user account")]
    [ProducesResponseType(typeof(ApiResponse<AuthResponse>), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<ApiResponse<AuthResponse>>> Register(RegisterRequest request)
    {
        if (await _db.Users.AnyAsync(u => u.Email == request.Email))
            throw new InvalidOperationException("An account with this email already exists.");

        if (!await _db.Governorates.AnyAsync(g => g.Id == request.GovernorateId))
            throw new KeyNotFoundException("Governorate not found.");
        if (!await _db.Cities.AnyAsync(c => c.Id == request.CityId))
            throw new KeyNotFoundException("City not found.");

        var userRole = await _db.Roles.FirstOrDefaultAsync(r => r.Name == Statuses.Role.User)
            ?? new Role { Name = Statuses.Role.User };
        if (userRole.Id == 0) _db.Roles.Add(userRole);

        var user = new User
        {
            FullName = request.FullName,
            Email = request.Email,
            PhoneNumber = request.PhoneNumber,
            PasswordHash = PasswordHasher.Hash(request.Password),
            GovernorateId = request.GovernorateId,
            CityId = request.CityId,
            VerificationStatus = Statuses.Verification.Pending,
            CreatedAt = DateTime.UtcNow,
            UserRoles = new List<UserRole> { new() { Role = userRole } }
        };
        _db.Users.Add(user);
        await _db.SaveChangesAsync();

        return StatusCode(StatusCodes.Status201Created,
            ApiResponse<AuthResponse>.Ok(await BuildAuthResponseAsync(user),
                "Welcome! Your account was created."));
    }

    /// <summary>Signs in with email + password and returns a JWT bearer token.</summary>
    [HttpPost("login")]
    [SwaggerOperation(Summary = "Log in and receive a JWT bearer token")]
    [ProducesResponseType(typeof(ApiResponse<AuthResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<ApiResponse<AuthResponse>>> Login(LoginRequest request)
    {
        var user = await _db.Users
            .Include(u => u.UserRoles).ThenInclude(ur => ur.Role)
            .FirstOrDefaultAsync(u => u.Email == request.Email);

        if (user is null || !PasswordHasher.Verify(request.Password, user.PasswordHash))
            throw new UnauthorizedAccessException("Invalid email or password.");

        if (user.IsSuspended)
            throw new UnauthorizedAccessException("Your account is suspended. Please contact an administrator.");

        return Ok(ApiResponse<AuthResponse>.Ok(await BuildAuthResponseAsync(user),
            $"Welcome back, {user.FullName}!"));
    }

    /// <summary>Logs out. JWTs are stateless, so the client simply discards the token.</summary>
    [Authorize]
    [HttpPost("logout")]
    [SwaggerOperation(Summary = "Log out (stateless — discard the token on the client)")]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status401Unauthorized)]
    public ActionResult<ApiResponse<object>> Logout() =>
        Ok(ApiResponse<object>.Ok(null, "Discard the token on the client"));

    /// <summary>Simulated forgot-password: no real e-mail is sent in this academic
    /// build. In production the reset token would be e-mailed to the user.</summary>
    [HttpPost("forgot-password")]
    [SwaggerOperation(Summary = "Request a password reset (simulated — returns a demo token)")]
    [ProducesResponseType(typeof(ApiResponse<ForgotPasswordResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ApiResponse<ForgotPasswordResponse>>> ForgotPassword(
        ForgotPasswordRequest request)
    {
        if (!await _db.Users.AnyAsync(u => u.Email == request.Email))
            throw new KeyNotFoundException("No account was found with this email.");

        return Ok(ApiResponse<ForgotPasswordResponse>.Ok(
            new ForgotPasswordResponse
            {
                ResetToken = "DEMO-RESET",
                Message = "Simulated email — demo token DEMO-RESET. In production this token would be e-mailed to you."
            },
            "Password reset token generated."));
    }

    /// <summary>Resets the password. Only the demo token "DEMO-RESET" is accepted.</summary>
    [HttpPost("reset-password")]
    [SwaggerOperation(Summary = "Reset the password with the demo token")]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ApiResponse<object>>> ResetPassword(ResetPasswordRequest request)
    {
        if (request.Token != "DEMO-RESET")
            return BadRequest(ApiResponse<object>.Fail("Invalid reset token."));

        var user = await _db.Users.FirstOrDefaultAsync(u => u.Email == request.Email);
        if (user is null)
            throw new KeyNotFoundException("No account was found with this email.");

        user.PasswordHash = PasswordHasher.Hash(request.NewPassword);
        await _db.SaveChangesAsync();

        return Ok(ApiResponse<object>.Ok(null, "Your password was reset. You can now sign in."));
    }

    /// <summary>Returns the currently signed-in user.</summary>
    [Authorize]
    [HttpGet("me")]
    [SwaggerOperation(Summary = "Get the current user")]
    [ProducesResponseType(typeof(ApiResponse<UserDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ApiResponse<UserDto>>> Me()
    {
        var user = await _db.Users
            .Include(u => u.Governorate).Include(u => u.City)
            .FirstOrDefaultAsync(u => u.Id == User.GetUserId());
        if (user is null) throw new KeyNotFoundException("User not found.");

        return Ok(ApiResponse<UserDto>.Ok(await Mapping.ToUserDtoAsync(_db, user)));
    }

    private async Task<AuthResponse> BuildAuthResponseAsync(User user)
    {
        var roles = await _db.UserRoles
            .Where(ur => ur.UserId == user.Id)
            .Include(ur => ur.Role)
            .Select(ur => ur.Role!.Name)
            .ToListAsync();
        var (token, expiresAt) = _jwt.GenerateToken(user, roles);
        var userDto = await Mapping.ToUserDtoAsync(_db, user);
        userDto.Roles = roles;
        return new AuthResponse { Token = token, ExpiresAt = expiresAt, User = userDto };
    }
}
