using System.ComponentModel.DataAnnotations;

namespace UsedMedicalDevicesMarketplace.DTOs;

public class CreateDisputeRequest
{
    [Required, Range(1, int.MaxValue)]
    public int OrderId { get; set; }

    [Required, MaxLength(40)]
    public string DisputeType { get; set; } = string.Empty;

    [Required, MaxLength(2000)]
    public string Description { get; set; } = string.Empty;

    [MaxLength(500)]
    public string? EvidenceFileUrl { get; set; }

    [MaxLength(500)]
    public string? EvidenceNote { get; set; }
}

public class DisputeEvidenceDto
{
    public int Id { get; set; }
    public int UploadedById { get; set; }
    public string? UploadedByName { get; set; }
    public string FileUrl { get; set; } = string.Empty;
    public string? Note { get; set; }
    public DateTime UploadedAt { get; set; }
}

public class DisputeDto
{
    public int Id { get; set; }
    public int? OrderId { get; set; }
    public string DisputeType { get; set; } = string.Empty;
    public int OpenedByUserId { get; set; }
    public string? OpenedByUserName { get; set; }
    public string Description { get; set; } = string.Empty;

    /// <summary>Simplified flow (BRD §32): Open -&gt; Resolved only.</summary>
    public string Status { get; set; } = string.Empty;

    public string? ResolutionNote { get; set; }
    public string? ResolutionAction { get; set; }
    public int? ResolvedByAdminId { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? ResolvedAt { get; set; }
    public List<DisputeEvidenceDto> Evidence { get; set; } = new();
}

public class AddEvidenceRequest
{
    [MaxLength(500)]
    public string? FileUrl { get; set; }

    [MaxLength(500)]
    public string? Note { get; set; }
}

public class ResolveDisputeRequest
{
    [Required, MaxLength(2000)]
    public string Note { get; set; } = string.Empty;

    [Required, MaxLength(500)]
    public string Action { get; set; } = string.Empty;

    [Range(0, double.MaxValue)]
    public decimal? RefundAmount { get; set; }
}
