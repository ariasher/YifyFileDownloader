using Microsoft.AspNetCore.Mvc;
using YifyApi.Models.DTOs;
using YifyApi.Models.Filters;
using YifyApi.Models.Transit.Request;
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
    public async Task<IActionResult> MoviesList([FromQuery] BaseRequestDTO request)
    {
        var validation = new ValidateBaseRequestDto().Validate(request);
        if (!validation.Status)
            return BadRequest(ResponseHelper.GetErrorResponse("Validation error.", validation.Errors));

        return MovieResponse(await helper.GetMovies(request));
    }

    [HttpGet("Movies/Filtered")]
    public async Task<IActionResult> MoviesFilteredList([FromQuery] BaseRequestDTO request, [FromQuery] MoviesRequestFilter filter)
    {
        var validation = new ValidateBaseRequestDto().Validate(request);
        if (!validation.Status)
            return BadRequest(ResponseHelper.GetErrorResponse("Validation error.", validation.Errors));

        var filterValidation = new ValidateMovieFilter(filter);
        var filterResult = filterValidation.Validate();
        if (!filterResult.Status)
            return BadRequest(ResponseHelper.GetErrorResponse("Filter validation error.", filterResult.Errors));

        filterValidation.CleanUp();
        return MovieResponse(await helper.GetMovies(request, filter));
    }

    private IActionResult MovieResponse(IEnumerable<MovieDTO> movies)
    {
        var items = movies.ToList();
        logger.LogInformation("Movies found = {count}.", items.Count);
        return Ok(ResponseHelper.GetSuccessResponse(items.Count > 0 ? "OK" : "No record found.", items));
    }
}
