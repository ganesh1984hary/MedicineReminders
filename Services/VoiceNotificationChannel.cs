using System.Diagnostics;
using MedicineReminders.Models;

namespace MedicineReminders.Services;

public sealed class VoiceNotificationChannel(ILogger<VoiceNotificationChannel> logger) : INotificationChannel
{
    public async Task SendAsync(MedicineReminder reminder, DateTimeOffset nowLocal, CancellationToken cancellationToken)
    {
        if (!reminder.VoiceEnabled)
        {
            return;
        }

        var escapedMessage = reminder.BuildSpokenMessage().Replace("'", "''");
        var startInfo = new ProcessStartInfo
        {
            FileName = "powershell",
            Arguments = $"-NoProfile -Command \"$voice = New-Object -ComObject SAPI.SpVoice; $voice.Speak('{escapedMessage}')\"",
            CreateNoWindow = true,
            UseShellExecute = false
        };

        try
        {
            using var process = Process.Start(startInfo);
            if (process is null)
            {
                logger.LogWarning("Unable to start voice process for reminder {ReminderId}", reminder.Id);
                return;
            }

            await process.WaitForExitAsync(cancellationToken);
            logger.LogInformation("Voice reminder completed for {ReminderName}", reminder.Name);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Voice reminder failed for {ReminderId}", reminder.Id);
        }
    }
}
