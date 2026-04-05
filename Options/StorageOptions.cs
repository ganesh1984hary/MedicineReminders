namespace MedicineReminders.Options;

public sealed class StorageOptions
{
    public const string SectionName = "Storage";

    public string ReminderFilePath { get; set; } = "Data/reminders.json";
    public string HistoryFilePath { get; set; } = "Data/history.json";
}
