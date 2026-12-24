using ACST.Domain.DTOs.ClassSession;
using ACST.Shared;

namespace ACST.Domain.Features.ClassSessions;

public interface IClassSessionService
{
    Task<Result<PagedResult<ClassSessionDto>>> GetSessionsAsync(GetClassSessionsRequest request, CancellationToken cancellationToken = default);
    Task<Result<ClassSessionDto>> GetSessionByIdAsync(long id, CancellationToken cancellationToken = default);
    Task<Result> GenerateSessionsAsync(GenerateSessionsRequest request, CancellationToken cancellationToken = default);
    /// <summary>Replaces the future unmarked sessions of changed schedules. Call it inside a transaction, after checking access.</summary>
    Task<Result> RebuildFutureSessionsAsync(long semesterId, long moduleId, IReadOnlyCollection<long> scheduleIds, CancellationToken cancellationToken = default);
    Task<Result> UpdateSessionStatusAsync(long id, UpdateSessionStatusRequest request, CancellationToken cancellationToken = default);
    Task<Result> BulkUpdateSessionStatusAsync(BulkUpdateSessionStatusRequest request, CancellationToken cancellationToken = default);
    Task<Result<string>> MarkAttendanceWithMagicLinkAsync(Guid token, CancellationToken cancellationToken = default);
    Task<Result> UpdateSessionAsync(long id, UpdateClassSessionRequest request, CancellationToken cancellationToken = default);
    Task<Result> DeleteSessionAsync(long id, CancellationToken cancellationToken = default);
    Task SyncGoogleCalendarEventAsync(long sessionId, CancellationToken cancellationToken = default);
}
