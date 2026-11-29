using depiR5gp.Data;
using depiR5gp.Models.Messaging;
using depiR5gp.Repositories.Interfaces;
using depiR5gp.ViewModels.Chat;
using Microsoft.EntityFrameworkCore;

namespace depiR5gp.Repositories.Implementations;

public class ConversationRepository(ApplicationDbContext context) : GenericRepository<Conversation>(context), IConversationRepository
{
    public async Task<Conversation?> GetWithParticipantsAsync(int conversationId)
    {
        return await _context.Conversations
            .Include(c => c.CustomerUser)
            .Include(c => c.ChefProfile).ThenInclude(cp => cp.User)
            .FirstOrDefaultAsync(c => c.Id == conversationId);
    }

    public async Task<Conversation?> GetByParticipantsAsync(int customerUserId, int chefProfileId)
    {
        return await _context.Conversations
            .FirstOrDefaultAsync(c => c.CustomerUserId == customerUserId && c.ChefProfileId == chefProfileId);
    }

    public async Task<List<ConversationListItemVM>> GetInboxAsync(int userId)
    {
        return await _context.Conversations
            .AsNoTracking()
            .Where(c => (c.CustomerUserId == userId || c.ChefProfile.UserId == userId)
                        && c.Messages.Any())
            .OrderByDescending(c => c.LastMessageAt ?? c.CreatedAt)
            .Select(c => new ConversationListItemVM
            {
                Id = c.Id,
                OtherUserId = c.CustomerUserId == userId ? c.ChefProfile.UserId : c.CustomerUserId,
                Title = c.CustomerUserId == userId
                    ? c.ChefProfile.KitchenName
                    : c.CustomerUser.FirstName + " " + c.CustomerUser.LastName,
                Subtitle = c.CustomerUserId == userId
                    ? c.ChefProfile.User.FirstName + " " + c.ChefProfile.User.LastName
                    : null,
                AvatarUrl = c.CustomerUserId == userId ? c.ChefProfile.PhotoUrl : c.CustomerUser.ProfileImagePath,
                LastMessageAt = c.LastMessageAt,
                LastMessagePreview = c.Messages
                    .OrderByDescending(m => m.Id)
                    .Select(m => m.Text == "" ? "Attachment" : m.Text)
                    .FirstOrDefault(),
                UnreadCount = c.Messages.Count(m => m.SenderUserId != userId && m.SeenAt == null)
            })
            .ToListAsync();
    }

    public async Task<(IReadOnlyList<AdminConversationListItemVM> Items, int Total)> GetAdminPagedAsync(
      AdminConversationFilter f, int page, int pageSize)
    {
        var q = _context.Conversations.AsNoTracking().AsQueryable();

        // Search: people (customer / kitchen / email) and/or message text
        string? term = f.Q?.Trim();
        if (!string.IsNullOrEmpty(term))
        {
            bool inPeople = f.Scope != "messages";
            bool inMessages = f.Scope != "people";

            q = q.Where(c =>
                (inPeople && (
                    c.ChefProfile.KitchenName.Contains(term) ||
                    c.CustomerUser.FirstName.Contains(term) ||
                    c.CustomerUser.LastName.Contains(term) ||
                    (c.CustomerUser.Email != null && c.CustomerUser.Email.Contains(term)))) ||
                (inMessages && c.Messages.Any(m => m.Text.Contains(term))));
        }

        // Filters
        if (f.Status == "active") q = q.Where(c => c.Messages.Any());
        else if (f.Status == "empty") q = q.Where(c => !c.Messages.Any());

        if (f.HasAttachments)
            q = q.Where(c => c.Messages.Any(m => m.Attachments.Any()));

        if (f.From is { } from)
        {
            var start = from.Date;
            q = q.Where(c => (c.LastMessageAt ?? c.CreatedAt) >= start);
        }
        if (f.To is { } to)
        {
            var end = to.Date.AddDays(1);
            q = q.Where(c => (c.LastMessageAt ?? c.CreatedAt) < end);
        }

        int total = await q.CountAsync();

        // Sorting
        IQueryable<Conversation> ordered = f.Sort switch
        {
            "oldest" => q.OrderBy(c => c.LastMessageAt ?? c.CreatedAt),
            "messages" => q.OrderByDescending(c => c.Messages.Count)
                           .ThenByDescending(c => c.LastMessageAt ?? c.CreatedAt),
            _ => q.OrderByDescending(c => c.LastMessageAt ?? c.CreatedAt)
        };

        var items = await ordered
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(c => new AdminConversationListItemVM
            {
                Id = c.Id,
                CustomerName = c.CustomerUser.FirstName + " " + c.CustomerUser.LastName,
                KitchenName = c.ChefProfile.KitchenName,
                MessageCount = c.Messages.Count,
                LastMessageAt = c.LastMessageAt,
                LastMessagePreview = c.Messages
                    .OrderByDescending(m => m.Id)
                    .Select(m => m.Text == "" ? "Attachment" : m.Text)
                    .FirstOrDefault()
            })
            .ToListAsync();

        return (items, total);
    }
}