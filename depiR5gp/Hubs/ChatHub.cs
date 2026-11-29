using depiR5gp.Models.Users;
using depiR5gp.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;

namespace depiR5gp.Hubs;

[Authorize]
public class ChatHub(IChatService chatService, IPresenceTracker presence, ILogger<ChatHub> logger) : Hub
{
    private const string JoinedKey = "joined-conversations";

    public static string AdminGroup(int conversationId) => $"admin-watch-{conversationId}";

    // Context.UserIdentifier = NameIdentifier claim = AppUser.Id (set by ASP.NET Identity)
    private int CurrentUserId =>
        int.TryParse(Context.UserIdentifier, out int id) ? id : throw new HubException("Unauthorized.");

    // conversationId -> the other participant's userId (filled after JoinConversation succeeds)
    private Dictionary<int, int> JoinedConversations
    {
        get
        {
            Dictionary<int, int>? joined = null;
            if (Context.Items.TryGetValue(JoinedKey, out var existing))
                joined = existing as Dictionary<int, int>;

            if (joined is null)
            {
                joined = new Dictionary<int, int>();
                Context.Items[JoinedKey] = joined;
            }
            return joined;
        }
    }

    public override async Task OnConnectedAsync()
    {
        presence.UserConnected(CurrentUserId, Context.ConnectionId);

        try
        {
            // Everything sent to this user while they were offline is now "Delivered".
            await chatService.MarkDeliveredForUserAsync(CurrentUserId);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Could not mark messages delivered for user {UserId}", Context.UserIdentifier);
        }

        await base.OnConnectedAsync();
    }

    public override Task OnDisconnectedAsync(Exception? exception)
    {
        presence.UserDisconnected(CurrentUserId, Context.ConnectionId);
        return base.OnDisconnectedAsync(exception);
    }

    /// Client calls this when it opens a conversation (authorizes typing + seen for that thread).
    public async Task JoinConversation(int conversationId)
    {
        var participants = await chatService.GetParticipantsAsync(conversationId, CurrentUserId)
            ?? throw new HubException("Conversation not found.");

        JoinedConversations[conversationId] = participants.OtherUserId(CurrentUserId);
    }

    public Task SendMessage(int conversationId, string text) =>
        Execute(() => chatService.SendMessageAsync(CurrentUserId, conversationId, text));

    public Task MarkSeen(int conversationId) =>
        Execute(() => chatService.MarkSeenAsync(CurrentUserId, conversationId));

    public async Task Typing(int conversationId, bool isTyping)
    {
        if (!JoinedConversations.TryGetValue(conversationId, out int otherUserId)) return;

        await Clients.User(otherUserId.ToString()).SendAsync(
            ChatHubEvents.UserTyping,
            new { conversationId, userId = CurrentUserId, isTyping });
    }

    [Authorize(Roles = AppRoles.Admin)]
    public async Task WatchConversation(int conversationId)
    {
        if (!await chatService.ConversationExistsAsync(conversationId))
            throw new HubException("Conversation not found.");

        await Groups.AddToGroupAsync(Context.ConnectionId, AdminGroup(conversationId));
    }

    [Authorize(Roles = AppRoles.Admin)]
    public Task UnwatchConversation(int conversationId) =>
        Groups.RemoveFromGroupAsync(Context.ConnectionId, AdminGroup(conversationId));

    // Only ChatException messages are safe to expose; anything else stays a generic hub error.
    private static async Task Execute(Func<Task> action)
    {
        try { await action(); }
        catch (ChatException ex) { throw new HubException(ex.Message); }
    }
}