using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Swashbuckle.AspNetCore.Annotations;
using UsedMedicalDevicesMarketplace.Data;
using UsedMedicalDevicesMarketplace.DTOs;

namespace UsedMedicalDevicesMarketplace.Controllers;

/// <summary>Public lookups: governorates and cities (profile fields and search filters).</summary>
[ApiController]
[Route("api")]
public class LookupController : ControllerBase
{
    private readonly AppDbContext _db;

    public LookupController(AppDbContext db) => _db = db;

    /// <summary>Lists all governorates (anonymous).</summary>
    [HttpGet("governorates")]
    [SwaggerOperation(Summary = "List all governorates")]
    [ProducesResponseType(typeof(ApiResponse<List<GovernorateDto>>), StatusCodes.Status200OK)]
    public async Task<ActionResult<ApiResponse<List<GovernorateDto>>>> GetGovernorates()
    {
        var items = await _db.Governorates.OrderBy(g => g.Name)
            .Select(g => new GovernorateDto { Id = g.Id, Name = g.Name })
            .ToListAsync();
        return Ok(ApiResponse<List<GovernorateDto>>.Ok(items));
    }

    /// <summary>Lists the cities of one governorate (anonymous).</summary>
    [HttpGet("governorates/{id:int}/cities")]
    [SwaggerOperation(Summary = "List the cities of a governorate")]
    [ProducesResponseType(typeof(ApiResponse<List<CityDto>>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ApiResponse<List<CityDto>>>> GetCitiesByGovernorate(int id)
    {
        if (!await _db.Governorates.AnyAsync(g => g.Id == id))
            throw new KeyNotFoundException("Governorate not found.");

        var items = await _db.Cities.Where(c => c.GovernorateId == id).OrderBy(c => c.Name)
            .Select(c => new CityDto { Id = c.Id, GovernorateId = c.GovernorateId, Name = c.Name })
            .ToListAsync();
        return Ok(ApiResponse<List<CityDto>>.Ok(items));
    }

    /// <summary>Returns one city (anonymous).</summary>
    [HttpGet("cities/{id:int}")]
    [SwaggerOperation(Summary = "Get a city by id")]
    [ProducesResponseType(typeof(ApiResponse<CityDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ApiResponse<CityDto>>> GetCity(int id)
    {
        var city = await _db.Cities.FindAsync(id);
        if (city is null) throw new KeyNotFoundException("City not found.");
        return Ok(ApiResponse<CityDto>.Ok(new CityDto
        {
            Id = city.Id, GovernorateId = city.GovernorateId, Name = city.Name
        }));
    }
}
