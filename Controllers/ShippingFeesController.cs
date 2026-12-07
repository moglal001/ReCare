using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Swashbuckle.AspNetCore.Annotations;
using UsedMedicalDevicesMarketplace.Data;
using UsedMedicalDevicesMarketplace.DTOs;
using UsedMedicalDevicesMarketplace.Models;
using UsedMedicalDevicesMarketplace.Services;

namespace UsedMedicalDevicesMarketplace.Controllers;

/// <summary>Shipping fees between governorates (BR-02: Total = device price +
/// shipping fee) and the public shipping quote used at checkout.</summary>
[ApiController]
[Route("api/[controller]")]
public class ShippingFeesController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly IShippingService _shipping;

    public ShippingFeesController(AppDbContext db, IShippingService shipping)
    {
        _db = db;
        _shipping = shipping;
    }

    /// <summary>Lists all configured shipping fees (paged).</summary>
    [HttpGet]
    [SwaggerOperation(Summary = "List shipping fees")]
    [ProducesResponseType(typeof(ApiResponse<PagedResult<ShippingFeeDto>>), StatusCodes.Status200OK)]
    public async Task<ActionResult<ApiResponse<PagedResult<ShippingFeeDto>>>> GetAll(
        [FromQuery] int page = 1, [FromQuery] int pageSize = 20)
    {
        var query = _db.ShippingFees
            .Include(s => s.FromGovernorate).Include(s => s.ToGovernorate)
            .OrderBy(s => s.FromGovernorateId).ThenBy(s => s.ToGovernorateId);
        var result = await Pagination.ToPagedResultAsync(query, page, pageSize, Mapping.ToShippingFeeDto);
        return Ok(ApiResponse<PagedResult<ShippingFeeDto>>.Ok(result));
    }

    /// <summary>Quotes the shipping fee for a from/to governorate pair.
/// Falls back to the system_settings defaults (same governorate 50 EGP,
/// other governorate 150 EGP) when no explicit fee is configured.</summary>
    [HttpGet("quote")]
    [SwaggerOperation(Summary = "Quote a shipping fee for a governorate pair")]
    [ProducesResponseType(typeof(ApiResponse<QuoteResponse>), StatusCodes.Status200OK)]
    public async Task<ActionResult<ApiResponse<QuoteResponse>>> Quote(
        [FromQuery] int fromGovernorateId, [FromQuery] int toGovernorateId)
    {
        var fee = await _shipping.GetFeeAsync(fromGovernorateId, toGovernorateId);
        return Ok(ApiResponse<QuoteResponse>.Ok(new QuoteResponse
        {
            FromGovernorateId = fromGovernorateId,
            ToGovernorateId = toGovernorateId,
            Fee = fee
        }));
    }

    /// <summary>Creates a shipping fee (Admin).</summary>
    [Authorize(Roles = "Admin")]
    [HttpPost]
    [SwaggerOperation(Summary = "Create a shipping fee (Admin)")]
    [ProducesResponseType(typeof(ApiResponse<ShippingFeeDto>), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<ApiResponse<ShippingFeeDto>>> Create(CreateShippingFeeRequest request)
    {
        if (await _db.ShippingFees.AnyAsync(s =>
            s.FromGovernorateId == request.FromGovernorateId
            && s.ToGovernorateId == request.ToGovernorateId))
            throw new InvalidOperationException("A shipping fee already exists for this governorate pair.");

        var fee = new ShippingFee
        {
            FromGovernorateId = request.FromGovernorateId,
            ToGovernorateId = request.ToGovernorateId,
            Fee = request.Fee
        };
        _db.ShippingFees.Add(fee);
        await _db.SaveChangesAsync();
        await _db.Entry(fee).Reference(s => s.FromGovernorate).LoadAsync();
        await _db.Entry(fee).Reference(s => s.ToGovernorate).LoadAsync();
        return StatusCode(StatusCodes.Status201Created,
            ApiResponse<ShippingFeeDto>.Ok(Mapping.ToShippingFeeDto(fee), "Shipping fee created."));
    }

    /// <summary>Updates a shipping fee (Admin).</summary>
    [Authorize(Roles = "Admin")]
    [HttpPut("{id:int}")]
    [SwaggerOperation(Summary = "Update a shipping fee (Admin)")]
    [ProducesResponseType(typeof(ApiResponse<ShippingFeeDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ApiResponse<ShippingFeeDto>>> Update(int id, CreateShippingFeeRequest request)
    {
        var fee = await _db.ShippingFees
            .Include(s => s.FromGovernorate).Include(s => s.ToGovernorate)
            .FirstOrDefaultAsync(s => s.Id == id);
        if (fee is null) throw new KeyNotFoundException("Shipping fee not found.");

        fee.FromGovernorateId = request.FromGovernorateId;
        fee.ToGovernorateId = request.ToGovernorateId;
        fee.Fee = request.Fee;
        await _db.SaveChangesAsync();
        return Ok(ApiResponse<ShippingFeeDto>.Ok(Mapping.ToShippingFeeDto(fee), "Shipping fee updated."));
    }

    /// <summary>Deletes a shipping fee (Admin).</summary>
    [Authorize(Roles = "Admin")]
    [HttpDelete("{id:int}")]
    [SwaggerOperation(Summary = "Delete a shipping fee (Admin)")]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ApiResponse<object>>> Delete(int id)
    {
        var fee = await _db.ShippingFees.FindAsync(id);
        if (fee is null) throw new KeyNotFoundException("Shipping fee not found.");
        _db.ShippingFees.Remove(fee);
        await _db.SaveChangesAsync();
        return Ok(ApiResponse<object>.Ok(null, "Shipping fee deleted."));
    }
}
