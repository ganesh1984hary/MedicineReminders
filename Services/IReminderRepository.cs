using MedicineReminders.Models;

namespace MedicineReminders.Services;

public interface IReminderRepository
{
    Task<IReadOnlyList<MedicineReminder>> GetAllAsync(CancellationToken cancellationToken);
    Task<MedicineReminder?> GetByIdAsync(Guid id, CancellationToken cancellationToken);
    Task UpsertAsync(MedicineReminder reminder, CancellationToken cancellationToken);
    Task<bool> DeleteAsync(Guid id, CancellationToken cancellationToken);
}
