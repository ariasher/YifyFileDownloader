using AutoMapper;
using Microsoft.AspNetCore.Mvc;
using YifyApi.Models.DTOs;
using YifyApi.Models.Transit.Request;
using YifyApi.Models.Transit.Response;
using YifyApi.Utilities.Helpers;
using YifyApi.Validations;
using YifyCommon.Models.Constants;
using YifyCommon.Models.DataModels;
using YifyCommon.Models.Utilities;
using YifyCommon.Services.Contracts;

namespace YifyApi.Controllers;

[ApiController]
[Route("api/v{version:apiVersion}/Data/Torrents")]
public class TorrentController(ITorrentDetailsService torrents, IMapper mapper) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> List([FromQuery] TorrentListRequest request, CancellationToken token)
    {
        var validation = new ValidateBaseRequestDto().Validate(request);
        if (!validation.Status)
            return BadRequest(ResponseHelper.GetErrorResponse("Validation error.", validation.Errors));
        if (!Enum.IsDefined(request.Sort) || !Enum.IsDefined(request.Order))
            return BadRequest(ResponseHelper.GetErrorResponse("Invalid ordering."));

        var result = await torrents.SearchAsync(request.Page, request.Limit, request.Scope,
            new TorrentSearchCriteria(request.MovieId, request.Hash, request.Quality, request.Type, request.Sort, request.Order), token);
        var response = ResponseHelper.GetSuccessResponse(data: mapper.Map<List<TorrentDTO>>(result.Items));
        response.Pagination = new PaginationDTO(result.Page, result.Limit, result.TotalCount);
        return Ok(response);
    }

    [HttpGet("{id:long}")]
    public async Task<IActionResult> Detail(long id, CancellationToken token, [FromQuery] MetadataScope scope = MetadataScope.Active)
    {
        if (id <= 0 || !Enum.IsDefined(scope))
            return BadRequest(ResponseHelper.GetErrorResponse("Invalid torrent ID or scope."));
        var torrent = await torrents.FindDetailAsync(id, scope, token);
        return torrent is null ? NotFound(ResponseHelper.GetErrorResponse("Torrent not found."))
            : Ok(ResponseHelper.GetSuccessResponse(data: mapper.Map<TorrentDTO>(torrent)));
    }

    [HttpPost]
    public async Task<IActionResult> Create([FromBody] TorrentCreateInput input, CancellationToken token)
    {
        var result = await torrents.CreateAsync(input, token);
        if (result.Status != MetadataWriteStatus.Success) return WriteResponse(result);
        var torrent = mapper.Map<TorrentDTO>(result.Entity!);
        return CreatedAtAction(nameof(Detail),
            new { version = RouteData.Values["version"], id = torrent.Id, scope = MetadataScope.All.ToString() },
            ResponseHelper.GetSuccessResponse("Torrent created.", torrent));
    }

    [HttpPut("{id:long}")]
    public async Task<IActionResult> Update(long id, [FromBody] TorrentMetadataInput input, CancellationToken token)
    {
        if (id <= 0) return BadRequest(ResponseHelper.GetErrorResponse("Invalid torrent ID."));
        return WriteResponse(await torrents.UpdateAsync(id, input, token));
    }

    [HttpPut("{id:long}/activation")]
    public Task<IActionResult> SetActivation(long id, [FromBody] ActivationRequest request, CancellationToken token) =>
        Lifecycle(id, request.IsActive == true ? MetadataLifecycleAction.Activate : MetadataLifecycleAction.Deactivate, token);

    [HttpDelete("{id:long}")]
    public Task<IActionResult> Delete(long id, CancellationToken token) => Lifecycle(id, MetadataLifecycleAction.SoftDelete, token);

    [HttpPost("{id:long}/restore")]
    public Task<IActionResult> Restore(long id, CancellationToken token) => Lifecycle(id, MetadataLifecycleAction.Restore, token);

    private async Task<IActionResult> Lifecycle(long id, MetadataLifecycleAction action, CancellationToken token)
    {
        if (id <= 0) return BadRequest(ResponseHelper.GetErrorResponse("Invalid torrent ID."));
        return WriteResponse(await torrents.ChangeLifecycleAsync(id, action, token));
    }

    private IActionResult WriteResponse(MetadataWriteResult<TorrentDetails> result) => result.Status switch
    {
        MetadataWriteStatus.Success => Ok(ResponseHelper.GetSuccessResponse(result.Changed
            ? "Torrent updated." : "Torrent unchanged.", mapper.Map<TorrentDTO>(result.Entity!))),
        MetadataWriteStatus.NotFound => NotFound(ResponseHelper.GetErrorResponse("Torrent or parent movie not found.")),
        MetadataWriteStatus.Conflict => Conflict(ResponseHelper.GetErrorResponse("Operation unavailable while the torrent or its parent is deleted. Restore the movie or torrent first.")),
        _ => throw new InvalidOperationException("Unexpected torrent update result.")
    };
}
