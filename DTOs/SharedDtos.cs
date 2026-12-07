using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;

namespace UsedMedicalDevicesMarketplace.DTOs;

public class NotificationDto
{
    public long Id { get; set; }
    public int UserId { get; set; }
    public string Type { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string? Body { get; set; }
    public string Channel { get; set; } = string.Empty;
    public bool IsRead { get; set; }
    public DateTime CreatedAt { get; set; }
}

public class GovernorateDto
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
}

public class CityDto
{
    public int Id { get; set; }
    public int GovernorateId { get; set; }
    public string Name { get; set; } = string.Empty;
}

public class ShippingFeeDto
{
    public int Id { get; set; }
    public int FromGovernorateId { get; set; }
    public string? FromGovernorateName { get; set; }
    public int ToGovernorateId { get; set; }
    public string? ToGovernorateName { get; set; }
    public decimal Fee { get; set; }
}

public class CreateShippingFeeRequest
{
    [Required, Range(1, int.MaxValue)]
    public int FromGovernorateId { get; set; }

    [Required, Range(1, int.MaxValue)]
    public int ToGovernorateId { get; set; }

    [Required, Range(0, double.MaxValue)]
    public decimal Fee { get; set; }
}

public class QuoteResponse
{
    public int FromGovernorateId { get; set; }
    public int ToGovernorateId { get; set; }
    public decimal Fee { get; set; }
}

public class SystemSettingDto
{
    public string Key { get; set; } = string.Empty;
    public string Value { get; set; } = string.Empty;
    public DateTime UpdatedAt { get; set; }
}

public class UpdateSettingRequest
{
    [Required, MaxLength(500)]
    public string Value { get; set; } = string.Empty;
}

public class IdentityVerificationDto
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public string? UserName { get; set; }
    public string DocumentType { get; set; } = string.Empty;
    public string DocumentUrl { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public int? ReviewedByAdminId { get; set; }
    public string? ReviewedByAdminName { get; set; }
    public string? ReviewNotes { get; set; }
    public DateTime SubmittedAt { get; set; }
    public DateTime? ReviewedAt { get; set; }
}

public class VerifyIdentityRequest
{
    public bool Approve { get; set; }

    [MaxLength(1000)]
    public string? Notes { get; set; }
}

/// <summary>Submitted by a user to prove their identity (BR-10 gate for
/// donation requests). File uploads are URL fields in this academic build.</summary>
public class SubmitIdentityVerificationRequest
{
    [Required, MaxLength(50)]
    public string DocumentType { get; set; } = string.Empty;

    [Required, MaxLength(500)]
    public string DocumentUrl { get; set; } = string.Empty;
}

public class AuditLogDto
{
    public long Id { get; set; }
    public int ActorUserId { get; set; }
    public string? ActorUserName { get; set; }
    public string Action { get; set; } = string.Empty;
    public string EntityType { get; set; } = string.Empty;
    public int EntityId { get; set; }
    public string? PreviousStatus { get; set; }
    public string? NewStatus { get; set; }
    public string? AdditionalInfo { get; set; }
    public DateTime CreatedAt { get; set; }
}

/// <summary>Report filters for GET api/admin/reports (bound with [FromQuery]).</summary>
public class ReportQuery
{
    public int? GovernorateId { get; set; }
    public int? CityId { get; set; }
    public string? ListingType { get; set; }
    public string? DeviceStatus { get; set; }
    public string? OrderStatus { get; set; }
    public string? PaymentStatus { get; set; }
    public DateTime? From { get; set; }
    public DateTime? To { get; set; }
}

public class ReportResultDto
{
    public int TotalOrders { get; set; }
    public int TotalDevices { get; set; }
    public int SoldCount { get; set; }
    public int DonatedCount { get; set; }
    public decimal TotalPayments { get; set; }
    public decimal TotalRefunds { get; set; }
    public int OpenDisputes { get; set; }
}

public class AdminDashboardDto
{
    public int TotalUsers { get; set; }
    public int TotalDevices { get; set; }
    public int AvailableDevices { get; set; }
    public int SoldDevices { get; set; }
    public int DonatedDevices { get; set; }
    public int TotalOrders { get; set; }
    public int TotalDonationRequests { get; set; }
    public int PendingRequests { get; set; }
    public int PendingCases { get; set; }
    public int OpenDisputes { get; set; }
    public decimal TotalPayments { get; set; }
    public decimal TotalRefunds { get; set; }
    public List<OrderDto> RecentOrders { get; set; } = new();
    public List<AuditLogDto> RecentAuditLogs { get; set; } = new();
}

public class UpdateDeliveryRequest
{
    [Required, MaxLength(20)]
    public string Status { get; set; } = string.Empty;

    [MaxLength(100)]
    public string? TrackingNumber { get; set; }

    [MaxLength(100)]
    public string? ShippingProvider { get; set; }

    [MaxLength(1000)]
    public string? Note { get; set; }
}

public class RejectRequest
{
    [Required, MaxLength(1000)]
    public string Reason { get; set; } = string.Empty;
}
