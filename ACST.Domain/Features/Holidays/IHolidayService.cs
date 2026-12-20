using ACST.Domain.DTOs.Holiday;
using ACST.Shared;

namespace ACST.Domain.Features.Holidays;

public interface IHolidayService
{
    Task<Result<PagedResult<HolidayDto>>> GetAllHolidaysAsync(int? pageNumber = null, int? pageSize = null, CancellationToken cancellationToken = default);
    Task<Result<HolidayDto>> CreateHolidayAsync(CreateHolidayRequest request, CancellationToken cancellationToken = default);
    Task<Result> DeleteHolidayAsync(long id, CancellationToken cancellationToken = default);
    Task<Result<int>> ImportGoogleCalendarHolidaysAsync(string calendarId, DateOnly startDate, DateOnly endDate, CancellationToken cancellationToken = default);
}
