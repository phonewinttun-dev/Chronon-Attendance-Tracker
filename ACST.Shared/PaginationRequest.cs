namespace ACST.Shared;

public class PaginationRequest
{
    public int PageNumber { get; set; } = DevCode.DefaultPageNumber;
    public int PageSize { get; set; } = DevCode.DefaultPageSize;
}
