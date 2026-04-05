namespace MedicineReminders.Options;

public sealed class ReminderEngineOptions
{
    public const string SectionName = "ReminderEngine";

    public int PollIntervalSeconds { get; set; } = 20;
    public int SuppressionWindowMinutes { get; set; } = 1;
    public string TimeZoneId { get; set; } = "India Standard Time";
}
