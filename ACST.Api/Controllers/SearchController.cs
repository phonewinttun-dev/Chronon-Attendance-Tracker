using ACST.Api.Middleware;
using ACST.Domain.DTOs.Search;
using ACST.Domain.Features.Search;
using ACST.Shared;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ACST.Api.Controllers;

[Authorize]
[Route("api/[controller]")]
[ApiController]
[HasPermission(Permissions.Search.View)]
public sealed class SearchController(ISearchService searchService) : ControllerBase
{
    [HttpGet("modules")]
    public async Task<IActionResult> SearchModules(
        [FromQuery] SearchDto? searchRequest = null,
        [FromQuery] int pageNumber = 1,
        [FromQuery] int pageSize = 10,
        [FromQuery] long? semesterId = null,
        CancellationToken cancellationToken = default)
    {
        var result = await searchService.SearchModuleAsync(searchRequest ?? new SearchDto(), pageNumber, pageSize, semesterId, cancellationToken);
        return result.IsSuccess ? Ok(result) : MapError(result);
    }

    [HttpGet("semesters")]
    public async Task<IActionResult> SearchSemesters(
        [FromQuery] SearchDto? searchRequest = null,
        [FromQuery] int pageNumber = 1,
        [FromQuery] int pageSize = 10,
        CancellationToken cancellationToken = default)
    {
        var result = await searchService.SearchSemesterAsync(searchRequest ?? new SearchDto(), pageNumber, pageSize, cancellationToken);
        return result.IsSuccess ? Ok(result) : MapError(result);
    }

    [HttpGet("sessions")]
    public async Task<IActionResult> SearchSessions(
        [FromQuery] SearchDto? searchRequest = null,
        [FromQuery] int pageNumber = 1,
        [FromQuery] int pageSize = 10,
        [FromQuery] long? semesterId = null,
        [FromQuery] long? moduleId = null,
        CancellationToken cancellationToken = default)
    {
        var result = await searchService.SearchSessionAsync(searchRequest ?? new SearchDto(), pageNumber, pageSize, semesterId, moduleId, cancellationToken);
        return result.IsSuccess ? Ok(result) : MapError(result);
    }

    private IActionResult MapError(Result result) => result.ErrorType switch
    {
        ErrorType.Validation => BadRequest(result),
        ErrorType.Unauthorized => Unauthorized(result),
        ErrorType.Forbidden => StatusCode(StatusCodes.Status403Forbidden, result),
        ErrorType.NotFound => NotFound(result),
        ErrorType.Conflict => Conflict(result),
        ErrorType.SystemError => StatusCode(StatusCodes.Status500InternalServerError, result),
        _ => BadRequest(result)
    };
}
