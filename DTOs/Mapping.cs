using Microsoft.EntityFrameworkCore;
using UsedMedicalDevicesMarketplace.Data;
using UsedMedicalDevicesMarketplace.Models;

namespace UsedMedicalDevicesMarketplace.DTOs;

/// <summary>Manual entity -&gt; DTO mapping. No EF entity is ever leaked in a
/// response; nested owner/buyer names and governorate/city names are included
/// where useful. Device location always comes from the owner's profile.</summary>
public static class Mapping
{
    public static async Task<UserDto> ToUserDtoAsync(AppDbContext db, User user)
    {
        var roles = await db.UserRoles
            .Where(ur => ur.UserId == user.Id)
            .Include(ur => ur.Role)
            .Select(ur => ur.Role!.Name)
            .ToListAsync();
        return new UserDto
        {
            Id = user.Id,
            FullName = user.FullName,
            Email = user.Email,
            PhoneNumber = user.PhoneNumber,
            ProfilePictureUrl = user.ProfilePictureUrl,
            GovernorateId = user.GovernorateId,
            GovernorateName = user.Governorate?.Name
                ?? await db.Governorates.Where(g => g.Id == user.GovernorateId)
                    .Select(g => g.Name).FirstOrDefaultAsync(),
            CityId = user.CityId,
            CityName = user.City?.Name
                ?? await db.Cities.Where(c => c.Id == user.CityId)
                    .Select(c => c.Name).FirstOrDefaultAsync(),
            IsEmailVerified = user.IsEmailVerified,
            IsPhoneVerified = user.IsPhoneVerified,
            VerificationStatus = user.VerificationStatus,
            IsSuspended = user.IsSuspended,
            Roles = roles,
            AverageRating = await db.Reviews.Where(r => r.ReviewedUserId == user.Id)
                .Select(r => (double?)r.Rating).AverageAsync() ?? 0,
            CompletedTransactions = await db.Orders.CountAsync(o =>
                (o.BuyerId == user.Id || o.SellerId == user.Id)
                && o.OrderStatus == Statuses.Order.Completed),
            CreatedAt = user.CreatedAt
        };
    }

    public static DeviceDto ToDeviceDto(Device d) => new()
    {
        Id = d.Id,
        OwnerId = d.OwnerId,
        OwnerName = d.Owner?.FullName,
        GovernorateId = d.Owner?.GovernorateId ?? 0,
        GovernorateName = d.Owner?.Governorate?.Name,
        CityId = d.Owner?.CityId ?? 0,
        CityName = d.Owner?.City?.Name,
        Name = d.Name,
        Brand = d.Brand,
        Model = d.Model,
        YearOfPurchase = d.YearOfPurchase,
        UsageDuration = d.UsageDuration,
        OriginalPrice = d.OriginalPrice,
        ListingPrice = d.ListingPrice,
        Description = d.Description,
        ListingType = d.ListingType,
        Status = d.Status,
        Condition = d.Condition,
        HasVerifiedBadge = d.HasVerifiedBadge,
        RejectionReason = d.RejectionReason,
        MediaUrls = d.Media.Select(m => m.FileUrl).ToList(),
        CreatedAt = d.CreatedAt,
        UpdatedAt = d.UpdatedAt
    };

    public static PaymentDto ToPaymentDto(Payment p) => new()
    {
        Id = p.Id,
        OrderId = p.OrderId,
        Provider = p.Provider,
        ProviderTransactionId = p.ProviderTransactionId,
        Amount = p.Amount,
        Status = p.Status,
        CreatedAt = p.CreatedAt,
        PaidAt = p.PaidAt
    };

    public static RefundDto ToRefundDto(Refund r) => new()
    {
        Id = r.Id,
        PaymentId = r.PaymentId,
        DisputeId = r.DisputeId,
        Amount = r.Amount,
        Reason = r.Reason,
        Status = r.Status,
        ProviderRefundId = r.ProviderRefundId,
        CreatedAt = r.CreatedAt,
        RefundedAt = r.RefundedAt
    };

    public static DeliveryDto ToDeliveryDto(Delivery d) => new()
    {
        Id = d.Id,
        OrderId = d.OrderId,
        DonationRequestId = d.DonationRequestId,
        DeviceName = d.Order?.Device?.Name ?? d.DonationRequest?.Device?.Name,
        ShippingProvider = d.ShippingProvider,
        TrackingNumber = d.TrackingNumber,
        Status = d.Status,
        InspectionResult = d.InspectionResult,
        RejectionReason = d.RejectionReason,
        UpdatedByAdminId = d.UpdatedByAdminId,
        UpdatedByAdminName = d.UpdatedByAdmin?.FullName,
        CreatedAt = d.CreatedAt,
        UpdatedAt = d.UpdatedAt
    };

    public static OrderDto ToOrderDto(Order o) => new()
    {
        Id = o.Id,
        BuyerId = o.BuyerId,
        BuyerName = o.Buyer?.FullName,
        SellerId = o.SellerId,
        SellerName = o.Seller?.FullName,
        DeviceId = o.DeviceId,
        DeviceName = o.Device?.Name,
        DevicePrice = o.DevicePrice,
        ShippingFee = o.ShippingFee,
        CommissionPercent = o.CommissionPercent,
        CommissionAmount = o.CommissionAmount,
        TotalAmount = o.TotalAmount,
        OrderStatus = o.OrderStatus,
        DeliveryAddress = o.DeliveryAddress,
        DeliveryGovernorateId = o.DeliveryGovernorateId,
        DeliveryGovernorateName = o.DeliveryGovernorate?.Name,
        DeliveryCityId = o.DeliveryCityId,
        DeliveryCityName = o.DeliveryCity?.Name,
        CreatedAt = o.CreatedAt,
        CancelledAt = o.CancelledAt,
        CompletedAt = o.CompletedAt,
        Payments = o.Payments.Select(ToPaymentDto).ToList(),
        Deliveries = o.Deliveries.Select(ToDeliveryDto).ToList()
    };

    public static DonationRequestDto ToDonationRequestDto(DonationRequest r) => new()
    {
        Id = r.Id,
        DeviceId = r.DeviceId,
        DeviceName = r.Device?.Name,
        DonorId = r.Device?.OwnerId ?? 0,
        DonorName = r.Device?.Owner?.FullName,
        BeneficiaryId = r.BeneficiaryId,
        BeneficiaryName = r.Beneficiary?.FullName,
        RequiredDeviceDesc = r.RequiredDeviceDesc,
        RequiredMedicalUse = r.RequiredMedicalUse,
        IdentityStatus = r.IdentityStatus,
        MedicalStatus = r.MedicalStatus,
        Status = r.Status,
        AdminId = r.AdminId,
        DecisionReason = r.DecisionReason,
        DecidedAt = r.DecidedAt,
        CreatedAt = r.CreatedAt,
        FulfilledAt = r.FulfilledAt,
        Documents = r.Documents.Select(d => new DonationDocumentDto
        {
            Id = d.Id,
            DocumentType = d.DocumentType,
            FileUrl = d.FileUrl,
            UploadedAt = d.UploadedAt
        }).ToList()
    };

    public static CaseDto ToCaseDto(Case c) => new()
    {
        Id = c.Id,
        CaseType = c.CaseType,
        DonationRequestId = c.DonationRequestId,
        DeviceId = c.DeviceId,
        DeviceName = c.Device?.Name ?? c.DonationRequest?.Device?.Name,
        SubmittedByUserId = c.SubmittedByUserId,
        SubmittedByUserName = c.SubmittedByUser?.FullName,
        ReviewerId = c.ReviewerId,
        ReviewerName = c.Reviewer?.FullName,
        Status = c.Status,
        CreatedAt = c.CreatedAt,
        ClosedAt = c.ClosedAt,
        Notes = c.Notes.Select(n => new CaseNoteDto
        {
            Id = n.Id,
            AuthorId = n.AuthorId,
            AuthorName = n.Author?.FullName,
            Note = n.Note,
            IsInfoRequest = n.IsInfoRequest,
            CreatedAt = n.CreatedAt
        }).ToList()
    };

    public static DisputeDto ToDisputeDto(Dispute d) => new()
    {
        Id = d.Id,
        OrderId = d.OrderId,
        DisputeType = d.DisputeType,
        OpenedByUserId = d.OpenedByUserId,
        OpenedByUserName = d.OpenedByUser?.FullName,
        Description = d.Description,
        Status = d.Status,
        ResolutionNote = d.ResolutionNote,
        ResolutionAction = d.ResolutionAction,
        ResolvedByAdminId = d.ResolvedByAdminId,
        CreatedAt = d.CreatedAt,
        ResolvedAt = d.ResolvedAt,
        Evidence = d.Evidence.Select(e => new DisputeEvidenceDto
        {
            Id = e.Id,
            UploadedById = e.UploadedById,
            UploadedByName = e.UploadedBy?.FullName,
            FileUrl = e.FileUrl,
            Note = e.Note,
            UploadedAt = e.UploadedAt
        }).ToList()
    };

    public static ReviewDto ToReviewDto(Review r) => new()
    {
        Id = r.Id,
        ReviewerUserId = r.ReviewerUserId,
        ReviewerUserName = r.ReviewerUser?.FullName,
        ReviewedUserId = r.ReviewedUserId,
        ReviewedUserName = r.ReviewedUser?.FullName,
        OrderId = r.OrderId,
        DonationRequestId = r.DonationRequestId,
        Rating = r.Rating,
        Comment = r.Comment,
        CreatedAt = r.CreatedAt
    };

    public static MessageDto ToMessageDto(Message m) => new()
    {
        Id = m.Id,
        ConversationId = m.ConversationId,
        SenderId = m.SenderId,
        SenderName = m.Sender?.FullName,
        Body = m.Body,
        IsRead = m.IsRead,
        SentAt = m.SentAt
    };

    public static ConversationDto ToConversationDto(Conversation c, int currentUserId) => new()
    {
        Id = c.Id,
        User1Id = c.User1Id,
        User1Name = c.User1?.FullName,
        User2Id = c.User2Id,
        User2Name = c.User2?.FullName,
        DeviceId = c.DeviceId,
        DeviceName = c.Device?.Name,
        OrderId = c.OrderId,
        DonationRequestId = c.DonationRequestId,
        CreatedAt = c.CreatedAt,
        LastMessageBody = c.Messages.OrderByDescending(m => m.SentAt)
            .Select(m => m.Body).FirstOrDefault(),
        LastMessageAt = c.Messages.OrderByDescending(m => m.SentAt)
            .Select(m => (DateTime?)m.SentAt).FirstOrDefault(),
        UnreadCount = c.Messages.Count(m => m.SenderId != currentUserId && !m.IsRead),
        Messages = c.Messages.OrderBy(m => m.SentAt).Select(ToMessageDto).ToList()
    };

    public static NotificationDto ToNotificationDto(Notification n) => new()
    {
        Id = n.Id,
        UserId = n.UserId,
        Type = n.Type,
        Title = n.Title,
        Body = n.Body,
        Channel = n.Channel,
        IsRead = n.IsRead,
        CreatedAt = n.CreatedAt
    };

    public static ShippingFeeDto ToShippingFeeDto(ShippingFee s) => new()
    {
        Id = s.Id,
        FromGovernorateId = s.FromGovernorateId,
        FromGovernorateName = s.FromGovernorate?.Name,
        ToGovernorateId = s.ToGovernorateId,
        ToGovernorateName = s.ToGovernorate?.Name,
        Fee = s.Fee
    };

    public static IdentityVerificationDto ToIdentityVerificationDto(IdentityVerification v) => new()
    {
        Id = v.Id,
        UserId = v.UserId,
        UserName = v.User?.FullName,
        DocumentType = v.DocumentType,
        DocumentUrl = v.DocumentUrl,
        Status = v.Status,
        ReviewedByAdminId = v.ReviewedByAdminId,
        ReviewedByAdminName = v.ReviewedByAdmin?.FullName,
        ReviewNotes = v.ReviewNotes,
        SubmittedAt = v.SubmittedAt,
        ReviewedAt = v.ReviewedAt
    };

    public static AuditLogDto ToAuditLogDto(AuditLog a) => new()
    {
        Id = a.Id,
        ActorUserId = a.ActorUserId,
        ActorUserName = a.ActorUser?.FullName,
        Action = a.Action,
        EntityType = a.EntityType,
        EntityId = a.EntityId,
        PreviousStatus = a.PreviousStatus,
        NewStatus = a.NewStatus,
        AdditionalInfo = a.AdditionalInfo,
        CreatedAt = a.CreatedAt
    };
}
