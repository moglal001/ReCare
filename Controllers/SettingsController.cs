using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Swashbuckle.AspNetCore.Annotations;
using UsedMedicalDevicesMarketplace.Data;
using UsedMedicalDevicesMarketplace.DTOs;

namespace UsedMedicalDevicesMarketplace.Controllers;

/// <summary>Public system settings (PlatformCommissionPercent, SiteName,
/// shipping defaults). Full management stays in AdminController.</summary>
[ApiController]
[Route("api/[controller]")]
public class SettingsController : ControllerBase
{
    private readonly AppDbContext _db;

    public SettingsController(AppDbContext db) => _db = db;

    /// <summary>Lists the public system settings (anonymous).</summary>
    [HttpGet]
    [SwaggerOperation(Summary = "List public system settings")]
    [ProducesResponseType(typeof(ApiResponse<List<SystemSettingDto>>), StatusCodes.Status200OK)]
    public async Task<ActionResult<ApiResponse<List<SystemSettingDto>>>> GetAll()
    {
        var items = await _db.SystemSettings.OrderBy(s => s.Key)
            .Select(s => new SystemSettingDto { Key = s.Key, Value = s.Value, UpdatedAt = s.UpdatedAt })
            .ToListAsync();
        return Ok(ApiResponse<List<SystemSettingDto>>.Ok(items));
    }
}
