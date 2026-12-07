using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Swashbuckle.AspNetCore.Annotations;
using UsedMedicalDevicesMarketplace.Data;
using UsedMedicalDevicesMarketplace.DTOs;
using UsedMedicalDevicesMarketplace.Models;
using UsedMedicalDevicesMarketplace.Services;

namespace UsedMedicalDevicesMarketplace.Controllers;

/// <summary>Reviews (BR-09): only after a completed order or a fulfilled
/// donation, only by a transaction participant, one review per transaction
/// per reviewer (a second review is a 409 Conflict).</summary>
[ApiController]
[Route("api/[controller]")]
[Authorize]
public class ReviewsController : ControllerBase
{
    private readonly AppDbContext _db;

    public ReviewsController(AppDbContext db) => _db = db;

    /// <summary>Creates a review of the other participant of a completed order
    /// or a fulfilled donation request.</summary>
    [HttpPost]
    [SwaggerOperation(Summary = "Review the other participant of a completed transaction")]
    [ProducesResponseType(typeof(ApiResponse<ReviewDto>), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<ApiResponse<ReviewDto>>> Create(CreateReviewRequest request)
    {
        var userId = User.GetUserId();
        if (request.OrderId.HasValue == request.DonationRequestId.HasValue)
            return BadRequest(ApiResponse<ReviewDto>.Fail(
                "Choose exactly one of orderId or donationRequestId to review."));

        int reviewedUserId;
        if (request.OrderId.HasValue)
        {
            var order = await _db.Orders
                .Include(o => o.Buyer).Include(o => o.Seller)
                .FirstOrDefaultAsync(o => o.Id == request.OrderId.Value);
            if (order is null) throw new KeyNotFoundException("Order not found.");
            if (order.OrderStatus != Statuses.Order.Completed)
                throw new InvalidOperationException("Reviews are only allowed after the order is completed.");
            if (order.BuyerId != userId && order.SellerId != userId)
                return StatusCode(StatusCodes.Status403Forbidden,
                    ApiResponse<ReviewDto>.Fail("Only the buyer or seller of this order can review it."));
            if (await _db.Reviews.AnyAsync(r => r.OrderId == request.OrderId.Value && r.ReviewerUserId == userId))
                throw new InvalidOperationException("You have already reviewed this transaction.");

            reviewedUserId = order.BuyerId == userId ? order.SellerId : order.BuyerId;
        }
        else
        {
            var donationRequestId = request.DonationRequestId!.Value;
            var donationRequest = await _db.DonationRequests
                .Include(r => r.Beneficiary)
                .Include(r => r.Device).ThenInclude(d => d!.Owner)
                .FirstOrDefaultAsync(r => r.Id == donationRequestId);
            if (donationRequest is null) throw new KeyNotFoundException("Donation request not found.");
            if (donationRequest.Status != Statuses.DonationRequest.Fulfilled)
                throw new InvalidOperationException("Reviews are only allowed after the donation is fulfilled.");
            var donorId = donationRequest.Device?.OwnerId ?? 0;
            if (donationRequest.BeneficiaryId != userId && donorId != userId)
                return StatusCode(StatusCodes.Status403Forbidden,
                    ApiResponse<ReviewDto>.Fail("Only the beneficiary or donor of this donation can review it."));
            if (await _db.Reviews.AnyAsync(r =>
                r.DonationRequestId == donationRequestId && r.ReviewerUserId == userId))
                throw new InvalidOperationException("You have already reviewed this transaction.");

            reviewedUserId = donationRequest.BeneficiaryId == userId ? donorId : donationRequest.BeneficiaryId;
        }

        var review = new Review
        {
            ReviewerUserId = userId,
            ReviewedUserId = reviewedUserId,
            OrderId = request.OrderId,
            DonationRequestId = request.DonationRequestId,
            Rating = (byte)request.Rating,
            Comment = request.Comment,
            CreatedAt = DateTime.UtcNow
        };
        _db.Reviews.Add(review);
        await _db.SaveChangesAsync();

        var created = await LoadReviewAsync(review.Id);
        return StatusCode(StatusCodes.Status201Created,
            ApiResponse<ReviewDto>.Ok(Mapping.ToReviewDto(created!),
                "Thank you — your review was submitted."));
    }

    /// <summary>Lists the reviews received by a user.</summary>
    [HttpGet("user/{userId:int}")]
    [SwaggerOperation(Summary = "List reviews received by a user")]
    [ProducesResponseType(typeof(ApiResponse<PagedResult<ReviewDto>>), StatusCodes.Status200OK)]
    public async Task<ActionResult<ApiResponse<PagedResult<ReviewDto>>>> GetByUser(
        int userId, [FromQuery] int page = 1, [FromQuery] int pageSize = 20)
    {
        var query = ReviewsQuery().Where(r => r.ReviewedUserId == userId);
        var result = await Pagination.ToPagedResultAsync(query, page, pageSize, Mapping.ToReviewDto);
        return Ok(ApiResponse<PagedResult<ReviewDto>>.Ok(result));
    }

    /// <summary>Lists the reviews I received.</summary>
    [HttpGet("mine")]
    [SwaggerOperation(Summary = "List reviews I received")]
    [ProducesResponseType(typeof(ApiResponse<PagedResult<ReviewDto>>), StatusCodes.Status200OK)]
    public async Task<ActionResult<ApiResponse<PagedResult<ReviewDto>>>> GetMine(
        [FromQuery] int page = 1, [FromQuery] int pageSize = 20)
    {
        var query = ReviewsQuery().Where(r => r.ReviewedUserId == User.GetUserId());
        var result = await Pagination.ToPagedResultAsync(query, page, pageSize, Mapping.ToReviewDto);
        return Ok(ApiResponse<PagedResult<ReviewDto>>.Ok(result));
    }

    private IQueryable<Review> ReviewsQuery() => _db.Reviews
        .Include(r => r.ReviewerUser)
        .Include(r => r.ReviewedUser)
        .Include(r => r.Order).ThenInclude(o => o!.Device)
        .Include(r => r.DonationRequest).ThenInclude(r => r!.Device)
        .OrderByDescending(r => r.CreatedAt);

    private Task<Review?> LoadReviewAsync(int id) => _db.Reviews
        .Include(r => r.ReviewerUser)
        .Include(r => r.ReviewedUser)
        .FirstOrDefaultAsync(r => r.Id == id);
}
