using System.Text.Json;
using System.Text.Json.Serialization;
using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using MedicineReminders.Components;
using MedicineReminders.Models;
using MedicineReminders.Options;
using MedicineReminders.Services;

var builder = WebApplication.CreateBuilder(args);

builder.Services.Configure<StorageOptions>(
    builder.Configuration.GetSection(StorageOptions.SectionName));
builder.Services.Configure<TwilioOptions>(
    builder.Configuration.GetSection(TwilioOptions.SectionName));
builder.Services.Configure<ReminderEngineOptions>(
    builder.Configuration.GetSection(ReminderEngineOptions.SectionName));
builder.Services.Configure<CaregiverAuthOptions>(
    builder.Configuration.GetSection(CaregiverAuthOptions.SectionName));

builder.Services.ConfigureHttpJsonOptions(options =>
{
    options.SerializerOptions.PropertyNamingPolicy = JsonNamingPolicy.CamelCase;
    options.SerializerOptions.WriteIndented = true;
    options.SerializerOptions.Converters.Add(new JsonStringEnumConverter());
});

builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();

builder.Services.AddCascadingAuthenticationState();
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.LoginPath = "/login";
        options.AccessDeniedPath = "/login";
        options.Cookie.Name = "MedicineReminders.Auth";
    });
builder.Services.AddAuthorization();

builder.Services.AddSingleton<IReminderRepository, JsonReminderRepository>();
builder.Services.AddSingleton<IHistoryRepository, JsonHistoryRepository>();
builder.Services.AddSingleton<HistoryWriter>();
builder.Services.AddSingleton<VoiceNotificationChannel>();
builder.Services.AddHttpClient<WhatsAppNotificationChannel>();
builder.Services.AddSingleton<INotificationChannel>(serviceProvider =>
{
    var channels = new INotificationChannel[]
    {
        serviceProvider.GetRequiredService<VoiceNotificationChannel>(),
        serviceProvider.GetRequiredService<WhatsAppNotificationChannel>()
    };

    return new CompositeNotificationChannel(channels);
});

builder.Services.AddHostedService<ReminderScheduler>();

var app = builder.Build();

app.UseStaticFiles();
app.UseAntiforgery();
app.UseAuthentication();
app.UseAuthorization();

app.MapGet("/api", () => Results.Ok(new
{
    service = "Medicine Reminders",
    status = "running",
    endpoints = new[]
    {
        "GET /api/reminders",
        "GET /api/reminders/{id}",
        "POST /api/reminders",
        "PUT /api/reminders/{id}",
        "DELETE /api/reminders/{id}",
        "POST /api/reminders/{id}/acknowledge"
    }
}))
    .RequireAuthorization();

app.MapPost("/account/login", async (
    HttpContext httpContext,
    IOptions<CaregiverAuthOptions> authOptions,
    [FromForm] LoginRequest request) =>
{
    var auth = authOptions.Value;
    if (!string.Equals(request.Username, auth.Username, StringComparison.Ordinal) ||
        !string.Equals(request.Password, auth.Password, StringComparison.Ordinal))
    {
        return Results.Redirect("/login?error=1");
    }

    var claims = new List<Claim>
    {
        new(ClaimTypes.Name, auth.DisplayName),
        new(ClaimTypes.NameIdentifier, auth.Username),
        new("display_name", auth.DisplayName)
    };

    var identity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
    var principal = new ClaimsPrincipal(identity);
    await httpContext.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, principal);
    return Results.Redirect("/");
})
    .AllowAnonymous()
    .DisableAntiforgery();

app.MapPost("/account/logout", async (HttpContext httpContext) =>
{
    await httpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
    return Results.Redirect("/login");
})
    .DisableAntiforgery();

app.MapGet("/api/reminders", async (IReminderRepository repository, CancellationToken cancellationToken) =>
{
    var reminders = await repository.GetAllAsync(cancellationToken);
    return Results.Ok(reminders.OrderBy(r => r.Name).ThenBy(r => r.PrimaryTimeOfDay));
})
    .RequireAuthorization();

app.MapGet("/api/reminders/{id:guid}", async (Guid id, IReminderRepository repository, CancellationToken cancellationToken) =>
{
    var reminder = await repository.GetByIdAsync(id, cancellationToken);
    return reminder is null ? Results.NotFound() : Results.Ok(reminder);
})
    .RequireAuthorization();

app.MapPost("/api/reminders", async (
    MedicineReminder reminder,
    IReminderRepository repository,
    HistoryWriter historyWriter,
    HttpContext httpContext,
    CancellationToken cancellationToken) =>
{
    var validationError = reminder.Validate();
    if (validationError is not null)
    {
        return Results.ValidationProblem(new Dictionary<string, string[]>
        {
            ["reminder"] = new[] { validationError }
        });
    }

    var created = reminder with
    {
        Id = reminder.Id == Guid.Empty ? Guid.NewGuid() : reminder.Id,
        CreatedAtUtc = DateTimeOffset.UtcNow
    };

    await repository.UpsertAsync(created, cancellationToken);
    await historyWriter.RecordAsync("Created", created, $"Reminder created for {created.PrimaryTimeOfDay}.", HistoryWriter.GetActor(httpContext.User), cancellationToken);
    return Results.Created($"/api/reminders/{created.Id}", created);
})
    .RequireAuthorization();

app.MapPut("/api/reminders/{id:guid}", async (
    Guid id,
    MedicineReminder reminder,
    IReminderRepository repository,
    HistoryWriter historyWriter,
    HttpContext httpContext,
    CancellationToken cancellationToken) =>
{
    var existing = await repository.GetByIdAsync(id, cancellationToken);
    if (existing is null)
    {
        return Results.NotFound();
    }

    var updated = reminder with
    {
        Id = id,
        CreatedAtUtc = existing.CreatedAtUtc
    };

    var validationError = updated.Validate();
    if (validationError is not null)
    {
        return Results.ValidationProblem(new Dictionary<string, string[]>
        {
            ["reminder"] = new[] { validationError }
        });
    }

    await repository.UpsertAsync(updated, cancellationToken);
    await historyWriter.RecordAsync("Updated", updated, $"Reminder schedule updated to {string.Join(", ", updated.TimesOfDay)}.", HistoryWriter.GetActor(httpContext.User), cancellationToken);
    return Results.Ok(updated);
})
    .RequireAuthorization();

app.MapDelete("/api/reminders/{id:guid}", async (
    Guid id,
    IReminderRepository repository,
    HistoryWriter historyWriter,
    HttpContext httpContext,
    CancellationToken cancellationToken) =>
{
    var reminder = await repository.GetByIdAsync(id, cancellationToken);
    var deleted = await repository.DeleteAsync(id, cancellationToken);
    if (!deleted || reminder is null)
    {
        return Results.NotFound();
    }

    await historyWriter.RecordAsync("Deleted", reminder, "Reminder removed from schedule.", HistoryWriter.GetActor(httpContext.User), cancellationToken);
    return Results.NoContent();
})
    .RequireAuthorization();

app.MapPost("/api/reminders/{id:guid}/acknowledge", async (
    Guid id,
    IReminderRepository repository,
    HistoryWriter historyWriter,
    HttpContext httpContext,
    CancellationToken cancellationToken) =>
{
    var reminder = await repository.GetByIdAsync(id, cancellationToken);
    if (reminder is null)
    {
        return Results.NotFound();
    }

    var updated = reminder with
    {
        LastAcknowledgedAtUtc = DateTimeOffset.UtcNow
    };

    await repository.UpsertAsync(updated, cancellationToken);
    await historyWriter.RecordAsync("Acknowledged", updated, "Dose acknowledged by caregiver.", HistoryWriter.GetActor(httpContext.User), cancellationToken);
    return Results.Ok(updated);
})
    .RequireAuthorization();

app.MapGet("/api/history", async (IHistoryRepository repository, CancellationToken cancellationToken) =>
{
    var history = await repository.GetAllAsync(cancellationToken);
    return Results.Ok(history.OrderByDescending(item => item.OccurredAtUtc));
})
    .RequireAuthorization();

app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();

app.Run();

public sealed record LoginRequest(string Username, string Password);
