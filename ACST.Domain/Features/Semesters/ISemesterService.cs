using ACST.Domain.DTOs.Semester;
using ACST.Shared;

namespace ACST.Domain.Features.Semesters;

public interface ISemesterService
{
    Task<Result<PagedResult<SemesterDto>>> GetAllSemestersAsync(PaginationRequest request, CancellationToken cancellationToken = default);
    Task<Result<SemesterDto>> GetSemesterByIdAsync(long id, CancellationToken cancellationToken = default);
    Task<Result<SemesterDto>> CreateSemesterAsync(CreateSemesterRequest request, CancellationToken cancellationToken = default);
    Task<Result<SemesterDto>> UpdateSemesterAsync(long id, UpdateSemesterRequest request, CancellationToken cancellationToken = default);
    Task<Result> DeleteSemesterAsync(long id, CancellationToken cancellationToken = default);
}
