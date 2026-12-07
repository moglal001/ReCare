using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;

namespace UsedMedicalDevicesMarketplace.DTOs;

public class DeviceDto
{
    public int Id { get; set; }
    public int OwnerId { get; set; }
    public string? OwnerName { get; set; }
    public int GovernorateId { get; set; }
    public string? GovernorateName { get; set; }
    public int CityId { get; set; }
    public string? CityName { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Brand { get; set; } = string.Empty;
    public string Model { get; set; } = string.Empty;
    public int YearOfPurchase { get; set; }
    public string? UsageDuration { get; set; }
    public decimal? OriginalPrice { get; set; }
    public decimal ListingPrice { get; set; }
    public string? Description { get; set; }
    public string ListingType { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public string? Condition { get; set; }
    public bool HasVerifiedBadge { get; set; }
    public string? RejectionReason { get; set; }
    public List<string> MediaUrls { get; set; } = new();
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
}

public class CreateDeviceRequest
{
    [Required, MaxLength(200)]
    public string Name { get; set; } = string.Empty;

    [Required, MaxLength(100)]
    public string Brand { get; set; } = string.Empty;

    [Required, MaxLength(100)]
    public string Model { get; set; } = string.Empty;

    [Range(1900, 2100)]
    public int YearOfPurchase { get; set; }

    [MaxLength(100)]
    public string? UsageDuration { get; set; }

    [Range(0, double.MaxValue)]
    public decimal? OriginalPrice { get; set; }

    // 0 is allowed only for Donation listings; a Sale listing must have price > 0.
    [Range(0, double.MaxValue)]
    public decimal ListingPrice { get; set; }

    public string? Description { get; set; }

    [Required, RegularExpression("Sale|Donation",
        ErrorMessage = "Listing type must be Sale or Donation.")]
    public string ListingType { get; set; } = "Sale";

    [MaxLength(50)]
    public string? Condition { get; set; }

    // File uploads are URL fields in this academic build (no upload endpoint).
    [MaxLength(500)]
    public string? PhotoUrl { get; set; }
}

public class UpdateDeviceRequest
{
    [Required, MaxLength(200)]
    public string Name { get; set; } = string.Empty;

    [Required, MaxLength(100)]
    public string Brand { get; set; } = string.Empty;

    [Required, MaxLength(100)]
    public string Model { get; set; } = string.Empty;

    [Range(1900, 2100)]
    public int YearOfPurchase { get; set; }

    [MaxLength(100)]
    public string? UsageDuration { get; set; }

    [Range(0, double.MaxValue)]
    public decimal? OriginalPrice { get; set; }

    [Range(0, double.MaxValue)]
    public decimal ListingPrice { get; set; }

    public string? Description { get; set; }

    [Required, RegularExpression("Sale|Donation",
        ErrorMessage = "Listing type must be Sale or Donation.")]
    public string ListingType { get; set; } = "Sale";

    [MaxLength(50)]
    public string? Condition { get; set; }

    [MaxLength(500)]
    public string? PhotoUrl { get; set; }
}

/// <summary>Search/filter query for GET api/devices (bound with [FromQuery]).
/// Device location is filtered via the owner's profile (GovernorateId/CityId).</summary>
public class DeviceSearchQuery
{
    [FromQuery(Name = "q")]
    public string? Q { get; set; }

    public string? Brand { get; set; }
    public string? ListingType { get; set; }
    public decimal? MinPrice { get; set; }
    public decimal? MaxPrice { get; set; }
    public string? Condition { get; set; }
    public int? GovernorateId { get; set; }
    public int? CityId { get; set; }

    /// <summary>price_asc | price_desc | newest (default).</summary>
    public string? Sort { get; set; }

    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 20;
}
