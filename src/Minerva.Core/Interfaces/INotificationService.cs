using Minerva.Core.Models;

namespace Minerva.Core.Interfaces;

public interface INotificationService
{
    Task AddAsync(Notification notification);
    Task<IReadOnlyList<Notification>> GetUnreadAsync();
    Task MarkReadAsync(int notificationId);
    Task DismissAsync(int notificationId);
    Task DismissAllAsync();
    event EventHandler<Notification>? NotificationAdded;
}
