using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace UsedMedicalDevicesMarketplace.Models;

// ERD tables: disputes, dispute_evidence, conversations, messages,
// notifications, reviews, audit_logs.

[Table("disputes")]
public class Dispute
{
    [Key]
    [Column("id")]
    public int Id { get; set; }

    [Column("order_id")]
    public int? OrderId { get; set; }
    public Order? Order { get; set; }

    // Simplified academic scope (BRD §32): Open -> Resolved only.
    // The outcome is free-text + an action, not separate tracked states.
    [Required, MaxLength(40)]
    [Column("dispute_type", TypeName = "nvarchar(40)")]
    public string DisputeType { get; set; } = string.Empty;

    [Column("opened_by_user_id")]
    public int OpenedByUserId { get; set; }
    public User? OpenedByUser { get; set; }

    [Required, MaxLength(2000)]
    [Column("description", TypeName = "nvarchar(2000)")]
    public string Description { get; set; } = string.Empty;

    [Required, MaxLength(20)]
    [Column("status", TypeName = "nvarchar(20)")]
    public string Status { get; set; } = Statuses.Dispute.Open;

    [MaxLength(2000)]
    [Column("resolution_note", TypeName = "nvarchar(2000)")]
    public string? ResolutionNote { get; set; }

    [MaxLength(500)]
    [Column("resolution_action", TypeName = "nvarchar(500)")]
    public string? ResolutionAction { get; set; }

    [Column("resolved_by_admin_id")]
    public int? ResolvedByAdminId { get; set; }
    public User? ResolvedByAdmin { get; set; }

    [Column("created_at", TypeName = "datetime2")]
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    [Column("resolved_at", TypeName = "datetime2")]
    public DateTime? ResolvedAt { get; set; }

    public ICollection<DisputeEvidence> Evidence { get; set; } = new List<DisputeEvidence>();
    public ICollection<Refund> Refunds { get; set; } = new List<Refund>();
}

[Table("dispute_evidence")]
public class DisputeEvidence
{
    [Key]
    [Column("id")]
    public int Id { get; set; }

    [Column("dispute_id")]
    public int DisputeId { get; set; }
    public Dispute? Dispute { get; set; }

    [Column("uploaded_by_id")]
    public int UploadedById { get; set; }
    public User? UploadedBy { get; set; }

    [Required, MaxLength(500)]
    [Column("file_url", TypeName = "nvarchar(500)")]
    public string FileUrl { get; set; } = string.Empty;

    [MaxLength(500)]
    [Column("note", TypeName = "nvarchar(500)")]
    public string? Note { get; set; }

    [Column("uploaded_at", TypeName = "datetime2")]
    public DateTime UploadedAt { get; set; } = DateTime.UtcNow;
}

[Table("conversations")]
public class Conversation
{
    [Key]
    [Column("id")]
    public int Id { get; set; }

    [Column("user1_id")]
    public int User1Id { get; set; }
    public User? User1 { get; set; }

    [Column("user2_id")]
    public int User2Id { get; set; }
    public User? User2 { get; set; }

    // Messaging is tied to a listing / order / donation where applicable (BRD §29).
    [Column("device_id")]
    public int? DeviceId { get; set; }
    public Device? Device { get; set; }

    [Column("order_id")]
    public int? OrderId { get; set; }
    public Order? Order { get; set; }

    [Column("donation_request_id")]
    public int? DonationRequestId { get; set; }
    public DonationRequest? DonationRequest { get; set; }

    [Column("created_at", TypeName = "datetime2")]
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public ICollection<Message> Messages { get; set; } = new List<Message>();
}

[Table("messages")]
public class Message
{
    [Key]
    [Column("id")]
    public long Id { get; set; }

    [Column("conversation_id")]
    public int ConversationId { get; set; }
    public Conversation? Conversation { get; set; }

    [Column("sender_id")]
    public int SenderId { get; set; }
    public User? Sender { get; set; }

    [Required, MaxLength(2000)]
    [Column("body", TypeName = "nvarchar(2000)")]
    public string Body { get; set; } = string.Empty;

    [Column("is_read")]
    public bool IsRead { get; set; }

    [Column("sent_at", TypeName = "datetime2")]
    public DateTime SentAt { get; set; } = DateTime.UtcNow;
}

[Table("notifications")]
public class Notification
{
    [Key]
    [Column("id")]
    public long Id { get; set; }

    [Column("user_id")]
    public int UserId { get; set; }
    public User? User { get; set; }

    [Required, MaxLength(50)]
    [Column("type", TypeName = "nvarchar(50)")]
    public string Type { get; set; } = string.Empty;

    [Required, MaxLength(200)]
    [Column("title", TypeName = "nvarchar(200)")]
    public string Title { get; set; } = string.Empty;

    [MaxLength(1000)]
    [Column("body", TypeName = "nvarchar(1000)")]
    public string? Body { get; set; }

    // InApp | Email | SMS — Email/SMS are SIMULATED in this academic build (BRD §30).
    [Required, MaxLength(10)]
    [Column("channel", TypeName = "nvarchar(10)")]
    public string Channel { get; set; } = "InApp";

    [Column("is_read")]
    public bool IsRead { get; set; }

    [Column("created_at", TypeName = "datetime2")]
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

[Table("reviews")]
public class Review
{
    [Key]
    [Column("id")]
    public int Id { get; set; }

    [Column("reviewer_user_id")]
    public int ReviewerUserId { get; set; }
    public User? ReviewerUser { get; set; }

    [Column("reviewed_user_id")]
    public int ReviewedUserId { get; set; }
    public User? ReviewedUser { get; set; }

    // A review belongs to a completed order OR a fulfilled donation request.
    [Column("order_id")]
    public int? OrderId { get; set; }
    public Order? Order { get; set; }

    [Column("donation_request_id")]
    public int? DonationRequestId { get; set; }
    public DonationRequest? DonationRequest { get; set; }

    // BR-09: reviews only after a completed transaction.
    [Range(1, 5)]
    [Column("rating")]
    public byte Rating { get; set; }

    [MaxLength(1000)]
    [Column("comment", TypeName = "nvarchar(1000)")]
    public string? Comment { get; set; }

    [Column("created_at", TypeName = "datetime2")]
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

[Table("audit_logs")]
public class AuditLog
{
    [Key]
    [Column("id")]
    public long Id { get; set; }

    [Column("actor_user_id")]
    public int ActorUserId { get; set; }
    public User? ActorUser { get; set; }

    [Required, MaxLength(100)]
    [Column("action", TypeName = "nvarchar(100)")]
    public string Action { get; set; } = string.Empty;

    [Required, MaxLength(50)]
    [Column("entity_type", TypeName = "nvarchar(50)")]
    public string EntityType { get; set; } = string.Empty;

    [Column("entity_id")]
    public int EntityId { get; set; }

    [MaxLength(50)]
    [Column("previous_status", TypeName = "nvarchar(50)")]
    public string? PreviousStatus { get; set; }

    [MaxLength(50)]
    [Column("new_status", TypeName = "nvarchar(50)")]
    public string? NewStatus { get; set; }

    [MaxLength(1000)]
    [Column("additional_info", TypeName = "nvarchar(1000)")]
    public string? AdditionalInfo { get; set; }

    [Column("created_at", TypeName = "datetime2")]
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
