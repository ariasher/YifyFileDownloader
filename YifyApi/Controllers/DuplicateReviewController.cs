using AutoMapper;
using Microsoft.AspNetCore.Mvc;
using System.Globalization;
using YifyApi.Models.DTOs;
using YifyApi.Models.Transit.Request;
using YifyApi.Models.Transit.Response;
using YifyApi.Utilities.Helpers;
using YifyCommon.Models.Utilities;
using YifyCommon.Services;

namespace YifyApi.Controllers;

[ApiController]
[Route("api/v{version:apiVersion}/Data")]
public sealed class DuplicateReviewController(DuplicateReviewService review, IMapper mapper) : ControllerBase
{
    [HttpGet("Movies/Duplicates")]
    public async Task<IActionResult> MovieGroups([FromQuery] MovieDuplicateReviewRequest request, CancellationToken token)
    {
        if (!Enum.IsDefined(request.Kind)) return BadRequest(ResponseHelper.GetErrorResponse("Invalid movie duplicate key kind."));
        return Result(await review.MovieGroupsAsync(request.Kind, request.IncludeDeleted, request.Page, request.Limit, token));
    }

    [HttpGet("Movies/Duplicates/Members")]
    public async Task<IActionResult> MovieMembers([FromQuery] MovieDuplicateReviewRequest request,
        [FromQuery] string? key, CancellationToken token)
    {
        if (!Enum.IsDefined(request.Kind) || string.IsNullOrWhiteSpace(key) || key.Length > 50 ||
            (request.Kind == MovieDuplicateKey.ExternalId &&
                (!int.TryParse(key, NumberStyles.None, CultureInfo.InvariantCulture, out var id) || id <= 0)))
            return BadRequest(ResponseHelper.GetErrorResponse("Invalid movie duplicate key."));
        var rows = await review.MovieMembersAsync(request.Kind, key, request.IncludeDeleted, request.Page, request.Limit, token);
        return Result(new PagedResult<MovieDTO>(mapper.Map<List<MovieDTO>>(rows.Items), rows.TotalCount, rows.Page, rows.Limit));
    }

    [HttpGet("Torrents/Duplicates")]
    public async Task<IActionResult> TorrentGroups([FromQuery] DuplicateReviewRequest request, CancellationToken token) =>
        Result(await review.TorrentGroupsAsync(request.IncludeDeleted, request.Page, request.Limit, token));

    [HttpGet("Torrents/Duplicates/Members")]
    public async Task<IActionResult> TorrentMembers([FromQuery] DuplicateReviewRequest request,
        [FromQuery] string? key, CancellationToken token)
    {
        if (string.IsNullOrWhiteSpace(key) || key.Length > 100)
            return BadRequest(ResponseHelper.GetErrorResponse("Invalid torrent duplicate key."));
        var rows = await review.TorrentMembersAsync(key, request.IncludeDeleted, request.Page, request.Limit, token);
        return Result(new PagedResult<TorrentDTO>(mapper.Map<List<TorrentDTO>>(rows.Items), rows.TotalCount, rows.Page, rows.Limit));
    }

    private IActionResult Result<T>(PagedResult<T> result)
    {
        var response = ResponseHelper.GetSuccessResponse(data: result.Items);
        response.Pagination = new PaginationDTO(result.Page, result.Limit, result.TotalCount);
        return Ok(response);
    }
}
