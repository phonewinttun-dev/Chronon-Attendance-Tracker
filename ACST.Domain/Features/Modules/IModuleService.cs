using ACST.Domain.DTOs.Module;
using ACST.Shared;

namespace ACST.Domain.Features.Modules;

public interface IModuleService
{
    Task<Result<PagedResult<ModuleDto>>> GetAllModulesAsync(PaginationRequest request, long? semesterId = null, CancellationToken cancellationToken = default);
    Task<Result<ModuleDto>> GetModuleByIdAsync(long id, CancellationToken cancellationToken = default);
    Task<Result<ModuleDto>> CreateModuleAsync(CreateModuleRequest request, CancellationToken cancellationToken = default);
    Task<Result<ModuleDto>> UpdateModuleAsync(long id, UpdateModuleRequest request, CancellationToken cancellationToken = default);
    Task<Result> DeleteModuleAsync(long id, CancellationToken cancellationToken = default);
}
