using System.ComponentModel.DataAnnotations;

namespace UsedMedicalDevicesMarketplace.DTOs;

public class CaseNoteDto
{
    public int Id { get; set; }
    public int AuthorId { get; set; }
    public string? AuthorName { get; set; }
    public string Note { get; set; } = string.Empty;
    public bool IsInfoRequest { get; set; }
    public DateTime CreatedAt { get; set; }
}

public class CaseDto
{
    public int Id { get; set; }
    public string CaseType { get; set; } = string.Empty;
    public int? DonationRequestId { get; set; }
    public int? DeviceId { get; set; }
    public string? DeviceName { get; set; }
    public int SubmittedByUserId { get; set; }
    public string? SubmittedByUserName { get; set; }
    public int? ReviewerId { get; set; }
    public string? ReviewerName { get; set; }
    public string Status { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
    public DateTime? ClosedAt { get; set; }
    public List<CaseNoteDto> Notes { get; set; } = new();
}

public class CaseDecisionRequest
{
    [Required, MaxLength(1000)]
    public string Reason { get; set; } = string.Empty;
}

public class CaseNoteRequest
{
    [Required, MaxLength(2000)]
    public string Note { get; set; } = string.Empty;

    public bool IsInfoRequest { get; set; }
}
