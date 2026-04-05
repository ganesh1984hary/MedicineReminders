using MedicineReminders.Models;

namespace MedicineReminders.Services;

public sealed class CompositeNotificationChannel(IEnumerable<INotificationChannel> channels) : INotificationChannel
{
    private readonly IReadOnlyList<INotificationChannel> _channels = channels.ToList();

    public async Task SendAsync(MedicineReminder reminder, DateTimeOffset nowLocal, CancellationToken cancellationToken)
    {
        foreach (var channel in _channels)
        {
            await channel.SendAsync(reminder, nowLocal, cancellationToken);
        }
    }
}
