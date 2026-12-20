using ACST.Domain.DTOs.Analytics;
using ACST.Shared;

namespace ACST.Domain.Features.Analytics;

public interface IAnalyticsService
{
    Task<Result<OverallAnalyticsDto>> GetOverallAnalyticsAsync(long semesterId, CancellationToken cancellationToken = default);
    Task<Result<ModuleAnalyticsDto>> GetModuleAnalyticsAsync(long moduleId, long semesterId, CancellationToken cancellationToken = default);
    Task<Result<DashboardSummaryDto>> GetDashboardSummaryAsync(long semesterId, CancellationToken cancellationToken = default);
    Task<Result<DashboardDailyWeeklyDto>> GetDashboardDailyWeeklyAsync(long semesterId, int? month = null, CancellationToken cancellationToken = default);
    Task<Result<List<ModuleAnalyticsDto>>> GetDashboardModulesAsync(long semesterId, int? month = null, CancellationToken cancellationToken = default);
}
