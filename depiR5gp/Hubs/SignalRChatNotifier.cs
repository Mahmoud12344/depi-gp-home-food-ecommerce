using depiR5gp.Services.Interfaces;
using depiR5gp.ViewModels.Chat;
using Microsoft.AspNetCore.SignalR;

namespace depiR5gp.Hubs;

public class SignalRChatNotifier(IHubContext<ChatHub> hubContext) : IChatNotifier
{
    public Task MessageSentAsync(ChatParticipants participants, ChatMessageVM message) =>
        BroadcastAsync(participants, ChatHubEvents.ReceiveMessage, message);

    public Task MessagesDeliveredAsync(ChatParticipants participants, MessageStatusUpdateVM update) =>
        BroadcastAsync(participants, ChatHubEvents.MessagesDelivered, update);

    public Task MessagesSeenAsync(ChatParticipants participants, MessageStatusUpdateVM update) =>
        BroadcastAsync(participants, ChatHubEvents.MessagesSeen, update);

    // Both participants (all their tabs/devices) + any admin currently watching this conversation.
    private Task BroadcastAsync(ChatParticipants p, string eventName, object payload)
    {
        string[] users = [p.CustomerUserId.ToString(), p.ChefUserId.ToString()];

        return Task.WhenAll(
            hubContext.Clients.Users(users).SendAsync(eventName, payload),
            hubContext.Clients.Group(ChatHub.AdminGroup(p.ConversationId)).SendAsync(eventName, payload));
    }
}