using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace UsedMedicalDevicesMarketplace.Models;

// ERD tables: devices, device_media, identity_verifications.

[Table("devices")]
public class Device
{
    [Key]
    [Column("id")]
    public int Id { get; set; }

    [Column("owner_id")]
    public int OwnerId { get; set; }
    public User? Owner { get; set; }

    [Required, MaxLength(200)]
    [Column("name", TypeName = "nvarchar(200)")]
    public string Name { get; set; } = string.Empty;

    [Required, MaxLength(100)]
    [Column("brand", TypeName = "nvarchar(100)")]
    public string Brand { get; set; } = string.Empty;

    [Required, MaxLength(100)]
    [Column("model", TypeName = "nvarchar(100)")]
    public string Model { get; set; } = string.Empty;

    [Column("year_of_purchase")]
    public int YearOfPurchase { get; set; }

    [MaxLength(100)]
    [Column("usage_duration", TypeName = "nvarchar(100)")]
    public string? UsageDuration { get; set; }

    [Column("original_price", TypeName = "decimal(12,2)")]
    public decimal? OriginalPrice { get; set; }

    [Column("listing_price", TypeName = "decimal(12,2)")]
    public decimal ListingPrice { get; set; }

    [Column("description", TypeName = "nvarchar(max)")]
    public string? Description { get; set; }

    // Sale | Donation only (BRD §8). No rental.
    [Required, MaxLength(10)]
    [Column("listing_type", TypeName = "nvarchar(10)")]
    public string ListingType { get; set; } = Statuses.ListingType.Sale;

    // Draft | PendingCheck | Available | Reserved | Sold | Donated | Unavailable (BRD §10, §48.1)
    [Required, MaxLength(20)]
    [Column("status", TypeName = "nvarchar(20)")]
    public string Status { get; set; } = Statuses.Device.Draft;

    [MaxLength(50)]
    [Column("condition", TypeName = "nvarchar(50)")]
    public string? Condition { get; set; }

    [Column("has_verified_badge")]
    public bool HasVerifiedBadge { get; set; }

    [MaxLength(1000)]
    [Column("rejection_reason", TypeName = "nvarchar(1000)")]
    public string? RejectionReason { get; set; }

    [Column("created_at", TypeName = "datetime2")]
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    [Column("updated_at", TypeName = "datetime2")]
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    public ICollection<DeviceMedia> Media { get; set; } = new List<DeviceMedia>();
    public ICollection<Order> Orders { get; set; } = new List<Order>();
}

[Table("device_media")]
public class DeviceMedia
{
    [Key]
    [Column("id")]
    public int Id { get; set; }

    [Column("device_id")]
    public int DeviceId { get; set; }
    public Device? Device { get; set; }

    [Required, MaxLength(500)]
    [Column("file_url", TypeName = "nvarchar(500)")]
    public string FileUrl { get; set; } = string.Empty;

    [Required, MaxLength(20)]
    [Column("media_type", TypeName = "nvarchar(20)")]
    public string MediaType { get; set; } = "Photo";

    [Column("uploaded_at", TypeName = "datetime2")]
    public DateTime UploadedAt { get; set; } = DateTime.UtcNow;
}

[Table("identity_verifications")]
public class IdentityVerification
{
    [Key]
    [Column("id")]
    public int Id { get; set; }

    [Column("user_id")]
    public int UserId { get; set; }
    public User? User { get; set; }

    [Required, MaxLength(50)]
    [Column("document_type", TypeName = "nvarchar(50)")]
    public string DocumentType { get; set; } = string.Empty;

    [Required, MaxLength(500)]
    [Column("document_url", TypeName = "nvarchar(500)")]
    public string DocumentUrl { get; set; } = string.Empty;

    [Required, MaxLength(20)]
    [Column("status", TypeName = "nvarchar(20)")]
    public string Status { get; set; } = Statuses.Verification.Pending;

    [Column("reviewed_by_admin_id")]
    public int? ReviewedByAdminId { get; set; }
    public User? ReviewedByAdmin { get; set; }

    [MaxLength(1000)]
    [Column("review_notes", TypeName = "nvarchar(1000)")]
    public string? ReviewNotes { get; set; }

    [Column("submitted_at", TypeName = "datetime2")]
    public DateTime SubmittedAt { get; set; } = DateTime.UtcNow;

    [Column("reviewed_at", TypeName = "datetime2")]
    public DateTime? ReviewedAt { get; set; }
}
