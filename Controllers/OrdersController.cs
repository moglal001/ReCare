using System.Globalization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Swashbuckle.AspNetCore.Annotations;
using UsedMedicalDevicesMarketplace.Data;
using UsedMedicalDevicesMarketplace.DTOs;
using UsedMedicalDevicesMarketplace.Models;
using UsedMedicalDevicesMarketplace.Services;

namespace UsedMedicalDevicesMarketplace.Controllers;

/// <summary>Sale orders (BRD §48.2): Order → Payment (Pending → Initiated →
/// Paid → Held/Reserved → Settled) → Reserved → Shipment → Delivery →
/// Inspection → Accepted → Completed → Settlement. Total = device price +
/// shipping fee (BR-02); commission comes from system_settings (initially 0%).
/// Cancellation is only possible before handover to the shipper.</summary>
[ApiController]
[Route("api/[controller]")]
[Authorize]
public class OrdersController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly IShippingService _shipping;
    private readonly IMockPaymentService _payments;
    private readonly INotificationService _notifications;
    private readonly IAuditService _audit;

    public OrdersController(AppDbContext db, IShippingService shipping, IMockPaymentService payments,
        INotificationService notifications, IAuditService audit)
    {
        _db = db;
        _shipping = shipping;
        _payments = payments;
        _notifications = notifications;
        _audit = audit;
    }

    /// <summary>Creates an order for an Available Sale device.
/// Shipping is priced from the seller's governorate (owner profile) to the
/// delivery governorate. The order starts in Created with a Pending payment.</summary>
    [HttpPost]
    [SwaggerOperation(Summary = "Create an order for a Sale device")]
    [ProducesResponseType(typeof(ApiResponse<OrderDto>), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<ApiResponse<OrderDto>>> Create(CreateOrderRequest request)
    {
        var device = await _db.Devices
            .Include(d => d.Owner)
            .FirstOrDefaultAsync(d => d.Id == request.DeviceId);
        if (device is null) throw new KeyNotFoundException("Device not found.");
        if (device.Status != Statuses.Device.Available
            || device.ListingType != Statuses.ListingType.Sale)
            throw new InvalidOperationException("This device is not available for purchase.");

        var buyerId = User.GetUserId();
        if (device.OwnerId == buyerId)
            throw new InvalidOperationException("You cannot buy your own device.");

        var hasOpenOrder = await _db.Orders.AnyAsync(o => o.DeviceId == device.Id
            && o.OrderStatus != Statuses.Order.Cancelled
            && o.OrderStatus != Statuses.Order.Completed
            && o.OrderStatus != Statuses.Order.Settled
            && o.OrderStatus != Statuses.Order.Refunded
            && o.OrderStatus != Statuses.Order.Rejected);
        if (hasOpenOrder)
            throw new InvalidOperationException("This device already has an open order.");

        var fee = await _shipping.GetFeeAsync(device.Owner?.GovernorateId ?? 0, request.DeliveryGovernorateId);
        var commissionPercent = await GetCommissionPercentAsync();
        var commissionAmount = device.ListingPrice * commissionPercent / 100m;

        var order = new Order
        {
            BuyerId = buyerId,
            SellerId = device.OwnerId,
            DeviceId = device.Id,
            DevicePrice = device.ListingPrice,
            ShippingFee = fee,
            CommissionPercent = commissionPercent,
            CommissionAmount = commissionAmount,
            TotalAmount = _shipping.CalculateTotal(device.ListingPrice, fee),
            OrderStatus = Statuses.Order.Created,
            DeliveryAddress = request.DeliveryAddress,
            DeliveryGovernorateId = request.DeliveryGovernorateId,
            DeliveryCityId = request.DeliveryCityId,
            CreatedAt = DateTime.UtcNow
        };
        _db.Orders.Add(order);
        _db.Payments.Add(new Payment
        {
            Order = order,
            Provider = "MockGateway",
            Amount = order.TotalAmount,
            Status = Statuses.Payment.Pending,
            CreatedAt = DateTime.UtcNow
        });
        await _db.SaveChangesAsync();

        var created = await LoadOrderAsync(order.Id);
        return StatusCode(StatusCodes.Status201Created,
            ApiResponse<OrderDto>.Ok(Mapping.ToOrderDto(created!),
                "Order created. Complete the payment to reserve the device."));
    }

    /// <summary>Returns one order (buyer, seller, or Admin).</summary>
    [HttpGet("{id:int}")]
    [SwaggerOperation(Summary = "Get an order by id")]
    [ProducesResponseType(typeof(ApiResponse<OrderDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ApiResponse<OrderDto>>> GetById(int id)
    {
        var order = await LoadOrderAsync(id);
        if (order is null) throw new KeyNotFoundException("Order not found.");

        var userId = User.GetUserId();
        if (order.BuyerId != userId && order.SellerId != userId && !User.IsInRole(Statuses.Role.Admin))
            return Forbid();

        return Ok(ApiResponse<OrderDto>.Ok(Mapping.ToOrderDto(order)));
    }

    /// <summary>Lists my orders (as buyer or seller), newest first.</summary>
    [HttpGet]
    [SwaggerOperation(Summary = "List my orders")]
    [ProducesResponseType(typeof(ApiResponse<PagedResult<OrderDto>>), StatusCodes.Status200OK)]
    public async Task<ActionResult<ApiResponse<PagedResult<OrderDto>>>> GetMine(
        [FromQuery] int page = 1, [FromQuery] int pageSize = 20)
    {
        var userId = User.GetUserId();
        var query = _db.Orders
            .Include(o => o.Device).Include(o => o.Buyer).Include(o => o.Seller)
            .Include(o => o.Payments).Include(o => o.Deliveries)
            .Include(o => o.DeliveryGovernorate).Include(o => o.DeliveryCity)
            .Where(o => o.BuyerId == userId || o.SellerId == userId)
            .OrderByDescending(o => o.CreatedAt);
        var result = await Pagination.ToPagedResultAsync(query, page, pageSize, Mapping.ToOrderDto);
        return Ok(ApiResponse<PagedResult<OrderDto>>.Ok(result));
    }

    /// <summary>Pays for an order via the simulated MockGateway. Card data is
    /// never stored — only the card holder name labels the mock transaction.
/// On success the payment is Held, the order is Reserved and the device is reserved.</summary>
    [HttpPost("{id:int}/pay")]
    [SwaggerOperation(Summary = "Pay for an order (simulated MockGateway)")]
    [ProducesResponseType(typeof(ApiResponse<OrderDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<ApiResponse<OrderDto>>> Pay(int id, PayOrderRequest request)
    {
        var order = await _db.Orders
            .Include(o => o.Device)
            .FirstOrDefaultAsync(o => o.Id == id);
        if (order is null) throw new KeyNotFoundException("Order not found.");
        if (order.BuyerId != User.GetUserId()) return Forbid();
        if (order.OrderStatus != Statuses.Order.Created && order.OrderStatus != Statuses.Order.PaymentPending)
            throw new InvalidOperationException("This order can no longer be paid for.");

        // Card data is never stored — only the holder name labels the mock transaction.
        await _payments.ChargeAsync(order, request.CardHolder);

        var paid = await LoadOrderAsync(id);
        return Ok(ApiResponse<OrderDto>.Ok(Mapping.ToOrderDto(paid!),
            "Payment successful — the device is reserved for you."));
    }

    /// <summary>Cancels an order. Only the buyer, only while the order is
    /// Created / PaymentPending / Paid / Confirmed / Reserved and no delivery
    /// has moved beyond Created. A paid order is fully refunded and the device
    /// returns to Available. The final status is Cancelled.</summary>
    [HttpPost("{id:int}/cancel")]
    [SwaggerOperation(Summary = "Cancel an order (buyer, before handover to shipper)")]
    [ProducesResponseType(typeof(ApiResponse<OrderDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<ApiResponse<OrderDto>>> Cancel(int id)
    {
        var userId = User.GetUserId();
        var order = await _db.Orders
            .Include(o => o.Device)
            .Include(o => o.Payments)
            .Include(o => o.Deliveries)
            .FirstOrDefaultAsync(o => o.Id == id);
        if (order is null) throw new KeyNotFoundException("Order not found.");
        if (order.BuyerId != userId) return Forbid();

        var cancellable = new[]
        {
            Statuses.Order.Created, Statuses.Order.PaymentPending, Statuses.Order.Paid,
            Statuses.Order.Confirmed, Statuses.Order.Reserved
        };
        var deliveryBeyondCreated = order.Deliveries.Any(d => d.Status != Statuses.Delivery.Created);
        if (!cancellable.Contains(order.OrderStatus) || deliveryBeyondCreated)
            throw new InvalidOperationException("This order can no longer be cancelled.");

        var previousStatus = order.OrderStatus;
        var paidPayment = order.Payments
            .FirstOrDefault(p => p.Status == Statuses.Payment.Paid || p.Status == Statuses.Payment.Held);
        if (paidPayment is not null)
            await _payments.RefundAsync(paidPayment, paidPayment.Amount, "Order cancelled by buyer", null);

        // RefundAsync sets the order to Refunded; a cancellation ends as Cancelled.
        order.OrderStatus = Statuses.Order.Cancelled;
        order.CancelledAt = DateTime.UtcNow;
        if (order.Device is not null)
        {
            order.Device.Status = Statuses.Device.Available;
            order.Device.UpdatedAt = DateTime.UtcNow;
        }
        await _db.SaveChangesAsync();

        await _notifications.NotifyAsync(order.SellerId, "OrderCancelled",
            "Order cancelled", $"Order #{order.Id} was cancelled by the buyer.");
        await _audit.LogAsync(userId, "CancelOrder", "Order", order.Id,
            previousStatus, Statuses.Order.Cancelled, null);

        var cancelled = await LoadOrderAsync(id);
        return Ok(ApiResponse<OrderDto>.Ok(Mapping.ToOrderDto(cancelled!), "Order cancelled."));
    }

    /// <summary>Inspects a delivered order. The delivery must be DeliveryAttempt
    /// or Delivered. Accept completes the order (payment Settled, settlement of
    /// price − commission released to the seller, device Sold). Reject marks
    /// both the delivery and the order Rejected and notifies the seller and Admin.</summary>
    [HttpPost("{id:int}/inspect")]
    [SwaggerOperation(Summary = "Accept or reject a delivered order")]
    [ProducesResponseType(typeof(ApiResponse<OrderDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<ApiResponse<OrderDto>>> Inspect(int id, InspectOrderRequest request)
    {
        var userId = User.GetUserId();
        var order = await _db.Orders
            .Include(o => o.Device)
            .Include(o => o.Payments)
            .Include(o => o.Deliveries)
            .FirstOrDefaultAsync(o => o.Id == id);
        if (order is null) throw new KeyNotFoundException("Order not found.");
        if (order.BuyerId != userId) return Forbid();

        var delivery = order.Deliveries.OrderByDescending(d => d.CreatedAt).FirstOrDefault();
        if (delivery is null || (delivery.Status != Statuses.Delivery.DeliveryAttempt
            && delivery.Status != Statuses.Delivery.Delivered))
            throw new InvalidOperationException("The delivery must be out for delivery or delivered before inspection.");

        var previousStatus = order.OrderStatus;
        if (request.Decision == "Accept")
        {
            delivery.Status = Statuses.Delivery.Accepted;
            delivery.InspectionResult = "Accepted";
            delivery.UpdatedAt = DateTime.UtcNow;

            order.OrderStatus = Statuses.Order.Completed;
            order.CompletedAt = DateTime.UtcNow;

            var payment = order.Payments
                .FirstOrDefault(p => p.Status == Statuses.Payment.Held || p.Status == Statuses.Payment.Paid);
            if (payment is not null) payment.Status = Statuses.Payment.Settled;

            _db.Settlements.Add(new Settlement
            {
                OrderId = order.Id,
                SellerId = order.SellerId,
                Amount = order.DevicePrice - order.CommissionAmount,
                Status = Statuses.Settlement.Settled,
                SettledAt = DateTime.UtcNow
            });

            if (order.Device is not null)
            {
                order.Device.Status = Statuses.Device.Sold;
                order.Device.UpdatedAt = DateTime.UtcNow;
            }

            await _db.SaveChangesAsync();
            await _notifications.NotifyAsync(order.SellerId, "OrderCompleted",
                "Buyer accepted the delivery",
                $"Order #{order.Id} is completed. Settlement of {order.DevicePrice - order.CommissionAmount:0.00} EGP was released to you.");
            await _audit.LogAsync(userId, "AcceptDelivery", "Order", order.Id,
                previousStatus, Statuses.Order.Completed, "Buyer accepted the device after inspection.");
        }
        else // Reject
        {
            delivery.Status = Statuses.Delivery.Rejected;
            delivery.InspectionResult = "Rejected";
            delivery.RejectionReason = request.Reason;
            delivery.UpdatedAt = DateTime.UtcNow;

            order.OrderStatus = Statuses.Order.Rejected;

            await _db.SaveChangesAsync();
            await _notifications.NotifyAsync(order.SellerId, "DeliveryRejected",
                "Buyer rejected the delivery",
                $"Order #{order.Id} was rejected by the buyer. Reason: {request.Reason}");
            await _notifications.NotifyRoleAsync(Statuses.Role.Admin, "DeliveryRejected",
                "Delivery rejected by buyer",
                $"Order #{order.Id} was rejected by the buyer. Reason: {request.Reason}");
            await _audit.LogAsync(userId, "RejectDelivery", "Order", order.Id,
                previousStatus, Statuses.Order.Rejected, request.Reason);
        }

        var inspected = await LoadOrderAsync(id);
        return Ok(ApiResponse<OrderDto>.Ok(Mapping.ToOrderDto(inspected!),
            request.Decision == "Accept"
                ? "Delivery accepted — order completed."
                : "Delivery rejected. The seller and admin have been notified."));
    }

    private Task<Order?> LoadOrderAsync(int id) => _db.Orders
        .Include(o => o.Device).Include(o => o.Buyer).Include(o => o.Seller)
        .Include(o => o.Payments).Include(o => o.Deliveries)
        .Include(o => o.DeliveryGovernorate).Include(o => o.DeliveryCity)
        .FirstOrDefaultAsync(o => o.Id == id);

    private async Task<decimal> GetCommissionPercentAsync()
    {
        var value = await _db.SystemSettings
            .Where(s => s.Key == "PlatformCommissionPercent")
            .Select(s => s.Value)
            .FirstOrDefaultAsync();
        return value is not null
            && decimal.TryParse(value, NumberStyles.Number, CultureInfo.InvariantCulture, out var parsed)
            ? parsed : 0m;
    }
}
