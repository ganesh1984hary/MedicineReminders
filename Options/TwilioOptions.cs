namespace MedicineReminders.Options;

public sealed class TwilioOptions
{
    public const string SectionName = "Twilio";

    public bool Enabled { get; set; }
    public string AccountSid { get; set; } = string.Empty;
    public string AuthToken { get; set; } = string.Empty;
    public string FromWhatsAppNumber { get; set; } = "whatsapp:+14155238886";
}
