using ACST.Domain.DTOs.ClassSession;
using ACST.Shared;
using Microsoft.Extensions.Logging;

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
        catch (Exception ex)
        {
            _logger.LogError(ex, "[ACST.Domain] GenerateSessionsAsync => Unexpected error for SemesterId={SemesterId}", request?.SemesterId);
            return Result.SystemError("Failed to generate sessions due to an unexpected error.");
        }
    }
}
