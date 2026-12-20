namespace ACST.Domain.DTOs.ClassSession;

public sealed record DashboardAttendanceRequest
{
    public long SessionId { get; set; }
    public string Status { get; set; } = string.Empty;
}
