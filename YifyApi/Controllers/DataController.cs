using Microsoft.AspNetCore.Mvc;
using YifyApi.Models.Filters;
using YifyApi.Models.Transit.Request;
using YifyApi.Models.Transit.Response.Contracts;
using YifyApi.Utilities.Helpers;
using YifyApi.Utilities.Helpers.ControllerHelpers;
using YifyApi.Validations;

namespace YifyApi.Controllers
{
    [ApiController]
    [Route("api/v{version:apiVersion}/[controller]")]
    public class DataController : ControllerBase
    {
        private readonly DataControllerHelper _helper;
        private readonly ILogger<DataController> _logger;

        public DataController(DataControllerHelper helper, ILogger<DataController> logger)
        {
            _helper = helper;
            _logger = logger;
        }

        [HttpGet]
        [Route("[action]")]
        //[ApiVersion("1.0")]
        public IActionResult Get()
        {
            return Ok("Hey");
        }

        [HttpGet]
        [Route("Movies")]
        public async Task<IActionResult> MoviesList([FromQuery] BaseRequestDTO request)
        {
            IResponseDTO response;

            try
            {
                _logger.LogInformation("Validating request data.");
                var validation = new ValidateBaseRequestDto();
                var validationResult = validation.Validate(request);
                _logger.LogInformation("Validated request data.");

                if (!validationResult.Status)
                {
                    response = ResponseHelper.GetErrorResponse("Validation error.", validationResult.Errors);
                    return BadRequest(response);
                }

                _logger.LogInformation("Retrieving movies data.");
                var moviesList = await _helper.GetMovies(request);
                _logger.LogInformation("Retrieved movies data.");

                if (moviesList == null)
                {
                    response = ResponseHelper.GetErrorResponse("No record found.");
                    return BadRequest(response);
                }

                int movieCount = moviesList.Count();
                string message = movieCount > 0 ? "OK" : "No record found.";
                _logger.LogInformation("Movies found = {count}.", movieCount);

                response = ResponseHelper.GetSuccessResponse(message, moviesList);
                return Ok(response);
            }
            catch (Exception ex)
            {
                response = ResponseHelper.GetErrorResponse("An error occurred.");
                AddErrorLog(nameof(MoviesList), ex);
                return BadRequest(response);
            }
        }

        [HttpGet]
        [Route("Movies/Filtered")]
        public async Task<IActionResult> MoviesFilteredList([FromQuery] BaseRequestDTO request, [FromQuery] MoviesRequestFilter filter)
        {
            IResponseDTO response;

            try
            {
                _logger.LogInformation("Validating request data.");
                var validation = new ValidateBaseRequestDto();
                var validationResult = validation.Validate(request);
                _logger.LogInformation("Validated request data.");

                if (!validationResult.Status)
                {
                    response = ResponseHelper.GetErrorResponse("Validation error.", validationResult.Errors);
                    return BadRequest(response);
                }

                _logger.LogInformation("Retrieving movies data.");
                var moviesList = await _helper.GetMovies(request);
                _logger.LogInformation("Retrieved movies data.");

                if (moviesList == null)
                {
                    response = ResponseHelper.GetErrorResponse("No record found.");
                    return BadRequest(response);
                }

                int movieCount = moviesList.Count();
                string message = movieCount > 0 ? "OK" : "No record found.";
                _logger.LogInformation("Movies found = {count}.", movieCount);

                response = ResponseHelper.GetSuccessResponse(message, moviesList);
                return Ok(response);
            }
            catch (Exception ex)
            {
                response = ResponseHelper.GetErrorResponse("An error occurred.");
                AddErrorLog(nameof(MoviesList), ex);
                return BadRequest(response);
            }
        }


        private void AddErrorLog(string method, Exception ex)
        {
            _logger.LogError($"Exception in {method}. Error: {ex.Message}.", ex.StackTrace);

            if (ex.InnerException != null)
                _logger.LogError(ex.InnerException.Message, ex.InnerException.StackTrace);
        }
    }
}
