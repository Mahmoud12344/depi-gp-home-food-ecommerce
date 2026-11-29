namespace depiR5gp.Services.Interfaces;

public interface IPresenceTracker
{
    void UserConnected(int userId, string connectionId);
    void UserDisconnected(int userId, string connectionId);
    bool IsOnline(int userId);
}