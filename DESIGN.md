# Design Doc

## Title

Real-Time Medicine Reminder System for Elderly with Voice + WhatsApp + Caregiver Dashboard

## Status

Proposed design based on the current implementation in `Program.cs` and the services under `Services/`.

## Goals

- Deliver medicine reminders to elderly patients at the right time.
- Support local voice alerts for in-home setups on Windows.
- Send WhatsApp reminders in near real time.
- Let caregivers manage schedules through a simple web UI.
- Track reminder activity and acknowledgements for caregiving visibility.

## Non-Goals

- Full hospital-grade EHR integration.
- Advanced clinical workflow rules.
- Multi-tenant enterprise identity.
- Guaranteed exactly-once delivery across distributed regions.

## 1. Overview

The system is a C# ASP.NET Core application with:

- A caregiver-facing Blazor UI.
- REST APIs for reminder management.
- A background scheduler that checks due reminders.
- Notification channels for voice and WhatsApp.
- File-based persistence for reminders and history.
- Lightweight caregiver authentication.

At a high level, caregivers create reminder schedules, the scheduler evaluates due reminders, and notifications are sent through configured channels. Each important action is written to history for later review.

## 2. Requirements

### Functional

- Create, edit, delete, activate, and deactivate reminders.
- Define reminder times and days of week.
- Send voice reminders locally on Windows.
- Send WhatsApp reminders to patients or caregivers.
- Allow caregivers to acknowledge doses.
- Show patient reminder history.
- Require caregiver login before accessing the dashboard.

### Non-Functional

- Low operational complexity for home or small clinic use.
- Fast enough for minute-level medicine schedules.
- Recover cleanly after restarts.
- Be understandable and maintainable by a small team.
- Degrade gracefully if WhatsApp fails.

## 3. Current Architecture

```mermaid
flowchart LR
    CG["Caregiver Browser"] --> UI["Blazor UI"]
    UI --> API["ASP.NET Core API"]
    API --> RR["Reminder Repository"]
    API --> HR["History Repository"]

    SCH["Background Scheduler"] --> RR
    SCH --> NC["Notification Dispatcher"]
    NC --> VOICE["Windows Voice"]
    NC --> WA["WhatsApp via Twilio"]

    RR --> RF["reminders.json"]
    HR --> HF["history.json"]
```

### Main Components

- `Program.cs` - app startup, APIs, auth, and route wiring
- `Services/ReminderScheduler.cs` - due reminder detection
- `Services/WhatsAppNotificationChannel.cs` - Twilio WhatsApp sender
- `Services/VoiceNotificationChannel.cs` - Windows voice delivery
- `Services/JsonReminderRepository.cs` - JSON reminder storage
- `Services/JsonHistoryRepository.cs` - JSON history storage
- `Components/Pages/Home.razor` - caregiver dashboard
- `Components/Pages/History.razor` - patient activity history
- `Components/Pages/Login.razor` - caregiver login screen

## 4. End-to-End Flows

### Reminder Creation

```mermaid
sequenceDiagram
    participant C as Caregiver
    participant B as Blazor UI
    participant A as API
    participant R as Reminder Store
    participant H as History Store

    C->>B: Submit reminder form
    B->>A: Create reminder
    A->>R: Save reminder
    A->>H: Record "Created"
    A-->>B: Success
```

### Real-Time Notification

```mermaid
sequenceDiagram
    participant S as Scheduler
    participant R as Reminder Store
    participant N as Notification Dispatcher
    participant W as WhatsApp
    participant V as Voice
    participant H as History Store

    S->>R: Load active reminders
    S->>S: Evaluate due reminders
    S->>N: Send notification
    alt WhatsApp enabled
        N->>W: POST message
    end
    alt Voice enabled
        N->>V: Speak locally
    end
    S->>R: Update LastNotifiedAtUtc
    S->>H: Record "Notified"
```

### Acknowledgement

```mermaid
sequenceDiagram
    participant C as Caregiver
    participant B as Blazor UI
    participant R as Reminder Store
    participant H as History Store

    C->>B: Click acknowledge
    B->>R: Update LastAcknowledgedAtUtc
    B->>H: Record "Acknowledged"
```

## 5. Data Model

### MedicineReminder

- `Id`
- `PatientName`
- `Name`
- `Dosage`
- `TimesOfDay[]`
- `DaysOfWeek[]`
- `WhatsAppNumber`
- `VoiceEnabled`
- `WhatsAppEnabled`
- `Instructions`
- `IsActive`
- `CreatedAtUtc`
- `LastNotifiedAtUtc`
- `LastAcknowledgedAtUtc`

### ReminderHistoryEntry

- `Id`
- `ReminderId`
- `PatientName`
- `MedicineName`
- `Action`
- `Details`
- `OccurredAtUtc`
- `PerformedBy`

### Why This Model

- Simple enough for file storage and UI binding.
- Supports both operations and audit history.
- Easy to migrate later to SQL tables.

## 6. Real-Time WhatsApp Design

"Real time" here means near-immediate delivery after a reminder becomes due. In the current design:

- The scheduler polls on a configured interval.
- Due reminders are detected at minute precision.
- WhatsApp messages are sent immediately through Twilio HTTP calls.

### Current Latency

- Roughly bounded by `PollIntervalSeconds` plus provider latency.
- With `PollIntervalSeconds = 5`, average scheduler delay is about 0 to 5 seconds before send starts.

### Why Polling Was Chosen

- Very simple operational model.
- No external job infrastructure.
- Good enough for minute-based medicine reminders in small deployments.

## 7. Authentication Design

Current caregiver auth uses a single configured username and password with cookie authentication.

### Pros

- Very easy to set up.
- No external identity dependency.
- Fits prototype or family-caregiver deployments.

### Cons

- Not appropriate for multi-user or regulated production environments.
- Credentials in config are operationally weak.
- No password reset, MFA, audit policy, or role separation.

### Recommended Next Step

- Replace with ASP.NET Core Identity, Entra ID, Auth0, or similar for production.

## 8. Trade-Offs

### File Storage vs Database

- File storage pros:
  - Minimal setup
  - Easy local development
  - Good for demos and single-node installs
- File storage cons:
  - Weak concurrency story
  - Harder querying and reporting
  - Riskier recovery at scale

### Polling Scheduler vs Job Scheduler

- Polling pros:
  - Simple
  - Few moving parts
  - Easy to reason about
- Polling cons:
  - Not exact second-level scheduling
  - Repeated scans become wasteful as reminder count grows
  - Harder to distribute safely across many nodes

### Direct Twilio HTTP vs SDK

- Direct HTTP pros:
  - Fewer dependencies
  - Transparent behavior
  - Easy to mock and test
- Direct HTTP cons:
  - Less ergonomic
  - Manual auth and payload handling
  - Easier to miss provider helper features

### Voice in App vs Dedicated Local Agent

- In-app pros:
  - Very easy for a home PC setup
  - No extra components
- In-app cons:
  - Tied to Windows host
  - Won't work in Linux-only hosting
  - Hard to separate local device concerns from server concerns

## 9. Scale Considerations

### Current Fit

Best for:

- Single household
- Small clinic
- A few dozen to low hundreds of reminders
- Single app instance

### Pressure Points As Scale Grows

- JSON file reads and writes on every operation.
- Full-scan due evaluation across all reminders.
- Single-process scheduler can become a bottleneck.
- Duplicate notifications if multiple app instances run simultaneously.
- History files can grow indefinitely without archival.

### Approximate Scaling Path

1. Small scale
   - JSON files
   - single node
   - polling every 5 to 20 seconds

2. Medium scale
   - SQLite or SQL Server
   - indexed reminders
   - durable history storage
   - structured retries
   - Twilio delivery webhooks

3. Larger scale
   - Quartz.NET or Hangfire scheduling
   - distributed lock or leader election
   - worker tier for notifications
   - idempotency keys and delivery state machine
   - observability dashboards and alerting

## 10. Failure Modes and Mitigations

### Twilio API Failure

- Risk:
  - Message not sent
- Mitigation:
  - Retry with backoff
  - Log failure reason
  - Show failed status in caregiver UI
  - Optional SMS fallback

### App Restart Near Due Time

- Risk:
  - Missed reminder
- Mitigation:
  - On startup, check recent missed windows
  - Replay reminders due in the last few minutes if not acknowledged

### Multiple App Instances

- Risk:
  - Duplicate WhatsApp sends
- Mitigation:
  - Move to DB-backed leasing or distributed lock
  - Add notification idempotency records

### File Corruption

- Risk:
  - Reminders or history unavailable
- Mitigation:
  - Atomic writes
  - Backups
  - Migrate to database

### Local Voice Unavailable

- Risk:
  - No spoken alert
- Mitigation:
  - Treat voice and WhatsApp independently
  - Log channel-level success or failure separately

## 11. Security Considerations

### Current Security Posture

- Cookie auth for caregiver pages and APIs.
- No transport-specific secrets management beyond config.
- Twilio credentials stored in app config.

### Gaps

- Demo credentials are not production safe.
- Secrets should move to environment variables, user secrets, or a vault.
- No MFA or account lockout.
- No encryption at rest for local files.
- No per-user authorization model.

### Recommended Improvements

- Use HTTPS only.
- Move secrets to secure secret storage.
- Replace config login with real identity.
- Add audit logs for auth events.
- Consider patient privacy and consent controls.

## 12. Observability

### Useful Metrics

- Reminders due per minute
- WhatsApp send success rate
- Voice send success rate
- Average send latency
- Acknowledgement delay
- Failed notifications by cause

### Useful Logs

- Reminder due evaluation
- Notification request and response summary
- Auth success and failure
- History write failures

### Useful Alerts

- WhatsApp failures above threshold
- Scheduler stops running
- Reminder backlog grows
- No notifications delivered in expected window

## 13. Recommended Future Architecture

```mermaid
flowchart LR
    UI["Blazor / Mobile UI"] --> API["API Gateway / App API"]
    API --> DB["SQL Database"]
    API --> AUTH["Identity Provider"]

    SCHED["Job Scheduler"] --> DB
    SCHED --> Q["Notification Queue"]

    Q --> WORK["Notification Workers"]
    WORK --> TW["Twilio WhatsApp"]
    WORK --> SMS["SMS Fallback"]
    WORK --> PUSH["Push / Voice Agent"]

    TW --> WEBHOOK["Delivery Webhook"]
    WEBHOOK --> API
    API --> DB
```

### Why This Evolution

- Better reliability.
- Safer horizontal scaling.
- Easier analytics and reporting.
- Cleaner separation between schedule computation and delivery.

## 14. Recommendation

For the current phase:

- Keep the present architecture for prototype or small deployment.
- Lower polling to 5 seconds for near-real-time WhatsApp.
- Replace config-based login before wider use.
- Move from JSON to SQLite as the next step.
- Add delivery retry and failed-send visibility.

For production:

- Database-backed reminders and history.
- Durable scheduling with Quartz.NET or Hangfire.
- Real identity provider.
- Twilio webhook integration for delivery tracking.
- Background worker separation and idempotent notification processing.

## 15. Open Questions

- Should reminders go to the patient, caregiver, or both on WhatsApp?
- Is missed-dose escalation required?
- Should patients be able to acknowledge via WhatsApp reply?
- Does the app need offline home-device mode, cloud hosting, or both?
- Is multi-caregiver support required?
