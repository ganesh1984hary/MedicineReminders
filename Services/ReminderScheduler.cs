using MedicineReminders.Models;
using MedicineReminders.Options;
using Microsoft.Extensions.Options;

namespace MedicineReminders.Services;

public sealed class ReminderScheduler(
    IReminderRepository repository,
    HistoryWriter historyWriter,
    INotificationChannel notificationChannel,
    IOptions<ReminderEngineOptions> engineOptions,
    ILogger<ReminderScheduler> logger) : BackgroundService
{
    private readonly IReminderRepository _repository = repository;
    private readonly HistoryWriter _historyWriter = historyWriter;
    private readonly INotificationChannel _notificationChannel = notificationChannel;
    private readonly ReminderEngineOptions _options = engineOptions.Value;
    private readonly ILogger<ReminderScheduler> _logger = logger;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var timeZone = ResolveTimeZone(_options.TimeZoneId);
        var interval = TimeSpan.FromSeconds(Math.Max(5, _options.PollIntervalSeconds));
        _logger.LogInformation("Reminder scheduler started using timezone {TimeZoneId}", timeZone.Id);

        while (!stoppingToken.IsCancellationRequested)
        {
            await ProcessTickAsync(timeZone, stoppingToken);
            try
            {
                await Task.Delay(interval, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
        }
    }

    private async Task ProcessTickAsync(TimeZoneInfo timeZone, CancellationToken cancellationToken)
    {
        var utcNow = DateTimeOffset.UtcNow;
        var localNow = TimeZoneInfo.ConvertTime(utcNow, timeZone);
        var reminders = await _repository.GetAllAsync(cancellationToken);

        foreach (var reminder in reminders.Where(r => r.IsDueAt(localNow)))
        {
            if (ShouldSuppress(reminder, utcNow))
            {
                continue;
            }

            await _notificationChannel.SendAsync(reminder, localNow, cancellationToken);
            var updated = reminder with
            {
                LastNotifiedAtUtc = utcNow
            };

            await _repository.UpsertAsync(updated, cancellationToken);
            await _historyWriter.RecordAsync("Notified", updated, $"Reminder sent for {localNow:hh:mm tt}.", "System", cancellationToken);
        }
    }

    private bool ShouldSuppress(MedicineReminder reminder, DateTimeOffset utcNow)
    {
        if (reminder.LastNotifiedAtUtc is null)
        {
            return false;
        }

        var minutesSinceLastNotification = utcNow - reminder.LastNotifiedAtUtc.Value;
        return minutesSinceLastNotification < TimeSpan.FromMinutes(Math.Max(1, _options.SuppressionWindowMinutes));
    }

    private TimeZoneInfo ResolveTimeZone(string timeZoneId)
    {
        try
        {
            return TimeZoneInfo.FindSystemTimeZoneById(timeZoneId);
        }
        catch
        {
            _logger.LogWarning("Falling back to local timezone because {TimeZoneId} was not found.", timeZoneId);
            return TimeZoneInfo.Local;
        }
    }
}
