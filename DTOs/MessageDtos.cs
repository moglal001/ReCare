using System.ComponentModel.DataAnnotations;

namespace UsedMedicalDevicesMarketplace.DTOs;

public class ConversationDto
{
    public int Id { get; set; }
    public int User1Id { get; set; }
    public string? User1Name { get; set; }
    public int User2Id { get; set; }
    public string? User2Name { get; set; }
    public int? DeviceId { get; set; }
    public string? DeviceName { get; set; }
    public int? OrderId { get; set; }
    public int? DonationRequestId { get; set; }
    public DateTime CreatedAt { get; set; }
    public string? LastMessageBody { get; set; }
    public DateTime? LastMessageAt { get; set; }
    public int UnreadCount { get; set; }
    public List<MessageDto> Messages { get; set; } = new();
}

public class MessageDto
{
    public long Id { get; set; }
    public int ConversationId { get; set; }
    public int SenderId { get; set; }
    public string? SenderName { get; set; }
    public string Body { get; set; } = string.Empty;
    public bool IsRead { get; set; }
    public DateTime SentAt { get; set; }
}

public class SendMessageRequest
{
    [Required, MaxLength(2000)]
    public string Body { get; set; } = string.Empty;
}

public class StartConversationRequest
{
    [Required, Range(1, int.MaxValue)]
    public int OtherUserId { get; set; }

    public int? DeviceId { get; set; }
    public int? OrderId { get; set; }
    public int? DonationRequestId { get; set; }
}
