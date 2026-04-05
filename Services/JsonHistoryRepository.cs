using System.Text.Json;
using MedicineReminders.Models;
using MedicineReminders.Options;
using Microsoft.Extensions.Options;

namespace MedicineReminders.Services;

public sealed class JsonHistoryRepository : IHistoryRepository
{
    private readonly JsonSerializerOptions _serializerOptions = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true
    };

    private readonly SemaphoreSlim _lock = new(1, 1);
    private readonly string _filePath;

    public JsonHistoryRepository(IOptions<StorageOptions> storageOptions)
    {
        _filePath = Path.GetFullPath(storageOptions.Value.HistoryFilePath);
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

    public async Task<IReadOnlyList<ReminderHistoryEntry>> GetAllAsync(CancellationToken cancellationToken)
    {
        await _lock.WaitAsync(cancellationToken);
        try
        {
            await using var stream = File.OpenRead(_filePath);
            var entries = await JsonSerializer.DeserializeAsync<List<ReminderHistoryEntry>>(stream, _serializerOptions, cancellationToken);
            return entries ?? [];
        }
        finally
        {
            _lock.Release();
        }
    }

    public async Task AddAsync(ReminderHistoryEntry entry, CancellationToken cancellationToken)
    {
        await _lock.WaitAsync(cancellationToken);
        try
        {
            List<ReminderHistoryEntry> entries;
            await using (var readStream = File.Open(_filePath, FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                entries = await JsonSerializer.DeserializeAsync<List<ReminderHistoryEntry>>(readStream, _serializerOptions, cancellationToken) ?? [];
            }

            entries.Add(entry);
            entries = entries
                .OrderByDescending(item => item.OccurredAtUtc)
                .Take(500)
                .ToList();

            await using var writeStream = File.Open(_filePath, FileMode.Create, FileAccess.Write, FileShare.None);
            await JsonSerializer.SerializeAsync(writeStream, entries, _serializerOptions, cancellationToken);
        }
        finally
        {
            _lock.Release();
        }
    }
}
