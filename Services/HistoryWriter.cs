using System.Security.Claims;
using MedicineReminders.Models;

namespace MedicineReminders.Services;

public sealed class HistoryWriter(IHistoryRepository repository)
{
    private readonly IHistoryRepository _repository = repository;

    public Task RecordAsync(
        string action,
        MedicineReminder reminder,
        string details,
        string performedBy,
        CancellationToken cancellationToken)
    {
        return _repository.AddAsync(new ReminderHistoryEntry
        {
            ReminderId = reminder.Id,
            PatientName = reminder.PatientName,
            MedicineName = reminder.Name,
            Action = action,
            Details = details,
            PerformedBy = string.IsNullOrWhiteSpace(performedBy) ? "System" : performedBy,
            OccurredAtUtc = DateTimeOffset.UtcNow
        }, cancellationToken);
    }

    public static string GetActor(ClaimsPrincipal user)
    {
        return user.Identity?.Name ?? user.FindFirst("display_name")?.Value ?? "Caregiver";
    }
}
