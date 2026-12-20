using ACST.Domain.DTOs.Search;
using ACST.Shared;

namespace ACST.Domain.Features.Search;

public interface ISearchService
{
    Task<Result<PagedResult<SearchModuleDto>>> SearchModuleAsync(SearchDto searchRequest, int pageNumber = 1, int pageSize = 10, long? semesterId = null, CancellationToken cancellationToken = default);
    Task<Result<PagedResult<SearchSemesterDto>>> SearchSemesterAsync(SearchDto searchRequest, int pageNumber = 1, int pageSize = 10, CancellationToken cancellationToken = default);
    Task<Result<PagedResult<SearchClassSessionDto>>> SearchSessionAsync(SearchDto searchRequest, int pageNumber = 1, int pageSize = 10, long? semesterId = null, long? moduleId = null, CancellationToken cancellationToken = default);
}
