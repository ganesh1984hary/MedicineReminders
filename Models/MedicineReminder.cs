namespace MedicineReminders.Models;

public sealed record MedicineReminder
{
    public Guid Id { get; init; }
    public string PatientName { get; init; } = string.Empty;
    public string Name { get; init; } = string.Empty;
    public string Dosage { get; init; } = string.Empty;
    public List<string> TimesOfDay { get; init; } = [];
    public List<DayOfWeek> DaysOfWeek { get; init; } = [];
    public string WhatsAppNumber { get; init; } = string.Empty;
    public bool VoiceEnabled { get; init; } = true;
    public bool WhatsAppEnabled { get; init; } = true;
    public string Instructions { get; init; } = string.Empty;
    public bool IsActive { get; init; } = true;
    public DateTimeOffset CreatedAtUtc { get; init; }
    public DateTimeOffset? LastNotifiedAtUtc { get; init; }
    public DateTimeOffset? LastAcknowledgedAtUtc { get; init; }

    public string PrimaryTimeOfDay => TimesOfDay.FirstOrDefault() ?? "00:00";

    public string BuildSpokenMessage()
    {
        var patient = string.IsNullOrWhiteSpace(PatientName) ? "Patient" : PatientName;
        var extra = string.IsNullOrWhiteSpace(Instructions) ? string.Empty : $" {Instructions}";
        return $"Hello {patient}. This is your medicine reminder. Please take {Name}, {Dosage}.{extra}";
    }

    public string BuildWhatsAppMessage(DateTimeOffset nowLocal)
    {
        var patient = string.IsNullOrWhiteSpace(PatientName) ? "there" : PatientName;
        return
            $"Hello {patient}, this is your medicine reminder for {nowLocal:hh:mm tt}.\n" +
            $"Medicine: {Name}\n" +
            $"Dose: {Dosage}\n" +
            $"{(string.IsNullOrWhiteSpace(Instructions) ? string.Empty : $"Instructions: {Instructions}\n")}" +
            "Please reply after taking it.";
    }

    public bool IsDueAt(DateTimeOffset localNow)
    {
        if (!IsActive || TimesOfDay.Count == 0 || DaysOfWeek.Count == 0)
        {
            return false;
        }

        if (!DaysOfWeek.Contains(localNow.DayOfWeek))
        {
            return false;
        }

        var currentTime = TimeOnly.FromDateTime(localNow.DateTime);
        foreach (var candidate in TimesOfDay)
        {
            if (TimeOnly.TryParse(candidate, out var time) && time.Hour == currentTime.Hour && time.Minute == currentTime.Minute)
            {
                return true;
            }
        }

        return false;
    }

    public string? Validate()
    {
        if (string.IsNullOrWhiteSpace(PatientName))
        {
            return "PatientName is required.";
        }

        if (string.IsNullOrWhiteSpace(Name))
        {
            return "Name is required.";
        }

        if (string.IsNullOrWhiteSpace(Dosage))
        {
            return "Dosage is required.";
        }

        if (TimesOfDay.Count == 0 || TimesOfDay.Any(t => !TimeOnly.TryParse(t, out _)))
        {
            return "TimesOfDay must contain one or more values in HH:mm format.";
        }

        if (DaysOfWeek.Count == 0)
        {
            return "DaysOfWeek must contain at least one day.";
        }

        if (WhatsAppEnabled && string.IsNullOrWhiteSpace(WhatsAppNumber))
        {
            return "WhatsAppNumber is required when WhatsAppEnabled is true.";
        }

        return null;
    }
}
