using System.ComponentModel.DataAnnotations;

namespace UsedMedicalDevicesMarketplace.DTOs;

public class CreateReviewRequest
{
    public int? OrderId { get; set; }
    public int? DonationRequestId { get; set; }

    [Required, Range(1, 5)]
    public int Rating { get; set; }

    [MaxLength(1000)]
    public string? Comment { get; set; }
}

public class ReviewDto
{
    public int Id { get; set; }
    public int ReviewerUserId { get; set; }
    public string? ReviewerUserName { get; set; }
    public int ReviewedUserId { get; set; }
    public string? ReviewedUserName { get; set; }
    public int? OrderId { get; set; }
    public int? DonationRequestId { get; set; }
    public int Rating { get; set; }
    public string? Comment { get; set; }
    public DateTime CreatedAt { get; set; }
}
