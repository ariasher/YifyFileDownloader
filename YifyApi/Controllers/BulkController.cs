using Microsoft.AspNetCore.Mvc;
using YifyApi.Utilities.Helpers;
using YifyCommon.Models.Utilities;
using YifyCommon.Services;

namespace YifyApi.Controllers;

[ApiController]
[Route("api/v{version:apiVersion}/Data")]
public class BulkController(BulkMetadataService bulk) : ControllerBase
{
    [HttpPost("Movies/Bulk")]
    public async Task<IActionResult> Movies([FromBody] BulkLifecycleRequest request, CancellationToken token) =>
        Result(await bulk.ChangeMoviesAsync(request, token));

    [HttpPost("Torrents/Bulk")]
    public async Task<IActionResult> Torrents([FromBody] BulkLifecycleRequest request, CancellationToken token) =>
        Result(await bulk.ChangeTorrentsAsync(request, token));

    private IActionResult Result(BulkLifecycleResult result) => result.Committed
        ? Ok(ResponseHelper.GetSuccessResponse("Bulk operation completed.", result))
        : Conflict(ResponseHelper.GetErrorResponse("Bulk operation rejected; no changes were committed.", result));
}
