using Microsoft.EntityFrameworkCore;
using UsedMedicalDevicesMarketplace.Data;
using UsedMedicalDevicesMarketplace.Models;

namespace UsedMedicalDevicesMarketplace.Services;

public interface IMockPaymentService
{
    Task<Payment> ChargeAsync(Order order, string cardHolder);
    Task<Refund> RefundAsync(Payment payment, decimal amount, string reason, int? disputeId);
}

/// <summary>
/// SIMULATED payment gateway ("MockGateway", BRD §19). No card data is ever
/// stored: the cardHolder parameter is used only for the transaction label and
/// is never persisted. Charge moves Payment Initiated -&gt; Paid -&gt; Held and
/// Order Paid -&gt; Reserved in a single SaveChanges, together with the
/// device reservation, delivery creation, notifications and audit entry.
/// </summary>
public class MockPaymentService : IMockPaymentService
{
    private readonly AppDbContext _db;

    // Note: notifications/audit for payments are written directly to the same
    // DbContext inside ChargeAsync/RefundAsync so everything lands in one SaveChanges.
    public MockPaymentService(AppDbContext db) => _db = db;

    public async Task<Payment> ChargeAsync(Order order, string cardHolder)
    {
        var dbOrder = await _db.Orders
            .Include(o => o.Device)
            .FirstAsync(o => o.Id == order.Id);
        var device = dbOrder.Device
            ?? throw new InvalidOperationException("Order has no device.");

        if (device.Status != Statuses.Device.Available)
            throw new InvalidOperationException("Device is not available for purchase.");

        var payment = new Payment
        {
            OrderId = dbOrder.Id,
            Provider = "MockGateway",
            ProviderTransactionId = "MOCK-" + Guid.NewGuid().ToString("N")[..8].ToUpperInvariant(),
            Amount = dbOrder.TotalAmount,
            // Simulated gateway flow: Initiated -> Paid -> Held (funds held until acceptance).
            Status = Statuses.Payment.Held,
            PaidAt = DateTime.UtcNow,
            CreatedAt = DateTime.UtcNow
        };
        _db.Payments.Add(payment);

        dbOrder.OrderStatus = Statuses.Order.Reserved;
        device.Status = Statuses.Device.Reserved;
        device.UpdatedAt = DateTime.UtcNow;

        _db.Deliveries.Add(new Delivery
        {
            OrderId = dbOrder.Id,
            Status = Statuses.Delivery.Created,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        });

        _db.Notifications.AddRange(
            new Notification
            {
                UserId = dbOrder.BuyerId, Type = "PaymentHeld",
                Title = "Payment received — funds held",
                Body = $"Your payment of {dbOrder.TotalAmount:0.00} EGP for '{device.Name}' was received via MockGateway (card holder: {cardHolder}) and is held until you accept the delivery.",
                Channel = "InApp", CreatedAt = DateTime.UtcNow
            },
            new Notification
            {
                UserId = dbOrder.SellerId, Type = "OrderPaid",
                Title = "Your device was purchased",
                Body = $"Order #{dbOrder.Id} for '{device.Name}' was paid ({dbOrder.TotalAmount:0.00} EGP). The device is now reserved.",
                Channel = "InApp", CreatedAt = DateTime.UtcNow
            });

        _db.AuditLogs.Add(new AuditLog
        {
            ActorUserId = dbOrder.BuyerId, Action = "Charge", EntityType = "Order",
            EntityId = dbOrder.Id, PreviousStatus = Statuses.Order.Created,
            NewStatus = Statuses.Order.Reserved,
            AdditionalInfo = $"MockGateway charge {payment.ProviderTransactionId} for {payment.Amount:0.00} EGP.",
            CreatedAt = DateTime.UtcNow
        });

        await _db.SaveChangesAsync();
        return payment;
    }

    public async Task<Refund> RefundAsync(Payment payment, decimal amount, string reason, int? disputeId)
    {
        var dbPayment = await _db.Payments
            .Include(p => p.Order)
            .ThenInclude(o => o!.Device)
            .FirstAsync(p => p.Id == payment.Id);
        var dbOrder = dbPayment.Order
            ?? throw new InvalidOperationException("Payment has no order.");
        var device = dbOrder.Device;

        var refund = new Refund
        {
            PaymentId = dbPayment.Id,
            DisputeId = disputeId,
            Amount = amount,
            Reason = reason,
            // Simulated gateway flow: Initiated -> Refunded.
            Status = Statuses.Refund.Refunded,
            ProviderRefundId = "MOCK-RFD-" + Guid.NewGuid().ToString("N")[..8].ToUpperInvariant(),
            RefundedAt = DateTime.UtcNow,
            CreatedAt = DateTime.UtcNow
        };
        _db.Refunds.Add(refund);

        var previousPaymentStatus = dbPayment.Status;
        dbPayment.Status = amount < dbPayment.Amount
            ? Statuses.Payment.PartiallyRefunded
            : Statuses.Payment.Refunded;

        // A Settled payment means the seller's settlement was already released
        // when the buyer accepted the delivery. Refunding it reverses that
        // settlement so the books stay consistent: a full refund reverses the
        // settlement entirely; a partial refund claws back only the refunded
        // part of the seller's proceeds (the refund is funded from the
        // settlement first, up to its amount).
        string? settlementNote = null;
        if (previousPaymentStatus == Statuses.Payment.Settled)
        {
            var settlements = await _db.Settlements
                .Where(s => s.OrderId == dbOrder.Id && s.Status == Statuses.Settlement.Settled)
                .ToListAsync();
            foreach (var settlement in settlements)
            {
                if (amount >= dbPayment.Amount)
                {
                    settlement.Status = Statuses.Settlement.Reversed;
                }
                else
                {
                    settlement.Amount = Math.Max(0, settlement.Amount - amount);
                    if (settlement.Amount == 0)
                        settlement.Status = Statuses.Settlement.Reversed;
                }
            }
            settlementNote = settlements.Count > 0
                ? $" Settlement #{string.Join(", ", settlements.Select(s => s.Id))} reversed by {amount:0.00} EGP (was Settled)."
                : " No settled settlement row found to reverse.";
        }

        dbOrder.OrderStatus = Statuses.Order.Refunded;

        if (device is not null)
        {
            device.Status = Statuses.Device.Available;
            device.UpdatedAt = DateTime.UtcNow;
        }

        _db.Notifications.AddRange(
            new Notification
            {
                UserId = dbOrder.BuyerId, Type = "RefundIssued",
                Title = "Refund issued",
                Body = $"A refund of {amount:0.00} EGP was issued for order #{dbOrder.Id} ({reason}).",
                Channel = "InApp", CreatedAt = DateTime.UtcNow
            },
            new Notification
            {
                UserId = dbOrder.SellerId, Type = "RefundIssued",
                Title = "Refund issued on your order",
                Body = $"A refund of {amount:0.00} EGP was issued for order #{dbOrder.Id} ({reason}).",
                Channel = "InApp", CreatedAt = DateTime.UtcNow
            });

        _db.AuditLogs.Add(new AuditLog
        {
            ActorUserId = dbOrder.BuyerId, Action = "Refund", EntityType = "Payment",
            EntityId = dbPayment.Id, PreviousStatus = previousPaymentStatus,
            NewStatus = dbPayment.Status,
            AdditionalInfo = $"Refund {refund.ProviderRefundId} of {amount:0.00} EGP. Reason: {reason}{settlementNote ?? string.Empty}",
            CreatedAt = DateTime.UtcNow
        });

        await _db.SaveChangesAsync();
        return refund;
    }
}
