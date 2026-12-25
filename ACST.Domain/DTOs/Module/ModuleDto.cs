using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using ACST.Domain.DTOs.RecurringSchedule;
using ACST.Shared;

namespace ACST.Domain.DTOs.Module;

public sealed class GetModulesRequest : PaginationRequest
{
    public long? SemesterId { get; set; }

    public string? Search { get; set; }
}

public sealed record ModuleDto
{
    public long Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string ModuleCode { get; set; } = string.Empty;
    public string? TeacherName { get; set; }
    public long? SemesterId { get; set; }
    public string? SemesterName { get; set; }
    public double AttendanceRate { get; set; }
    public int TotalValidSessions { get; set; }
    public int PresentSessions { get; set; }
    public int AbsentSessions { get; set; }
    public int CompletedSessions { get; set; }
    public List<RecurringScheduleDto> Schedules { get; set; } = new();
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
}

public sealed record CreateModuleRequest
{
    [Required]
    [MaxLength(255)]
    public string Name { get; set; } = string.Empty;

    [Required]
    [MaxLength(50)]
    public string ModuleCode { get; set; } = string.Empty;

    [MaxLength(255)]
    public string? TeacherName { get; set; }

    public long? SemesterId { get; set; }

    public List<CreateRecurringScheduleRequest> Schedules { get; set; } = new();

    public bool GenerateSessions { get; set; } = false;

    public bool SyncWithGoogleCalendar { get; set; } = false;
}

public sealed record UpdateModuleRequest
{
    [Required]
    [MaxLength(255)]
    public string Name { get; set; } = string.Empty;

    [Required]
    [MaxLength(50)]
    public string ModuleCode { get; set; } = string.Empty;

    [MaxLength(255)]
    public string? TeacherName { get; set; }

    public long? SemesterId { get; set; }

    public List<UpdateRecurringScheduleRequest>? Schedules { get; set; }
}
