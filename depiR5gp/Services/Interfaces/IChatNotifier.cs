using depiR5gp.ViewModels.Chat;

namespace depiR5gp.Services.Interfaces;

/// Pushes chat events to connected clients (implemented with SignalR in Hubs/SignalRChatNotifier.cs).
public interface IChatNotifier
{
    Task MessageSentAsync(ChatParticipants participants, ChatMessageVM message);
    Task MessagesDeliveredAsync(ChatParticipants participants, MessageStatusUpdateVM update);
    Task MessagesSeenAsync(ChatParticipants participants, MessageStatusUpdateVM update);
}