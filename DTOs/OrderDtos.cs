using System.ComponentModel.DataAnnotations;

namespace UsedMedicalDevicesMarketplace.DTOs;

public class CreateOrderRequest
{
    [Required, Range(1, int.MaxValue)]
    public int DeviceId { get; set; }

    [Required, MaxLength(500)]
    public string DeliveryAddress { get; set; } = string.Empty;

    [Required, Range(1, int.MaxValue)]
    public int DeliveryGovernorateId { get; set; }

    [Required, Range(1, int.MaxValue)]
    public int DeliveryCityId { get; set; }
}

public class OrderDto
{
    public int Id { get; set; }
    public int BuyerId { get; set; }
    public string? BuyerName { get; set; }
    public int SellerId { get; set; }
    public string? SellerName { get; set; }
    public int DeviceId { get; set; }
    public string? DeviceName { get; set; }
    public decimal DevicePrice { get; set; }
    public decimal ShippingFee { get; set; }
    public decimal CommissionPercent { get; set; }
    public decimal CommissionAmount { get; set; }

    /// <summary>Total = device price + shipping fee (BR-02).</summary>
    public decimal TotalAmount { get; set; }

    public string OrderStatus { get; set; } = string.Empty;
    public string DeliveryAddress { get; set; } = string.Empty;
    public int DeliveryGovernorateId { get; set; }
    public string? DeliveryGovernorateName { get; set; }
    public int DeliveryCityId { get; set; }
    public string? DeliveryCityName { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? CancelledAt { get; set; }
    public DateTime? CompletedAt { get; set; }
    public List<PaymentDto> Payments { get; set; } = new();
    public List<DeliveryDto> Deliveries { get; set; } = new();
}

public class PaymentDto
{
    public int Id { get; set; }
    public int OrderId { get; set; }
    public string Provider { get; set; } = string.Empty;
    public string? ProviderTransactionId { get; set; }
    public decimal Amount { get; set; }
    public string Status { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
    public DateTime? PaidAt { get; set; }
}

public class RefundDto
{
    public int Id { get; set; }
    public int PaymentId { get; set; }
    public int? DisputeId { get; set; }
    public decimal Amount { get; set; }
    public string Reason { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public string? ProviderRefundId { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? RefundedAt { get; set; }
}

public class DeliveryDto
{
    public int Id { get; set; }
    public int? OrderId { get; set; }
    public int? DonationRequestId { get; set; }
    public string? DeviceName { get; set; }
    public string? ShippingProvider { get; set; }
    public string? TrackingNumber { get; set; }
    public string Status { get; set; } = string.Empty;
    public string? InspectionResult { get; set; }
    public string? RejectionReason { get; set; }
    public int? UpdatedByAdminId { get; set; }
    public string? UpdatedByAdminName { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
}

/// <summary>Card data for the SIMULATED MockGateway payment. It is NEVER
/// persisted — only the card holder name labels the mock transaction.</summary>
public class PayOrderRequest
{
    [Required, MaxLength(100)]
    public string CardHolder { get; set; } = string.Empty;

    [Required, MaxLength(19)]
    public string CardNumber { get; set; } = string.Empty;

    [Required, MaxLength(7)]
    public string Expiry { get; set; } = string.Empty;

    [Required, MaxLength(4)]
    public string Cvv { get; set; } = string.Empty;
}

public class InspectOrderRequest
{
    [Required, RegularExpression("Accept|Reject",
        ErrorMessage = "Decision must be Accept or Reject.")]
    public string Decision { get; set; } = string.Empty;

    [MaxLength(1000)]
    public string? Reason { get; set; }
}
