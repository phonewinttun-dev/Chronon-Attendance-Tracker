using System;

namespace ACST.Domain.DTOs.Search;

public sealed record SearchDto
{
    public long? Id { get; set; }
    public string? Name { get; set; }
    public string? ModuleCode { get; set; }
    public string? TeacherName { get; set; }
}

public sealed record SearchModuleDto
{
    public long Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string ModuleCode { get; set; } = string.Empty;
    public string? TeacherName { get; set; }
    public long? SemesterId { get; set; }
    public string? SemesterName { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
}

public sealed record SearchSemesterDto
{
    public long Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public DateOnly StartDate { get; set; }
    public DateOnly EndDate { get; set; }
    public DateOnly? LectureEndDate { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
}

public sealed record SearchClassSessionDto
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
