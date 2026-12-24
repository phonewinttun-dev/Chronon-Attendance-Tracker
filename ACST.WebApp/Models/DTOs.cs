using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;

namespace ACST.WebApp.Models;

public class SemesterDto
{
    public long Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public DateOnly StartDate { get; set; }
    public DateOnly EndDate { get; set; }
    public DateOnly? LectureEndDate { get; set; }
}

public class ModuleDto
{
    public long Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string ModuleCode { get; set; } = string.Empty;
    public string TeacherName { get; set; } = string.Empty;
    public long? SemesterId { get; set; }
    public string? SemesterName { get; set; }
    public double AttendanceRate { get; set; }
    public int TotalValidSessions { get; set; }
    public int PresentSessions { get; set; }
    public int AbsentSessions { get; set; }
    public int CompletedSessions { get; set; }
    public List<RecurringScheduleDto> Schedules { get; set; } = new();
}

public class HolidayDto
{
    public long Id { get; set; }
    public DateOnly HolidayDate { get; set; }
    public string Name { get; set; } = string.Empty;
}

public class ClassSessionDto
{
    public long Id { get; set; }
    public long ModuleId { get; set; }
    public string ModuleName { get; set; } = string.Empty;
    public string ModuleCode { get; set; } = string.Empty;
    public DateOnly SessionDate { get; set; }
    public string Status { get; set; } = string.Empty;
    public DateTime StartDatetime { get; set; }
    public DateTime EndDatetime { get; set; }
}

public class DashboardSummaryDto
{
    public int UpcomingSessionsCount { get; set; }
    public int TodaySessionsCount { get; set; }
    public double SemesterHealthRate { get; set; }
    public List<string> Warnings { get; set; } = new();

    // Semester Details
    public string SemesterName { get; set; } = string.Empty;
    public DateOnly StartDate { get; set; }
    public DateOnly EndDate { get; set; }

    // Reconciliation Data
    public int TotalSessions { get; set; }
    public int PresentSessions { get; set; }
    public int AbsentSessions { get; set; }
    public int LateSessions { get; set; }
    public int CancelledSessions { get; set; }
    public int HolidaySessions { get; set; }
    public int NotMarkedSessions { get; set; }
    public int ValidSessions { get; set; }
    public double CalculatedRate { get; set; }
    public double? TodayAttendanceRate { get; set; }

    // Breakdowns
    public List<DailyAttendanceDto> DailyAttendance { get; set; } = new();
    public List<WeeklyAttendanceDto> WeeklyAttendance { get; set; } = new();
    public List<MonthlyAttendanceDto> MonthlyAttendance { get; set; } = new();
    public List<ModuleAnalyticsDto> ModuleAttendance { get; set; } = new();
}

public class DailyAttendanceDto
{
    public string DayOfWeek { get; set; } = string.Empty;
    public int TotalSessions { get; set; }
    public int Present { get; set; }
    public int Absent { get; set; }
    public int Late { get; set; }
    public int Cancelled { get; set; }
    public int Holiday { get; set; }
    public int NotMarked { get; set; }
    public int ValidSessions { get; set; }
    public double AttendanceRate { get; set; }
}

public class WeeklyAttendanceDto
{
    public int WeekNumber { get; set; }
    public DateOnly WeekStartDate { get; set; }
    public DateOnly WeekEndDate { get; set; }
    public int TotalSessions { get; set; }
    public int Present { get; set; }
    public int Absent { get; set; }
    public int Late { get; set; }
    public int Cancelled { get; set; }
    public int Holiday { get; set; }
    public int NotMarked { get; set; }
    public int ValidSessions { get; set; }
    public double AttendanceRate { get; set; }
}

public class MonthlyAttendanceDto
{
    public string MonthName { get; set; } = string.Empty;
    public int Year { get; set; }
    public int Month { get; set; }
    public int TotalSessions { get; set; }
    public int Present { get; set; }
    public int Absent { get; set; }
    public int Late { get; set; }
    public int Cancelled { get; set; }
    public int Holiday { get; set; }
    public int NotMarked { get; set; }
    public int ValidSessions { get; set; }
    public double AttendanceRate { get; set; }
}

public class ModuleAnalyticsDto
{
    public long ModuleId { get; set; }
    public string ModuleCode { get; set; } = string.Empty;
    public string ModuleName { get; set; } = string.Empty;
    public string? TeacherName { get; set; }
    public double AttendanceRate { get; set; }
    public int TotalPresent { get; set; }
    public int TotalAbsent { get; set; }
    public int TotalLate { get; set; }
    public int TotalSessions { get; set; }
    public int NotMarked { get; set; }
    public int Cancelled { get; set; }
    public int Holiday { get; set; }
}

public class RecurringScheduleDto
{
    public long Id { get; set; }
    public string ModuleName { get; set; } = string.Empty;
    public string SemesterName { get; set; } = string.Empty;
    public short DayOfWeek { get; set; }
    public TimeOnly StartTime { get; set; }
    public TimeOnly EndTime { get; set; }
    public DateOnly? EffectiveStartDate { get; set; }
    public DateOnly? EffectiveEndDate { get; set; }
}

// --- Requests ---

public class CreateSemesterRequest
{
    [Required(ErrorMessage = "Semester name is required.")]
    [StringLength(120)]
    public string Name { get; set; } = string.Empty;
    public DateOnly StartDate { get; set; }
    public DateOnly EndDate { get; set; }
    public DateOnly? LectureEndDate { get; set; }
}

public class UpdateSemesterRequest
{
    [Required(ErrorMessage = "Semester name is required.")]
    [StringLength(120)]
    public string Name { get; set; } = string.Empty;
    public DateOnly StartDate { get; set; }
    public DateOnly EndDate { get; set; }
    public DateOnly? LectureEndDate { get; set; }
}

public class CreateModuleRequest
{
    [Required(ErrorMessage = "Module name is required.")]
    [StringLength(150)]
    public string Name { get; set; } = string.Empty;
    [Required(ErrorMessage = "Module code is required.")]
    [StringLength(40)]
    public string ModuleCode { get; set; } = string.Empty;
    [StringLength(120)]
    public string TeacherName { get; set; } = string.Empty;
    public long? SemesterId { get; set; }
    public List<CreateRecurringScheduleRequest> Schedules { get; set; } = [];
    public bool GenerateSessions { get; set; } = false;
    public bool SyncWithGoogleCalendar { get; set; } = false;
}

public class CreateRecurringScheduleRequest
{
    public short DayOfWeek { get; set; }
    public TimeOnly StartTime { get; set; }
    public TimeOnly EndTime { get; set; }
    public DateOnly? EffectiveStartDate { get; set; }
    public DateOnly? EffectiveEndDate { get; set; }
    public bool GenerateSessions { get; set; } = true;
    public bool SyncWithGoogleCalendar { get; set; } = false;
}

public class UpdateRecurringScheduleRequest
{
    public long? Id { get; set; }
    public short DayOfWeek { get; set; }
    public TimeOnly StartTime { get; set; }
    public TimeOnly EndTime { get; set; }
    public DateOnly? EffectiveStartDate { get; set; }
    public DateOnly? EffectiveEndDate { get; set; }
}

public class UpdateModuleRequest
{
    [Required(ErrorMessage = "Module name is required.")]
    [StringLength(150)]
    public string Name { get; set; } = string.Empty;
    [Required(ErrorMessage = "Module code is required.")]
    [StringLength(40)]
    public string ModuleCode { get; set; } = string.Empty;
    [StringLength(120)]
    public string TeacherName { get; set; } = string.Empty;
    public long? SemesterId { get; set; }
    public List<UpdateRecurringScheduleRequest>? Schedules { get; set; }
}

public class BulkUpdateSessionStatusRequest
{
    public List<long> SessionIds { get; set; } = new();
    public string Status { get; set; } = string.Empty;
}

// --- API Wrappers ---

public class ApiResult<T>
{
    public bool IsSuccess { get; set; }
    public string Message { get; set; } = string.Empty;
    public T? Data { get; set; }
}

public class ApiResult
{
    public bool IsSuccess { get; set; }
    public string Message { get; set; } = string.Empty;
}

public class SearchModuleDto
{
    public long Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string ModuleCode { get; set; } = string.Empty;
    public string TeacherName { get; set; } = string.Empty;
    public long? SemesterId { get; set; }
    public string? SemesterName { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
}

public class SearchSemesterDto
{
    public long Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public DateOnly StartDate { get; set; }
    public DateOnly EndDate { get; set; }
    public DateOnly? LectureEndDate { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
}

public class SearchClassSessionDto
{
    public long Id { get; set; }
    public long ModuleId { get; set; }
    public string ModuleName { get; set; } = string.Empty;
    public string ModuleCode { get; set; } = string.Empty;
    public long SemesterId { get; set; }
    public string SemesterName { get; set; } = string.Empty;
    public DateOnly SessionDate { get; set; }
    public DateTime StartDatetime { get; set; }
    public DateTime EndDatetime { get; set; }
    public string Status { get; set; } = string.Empty;
    public Guid MagicLinkToken { get; set; }
    public string? GoogleEventId { get; set; }
}

public class DashboardDailyWeeklyDto
{
    public List<DailyAttendanceDto> DailyAttendance { get; set; } = new();
    public List<WeeklyAttendanceDto> WeeklyAttendance { get; set; } = new();
    public List<MonthlyAttendanceDto> MonthlyAttendance { get; set; } = new();
}

public class ImportGoogleHolidaysRequest
{
    public string CalendarId { get; set; } = string.Empty;
    public DateOnly StartDate { get; set; }
    public DateOnly EndDate { get; set; }
}

// Role & Permission Management DTOs
public class RoleDto
{
    public int RoleId { get; set; }
    public string RoleName { get; set; } = string.Empty;
}

public class PermissionDto
{
    public int PermissionId { get; set; }
    public string PermissionName { get; set; } = string.Empty;
}

public class RolePermissionsDto
{
    public int RoleId { get; set; }
    public string RoleName { get; set; } = string.Empty;
    public List<PermissionDto> Permissions { get; set; } = new();
}

public class SetRolePermissionsRequestDto
{
    public List<int> PermissionIds { get; set; } = new();
}

public class CreateRoleRequestDto
{
    public string RoleName { get; set; } = string.Empty;
}

// Authentication & Authorization DTOs
public class RegisterRequestDto
{
    [Required(ErrorMessage = "Email is required.")]
    [EmailAddress(ErrorMessage = "Enter a valid email address.")]
    public string Email { get; set; } = string.Empty;

    [Required(ErrorMessage = "Password is required.")]
    [MinLength(6, ErrorMessage = "Password must be at least 6 characters.")]
    public string Password { get; set; } = string.Empty;

    [Required(ErrorMessage = "Confirm your password.")]
    [Compare(nameof(Password), ErrorMessage = "Passwords do not match.")]
    public string ConfirmPassword { get; set; } = string.Empty;

    [Required(ErrorMessage = "Full name is required.")]
    public string FullName { get; set; } = string.Empty;

    public string? MobileNum { get; set; }
    public int RoleId { get; set; }
}

public class LoginRequestDto
{
    public string Email { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;
}

public class LoginResponseDto
{
    public string AccessToken { get; set; } = string.Empty;
    public string RefreshToken { get; set; } = string.Empty;
    public string FullName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string RoleName { get; set; } = string.Empty;
    public List<string> Permissions { get; set; } = new();
}

public class UserAccountDto
{
    public int UserId { get; set; }
    public string FullName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string? MobileNum { get; set; }
    public int? RoleId { get; set; }
    public string? RoleName { get; set; }
    public DateTime? CreatedAt { get; set; }
}

public class RegisterResponseDto
{
    public string Email { get; set; } = string.Empty;
    public bool RequiresVerification { get; set; }
}

public class VerifyEmailRequestDto
{
    [Required(ErrorMessage = "Email is required.")]
    [EmailAddress(ErrorMessage = "Please enter a valid email address.")]
    public string Email { get; set; } = string.Empty;

    [Required(ErrorMessage = "Password is required.")]
    public string Password { get; set; } = string.Empty;

    [Required(ErrorMessage = "Verification code is required.")]
    [RegularExpression(@"^\d{6}$", ErrorMessage = "Code must be exactly 6 digits.")]
    public string Code { get; set; } = string.Empty;
}

public class ResendOtpRequestDto
{
    [Required(ErrorMessage = "Email is required.")]
    [EmailAddress(ErrorMessage = "Please enter a valid email address.")]
    public string Email { get; set; } = string.Empty;

    public string Purpose { get; set; } = string.Empty;
}

public class ForgotPasswordRequestDto
{
    [Required(ErrorMessage = "Email is required.")]
    [EmailAddress(ErrorMessage = "Please enter a valid email address.")]
    public string Email { get; set; } = string.Empty;
}

public class ResetPasswordRequestDto
{
    [Required(ErrorMessage = "Email is required.")]
    [EmailAddress(ErrorMessage = "Please enter a valid email address.")]
    public string Email { get; set; } = string.Empty;

    [Required(ErrorMessage = "Reset code is required.")]
    [RegularExpression(@"^\d{6}$", ErrorMessage = "Code must be exactly 6 digits.")]
    public string Code { get; set; } = string.Empty;

    [Required(ErrorMessage = "New password is required.")]
    [MinLength(6, ErrorMessage = "Password must be at least 6 characters.")]
    public string NewPassword { get; set; } = string.Empty;

    [Required(ErrorMessage = "Please confirm your new password.")]
    [Compare(nameof(NewPassword), ErrorMessage = "Passwords do not match.")]
    public string ConfirmPassword { get; set; } = string.Empty;
}

