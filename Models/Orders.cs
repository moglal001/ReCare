using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace UsedMedicalDevicesMarketplace.Models;

// ERD tables: orders, payments, refunds, settlements, deliveries, delivery_evidence.
// BR-02: Total = device price + shipping fee. BR-05: commission 0% initially, configurable.

[Table("orders")]
public class Order
{
    [Key]
    [Column("id")]
    public int Id { get; set; }

    [Column("buyer_id")]
    public int BuyerId { get; set; }
    public User? Buyer { get; set; }

    [Column("seller_id")]
    public int SellerId { get; set; }
    public User? Seller { get; set; }

    [Column("device_id")]
    public int DeviceId { get; set; }
    public Device? Device { get; set; }

    [Column("device_price", TypeName = "decimal(12,2)")]
    public decimal DevicePrice { get; set; }

    [Column("shipping_fee", TypeName = "decimal(10,2)")]
    public decimal ShippingFee { get; set; }

    [Column("commission_percent", TypeName = "decimal(5,2)")]
    public decimal CommissionPercent { get; set; }

    [Column("commission_amount", TypeName = "decimal(12,2)")]
    public decimal CommissionAmount { get; set; }

    [Column("total_amount", TypeName = "decimal(12,2)")]
    public decimal TotalAmount { get; set; }

    // Created | PaymentPending | Paid | Confirmed | Reserved | Shipped |
    // DeliveryAttempt | Accepted | Completed | Settled | Rejected | Disputed | Refunded | Cancelled (§48.2)
    [Required, MaxLength(20)]
    [Column("order_status", TypeName = "nvarchar(20)")]
    public string OrderStatus { get; set; } = Statuses.Order.Created;

    [Required, MaxLength(500)]
    [Column("delivery_address", TypeName = "nvarchar(500)")]
    public string DeliveryAddress { get; set; } = string.Empty;

    [Column("delivery_governorate_id")]
    public int DeliveryGovernorateId { get; set; }
    public Governorate? DeliveryGovernorate { get; set; }

    [Column("delivery_city_id")]
    public int DeliveryCityId { get; set; }
    public City? DeliveryCity { get; set; }

    [Column("created_at", TypeName = "datetime2")]
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    [Column("cancelled_at", TypeName = "datetime2")]
    public DateTime? CancelledAt { get; set; }

    [Column("completed_at", TypeName = "datetime2")]
    public DateTime? CompletedAt { get; set; }

    public ICollection<Payment> Payments { get; set; } = new List<Payment>();
    public ICollection<Delivery> Deliveries { get; set; } = new List<Delivery>();
    public ICollection<Dispute> Disputes { get; set; } = new List<Dispute>();
}

[Table("payments")]
public class Payment
{
    [Key]
    [Column("id")]
    public int Id { get; set; }

    [Column("order_id")]
    public int OrderId { get; set; }
    public Order? Order { get; set; }

    // Simulated gateway name, e.g. "MockGateway". No card data is ever stored (BRD §19).
    [Required, MaxLength(50)]
    [Column("provider", TypeName = "nvarchar(50)")]
    public string Provider { get; set; } = "MockGateway";

    [MaxLength(100)]
    [Column("provider_transaction_id", TypeName = "nvarchar(100)")]
    public string? ProviderTransactionId { get; set; }

    [Column("amount", TypeName = "decimal(12,2)")]
    public decimal Amount { get; set; }

    // Pending | Initiated | Paid | Held | Settled | Disputed | Refunded | PartiallyRefunded | Failed (§48.4)
    [Required, MaxLength(20)]
    [Column("status", TypeName = "nvarchar(20)")]
    public string Status { get; set; } = Statuses.Payment.Pending;

    [Column("created_at", TypeName = "datetime2")]
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    [Column("paid_at", TypeName = "datetime2")]
    public DateTime? PaidAt { get; set; }

    public ICollection<Refund> Refunds { get; set; } = new List<Refund>();
}

[Table("refunds")]
public class Refund
{
    [Key]
    [Column("id")]
    public int Id { get; set; }

    [Column("payment_id")]
    public int PaymentId { get; set; }
    public Payment? Payment { get; set; }

    [Column("dispute_id")]
    public int? DisputeId { get; set; }
    public Dispute? Dispute { get; set; }

    [Column("amount", TypeName = "decimal(12,2)")]
    public decimal Amount { get; set; }

    [Required, MaxLength(500)]
    [Column("reason", TypeName = "nvarchar(500)")]
    public string Reason { get; set; } = string.Empty;

    [Required, MaxLength(20)]
    [Column("status", TypeName = "nvarchar(20)")]
    public string Status { get; set; } = Statuses.Refund.Pending;

    [MaxLength(100)]
    [Column("provider_refund_id", TypeName = "nvarchar(100)")]
    public string? ProviderRefundId { get; set; }

    [Column("created_at", TypeName = "datetime2")]
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    [Column("refunded_at", TypeName = "datetime2")]
    public DateTime? RefundedAt { get; set; }
}

[Table("settlements")]
public class Settlement
{
    [Key]
    [Column("id")]
    public int Id { get; set; }

    [Column("order_id")]
    public int OrderId { get; set; }
    public Order? Order { get; set; }

    [Column("seller_id")]
    public int SellerId { get; set; }
    public User? Seller { get; set; }

    [Column("amount", TypeName = "decimal(12,2)")]
    public decimal Amount { get; set; }

    [Required, MaxLength(20)]
    [Column("status", TypeName = "nvarchar(20)")]
    public string Status { get; set; } = Statuses.Settlement.Pending;

    [Column("settled_at", TypeName = "datetime2")]
    public DateTime? SettledAt { get; set; }
}

[Table("deliveries")]
public class Delivery
{
    [Key]
    [Column("id")]
    public int Id { get; set; }

    // Exactly one of OrderId / DonationRequestId is set: a delivery serves a sale OR a donation.
    [Column("order_id")]
    public int? OrderId { get; set; }
    public Order? Order { get; set; }

    [Column("donation_request_id")]
    public int? DonationRequestId { get; set; }
    public DonationRequest? DonationRequest { get; set; }

    [MaxLength(100)]
    [Column("shipping_provider", TypeName = "nvarchar(100)")]
    public string? ShippingProvider { get; set; }

    [MaxLength(100)]
    [Column("tracking_number", TypeName = "nvarchar(100)")]
    public string? TrackingNumber { get; set; }

    // Created | Collected | InTransit | DeliveryAttempt | Delivered | Accepted | Rejected (§16).
    // Updated MANUALLY by Admin — there is no Delivery Agent role (BRD §4.2, §16).
    [Required, MaxLength(20)]
    [Column("status", TypeName = "nvarchar(20)")]
    public string Status { get; set; } = Statuses.Delivery.Created;

    [MaxLength(10)]
    [Column("inspection_result", TypeName = "nvarchar(10)")]
    public string? InspectionResult { get; set; }

    [MaxLength(1000)]
    [Column("rejection_reason", TypeName = "nvarchar(1000)")]
    public string? RejectionReason { get; set; }

    [Column("updated_by_admin_id")]
    public int? UpdatedByAdminId { get; set; }
    public User? UpdatedByAdmin { get; set; }

    [Column("created_at", TypeName = "datetime2")]
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    [Column("updated_at", TypeName = "datetime2")]
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    public ICollection<DeliveryEvidence> Evidence { get; set; } = new List<DeliveryEvidence>();
}

[Table("delivery_evidence")]
public class DeliveryEvidence
{
    [Key]
    [Column("id")]
    public int Id { get; set; }

    [Column("delivery_id")]
    public int DeliveryId { get; set; }
    public Delivery? Delivery { get; set; }

    [Required, MaxLength(500)]
    [Column("file_url", TypeName = "nvarchar(500)")]
    public string FileUrl { get; set; } = string.Empty;

    [MaxLength(500)]
    [Column("note", TypeName = "nvarchar(500)")]
    public string? Note { get; set; }

    [Column("uploaded_at", TypeName = "datetime2")]
    public DateTime UploadedAt { get; set; } = DateTime.UtcNow;
}
