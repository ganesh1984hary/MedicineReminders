using MedicineReminders.Models;

namespace MedicineReminders.Services;

public interface IHistoryRepository
{
    Task<IReadOnlyList<ReminderHistoryEntry>> GetAllAsync(CancellationToken cancellationToken);
    Task AddAsync(ReminderHistoryEntry entry, CancellationToken cancellationToken);
}
