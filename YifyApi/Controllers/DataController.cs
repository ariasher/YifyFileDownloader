using Microsoft.AspNetCore.Mvc;
using YifyApi.Models.DTOs;
using YifyApi.Models.Filters;
using YifyApi.Models.Transit.Request;
using YifyApi.Models.Transit.Response;
using YifyCommon.Models.Constants;
using YifyCommon.Models.Utilities;
using YifyApi.Utilities.Helpers;
using YifyApi.Utilities.Helpers.ControllerHelpers;
using YifyApi.Validations;

namespace YifyApi.Controllers;

[ApiController]
[Route("api/v{version:apiVersion}/[controller]")]
public class DataController(DataControllerHelper helper, ILogger<DataController> logger) : ControllerBase
{
    [HttpGet]
    [Route("[action]")]
    public IActionResult Get() => Ok("Hey");

    [HttpGet("Movies")]
    public async Task<IActionResult> MoviesList([FromQuery] BaseRequestDTO request, CancellationToken token)
    {
        var validation = new ValidateBaseRequestDto().Validate(request);
        if (!validation.Status)
            return BadRequest(ResponseHelper.GetErrorResponse("Validation error.", validation.Errors));

        return MovieResponse(await helper.GetMovies(request, cancellationToken: token));
    }

    [HttpGet("Movies/Filtered")]
    public async Task<IActionResult> MoviesFilteredList([FromQuery] BaseRequestDTO request, [FromQuery] MoviesRequestFilter filter, CancellationToken token)
    {
        var validation = new ValidateBaseRequestDto().Validate(request);
        if (!validation.Status)
            return BadRequest(ResponseHelper.GetErrorResponse("Validation error.", validation.Errors));

        var filterValidation = new ValidateMovieFilter(filter);
        var filterResult = filterValidation.Validate();
        if (!filterResult.Status)
            return BadRequest(ResponseHelper.GetErrorResponse("Filter validation error.", filterResult.Errors));

        filterValidation.CleanUp();
        return MovieResponse(await helper.GetMovies(request, filter, token));
    }

    [HttpGet("Movies/{id:long}")]
    public async Task<IActionResult> MovieDetail(long id, CancellationToken token, [FromQuery] MetadataScope scope = MetadataScope.Active)
    {
        if (id <= 0 || !Enum.IsDefined(scope))
            return BadRequest(ResponseHelper.GetErrorResponse("Invalid movie ID or scope."));

        var movie = await helper.GetMovie(id, scope, token);
        return movie is null
            ? NotFound(ResponseHelper.GetErrorResponse("Movie not found."))
            : Ok(ResponseHelper.GetSuccessResponse(data: movie));
    }

    [HttpPost("Movies")]
    public async Task<IActionResult> CreateMovie([FromBody] MovieMetadataInput input, CancellationToken token)
    {
        var movie = await helper.CreateMovie(input, token);
        return CreatedAtAction(nameof(MovieDetail),
            new { version = RouteData.Values["version"], id = movie.Id },
            ResponseHelper.GetSuccessResponse("Movie created.", movie));
    }

    [HttpPut("Movies/{id:long}")]
    public async Task<IActionResult> UpdateMovie(long id, [FromBody] MovieMetadataInput input, CancellationToken token)
    {
        if (id <= 0) return BadRequest(ResponseHelper.GetErrorResponse("Invalid movie ID."));

        var result = await helper.UpdateMovie(id, input, token);
        return result.Status switch
        {
            MetadataWriteStatus.Success => Ok(ResponseHelper.GetSuccessResponse("Movie updated.", result.Entity)),
            MetadataWriteStatus.NotFound => NotFound(ResponseHelper.GetErrorResponse("Movie not found.")),
            MetadataWriteStatus.Conflict => Conflict(ResponseHelper.GetErrorResponse("Restore the deleted movie before editing it.")),
            _ => throw new InvalidOperationException("Unexpected movie update result.")
        };
    }

    [HttpPut("Movies/{id:long}/activation")]
    public Task<IActionResult> SetMovieActivation(long id, [FromBody] ActivationRequest request, CancellationToken token) =>
        MovieLifecycleResponse(id, request.IsActive == true ? MetadataLifecycleAction.Activate : MetadataLifecycleAction.Deactivate, token);

    [HttpDelete("Movies/{id:long}")]
    public Task<IActionResult> DeleteMovie(long id, CancellationToken token) =>
        MovieLifecycleResponse(id, MetadataLifecycleAction.SoftDelete, token);

    [HttpPost("Movies/{id:long}/restore")]
    public Task<IActionResult> RestoreMovie(long id, CancellationToken token) =>
        MovieLifecycleResponse(id, MetadataLifecycleAction.Restore, token);

    private async Task<IActionResult> MovieLifecycleResponse(long id, MetadataLifecycleAction action, CancellationToken token)
    {
        if (id <= 0) return BadRequest(ResponseHelper.GetErrorResponse("Invalid movie ID."));
        var result = await helper.ChangeMovieLifecycle(id, action, token);
        return result.Status switch
        {
            MetadataWriteStatus.Success => Ok(ResponseHelper.GetSuccessResponse(result.Changed
                ? "Movie state updated." : "Movie state unchanged.", result.Entity)),
            MetadataWriteStatus.NotFound => NotFound(ResponseHelper.GetErrorResponse("Movie not found.")),
            MetadataWriteStatus.Conflict => Conflict(ResponseHelper.GetErrorResponse("Restore the deleted movie before changing activation.")),
            _ => throw new InvalidOperationException("Unexpected movie lifecycle result.")
        };
    }

    private IActionResult MovieResponse(PagedResult<MovieDTO> result)
    {
        logger.LogInformation("Movies found = {count}, total = {total}.", result.Items.Count, result.TotalCount);
        var response = ResponseHelper.GetSuccessResponse(result.Items.Count > 0 ? "OK" : "No record found.", result.Items);
        response.Pagination = new PaginationDTO(result.Page, result.Limit, result.TotalCount);
        return Ok(response);
    }
}
