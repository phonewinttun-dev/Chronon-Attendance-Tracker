using ACST.Domain.DTOs.ClassSession;
using ACST.Shared;
using Microsoft.Extensions.Logging;

namespace ACST.Domain.Features.ClassSessions;

public sealed partial class ClassSessionService
{
    public async Task<Result> UpdateSessionAsync(
        long id,
        UpdateClassSessionRequest request,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var validation = await ValidateUpdateSessionAsync(id, request, cancellationToken);
            if (validation.IsFailure)
            {
                return validation;
            }

            await PersistUpdatedSessionAsync(validation.Data!, request, cancellationToken);
            _logger.LogInformation("[ACST.Domain] UpdateSessionAsync => Updated SessionId={SessionId}", id);
            return Result.Success("Session updated successfully.");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "[ACST.Domain] UpdateSessionAsync => Unexpected error for SessionId={SessionId}", id);
            return Result.SystemError("Failed to update session due to an unexpected error.");
        }
    }
}
