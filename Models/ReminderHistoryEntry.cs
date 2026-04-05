namespace MedicineReminders.Models;

public sealed record ReminderHistoryEntry
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public Guid? ReminderId { get; init; }
    public string PatientName { get; init; } = string.Empty;
    public string MedicineName { get; init; } = string.Empty;
    public string Action { get; init; } = string.Empty;
    public string Details { get; init; } = string.Empty;
    public DateTimeOffset OccurredAtUtc { get; init; } = DateTimeOffset.UtcNow;
    public string PerformedBy { get; init; } = "System";
}
