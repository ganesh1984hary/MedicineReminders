namespace MedicineReminders.Options;

public sealed class CaregiverAuthOptions
{
    public const string SectionName = "CaregiverAuth";

    public string Username { get; set; } = "caregiver";
    public string Password { get; set; } = "ChangeMe123!";
    public string DisplayName { get; set; } = "Primary Caregiver";
}
