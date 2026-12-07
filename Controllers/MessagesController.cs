using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Swashbuckle.AspNetCore.Annotations;
using UsedMedicalDevicesMarketplace.Data;
using UsedMedicalDevicesMarketplace.DTOs;
using UsedMedicalDevicesMarketplace.Models;
using UsedMedicalDevicesMarketplace.Services;

namespace UsedMedicalDevicesMarketplace.Controllers;

/// <summary>Messaging (BRD §29): conversations tied to a listing, order, or
/// donation request where applicable. Opening a conversation marks the other
/// participant's messages as read.</summary>
[ApiController]
[Route("api/[controller]")]
[Authorize]
public class MessagesController : ControllerBase
{
    private readonly AppDbContext _db;

    public MessagesController(AppDbContext db) => _db = db;

    /// <summary>Lists my conversations, newest first.</summary>
    [HttpGet]
    [SwaggerOperation(Summary = "List my conversations")]
    [ProducesResponseType(typeof(ApiResponse<PagedResult<ConversationDto>>), StatusCodes.Status200OK)]
    public async Task<ActionResult<ApiResponse<PagedResult<ConversationDto>>>> GetConversations(
        [FromQuery] int page = 1, [FromQuery] int pageSize = 20)
    {
        var userId = User.GetUserId();
        var query = _db.Conversations
            .Include(c => c.User1)
            .Include(c => c.User2)
            .Include(c => c.Device)
            .Include(c => c.Messages).ThenInclude(m => m.Sender)
            .Where(c => c.User1Id == userId || c.User2Id == userId)
            .OrderByDescending(c => c.CreatedAt);
        var (p, ps) = Pagination.Normalize(page, pageSize);
        var total = await query.CountAsync();
        var items = await query.Skip((p - 1) * ps).Take(ps).ToListAsync();
        return Ok(ApiResponse<PagedResult<ConversationDto>>.Ok(new PagedResult<ConversationDto>
        {
            Items = items.Select(c => Mapping.ToConversationDto(c, userId)).ToList(),
            TotalCount = total,
            Page = p,
            PageSize = ps
        }));
    }

    /// <summary>Returns one conversation with its messages. The other
    /// participant's messages are marked as read.</summary>
    [HttpGet("{id:int}")]
    [SwaggerOperation(Summary = "Get a conversation (marks messages read)")]
    [ProducesResponseType(typeof(ApiResponse<ConversationDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ApiResponse<ConversationDto>>> GetConversation(int id)
    {
        var userId = User.GetUserId();
        var conversation = await LoadConversationAsync(id);
        if (conversation is null) throw new KeyNotFoundException("Conversation not found.");
        if (conversation.User1Id != userId && conversation.User2Id != userId) return Forbid();

        // Mark the other participant's messages as read.
        var unread = conversation.Messages.Where(m => m.SenderId != userId && !m.IsRead).ToList();
        if (unread.Count > 0)
        {
            foreach (var message in unread) message.IsRead = true;
            await _db.SaveChangesAsync();
        }

        return Ok(ApiResponse<ConversationDto>.Ok(Mapping.ToConversationDto(conversation, userId)));
    }

    /// <summary>Sends a message in a conversation.</summary>
    [HttpPost("{id:int}/messages")]
    [SwaggerOperation(Summary = "Send a message in a conversation")]
    [ProducesResponseType(typeof(ApiResponse<MessageDto>), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ApiResponse<MessageDto>>> SendMessage(int id, SendMessageRequest request)
    {
        var userId = User.GetUserId();
        var conversation = await _db.Conversations.FindAsync(id);
        if (conversation is null) throw new KeyNotFoundException("Conversation not found.");
        if (conversation.User1Id != userId && conversation.User2Id != userId) return Forbid();

        var message = new Message
        {
            ConversationId = id,
            SenderId = userId,
            Body = request.Body.Trim(),
            IsRead = false,
            SentAt = DateTime.UtcNow
        };
        _db.Messages.Add(message);
        await _db.SaveChangesAsync();

        await _db.Entry(message).Reference(m => m.Sender).LoadAsync();
        return StatusCode(StatusCodes.Status201Created,
            ApiResponse<MessageDto>.Ok(Mapping.ToMessageDto(message), "Message sent."));
    }

    /// <summary>Starts (or returns the existing) conversation with another
    /// user, optionally tied to a device, order, or donation request.</summary>
    [HttpPost("start")]
    [SwaggerOperation(Summary = "Start or resume a conversation")]
    [ProducesResponseType(typeof(ApiResponse<ConversationDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<ConversationDto>), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ApiResponse<ConversationDto>>> Start(StartConversationRequest request)
    {
        var userId = User.GetUserId();
        if (request.OtherUserId == userId)
            return BadRequest(ApiResponse<ConversationDto>.Fail("You cannot message yourself."));

        if (!await _db.Users.AnyAsync(u => u.Id == request.OtherUserId))
            throw new KeyNotFoundException("The other user was not found.");

        var existing = await _db.Conversations.FirstOrDefaultAsync(c =>
            ((c.User1Id == userId && c.User2Id == request.OtherUserId)
                || (c.User1Id == request.OtherUserId && c.User2Id == userId))
            && c.DeviceId == request.DeviceId && c.OrderId == request.OrderId
            && c.DonationRequestId == request.DonationRequestId);

        if (existing is not null)
        {
            var loaded = await LoadConversationAsync(existing.Id);
            return Ok(ApiResponse<ConversationDto>.Ok(
                Mapping.ToConversationDto(loaded!, userId), "Conversation resumed."));
        }

        var conversation = new Conversation
        {
            User1Id = userId,
            User2Id = request.OtherUserId,
            DeviceId = request.DeviceId,
            OrderId = request.OrderId,
            DonationRequestId = request.DonationRequestId,
            CreatedAt = DateTime.UtcNow
        };
        _db.Conversations.Add(conversation);
        await _db.SaveChangesAsync();

        var created = await LoadConversationAsync(conversation.Id);
        return StatusCode(StatusCodes.Status201Created,
            ApiResponse<ConversationDto>.Ok(Mapping.ToConversationDto(created!, userId),
                "Conversation started."));
    }

    private Task<Conversation?> LoadConversationAsync(int id) => _db.Conversations
        .Include(c => c.User1)
        .Include(c => c.User2)
        .Include(c => c.Device)
        .Include(c => c.Order)
        .Include(c => c.DonationRequest)
        .Include(c => c.Messages).ThenInclude(m => m.Sender)
        .FirstOrDefaultAsync(c => c.Id == id);
}
