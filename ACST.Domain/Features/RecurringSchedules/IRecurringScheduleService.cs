using ACST.Domain.DTOs.RecurringSchedule;
using ACST.Shared;

namespace ACST.Domain.Features.RecurringSchedules;

public interface IRecurringScheduleService
{
    Task<Result<IEnumerable<RecurringScheduleDto>>> GetSchedulesByModuleAsync(long moduleId, CancellationToken cancellationToken = default);
    Task<Result<RecurringScheduleDto>> CreateScheduleAsync(long moduleId, long semesterId, CreateRecurringScheduleRequest request, CancellationToken cancellationToken = default);
    Task<Result<RecurringScheduleDto>> UpdateScheduleAsync(long id, UpdateRecurringScheduleRequest request, CancellationToken cancellationToken = default);
    Task<Result> DeleteScheduleAsync(long id, CancellationToken cancellationToken = default);
}
