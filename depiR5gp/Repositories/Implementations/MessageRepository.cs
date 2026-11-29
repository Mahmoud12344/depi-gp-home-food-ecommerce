using depiR5gp.Data;
using depiR5gp.Models.Messaging;
using depiR5gp.Repositories.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace depiR5gp.Repositories.Implementations;

public class MessageRepository(ApplicationDbContext context) : GenericRepository<Message>(context), IMessageRepository
{
    public async Task<List<Message>> GetPageAsync(int conversationId, int? beforeMessageId, int take)
    {
        var query = _context.Messages
            .AsNoTracking()
            .Include(m => m.Attachments)
            .Where(m => m.ConversationId == conversationId);

        if (beforeMessageId.HasValue)
        {
            query = query.Where(m => m.Id < beforeMessageId.Value);
        }

        var page = await query.OrderByDescending(m => m.Id).Take(take).ToListAsync();
        page.Reverse();
        return page;
    }

    public async Task<List<Message>> GetUnseenForRecipientAsync(int conversationId, int recipientUserId)
    {
        return await _context.Messages
            .Where(m => m.ConversationId == conversationId
                        && m.SenderUserId != recipientUserId
                        && m.SeenAt == null)
            .ToListAsync();
    }

    public async Task<List<Message>> GetUndeliveredForRecipientAsync(int recipientUserId)
    {
        return await _context.Messages
            .Include(m => m.Conversation).ThenInclude(c => c.ChefProfile)
            .Where(m => m.DeliveredAt == null
                        && m.SenderUserId != recipientUserId
                        && (m.Conversation.CustomerUserId == recipientUserId
                            || m.Conversation.ChefProfile.UserId == recipientUserId))
            .ToListAsync();
    }

    public async Task<MessageAttachment?> GetAttachmentWithConversationAsync(int attachmentId)
    {
        return await _context.MessageAttachments
            .AsNoTracking()
            .Include(a => a.Message).ThenInclude(m => m.Conversation).ThenInclude(c => c.ChefProfile)
            .FirstOrDefaultAsync(a => a.Id == attachmentId);
    }
}