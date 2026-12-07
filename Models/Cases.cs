using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace UsedMedicalDevicesMarketplace.Models;

// ERD tables: cases, case_notes, donation_requests, donation_documents.
// The Reviewer role is the merged Doctor + Technical Engineer (BRD §4.3):
// a Case has case_type Medical (beneficiary eligibility) or Technical (device condition).

[Table("cases")]
public class Case
{
    [Key]
    [Column("id")]
    public int Id { get; set; }

    // Medical | Technical
    [Required, MaxLength(10)]
    [Column("case_type", TypeName = "nvarchar(10)")]
    public string CaseType { get; set; } = Statuses.CaseType.Technical;

    [Column("donation_request_id")]
    public int? DonationRequestId { get; set; }
    public DonationRequest? DonationRequest { get; set; }

    [Column("device_id")]
    public int? DeviceId { get; set; }
    public Device? Device { get; set; }

    [Column("submitted_by_user_id")]
    public int SubmittedByUserId { get; set; }
    public User? SubmittedByUser { get; set; }

    [Column("reviewer_id")]
    public int? ReviewerId { get; set; }
    public User? Reviewer { get; set; }

    // Pending | UnderReview | AdditionalInfoRequired | Verified | Rejected
    [Required, MaxLength(30)]
    [Column("status", TypeName = "nvarchar(30)")]
    public string Status { get; set; } = Statuses.Case.Pending;

    [Column("created_at", TypeName = "datetime2")]
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    [Column("closed_at", TypeName = "datetime2")]
    public DateTime? ClosedAt { get; set; }

    public ICollection<CaseNote> Notes { get; set; } = new List<CaseNote>();
}

[Table("case_notes")]
public class CaseNote
{
    [Key]
    [Column("id")]
    public int Id { get; set; }

    [Column("case_id")]
    public int CaseId { get; set; }
    public Case? Case { get; set; }

    [Column("author_id")]
    public int AuthorId { get; set; }
    public User? Author { get; set; }

    [Required, MaxLength(2000)]
    [Column("note", TypeName = "nvarchar(2000)")]
    public string Note { get; set; } = string.Empty;

    [Column("is_info_request")]
    public bool IsInfoRequest { get; set; }

    [Column("created_at", TypeName = "datetime2")]
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

[Table("donation_requests")]
public class DonationRequest
{
    [Key]
    [Column("id")]
    public int Id { get; set; }

    [Column("device_id")]
    public int DeviceId { get; set; }
    public Device? Device { get; set; }

    [Column("beneficiary_id")]
    public int BeneficiaryId { get; set; }
    public User? Beneficiary { get; set; }

    [Required, MaxLength(1000)]
    [Column("required_device_desc", TypeName = "nvarchar(1000)")]
    public string RequiredDeviceDesc { get; set; } = string.Empty;

    [MaxLength(500)]
    [Column("required_medical_use", TypeName = "nvarchar(500)")]
    public string? RequiredMedicalUse { get; set; }

    // BR-10 / §27: BOTH identity and medical verification must pass before approval.
    [Required, MaxLength(20)]
    [Column("identity_status", TypeName = "nvarchar(20)")]
    public string IdentityStatus { get; set; } = Statuses.Verification.Pending;

    [Required, MaxLength(20)]
    [Column("medical_status", TypeName = "nvarchar(20)")]
    public string MedicalStatus { get; set; } = Statuses.Verification.Pending;

    [Required, MaxLength(20)]
    [Column("status", TypeName = "nvarchar(20)")]
    public string Status { get; set; } = Statuses.DonationRequest.Pending;

    [Column("admin_id")]
    public int? AdminId { get; set; }
    public User? Admin { get; set; }

    [MaxLength(1000)]
    [Column("decision_reason", TypeName = "nvarchar(1000)")]
    public string? DecisionReason { get; set; }

    [Column("decided_at", TypeName = "datetime2")]
    public DateTime? DecidedAt { get; set; }

    [Column("created_at", TypeName = "datetime2")]
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    [Column("fulfilled_at", TypeName = "datetime2")]
    public DateTime? FulfilledAt { get; set; }

    public ICollection<DonationDocument> Documents { get; set; } = new List<DonationDocument>();
    public ICollection<Case> Cases { get; set; } = new List<Case>();
}

[Table("donation_documents")]
public class DonationDocument
{
    [Key]
    [Column("id")]
    public int Id { get; set; }

    [Column("donation_request_id")]
    public int DonationRequestId { get; set; }
    public DonationRequest? DonationRequest { get; set; }

    [Required, MaxLength(30)]
    [Column("document_type", TypeName = "nvarchar(30)")]
    public string DocumentType { get; set; } = string.Empty;

    [Required, MaxLength(500)]
    [Column("file_url", TypeName = "nvarchar(500)")]
    public string FileUrl { get; set; } = string.Empty;

    [Column("uploaded_at", TypeName = "datetime2")]
    public DateTime UploadedAt { get; set; } = DateTime.UtcNow;
}
