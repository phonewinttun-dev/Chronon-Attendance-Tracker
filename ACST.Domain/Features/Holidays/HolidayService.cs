using ACST.Database.ApplicationDbContextModels.Models;
using ACST.Domain.DTOs.Holiday;
using ACST.Domain.Features.GoogleCalendar;
using ACST.Shared;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace ACST.Domain.Features.Holidays;

public sealed class HolidayService(
    AppDbContext context,
    IGoogleCalendarService calendarService,
    ILogger<HolidayService>? logger = null) : IHolidayService
{
    public async Task<Result<PagedResult<HolidayDto>>> GetAllHolidaysAsync(
        int? pageNumber = null,
        int? pageSize = null,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var query = context.TblHolidays
                .AsNoTracking()
                .Where(h => !h.IsDeleted)
                .OrderByDescending(h => h.HolidayDate);

            int totalCount = await query.CountAsync(cancellationToken);
            List<HolidayDto> items;
            Pagination pagination;

            if (pageNumber.HasValue && pageSize.HasValue)
            {
                var normalizedPageNumber = pageNumber.Value.NormalizePageNumber();
                var normalizedPageSize = pageSize.Value.NormalizePageSize();

                items = await query
                    .Paginate(normalizedPageNumber, normalizedPageSize)
                    .Select(h => new HolidayDto
                    {
                        Id = h.Id,
                        Name = h.Name,
                        HolidayDate = h.HolidayDate
                    })
                    .ToListAsync(cancellationToken);

                pagination = new Pagination(normalizedPageNumber, normalizedPageSize, totalCount);
            }
            else
            {
                items = await query
                    .Select(h => new HolidayDto
                    {
                        Id = h.Id,
                        Name = h.Name,
                        HolidayDate = h.HolidayDate
                    })
                    .ToListAsync(cancellationToken);

                pagination = new Pagination(1, totalCount > 0 ? totalCount : 1, totalCount);
            }

            return Result<PagedResult<HolidayDto>>.Success(PagedResult<HolidayDto>.Success(items, pagination));
        }
        catch (Exception ex)
        {
            logger?.LogError(ex, "GetAllHolidaysAsync => Failed to retrieve holidays");
            return Result<PagedResult<HolidayDto>>.SystemError("Failed to retrieve holidays.");
        }
    }

    public async Task<Result<HolidayDto>> CreateHolidayAsync(CreateHolidayRequest request, CancellationToken cancellationToken = default)
    {
        try
        {
            var existing = await context.TblHolidays.FirstOrDefaultAsync(h => h.HolidayDate == request.HolidayDate && !h.IsDeleted, cancellationToken);
            if (existing is not null)
                return Result<HolidayDto>.Conflict($"A holiday already exists for date {request.HolidayDate}.");

            var holiday = new TblHoliday
            {
                Name = request.Name,
                HolidayDate = request.HolidayDate,
                IsDeleted = false,
                CreatedAt = DateTime.UtcNow
            };

            context.TblHolidays.Add(holiday);
            await context.SaveChangesAsync(cancellationToken);

            return Result<HolidayDto>.Success(new HolidayDto
            {
                Id = holiday.Id,
                Name = holiday.Name,
                HolidayDate = holiday.HolidayDate
            }, "Holiday created successfully.");
        }
        catch (Exception ex)
        {
            logger?.LogError(ex, "CreateHolidayAsync => Failed to create holiday for {HolidayDate}", request.HolidayDate);
            return Result<HolidayDto>.SystemError("Failed to create holiday.");
        }
    }

    public async Task<Result> DeleteHolidayAsync(long id, CancellationToken cancellationToken = default)
    {
        try
        {
            var holiday = await context.TblHolidays.FirstOrDefaultAsync(h => h.Id == id && !h.IsDeleted, cancellationToken);
            if (holiday is null)
                return Result.NotFound("Holiday not found.");

            holiday.IsDeleted = true;
            await context.SaveChangesAsync(cancellationToken);

            return Result.Success("Holiday deleted successfully.");
        }
        catch (Exception ex)
        {
            logger?.LogError(ex, "DeleteHolidayAsync => Failed to delete holiday {HolidayId}", id);
            return Result.SystemError("Failed to delete holiday.");
        }
    }

    public async Task<Result<int>> ImportGoogleCalendarHolidaysAsync(
        string calendarId,
        DateOnly startDate,
        DateOnly endDate,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var startUtc = startDate.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
            var endUtc = endDate.ToDateTime(TimeOnly.MaxValue, DateTimeKind.Utc);

            var fetchResult = await calendarService.FetchHolidaysAsync(calendarId, startUtc, endUtc);
            if (!fetchResult.IsSuccess)
            {
                return Result<int>.Failure($"Failed to fetch holidays from Google Calendar: {fetchResult.Message}");
            }

            var fetchedHolidays = fetchResult.Data;
            if (fetchedHolidays is null || fetchedHolidays.Count == 0)
            {
                return Result<int>.Success(0, "No holidays found in the specified calendar and date range.");
            }

            int addedCount = 0;
            var existingHolidays = await context.TblHolidays
                .Where(h => !h.IsDeleted && h.HolidayDate >= startDate && h.HolidayDate <= endDate)
                .Select(h => h.HolidayDate)
                .ToListAsync(cancellationToken);

            var existingDates = new HashSet<DateOnly>(existingHolidays);

            foreach (var holiday in fetchedHolidays)
            {
                if (!existingDates.Contains(holiday.HolidayDate))
                {
                    context.TblHolidays.Add(new TblHoliday
                    {
                        Name = holiday.Name,
                        HolidayDate = holiday.HolidayDate,
                        IsDeleted = false,
                        CreatedAt = DateTime.UtcNow
                    });

                    existingDates.Add(holiday.HolidayDate);
                    addedCount++;
                }
            }

            if (addedCount > 0)
            {
                await context.SaveChangesAsync(cancellationToken);
            }

            return Result<int>.Success(addedCount, $"Successfully imported {addedCount} new holidays.");
        }
        catch (Exception ex)
        {
            logger?.LogError(ex, "ImportGoogleCalendarHolidaysAsync => Failed to import holidays for {CalendarId}", calendarId);
            return Result<int>.SystemError("Failed to import holidays.");
        }
    }
}
