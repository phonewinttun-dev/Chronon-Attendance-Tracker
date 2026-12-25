# ACST API Endpoints & RBAC Reference

This document lists all of the HTTP endpoints defined within the project, detailing their routing, methods, purpose, and required RBAC permissions.

> **Note on Admin Access**: Users with the `Admin` role automatically bypass all permission checks.

---

## 1. Authentication
* **Controller:** [AuthController.cs](file:///d:/Practice/aspdotnetcore/attendance-tracker/Chronon-Attendance-Tracker/ACST.Api/Controllers/AuthController.cs)
* **Base Route:** `api/Auth`
* **Rate Limiting:** Enforced via `auth-policy` (20 requests / minute per client IP) and `session-policy` (60 / minute, for `refresh-token` and `logout`). Returns HTTP `429 Too Many Requests` when exceeded.

| HTTP Verb | Route | Method | Required Permission | Description |
| :--- | :--- | :--- | :--- | :--- |
| `POST` | `api/Auth/register` | `Register` | *None (Public)* | Registers a new unverified user account (or updates an unverified pending account) and emails a 6-digit verification OTP; returns `RegisterResponse` without tokens (Rate limited: 20 req/min). |
| `POST` | `api/Auth/verify-email` | `VerifyEmail` | *None (Public)* | Verifies the 6-digit registration OTP and the account password, activates the account, and issues JWT access & refresh tokens (Rate limited: 20 req/min). |
| `POST` | `api/Auth/resend-otp` | `ResendOtp` | *None (Public)* | Re-issues a 6-digit OTP for `VerifyEmail` or `ResetPassword` subject to 60 s cooldown and 5/hour cap (Rate limited: 20 req/min). |
| `POST` | `api/Auth/forgot-password` | `ForgotPassword` | *None (Public)* | Emails a 6-digit password reset OTP for verified accounts; always returns `200 OK` with a neutral message to prevent account enumeration (Rate limited: 20 req/min). |
| `POST` | `api/Auth/reset-password` | `ResetPassword` | *None (Public)* | Validates the 6-digit reset OTP, updates the user's password, and revokes all existing refresh tokens (Rate limited: 20 req/min). |
| `POST` | `api/Auth/login` | `Login` | *None (Public)* | Authenticates user credentials and issues JWT access & refresh tokens; returns `403 Forbidden` if the account's email is not yet verified (Rate limited: 20 req/min). |
| `POST` | `api/Auth/refresh-token` | `RefreshToken` | *None (Public)* | Rotates expired access token using a valid refresh token (Rate limited: 60 req/min). |
| `POST` | `api/Auth/logout` | `Logout` | *None (Public)* | Revokes the given refresh token; always returns `200 OK`, also for unknown tokens (Rate limited: 60 req/min). |
| `GET` | `api/Auth/users` | `GetUsers` | `Permissions.Roles.View` *(Authenticated)* | Retrieves all registered system user accounts. |
| `DELETE` | `api/Auth/users/{userId}` | `DeleteUser` | `Admin` role only | Soft deletes a registered system user account. Admins cannot delete their own account. |

---

## 2. Role & Permission Management
* **Controller:** [RolePermissionController.cs](file:///d:/Practice/aspdotnetcore/attendance-tracker/Chronon-Attendance-Tracker/ACST.Api/Controllers/RolePermissionController.cs)
* **Base Route:** `api/RolePermission`

| HTTP Verb | Route | Method | Required Permission | Description |
| :--- | :--- | :--- | :--- | :--- |
| `GET` | `api/RolePermission/roles` | `GetRoles` | `Permissions.Roles.View` | Retrieves a list of all user roles. |
| `GET` | `api/RolePermission/permissions` | `GetPermissions` | `Permissions.Roles.View` | Retrieves a list of all system permissions. |
| `GET` | `api/RolePermission/roles/{roleId}/permissions` | `GetRolePermissions` | `Permissions.Roles.View` | Retrieves assigned permissions for a specific role. |
| `POST` | `api/RolePermission/roles/{roleId}/permissions` | `SetRolePermissions` | `Admin` role only | Sets or updates permissions assigned to a role. |
| `POST` | `api/RolePermission/roles` | `CreateRole` | `Admin` role only | Creates a new role. |

---

## 3. Semesters
* **Controller:** [SemestersController.cs](file:///d:/Practice/aspdotnetcore/attendance-tracker/Chronon-Attendance-Tracker/ACST.Api/Controllers/SemestersController.cs)
* **Base Route:** `api/Semesters`

| HTTP Verb | Route | Method | Required Permission | Description |
| :--- | :--- | :--- | :--- | :--- |
| `GET` | `api/Semesters` | `GetAll` | `Permissions.Semesters.View` | Retrieves a paginated list of all semesters (including optional `lectureEndDate`). |
| `GET` | `api/Semesters/{id}` | `GetById` | `Permissions.Semesters.View` | Retrieves a specific semester by its unique ID. |
| `POST` | `api/Semesters` | `Create` | `Permissions.Semesters.Create` | Creates a new semester with optional `lectureEndDate`. |
| `PATCH` | `api/Semesters/{id}` | `Update` | `Permissions.Semesters.Update` | Updates details of an existing semester (updating `lectureEndDate` or `endDate` auto-deletes out-of-range sessions). |
| `DELETE` | `api/Semesters/{id}` | `Delete` | `Permissions.Semesters.Delete` | Deletes a semester and cascades soft-delete to modules, schedules, and sessions. |

---

## 4. Modules
* **Controller:** [ModulesController.cs](file:///d:/Practice/aspdotnetcore/attendance-tracker/Chronon-Attendance-Tracker/ACST.Api/Controllers/ModulesController.cs)
* **Base Route:** `api/Modules`

| HTTP Verb | Route | Method | Required Permission | Description |
| :--- | :--- | :--- | :--- | :--- |
| `GET` | `api/Modules` | `GetAll` | `Permissions.Modules.View` | Retrieves a paginated list of all modules, optionally filtered by `semesterId` and by `search` (matches name, code or teacher). Results always include schedules and attendance. |
| `GET` | `api/Modules/{id}` | `GetById` | `Permissions.Modules.View` | Retrieves a specific module by its unique ID. |
| `POST` | `api/Modules` | `Create` | `Permissions.Modules.Create` | Creates a new module. |
| `PUT` | `api/Modules/{id}` | `Update` | `Permissions.Modules.Update` | Replaces/updates details of an existing module by its ID. |
| `DELETE` | `api/Modules/{id}` | `Delete` | `Permissions.Modules.Delete` | Deletes a module by its ID. |

---

## 5. Class Sessions & Attendance
* **Controller:** [ClassSessionsController.cs](file:///d:/Practice/aspdotnetcore/attendance-tracker/Chronon-Attendance-Tracker/ACST.Api/Controllers/ClassSessionsController.cs)
* **Base Route:** `api/ClassSessions`

| HTTP Verb | Route | Method | Required Permission | Description |
| :--- | :--- | :--- | :--- | :--- |
| `GET` | `api/ClassSessions` | `Get` | `Permissions.ClassSessions.View` | Retrieves a list of class sessions matching query filters. |
| `GET` | `api/ClassSessions/{id}` | `GetById` | `Permissions.ClassSessions.View` | Retrieves a specific class session by its unique ID. |
| `POST` | `api/ClassSessions/generate` | `Generate` | `Permissions.ClassSessions.Manage` | Generates recurring class sessions based on a range and schedule. Sessions that the user moved or deleted are not created again. |
| `PATCH` | `api/ClassSessions/{id}/status` | `UpdateStatus` | `Permissions.ClassSessions.Manage` | Updates the status of a specific class session. |
| `PATCH` | `api/ClassSessions/bulk-status` | `BulkUpdateStatus` | `Permissions.ClassSessions.Manage` | Bulk updates the status of multiple class sessions. |
| `PUT` | `api/ClassSessions/{id}` | `Update` | `Permissions.ClassSessions.Manage` | Replaces/updates details of an existing class session. |
| `DELETE` | `api/ClassSessions/{id}` | `Delete` | `Permissions.ClassSessions.Delete` | Deletes a specific class session by its ID. |
| `GET` | `api/ClassSessions/magic-link/{token}` | `MagicLink` | *None (Public)* | Marks attendance via single-click email link (Rate limited: 10 req/min), returning styled HTML. |
| `POST` | `api/ClassSessions/attendance` | `MarkAttendance` | `Permissions.ClassSessions.Manage` | Marks or updates attendance status from the dashboard. |

---

## 6. Search
* **Controller:** [SearchController.cs](file:///d:/Practice/aspdotnetcore/attendance-tracker/Chronon-Attendance-Tracker/ACST.Api/Controllers/SearchController.cs)
* **Base Route:** `api/Search`

| HTTP Verb | Route | Method | Required Permission | Description |
| :--- | :--- | :--- | :--- | :--- |
| `GET` | `api/Search/modules` | `SearchModules` | `Permissions.Search.View` | Searches for modules matching query criteria. |
| `GET` | `api/Search/semesters` | `SearchSemesters` | `Permissions.Search.View` | Searches for semesters matching query criteria. |
| `GET` | `api/Search/sessions` | `SearchSessions` | `Permissions.Search.View` | Searches for class sessions matching query criteria. |

---

## 7. Recurring Schedules
* **Controller:** [RecurringSchedulesController.cs](file:///d:/Practice/aspdotnetcore/attendance-tracker/Chronon-Attendance-Tracker/ACST.Api/Controllers/RecurringSchedulesController.cs)
* **Base Route:** `api/modules/{moduleId}/recurring-schedules`

| HTTP Verb | Route | Method | Required Permission | Description |
| :--- | :--- | :--- | :--- | :--- |
| `GET` | `api/modules/{moduleId}/recurring-schedules` | `GetByModule` | `Permissions.RecurringSchedules.View` | Retrieves recurring schedules for a module. |
| `POST` | `api/modules/{moduleId}/recurring-schedules/{semesterId}` | `Create` | `Permissions.RecurringSchedules.Manage` | Creates a new recurring schedule for a module with optional effective date range (`EffectiveStartDate`, `EffectiveEndDate`). |
| `PUT` | `api/recurring-schedules/{id}` | `Update` | `Permissions.RecurringSchedules.Manage` | Updates details and effective dates of an existing recurring schedule (`~/api/recurring-schedules/{id}`). |
| `DELETE` | `api/recurring-schedules/{id}` | `Delete` | `Permissions.RecurringSchedules.Manage` | Deletes a recurring schedule by ID (`~/api/recurring-schedules/{id}`) and cascades soft-delete to future unmarked sessions only. |

---

## 8. Holidays
* **Controller:** [HolidaysController.cs](file:///d:/Practice/aspdotnetcore/attendance-tracker/Chronon-Attendance-Tracker/ACST.Api/Controllers/HolidaysController.cs)
* **Base Route:** `api/Holidays`

| HTTP Verb | Route | Method | Required Permission | Description |
| :--- | :--- | :--- | :--- | :--- |
| `GET` | `api/Holidays` | `GetAll` | `Permissions.Holidays.View` | Retrieves a paginated list of configured holidays. |
| `POST` | `api/Holidays` | `Create` | `Permissions.Holidays.Manage` | Creates a new holiday entry and changes `Not Marked` sessions on that date to `Holiday`, for all users. |
| `POST` | `api/Holidays/import-google` | `ImportGoogleHolidays` | `Permissions.Holidays.Manage` | Imports holidays from Google Calendar and changes `Not Marked` sessions on those dates to `Holiday`. |
| `DELETE` | `api/Holidays/{id}` | `Delete` | `Permissions.Holidays.Manage` | Deletes a holiday by its unique ID and changes `Holiday` sessions on that date back to `Not Marked`. |

---

## 9. Google Calendar Integration
* **Controller:** [GoogleCalendarController.cs](file:///d:/Practice/aspdotnetcore/attendance-tracker/Chronon-Attendance-Tracker/ACST.Api/Controllers/GoogleCalendarController.cs)
* **Base Routes:** `api/google-auth` or `api/googlecalendar`

| HTTP Verb | Route | Method | Required Permission | Description |
| :--- | :--- | :--- | :--- | :--- |
| `GET` | `api/google-auth/status`<br>`api/googlecalendar/status` | `GetStatus` | `Permissions.GoogleCalendar.Manage` | Checks whether integration is enabled and user is connected. |
| `GET` | `api/google-auth/connect`<br>`api/googlecalendar/connect` | `Connect` | `Permissions.GoogleCalendar.Manage` | Initiates Google OAuth authorization redirect. |
| `GET` | `api/google-auth/callback`<br>`api/googlecalendar/callback` | `Callback` | *None (OAuth Callback)* | Handles OAuth callback and token exchange. |
| `POST` | `api/google-auth/disconnect`<br>`api/googlecalendar/disconnect` | `Disconnect` | `Permissions.GoogleCalendar.Manage` | Revokes and disconnects Google Calendar integration. |

---

## 10. Analytics
* **Controller:** [AnalyticsController.cs](file:///d:/Practice/aspdotnetcore/attendance-tracker/Chronon-Attendance-Tracker/ACST.Api/Controllers/AnalyticsController.cs)
* **Base Route:** `api/Analytics`

| HTTP Verb | Route | Method | Required Permission | Description |
| :--- | :--- | :--- | :--- | :--- |
| `GET` | `api/Analytics/overall/{semesterId}` | `GetOverall` | `Permissions.Analytics.View` | Retrieves overall statistics for a semester ID. |
| `GET` | `api/Analytics/modules/{moduleId}/{semesterId}` | `GetByModule` | `Permissions.Analytics.View` | Retrieves module-level analytics. |
| `GET` | `api/semesters/{id}/dashboard/summary` | `GetDashboardSummary` | `Permissions.Analytics.View` | Retrieves dashboard summary for current semester & warnings (includes module attendance with `ModuleCode`). |
| `GET` | `api/semesters/{id}/dashboard/daily-weekly` | `GetDashboardDailyWeekly` | `Permissions.Analytics.View` | Retrieves day/week chart data (supports optional `month` query parameter). |
| `GET` | `api/semesters/{id}/dashboard/modules` | `GetDashboardModules` | `Permissions.Analytics.View` | Retrieves module breakdown chart data with `ModuleCode` (supports optional `month` query parameter). |

---

## 11. System & Diagnostics
* **Base Route:** `/health`

| HTTP Verb | Route | Method | Required Permission | Description |
| :--- | :--- | :--- | :--- | :--- |
| `GET` | `/health` | `HealthCheck` | *None (Public)* | Checks status and connectivity of the Supabase PostgreSQL database (`AppDbContext`). Returns HTTP 200 (`Healthy`) or HTTP 503 (`Unhealthy`). |

