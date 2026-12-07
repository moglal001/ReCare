using System.ComponentModel.DataAnnotations;

namespace UsedMedicalDevicesMarketplace.DTOs;

public class CreateDonationRequestRequest
{
    [Required, MaxLength(1000)]
    public string RequiredDeviceDesc { get; set; } = string.Empty;

    [MaxLength(500)]
    public string? RequiredMedicalUse { get; set; }

    [Required, MaxLength(500)]
    public string IdentityDocumentUrl { get; set; } = string.Empty;

    [Required, MaxLength(500)]
    public string MedicalDocumentUrl { get; set; } = string.Empty;
}

public class DonationDocumentDto
{
    public int Id { get; set; }
    public string DocumentType { get; set; } = string.Empty;
    public string FileUrl { get; set; } = string.Empty;
    public DateTime UploadedAt { get; set; }
}

public class DonationRequestDto
{
    public int Id { get; set; }
    public int DeviceId { get; set; }
    public string? DeviceName { get; set; }
    public int DonorId { get; set; }
    public string? DonorName { get; set; }
    public int BeneficiaryId { get; set; }
    public string? BeneficiaryName { get; set; }
    public string RequiredDeviceDesc { get; set; } = string.Empty;
    public string? RequiredMedicalUse { get; set; }

    /// <summary>Identity gate: both IdentityStatus and MedicalStatus must be Verified before admin approval.</summary>
    public string IdentityStatus { get; set; } = string.Empty;

    public string MedicalStatus { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public int? AdminId { get; set; }
    public string? DecisionReason { get; set; }
    public DateTime? DecidedAt { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? FulfilledAt { get; set; }
    public List<DonationDocumentDto> Documents { get; set; } = new();
}
