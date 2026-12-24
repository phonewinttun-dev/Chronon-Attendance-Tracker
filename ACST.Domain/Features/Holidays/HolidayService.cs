using ACST.Database.ApplicationDbContextModels.Models;
using ACST.Domain.DTOs.Holiday;
using ACST.Domain.Features.GoogleCalendar;
using ACST.Shared;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Npgsql;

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
            return await InTransactionAsync(async token =>
            {
                var existing = await context.TblHolidays.FirstOrDefaultAsync(h => h.HolidayDate == request.HolidayDate && !h.IsDeleted, token);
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
                await context.SaveChangesAsync(token);
                await ChangeSessionStatusAsync([request.HolidayDate], "Not Marked", "Holiday", token);

                return Result<HolidayDto>.Success(new HolidayDto
                {
                    Id = holiday.Id,
                    Name = holiday.Name,
                    HolidayDate = holiday.HolidayDate
                }, "Holiday created successfully.");
            }, cancellationToken);
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            return Result<HolidayDto>.Conflict("A holiday already exists for this date.");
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
            return await InTransactionAsync(async token =>
            {
                var holiday = await context.TblHolidays.FirstOrDefaultAsync(h => h.Id == id && !h.IsDeleted, token);
                if (holiday is null)
                    return Result.NotFound("Holiday not found.");

                holiday.IsDeleted = true;
                await context.SaveChangesAsync(token);
                await ChangeSessionStatusAsync([holiday.HolidayDate], "Holiday", "Not Marked", token);

                return Result.Success("Holiday deleted successfully.");
            }, cancellationToken);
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

            return await InTransactionAsync(async token =>
            {
                var existingHolidays = await context.TblHolidays
                    .Where(h => !h.IsDeleted && h.HolidayDate >= startDate && h.HolidayDate <= endDate)
                    .Select(h => h.HolidayDate)
                    .ToListAsync(token);

                var existingDates = new HashSet<DateOnly>(existingHolidays);

                var addedDates = new List<DateOnly>();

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
                        addedDates.Add(holiday.HolidayDate);
                    }
                }

                if (addedDates.Count > 0)
                {
                    await context.SaveChangesAsync(token);
                    await ChangeSessionStatusAsync(addedDates, "Not Marked", "Holiday", token);
                }

                return Result<int>.Success(addedDates.Count, $"Successfully imported {addedDates.Count} new holidays.");
            }, cancellationToken);
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            return Result<int>.Conflict("These holidays were just added. Please refresh the page.");
        }
        catch (Exception ex)
        {
            logger?.LogError(ex, "ImportGoogleCalendarHolidaysAsync => Failed to import holidays for {CalendarId}", calendarId);
            return Result<int>.SystemError("Failed to import holidays.");
        }
    }

    private Task<T> InTransactionAsync<T>(Func<CancellationToken, Task<T>> work, CancellationToken cancellationToken) where T : Result =>
        // A retrying execution strategy only accepts a transaction that it can replay as a whole.
        context.Database.CreateExecutionStrategy().ExecuteAsync(async token =>
        {
            // A retry must not save entities still tracked from the failed attempt.
            context.ChangeTracker.Clear();

            await using var transaction = await context.Database.BeginTransactionAsync(token);
            var result = await work(token);
            if (result.IsSuccess)
            {
                await transaction.CommitAsync(token);
            }

            return result;
        }, cancellationToken);

    // Holidays are shared, so this changes the sessions of every user. Marked and cancelled sessions never change.
    private async Task ChangeSessionStatusAsync(IReadOnlyCollection<DateOnly> dates, string fromStatus, string toStatus, CancellationToken cancellationToken)
    {
        var sessionsQuery = context.TblSessions.Where(s => dates.Contains(s.SessionDate) && !s.IsDeleted && s.Status == fromStatus);
        if (context.Database.IsRelational())
        {
            await sessionsQuery.ExecuteUpdateAsync(s => s.SetProperty(x => x.Status, toStatus), cancellationToken);
            return;
        }

        foreach (var session in await sessionsQuery.ToListAsync(cancellationToken))
        {
            session.Status = toStatus;
        }

        await context.SaveChangesAsync(cancellationToken);
    }
}
