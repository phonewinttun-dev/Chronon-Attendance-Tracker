using ACST.Domain.DTOs.ClassSession;
using ACST.Shared;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Npgsql;

namespace ACST.Domain.Features.ClassSessions;

public sealed partial class ClassSessionService
{
    public async Task<Result> GenerateSessionsAsync(
        GenerateSessionsRequest request,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var validation = await ValidateGenerateSessionsAsync(request, cancellationToken);
            if (validation.IsFailure)
            {
                return validation;
            }

            var preparation = await PrepareSessionsToGenerateAsync(request, validation.Data!, cancellationToken);
            if (preparation.IsFailure)
            {
                return preparation;
            }

            var createdCount = await PersistGeneratedSessionsAsync(request, preparation.Data!, cancellationToken);
            _logger.LogInformation("[ACST.Domain] GenerateSessionsAsync => Generated {Count} sessions for SemesterId={SemesterId}", createdCount, request.SemesterId);
            return Result.Success($"Successfully generated {createdCount} new class sessions.");
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            _logger.LogWarning("[ACST.Domain] GenerateSessionsAsync => Sessions already generated for SemesterId={SemesterId}", request.SemesterId);
            return Result.Conflict("These sessions were just generated. Please refresh the page.");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "[ACST.Domain] GenerateSessionsAsync => Unexpected error for SemesterId={SemesterId}", request?.SemesterId);
            return Result.SystemError("Failed to generate sessions due to an unexpected error.");
        }
    }

    public async Task<Result> RebuildFutureSessionsAsync(
        long semesterId,
        long moduleId,
        IReadOnlyCollection<long> scheduleIds,
        CancellationToken cancellationToken = default)
    {
        var now = DateTime.UtcNow;
        var futureSessions = await _context.TblSessions
            .Where(s => scheduleIds.Contains(s.RecurringScheduleId) && !s.IsDeleted && s.StartDatetime > now && (s.Status == "Not Marked" || s.Status == "Holiday"))
            .ToListAsync(cancellationToken);
        foreach (var session in futureSessions)
        {
            session.IsDeleted = true;
        }

        await _context.SaveChangesAsync(cancellationToken);
        return await GenerateSessionsAsync(new GenerateSessionsRequest { SemesterId = semesterId, ModuleId = moduleId }, cancellationToken);
    }
}
