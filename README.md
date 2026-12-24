# Chronon: Personal Attendance & Class Schedule Tracker

[![.NET 10](https://img.shields.io/badge/.NET-10.0-blue.svg)](https://dotnet.microsoft.com/)
[![Database](https://img.shields.io/badge/Database-Supabase%20%2F%20PostgreSQL-3ECF8E.svg)](https://supabase.com/)
[![Frontend](https://img.shields.io/badge/Frontend-Blazor%20WASM%20%2B%20TailwindCSS-purple.svg)](https://dotnet.microsoft.com/en-us/apps/aspnet/web-apps/blazor)
[![API Docs](https://img.shields.io/badge/API%20Docs-Scalar%20%2F%20OpenAPI-orange.svg)](https://scalar.com/)

**Chronon** is a personal academic operations platform designed to organize class schedules, monitor attendance rates in real time, and log attendance quickly. Public holidays can be imported from Google Calendar.

---

## Motivation & Purpose

Academic guidelines commonly enforce strict attendance policies requiring students to maintain an attendance rate of **$\ge 75\%$** to qualify for final examinations.

Chronon addresses irregular class attendance and schedule complexity by providing:

1. **Real-time visibility**: Immediate insight into overall and per-module attendance performance.
2. **Early warning system**: Visual health indicators (Green / Yellow / Red alerts) to safeguard against falling below the critical 75% threshold.
3. **Quick logging**: Mark one session or many at once in the web app.
4. **Automation**: Weekly schedules become class sessions, and public holidays are left out of the attendance rate.

---

## Project Architecture

Chronon follows a **Vertical Slice-like (Feature-based) Organization** to ensure high cohesion, low coupling, and clear separation of business domains.

```
Chronon-Attendance-Tracker/
├── ACST.Api/            # ASP.NET Core 10 Web API (Controllers, Auth, Middlewares, Rate Limiting, OpenAPI/Scalar)
├── ACST.Domain/         # Business Logic Feature Slices (Services, DTOs, Security Extensions)
├── ACST.Database/       # EF Core AppDbContext, Npgsql PostgreSQL Models (Tbl*), and db.sql schema
├── ACST.Shared/         # Shared helpers, Pagination models, and Result/Result<T> functional patterns
├── ACST.Domain.Tests/   # Unit test suite (xUnit) mirroring Domain feature slices
└── ACST.WebApp/         # Blazor WebAssembly client (TailwindCSS, PWA, Dark Mode, Interactive Dashboard)
```

### Architectural Principles

* **Direct Request-to-Persistence Pipeline**: Requests flow cleanly from API Controllers into domain service feature slices, persisting via Entity Framework Core (`AppDbContext`).
* **The Result Pattern**: Services encapsulate outcomes in strongly-typed `Result` or `Result<T>` containers rather than throwing control-flow exceptions.
* **Unified Timezone Handling**: All database records and server calculations operate strictly in **UTC**, formatted to the user's local timezone (Myanmar Time, UTC+06:30) at the UI representation layer.
* **Auditing & Soft Deletion**: Destructive actions employ soft deletion (`IsDeleted` / `DeleteFlag`) with automated query filters and cascading cleanup.

---

## Comprehensive Feature Modules

Chronon is organized into **10 core feature modules**, coordinating frontend views and backend APIs:

```
┌─────────────────────────────────────────────────────────────────────────────────────────────┐
│                                       CHRONON DOMAIN                                        │
├──────────────────────────┬──────────────────────────┬───────────────────────────────────────┤
│ 1. Identity & RBAC       │ 2. Academic Structure    │ 3. Schedule & Attendance Engine       │
│  • Auth & Users          │  • Semesters             │  • Recurring Schedules                │
│  • Role & Permissions    │  • Modules (Courses)     │  • Class Sessions & Attendance Log    │
├──────────────────────────┼──────────────────────────┼───────────────────────────────────────┤
│ 4. Holidays              │ 5. Diagnostics           │ 6. Intelligence & Search              │
│  • Google Calendar OAuth │  • System Health Checks  │  • Real-Time Analytics & Dashboard    │
│  • Holidays Management   │  • API Reference (dev)   │  • Unified Cross-Entity Search        │
└──────────────────────────┴──────────────────────────┴───────────────────────────────────────┘
```

### 1. Authentication & User Management
* **JWT Token Lifecycles**: Issues cryptographically signed JWT access tokens and long-lived refresh tokens with automatic token rotation.
* **Security & IP Rate Limiting**: Built-in fixed-window rate limiters (`auth-policy`: 20 req/min) mitigate brute-force attempts on login and registration endpoints. Behind a proxy all users share one limit until `RateLimiting__ClientIpHeader` names a header that the host always overwrites (for example `CF-Connecting-IP`). To check: send 21 logins in a minute, each with a different fake value in that header. The last one must return `429`.
* **User Lifecycle**: Supports user registration, profile queries, and administrative soft deletion.

### 2. Role & Permission Management (RBAC)
* **Granular Matrix**: Dynamic mapping of system roles (`Admin`, `User`, etc.) to functional permissions across all endpoints.
* **Administrative Bypass**: Built-in permission handlers allow users with the `Admin` role to bypass individual permission checks across all administrative actions.

### 3. Semester Management
* **Academic Boundaries**: Configures semester lifecycles with strict start and end dates.
* **Lecture End Date & Horizon Pruning**: Supports dedicated `lectureEndDate` boundaries; modifying this date automatically identifies and removes orphan sessions scheduled beyond class weeks.
* **Cascading Soft-Delete**: Deleting a semester safely soft-deletes nested modules, recurring schedules, and class sessions in one transaction.

### 4. Modules (Courses)
* **Course Cataloging**: Defines academic courses with a name and a module code.
* **Soft Deletion**: Deleting a module also removes its schedules and sessions.

### 5. Recurring Schedules
* **Recurrence Engine**: Maps weekly course meeting rules (day of week, start time, end time) to academic modules.
* **Bounded Expansion**: Generates recurring sessions within the exact date boundaries of the host semester.
* **Cascade Rescheduling**: Adjusting or deleting recurrence rules synchronizes directly with affected future sessions.

### 6. Class Sessions & Attendance Tracking
* **Automated Session Creation**: Generates sessions from recurrence rules. Sessions that the user moved or deleted are not created again.
* **5-State Attendance Tracking**: Tracks each class session as `Not Marked`, `Present`, `Absent`, `Cancelled`, or `Holiday`.
* **Magic Links**: Each session has a unique link that marks it as present without a login. The links work, but nothing sends or shows them to users today.
* **UTC Grace-Period Validation**: Magic links are strictly validated against a dynamic grace period (**from 15 minutes before class until 1 hour after class**), preventing early or retroactive check-in tampering.
* **Bulk Attendance Operations**: Blazor UI supports multi-select bulk operations to mark or cancel multiple sessions simultaneously with confirmation modal flows.

### 7. Google Calendar Connection
* **Off by Default**: Set `GoogleCalendar:Enabled`, `ClientId` and `ClientSecret` to turn it on.
* **OAuth 2.0 Authorization**: Connects to a Google account. Today the connection is only used to import holidays.
* **Not Implemented**: Class sessions are not sent to Google Calendar.

### 8. Holidays Management
* **Exception Handling**: Allows manual registration of academic and campus holidays.
* **Google Calendar Holiday Import**: Imports national and religious public holidays directly from Google Calendar feeds.
* **Automatic Session Tagging**: Adding a holiday changes `Not Marked` sessions on that date to `Holiday`, and deleting it changes them back. `Holiday` sessions are left out of the attendance rate.

### 9. Analytics & Health Dashboard
* **Dynamic Month Filtering**: Allows instantaneous filtering of statistics by overall semester or specific calendar months.
* **Live Figures**: Statistics are calculated from the sessions on each request.
* **Visual Metric Indicators**: Real-time progress bars and status banners:
  * 🟢 **Green ($\ge 75\%$)**: Safe attendance standing.
  * 🟡 **Yellow ($60\% - 74\%$)**: Warning state — imminent risk of falling below examination threshold.
  * 🔴 **Red ($< 60\%$)**: Critical failure state — immediate remediation required.
* **Trend Visualizations**: Daily and weekly distribution charts, alongside per-module breakdown graphs.

### 10. Global Search & System Diagnostics
* **Unified Multi-Entity Search**: Instantaneous search indexing across active Semesters, Modules, and Class Sessions.
* **System Health Probes**: Dedicated `/health` endpoint validating Supabase PostgreSQL connection pool readiness.
* **Required JWT Key**: The API does not start without `JwtSettings:SecretKey` (32 characters or more). Never commit it. Locally run `dotnet user-secrets set "JwtSettings:SecretKey" "<random text>" --project ACST.Api`. On a server set the `JwtSettings__SecretKey` environment variable.
* **Interactive API Reference**: Scalar API documentation at `/scalar/v1`, in the development environment only.

---

## End-to-End Project Flow

The following sequence details how students, client applications, backend APIs, and external services interact across the complete system lifecycle.

### System Interaction Diagram

```mermaid
flowchart TD
    Web["Blazor WebApp (WASM / PWA)"]
    API["ASP.NET Core 10 Web API: controllers, permissions, domain services"]
    DB[("Supabase PostgreSQL")]
    GCal["Google Calendar API"]

    Web -->|"1. Set up semesters, modules and schedules"| API
    API -->|"2. Generate sessions"| DB
    GCal -.->|"3. Import holidays (optional)"| API
    Web -->|"4. Mark attendance, one or many"| API
    API -->|"5. Calculate statistics from sessions"| Web
```

### The 4-Stage Lifecycle Workflow

```
[ Stage 1: Setup ] ──> [ Stage 2: Generation ] ──> [ Stage 3: Attendance Logging ] ──> [ Stage 4: Analytics ]
```

#### Stage 1: Academic Configuration & Setup
1. **Authentication & RBAC**: The user authenticates; the system validates credentials and verifies role permissions via JWT.
2. **Academic Scaffolding**: The user defines an active semester with date ranges.
3. **Course & Schedule Mapping**: Academic modules are created and mapped to weekly recurring schedule slots (e.g., *CS101 on Mon & Wed 09:00 - 11:00*).
4. **Holiday Ingestion**: National or institutional holidays are imported from Google Calendar or defined manually.

#### Stage 2: Schedule Generation
1. **Materialization**: The schedule engine expands weekly recurrence rules across the semester timeline, generating individual `TblSession` records.
2. **Holiday Resolution**: The engine cross-references generated dates with holiday tables, automatically tagging intersecting sessions as `Holiday`.
3. **Token Generation**: A unique `MagicLinkToken` is assigned to each session.

#### Stage 3: Daily Attendance Logging
1. **Web app**: The student marks one session, or many sessions from a filtered list.
2. **Magic link**: Opening the link sets the session to `Present`, but only inside this time window:
     $$\text{Start Time} - 15 \text{ mins} \le \text{Current UTC Time} \le \text{End Time} + 60 \text{ mins}$$

#### Stage 4: Analytics Monitoring
1. **Visual Health Assessment**: The Blazor dashboard shows current stats and monthly trend charts, with color-coded alerts when attendance falls below the 75% threshold.

---

## Attendance Calculation Formula

To guarantee that statistics reflect only actionable classes, cancelled classes and public holidays are excluded from the denominator. Furthermore, `Not Marked` (future or unrecorded) sessions are excluded from calculations until they are evaluated:

$$\text{Attendance Rate (\%)} = \frac{\text{Present Sessions}}{\text{Total Graded Sessions} - (\text{Holidays} + \text{Cancelled})} \times 100$$

### Indicator Thresholds

| Indicator | Attendance Rate | Status Definition | Recommended Action |
| :---: | :---: | :--- | :--- |
| 🟢 **Green** | **$\ge 75\%$** | Safe Standing | Attendance meets or exceeds university examination criteria. |
| 🟡 **Yellow** | **$60\% - 74.9\%$** | Warning Zone | High risk: missing additional sessions may result in academic penalties. |
| 🔴 **Red** | **$< 60\%$** | Critical Danger | Below permissible attendance limits; exam debarment imminent. |

---

