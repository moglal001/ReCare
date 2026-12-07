using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Swashbuckle.AspNetCore.Annotations;
using UsedMedicalDevicesMarketplace.Data;
using UsedMedicalDevicesMarketplace.DTOs;
using UsedMedicalDevicesMarketplace.Models;
using UsedMedicalDevicesMarketplace.Services;

namespace UsedMedicalDevicesMarketplace.Controllers;

/// <summary>Deliveries (BRD §16): updated MANUALLY by Admin — there is no
/// delivery-agent role. A delivery serves a sale order OR a donation request.</summary>
[ApiController]
[Route("api/[controller]")]
[Authorize]
public class DeliveriesController : ControllerBase
{
    private readonly AppDbContext _db;

    public DeliveriesController(AppDbContext db) => _db = db;

    /// <summary>Lists all deliveries (Admin), optionally filtered by status.</summary>
    [Authorize(Roles = "Admin")]
    [HttpGet]
    [SwaggerOperation(Summary = "List all deliveries (Admin)")]
    [ProducesResponseType(typeof(ApiResponse<PagedResult<DeliveryDto>>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<ApiResponse<PagedResult<DeliveryDto>>>> GetAll(
        [FromQuery] string? status, [FromQuery] int page = 1, [FromQuery] int pageSize = 20)
    {
        var query = DeliveriesQuery();
        if (!string.IsNullOrWhiteSpace(status))
            query = query.Where(d => d.Status == status);
        query = query.OrderByDescending(d => d.CreatedAt);
        var result = await Pagination.ToPagedResultAsync(query, page, pageSize, Mapping.ToDeliveryDto);
        return Ok(ApiResponse<PagedResult<DeliveryDto>>.Ok(result));
    }

    /// <summary>Returns one delivery (buyer, seller, beneficiary, or Admin).</summary>
    [HttpGet("{id:int}")]
    [SwaggerOperation(Summary = "Get a delivery by id")]
    [ProducesResponseType(typeof(ApiResponse<DeliveryDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ApiResponse<DeliveryDto>>> GetById(int id)
    {
        var delivery = await DeliveriesQuery().FirstOrDefaultAsync(d => d.Id == id);
        if (delivery is null) throw new KeyNotFoundException("Delivery not found.");
        if (!IsParticipant(delivery)) return Forbid();
        return Ok(ApiResponse<DeliveryDto>.Ok(Mapping.ToDeliveryDto(delivery)));
    }

    /// <summary>Returns the delivery of one order (buyer, seller, or Admin).</summary>
    [HttpGet("order/{orderId:int}")]
    [SwaggerOperation(Summary = "Get the delivery of an order")]
    [ProducesResponseType(typeof(ApiResponse<DeliveryDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ApiResponse<DeliveryDto>>> GetByOrder(int orderId)
    {
        var delivery = await DeliveriesQuery()
            .OrderByDescending(d => d.CreatedAt)
            .FirstOrDefaultAsync(d => d.OrderId == orderId);
        if (delivery is null) throw new KeyNotFoundException("Delivery not found for this order.");
        if (!IsParticipant(delivery)) return Forbid();
        return Ok(ApiResponse<DeliveryDto>.Ok(Mapping.ToDeliveryDto(delivery)));
    }

    /// <summary>Returns the delivery of one donation request (beneficiary, donor, or Admin).</summary>
    [HttpGet("donation/{donationRequestId:int}")]
    [SwaggerOperation(Summary = "Get the delivery of a donation request")]
    [ProducesResponseType(typeof(ApiResponse<DeliveryDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ApiResponse<DeliveryDto>>> GetByDonation(int donationRequestId)
    {
        var delivery = await DeliveriesQuery()
            .OrderByDescending(d => d.CreatedAt)
            .FirstOrDefaultAsync(d => d.DonationRequestId == donationRequestId);
        if (delivery is null) throw new KeyNotFoundException("Delivery not found for this donation request.");
        if (!IsParticipant(delivery)) return Forbid();
        return Ok(ApiResponse<DeliveryDto>.Ok(Mapping.ToDeliveryDto(delivery)));
    }

    private IQueryable<Delivery> DeliveriesQuery() => _db.Deliveries
        .Include(d => d.Order).ThenInclude(o => o!.Device)
        .Include(d => d.Order).ThenInclude(o => o!.Buyer)
        .Include(d => d.Order).ThenInclude(o => o!.Seller)
        .Include(d => d.DonationRequest).ThenInclude(r => r!.Device)
        .Include(d => d.DonationRequest).ThenInclude(r => r!.Beneficiary)
        .Include(d => d.UpdatedByAdmin);

    private bool IsParticipant(Delivery delivery)
    {
        var userId = User.GetUserId();
        var isOrderParticipant = delivery.Order is not null
            && (delivery.Order.BuyerId == userId || delivery.Order.SellerId == userId);
        var isDonationParticipant = delivery.DonationRequest is not null
            && (delivery.DonationRequest.BeneficiaryId == userId
                || delivery.DonationRequest.Device?.OwnerId == userId);
        return isOrderParticipant || isDonationParticipant || User.IsInRole(Statuses.Role.Admin);
    }
}
