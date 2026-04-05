using System.Text.Json;
using System.Text.Json.Serialization;
using MedicineReminders.Models;
using MedicineReminders.Options;
using Microsoft.Extensions.Options;

namespace MedicineReminders.Services;

public sealed class JsonReminderRepository : IReminderRepository
{
    private readonly JsonSerializerOptions _serializerOptions = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true
    };

    private readonly SemaphoreSlim _lock = new(1, 1);
    private readonly string _filePath;

    public JsonReminderRepository(IOptions<StorageOptions> storageOptions)
    {
        _serializerOptions.Converters.Add(new JsonStringEnumConverter());
        _filePath = Path.GetFullPath(storageOptions.Value.ReminderFilePath);
        var directory = Path.GetDirectoryName(_filePath);
        if (!string.IsNullOrWhiteSpace(directory))
        {
            Directory.CreateDirectory(directory);
        }

        if (!File.Exists(_filePath))
        {
            File.WriteAllText(_filePath, "[]");
        }
    }

    public async Task<IReadOnlyList<MedicineReminder>> GetAllAsync(CancellationToken cancellationToken)
    {
        await _lock.WaitAsync(cancellationToken);
        try
        {
            await using var stream = File.OpenRead(_filePath);
            var reminders = await JsonSerializer.DeserializeAsync<List<MedicineReminder>>(stream, _serializerOptions, cancellationToken);
            return reminders ?? [];
        }
        finally
        {
            _lock.Release();
        }
    }

    public async Task<MedicineReminder?> GetByIdAsync(Guid id, CancellationToken cancellationToken)
    {
        var reminders = await GetAllAsync(cancellationToken);
        return reminders.FirstOrDefault(r => r.Id == id);
    }

    public async Task UpsertAsync(MedicineReminder reminder, CancellationToken cancellationToken)
    {
        await _lock.WaitAsync(cancellationToken);
        try
        {
            var reminders = await ReadWithoutLockAsync(cancellationToken);
            var existingIndex = reminders.FindIndex(r => r.Id == reminder.Id);
            if (existingIndex >= 0)
            {
                reminders[existingIndex] = reminder;
            }
            else
            {
                reminders.Add(reminder);
            }

            await WriteWithoutLockAsync(reminders, cancellationToken);
        }
        finally
        {
            _lock.Release();
        }
    }

    public async Task<bool> DeleteAsync(Guid id, CancellationToken cancellationToken)
    {
        await _lock.WaitAsync(cancellationToken);
        try
        {
            var reminders = await ReadWithoutLockAsync(cancellationToken);
            var removed = reminders.RemoveAll(r => r.Id == id) > 0;
            if (!removed)
            {
                return false;
            }

            await WriteWithoutLockAsync(reminders, cancellationToken);
            return true;
        }
        finally
        {
            _lock.Release();
        }
    }

    private async Task<List<MedicineReminder>> ReadWithoutLockAsync(CancellationToken cancellationToken)
    {
        await using var stream = File.Open(_filePath, FileMode.Open, FileAccess.Read, FileShare.Read);
        var reminders = await JsonSerializer.DeserializeAsync<List<MedicineReminder>>(stream, _serializerOptions, cancellationToken);
        return reminders ?? [];
    }

    private async Task WriteWithoutLockAsync(List<MedicineReminder> reminders, CancellationToken cancellationToken)
    {
        await using var stream = File.Open(_filePath, FileMode.Create, FileAccess.Write, FileShare.None);
        await JsonSerializer.SerializeAsync(stream, reminders, _serializerOptions, cancellationToken);
    }
}
