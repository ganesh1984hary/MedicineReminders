# Medicine Reminders for Elderly

This is a small ASP.NET Core application in C# for elderly medicine reminders with:

- scheduled medicine reminders
- local voice announcements on Windows
- WhatsApp messages through Twilio
- simple REST endpoints to manage reminders
- a Blazor caregiver dashboard
- caregiver login with cookie-based authentication
- patient reminder history tracking

## Features

- Stores reminders in `Data/reminders.json`
- Runs a background scheduler every few seconds
- Announces reminders using the Windows SAPI voice engine
- Sends WhatsApp reminders through Twilio's WhatsApp API
- Lets caregivers mark a dose as acknowledged
- Includes a browser dashboard for adding and managing reminders
- Protects the dashboard with a simple caregiver login
- Records create, update, acknowledge, delete, and notification history

## Project Structure

- `Program.cs` - API and dependency wiring
- `Components/Pages/Home.razor` - caregiver dashboard UI
- `Components/Pages/Login.razor` - caregiver sign-in page
- `Components/Pages/History.razor` - patient activity history view
- `Models/MedicineReminder.cs` - reminder model and validation
- `Models/ReminderHistoryEntry.cs` - audit/history model
- `Services/ReminderScheduler.cs` - background scheduler
- `Services/VoiceNotificationChannel.cs` - local spoken reminder
- `Services/WhatsAppNotificationChannel.cs` - Twilio WhatsApp sender
- `Services/JsonReminderRepository.cs` - JSON file storage
- `Services/JsonHistoryRepository.cs` - history storage

## Requirements

- Windows machine
- .NET 8 SDK
- Twilio account with WhatsApp enabled if you want WhatsApp delivery

## Run

```powershell
cd MedicineReminders
dotnet restore
dotnet run
```

The API will start on the default ASP.NET Core URL. Open:

- `GET /` for the Blazor caregiver dashboard
- `GET /login` for caregiver sign-in
- `GET /history` for patient reminder history
- `GET /api` for service info
- `GET /api/reminders`

## Configuration

Edit `appsettings.json`.

### Storage

```json
"Storage": {
  "ReminderFilePath": "Data/reminders.json",
  "HistoryFilePath": "Data/history.json"
}
```

### Scheduler

```json
"ReminderEngine": {
  "PollIntervalSeconds": 20,
  "SuppressionWindowMinutes": 1,
  "TimeZoneId": "India Standard Time"
}
```

### Twilio WhatsApp

```json
"Twilio": {
  "Enabled": true,
  "AccountSid": "ACxxxxxxxxxxxxxxxxxxxxxxxxxxxxx",
  "AuthToken": "your_auth_token",
  "FromWhatsAppNumber": "whatsapp:+14155238886"
}
```

Set `Enabled` to `false` if you only want voice reminders.

### Caregiver Login

```json
"CaregiverAuth": {
  "Username": "caregiver",
  "Password": "ChangeMe123!",
  "DisplayName": "Primary Caregiver"
}
```

Change these before using the app outside local testing. This is a lightweight demo login, not a full identity system.

## API Examples

### Create a reminder

```powershell
Invoke-RestMethod -Method Post `
  -Uri http://localhost:5000/api/reminders `
  -ContentType "application/json" `
  -Body '{
    "patientName": "Lakshmi",
    "name": "Diabetes Tablet",
    "dosage": "1 tablet after lunch",
    "timesOfDay": ["13:30"],
    "daysOfWeek": ["Monday","Tuesday","Wednesday","Thursday","Friday","Saturday","Sunday"],
    "whatsAppNumber": "whatsapp:+919999999999",
    "voiceEnabled": true,
    "whatsAppEnabled": true,
    "instructions": "Take with water.",
    "isActive": true
  }'
```

### Acknowledge a dose

```powershell
Invoke-RestMethod -Method Post `
  -Uri http://localhost:5000/api/reminders/{id}/acknowledge
```

## Notes

- Voice reminders use Windows PowerShell plus the built-in SAPI voice engine.
- WhatsApp sending uses Twilio's REST API over HTTPS.
- The dashboard is a simple Blazor Server-style UI hosted in the same app.
- History is stored locally in `Data/history.json`.
- This project was scaffolded in an environment without the .NET SDK, so compilation was not verified here.

## Good Next Steps

- replace demo login with ASP.NET Core Identity or Azure AD B2C
- add SMS fallback when WhatsApp is unavailable
- store reminders and history in SQL Server or SQLite
- add repeat escalation if a reminder is not acknowledged
