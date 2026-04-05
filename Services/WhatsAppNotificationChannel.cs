using System.Net.Http.Headers;
using System.Text;
using MedicineReminders.Models;
using MedicineReminders.Options;
using Microsoft.Extensions.Options;

namespace MedicineReminders.Services;

public sealed class WhatsAppNotificationChannel(
    HttpClient httpClient,
    IOptions<TwilioOptions> twilioOptions,
    ILogger<WhatsAppNotificationChannel> logger) : INotificationChannel
{
    private readonly HttpClient _httpClient = httpClient;
    private readonly TwilioOptions _options = twilioOptions.Value;
    private readonly ILogger<WhatsAppNotificationChannel> _logger = logger;

    public async Task SendAsync(MedicineReminder reminder, DateTimeOffset nowLocal, CancellationToken cancellationToken)
    {
        if (!reminder.WhatsAppEnabled)
        {
            return;
        }

        if (!_options.Enabled)
        {
            _logger.LogInformation("WhatsApp sending skipped because Twilio is disabled.");
            return;
        }

        if (string.IsNullOrWhiteSpace(_options.AccountSid) ||
            string.IsNullOrWhiteSpace(_options.AuthToken) ||
            string.IsNullOrWhiteSpace(_options.FromWhatsAppNumber) ||
            string.IsNullOrWhiteSpace(reminder.WhatsAppNumber))
        {
            _logger.LogWarning("WhatsApp sending skipped because Twilio credentials or target number are missing.");
            return;
        }

        var url = $"https://api.twilio.com/2010-04-01/Accounts/{_options.AccountSid}/Messages.json";
        var request = new HttpRequestMessage(HttpMethod.Post, url);
        var auth = Convert.ToBase64String(Encoding.ASCII.GetBytes($"{_options.AccountSid}:{_options.AuthToken}"));
        request.Headers.Authorization = new AuthenticationHeaderValue("Basic", auth);
        request.Content = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["From"] = _options.FromWhatsAppNumber,
            ["To"] = reminder.WhatsAppNumber,
            ["Body"] = reminder.BuildWhatsAppMessage(nowLocal)
        });

        try
        {
            var response = await _httpClient.SendAsync(request, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                var body = await response.Content.ReadAsStringAsync(cancellationToken);
                _logger.LogWarning(
                    "WhatsApp send failed for {ReminderId}. Status: {StatusCode}. Body: {Body}",
                    reminder.Id,
                    (int)response.StatusCode,
                    body);
                return;
            }

            _logger.LogInformation("WhatsApp reminder sent to {Number}", reminder.WhatsAppNumber);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "WhatsApp reminder failed for {ReminderId}", reminder.Id);
        }
    }
}
