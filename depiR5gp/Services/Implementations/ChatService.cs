using depiR5gp.Models.Messaging;
using depiR5gp.Models.Users;
using depiR5gp.Repositories.Interfaces;
using depiR5gp.Services.Interfaces;
using depiR5gp.ViewModels.Chat;

namespace depiR5gp.Services.Implementations;

public class ChatService(
    IUnitOfWork unitOfWork,
    IChatAttachmentStorage storage,
    IChatNotifier notifier,
    IPresenceTracker presence,
    INotificationService notificationService) : IChatService
{
    private const int MaxTextLength = 2000;
    private const int MaxAttachmentsPerMessage = 3;
    private const long MaxAttachmentBytes = 8 * 1024 * 1024; // 8 MB each
    private const int PageSize = 30;
    private const int AdminPageSize = 20;
    private const int PreviewLength = 60;

    private static readonly Dictionary<string, string> AllowedTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        [".jpg"] = "image/jpeg",
        [".jpeg"] = "image/jpeg",
        [".png"] = "image/png",
        [".webp"] = "image/webp",
        [".gif"] = "image/gif",
        [".pdf"] = "application/pdf",
        [".doc"] = "application/msword",
        [".docx"] = "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
        [".xls"] = "application/vnd.ms-excel",
        [".xlsx"] = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
        [".txt"] = "text/plain"
    };

    private static readonly HashSet<string> ImageExtensions =
        new(StringComparer.OrdinalIgnoreCase) { ".jpg", ".jpeg", ".png", ".webp", ".gif" };

    // ───────────── Conversations ─────────────

    public async Task<int> StartConversationAsync(int customerUserId, int chefProfileId)
    {
        var chef = await unitOfWork.Chefs.GetByIdAsync(chefProfileId);
        if (chef is null || chef.Status != "Approved")
            throw new ChatException("This chef is not available for chat.");

        if (chef.UserId == customerUserId)
            throw new ChatException("You cannot start a conversation with yourself.");

        var chefUser = await unitOfWork.Users.GetByIdAsync(chef.UserId);
        if (chefUser is null || chefUser.Status != UserStatus.Active)
            throw new ChatException("This chef is not available for chat.");

        var existing = await unitOfWork.Conversations.GetByParticipantsAsync(customerUserId, chefProfileId);
        if (existing is not null) return existing.Id;

        var conversation = new Conversation { CustomerUserId = customerUserId, ChefProfileId = chefProfileId };
        await unitOfWork.Conversations.AddAsync(conversation);
        await unitOfWork.CompleteAsync();
        return conversation.Id;
    }

    public async Task<ChatInboxVM> GetInboxAsync(int userId, int? selectedConversationId)
    {
        var list = await unitOfWork.Conversations.GetInboxAsync(userId);
        foreach (var item in list)
        {
            item.LastMessagePreview = Truncate(item.LastMessagePreview);
            item.LastMessageAt = AsUtc(item.LastMessageAt);
        }

        ChatThreadVM? thread = null;
        if (selectedConversationId is int id)
        {
            var conversation = await unitOfWork.Conversations.GetWithParticipantsAsync(id);
            if (conversation is not null && IsParticipant(conversation, userId))
            {
                thread = await BuildThreadAsync(conversation, userId, isReadOnly: false);
            }
        }

        return new ChatInboxVM { CurrentUserId = userId, Conversations = list, SelectedThread = thread };
    }

    public async Task<IReadOnlyList<ChatMessageVM>> GetMessagesAsync(
        int conversationId, int userId, bool isAdmin, int? beforeMessageId = null)
    {
        bool allowed = await unitOfWork.Conversations.ExistsAsync(c =>
            c.Id == conversationId &&
            (isAdmin || c.CustomerUserId == userId || c.ChefProfile.UserId == userId));

        if (!allowed) throw new ChatException("Conversation not found.");

        var messages = await unitOfWork.Messages.GetPageAsync(conversationId, beforeMessageId, PageSize);
        return messages.Select(ToVM).ToList();
    }

    public async Task<ChatParticipants?> GetParticipantsAsync(int conversationId, int userId)
    {
        var conversation = await unitOfWork.Conversations.GetWithParticipantsAsync(conversationId);
        return conversation is not null && IsParticipant(conversation, userId)
            ? ToParticipants(conversation)
            : null;
    }

    public Task<bool> ConversationExistsAsync(int conversationId) =>
        unitOfWork.Conversations.ExistsAsync(c => c.Id == conversationId);

    // ───────────── Messaging ─────────────

    public async Task<ChatMessageVM> SendMessageAsync(
        int senderUserId, int conversationId, string? text,
        IReadOnlyList<ChatAttachmentUpload>? attachments = null)
    {
        text = text?.Trim() ?? string.Empty;
        attachments ??= [];

        if (text.Length == 0 && attachments.Count == 0)
            throw new ChatException("Message cannot be empty.");
        if (text.Length > MaxTextLength)
            throw new ChatException($"Message cannot exceed {MaxTextLength} characters.");
        if (attachments.Count > MaxAttachmentsPerMessage)
            throw new ChatException($"You can attach up to {MaxAttachmentsPerMessage} files per message.");
        foreach (var upload in attachments) ValidateAttachment(upload);

        var conversation = await unitOfWork.Conversations.GetWithParticipantsAsync(conversationId);
        if (conversation is null || !IsParticipant(conversation, senderUserId))
            throw new ChatException("Conversation not found.");

        bool senderIsCustomer = senderUserId == conversation.CustomerUserId;
        var sender = senderIsCustomer ? conversation.CustomerUser : conversation.ChefProfile.User;
        var recipient = senderIsCustomer ? conversation.ChefProfile.User : conversation.CustomerUser;

        // A suspended / deleted account must not keep chatting over an already-open socket.
        if (sender.Status != UserStatus.Active || recipient.Status != UserStatus.Active)
            throw new ChatException("This conversation is currently unavailable.");

        var savedFiles = new List<string>();
        Message message;
        try
        {
            var entities = new List<MessageAttachment>();
            foreach (var upload in attachments)
            {
                string ext = Path.GetExtension(upload.FileName).ToLowerInvariant();
                string storedName = await storage.SaveAsync(upload.Content, ext);
                savedFiles.Add(storedName);

                entities.Add(new MessageAttachment
                {
                    FileName = SanitizeFileName(upload.FileName),
                    StoredFileName = storedName,
                    ContentType = AllowedTypes[ext],
                    SizeBytes = upload.Length,
                    IsImage = ImageExtensions.Contains(ext)
                });
            }

            message = new Message
            {
                ConversationId = conversationId,
                SenderUserId = senderUserId,
                Text = text,
                SentAt = DateTime.UtcNow,
                Attachments = entities
            };

            await unitOfWork.Messages.AddAsync(message);
            conversation.LastMessageAt = message.SentAt;
            await unitOfWork.CompleteAsync();
        }
        catch
        {
            foreach (string file in savedFiles) await storage.DeleteAsync(file);
            throw;
        }

        // Persist first, then check presence: either this check sees the recipient online,
        // or their OnConnected pass (MarkDeliveredForUserAsync) sees this saved message.
        if (presence.IsOnline(recipient.Id))
        {
            message.DeliveredAt = DateTime.UtcNow;
            await unitOfWork.CompleteAsync();
        }

        var vm = ToVM(message);
        await notifier.MessageSentAsync(ToParticipants(conversation), vm);

        var senderName = senderIsCustomer
            ? $"{sender.FirstName} {sender.LastName}".Trim()
            : conversation.ChefProfile.KitchenName;
        if (string.IsNullOrWhiteSpace(senderName)) senderName = "Someone";

        var preview = string.IsNullOrWhiteSpace(text)
            ? "sent an attachment"
            : (text.Length > 60 ? text[..60] + "…" : text);

        await notificationService.NotifyAsync(
            recipient.Id,
            "Chat",
            $"{senderName}: {preview}",
            $"/Chat?id={conversationId}");

        return vm;
    }

    public async Task MarkSeenAsync(int userId, int conversationId)
    {
        var participants = await GetParticipantsAsync(conversationId, userId)
            ?? throw new ChatException("Conversation not found.");

        var unseen = await unitOfWork.Messages.GetUnseenForRecipientAsync(conversationId, userId);
        if (unseen.Count == 0) return;

        var now = DateTime.UtcNow;
        foreach (var message in unseen)
        {
            message.SeenAt = now;
            message.DeliveredAt ??= now;
            message.IsRead = true;
        }
        await unitOfWork.CompleteAsync();

        await notifier.MessagesSeenAsync(participants, new MessageStatusUpdateVM
        {
            ConversationId = conversationId,
            MessageIds = unseen.Select(m => m.Id).ToArray(),
            At = now
        });
    }

    public async Task MarkDeliveredForUserAsync(int userId)
    {
        var pending = await unitOfWork.Messages.GetUndeliveredForRecipientAsync(userId);
        if (pending.Count == 0) return;

        var now = DateTime.UtcNow;
        foreach (var message in pending) message.DeliveredAt = now;
        await unitOfWork.CompleteAsync();

        foreach (var group in pending.GroupBy(m => m.ConversationId))
        {
            var conversation = group.First().Conversation;
            await notifier.MessagesDeliveredAsync(
                new ChatParticipants(conversation.Id, conversation.CustomerUserId, conversation.ChefProfile.UserId),
                new MessageStatusUpdateVM
                {
                    ConversationId = group.Key,
                    MessageIds = group.Select(m => m.Id).ToArray(),
                    At = now
                });
        }
    }

    public async Task<ChatAttachmentFile?> GetAttachmentAsync(int attachmentId, int userId, bool isAdmin)
    {
        var attachment = await unitOfWork.Messages.GetAttachmentWithConversationAsync(attachmentId);
        if (attachment is null) return null;

        var conversation = attachment.Message.Conversation;
        bool allowed = isAdmin
                       || conversation.CustomerUserId == userId
                       || conversation.ChefProfile.UserId == userId;
        if (!allowed) return null;

        var stream = await storage.OpenReadAsync(attachment.StoredFileName);
        return stream is null
            ? null
            : new ChatAttachmentFile(stream, attachment.FileName, attachment.ContentType, attachment.IsImage);
    }

    // ───────────── Admin (read-only) ─────────────

    public async Task<AdminConversationListVM> GetAdminConversationsAsync(AdminConversationFilter filter, int page)
    {
        page = Math.Max(page, 1);
        var (items, total) = await unitOfWork.Conversations.GetAdminPagedAsync(filter, page, AdminPageSize);

        foreach (var item in items)
        {
            item.LastMessagePreview = Truncate(item.LastMessagePreview);
            item.LastMessageAt = AsUtc(item.LastMessageAt);
        }

        return new AdminConversationListVM
        {
            Items = items,
            Query = filter.Q,
            Filter = filter,
            Page = page,
            PageSize = AdminPageSize,
            Total = total
        };
    }

    public async Task<ChatThreadVM?> GetThreadForAdminAsync(int conversationId)
    {
        var conversation = await unitOfWork.Conversations.GetWithParticipantsAsync(conversationId);
        // The customer is used as the "viewer" so their bubbles align to the right.
        return conversation is null
            ? null
            : await BuildThreadAsync(conversation, conversation.CustomerUserId, isReadOnly: true);
    }

    // ───────────── Helpers ─────────────

    private async Task<ChatThreadVM> BuildThreadAsync(Conversation conversation, int viewerUserId, bool isReadOnly)
    {
        var messages = await unitOfWork.Messages.GetPageAsync(conversation.Id, null, PageSize);

        bool viewerIsCustomer = conversation.CustomerUserId == viewerUserId;
        string customerName = FullName(conversation.CustomerUser);
        string kitchenName = conversation.ChefProfile.KitchenName;

        string title = isReadOnly
            ? $"{customerName} ↔ {kitchenName}"
            : viewerIsCustomer ? kitchenName : customerName;

        return new ChatThreadVM
        {
            ConversationId = conversation.Id,
            CurrentUserId = viewerUserId,
            OtherUserId = viewerIsCustomer ? conversation.ChefProfile.UserId : conversation.CustomerUserId,
            Title = title,
            Subtitle = !isReadOnly && viewerIsCustomer ? FullName(conversation.ChefProfile.User) : null,
            AvatarUrl = viewerIsCustomer
                ? (string.IsNullOrWhiteSpace(conversation.ChefProfile.PhotoUrl) ? "/images/defaults/chef_profile_photo_default.jpg" : conversation.ChefProfile.PhotoUrl)
                : (string.IsNullOrWhiteSpace(conversation.CustomerUser.ProfileImagePath) ? "/images/defaults/default-user-avatar.png" : conversation.CustomerUser.ProfileImagePath),
            IsReadOnly = isReadOnly,
            HasMore = messages.Count == PageSize,
            SenderNames = new Dictionary<int, string>
            {
                [conversation.CustomerUserId] = customerName,
                [conversation.ChefProfile.UserId] = kitchenName
            },
            Messages = messages.Select(ToVM).ToList()
        };
    }

    private static void ValidateAttachment(ChatAttachmentUpload upload)
    {
        if (upload.Length <= 0)
            throw new ChatException("Attachment cannot be empty.");
        if (upload.Length > MaxAttachmentBytes)
            throw new ChatException("Each attachment must be 8 MB or smaller.");

        string ext = Path.GetExtension(upload.FileName);
        if (string.IsNullOrWhiteSpace(ext) || !AllowedTypes.ContainsKey(ext))
            throw new ChatException("Allowed files: images (JPG, PNG, WEBP, GIF), PDF, Word, Excel and TXT.");
    }

    private static string SanitizeFileName(string fileName)
    {
        string name = Path.GetFileName(fileName).Trim();
        return name.Length > 200 ? name[^200..] : name;
    }

    private static bool IsParticipant(Conversation c, int userId) =>
        c.CustomerUserId == userId || c.ChefProfile.UserId == userId;

    private static ChatParticipants ToParticipants(Conversation c) =>
        new(c.Id, c.CustomerUserId, c.ChefProfile.UserId);

    private static string FullName(AppUser user) => $"{user.FirstName} {user.LastName}".Trim();

    private static string? Truncate(string? text) =>
        text is { Length: > PreviewLength } ? text[..PreviewLength] + "…" : text;

    // EF returns datetime2 as Kind=Unspecified; without this JS would parse it as local time.
    private static DateTime AsUtc(DateTime value) => DateTime.SpecifyKind(value, DateTimeKind.Utc);
    private static DateTime? AsUtc(DateTime? value) => value.HasValue ? AsUtc(value.Value) : null;

    private static ChatMessageVM ToVM(Message m) => new()
    {
        Id = m.Id,
        ConversationId = m.ConversationId,
        SenderUserId = m.SenderUserId,
        Text = m.Text,
        SentAt = AsUtc(m.SentAt),
        DeliveredAt = AsUtc(m.DeliveredAt),
        SeenAt = AsUtc(m.SeenAt),
        Status = m.SeenAt is not null ? "Seen" : m.DeliveredAt is not null ? "Delivered" : "Sent",
        Attachments = m.Attachments.Select(a => new ChatAttachmentVM
        {
            Id = a.Id,
            FileName = a.FileName,
            ContentType = a.ContentType,
            SizeBytes = a.SizeBytes,
            IsImage = a.IsImage,
            Url = $"/Chat/Attachment/{a.Id}"
        }).ToList()
    };
}