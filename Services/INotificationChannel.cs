using MedicineReminders.Models;

namespace MedicineReminders.Services;

public interface INotificationChannel
{
    Task SendAsync(MedicineReminder reminder, DateTimeOffset nowLocal, CancellationToken cancellationToken);
}
