namespace YifyApi.Models.Transit.Response;

public sealed record PaginationDTO(int Page, int Limit, long TotalCount)
{
    public long TotalPages => TotalCount == 0 ? 0 : (TotalCount - 1) / Limit + 1;
}
