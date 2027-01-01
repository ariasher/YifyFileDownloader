using Microsoft.AspNetCore.Mvc;
using YifyApi.Models.Transit.Request;
using YifyApi.Models.Transit.Response;
using YifyApi.Utilities.Helpers;
using YifyCommon.Services;

namespace YifyApi.Controllers;

[ApiController]
[Route("api/v{version:apiVersion}/Configuration")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class ConfigurationController(ApplicationSettingsService settings) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Get(CancellationToken token) =>
        Ok(ResponseHelper.GetSuccessResponse(data: ConfigurationDTO.FromSnapshot(await settings.GetAsync(token))));

    [HttpPut]
    public async Task<IActionResult> Update([FromBody] UpdateConfigurationRequest request, CancellationToken token)
    {
        var validation = request.Settings!.Validate();
        if (validation.Count > 0)
            return BadRequest(ResponseHelper.GetErrorResponse("Configuration validation error.", validation));

        var updated = await settings.SaveAsync(request.Settings, request.ExpectedRevision!.Value, token);
        if (updated is null)
        {
            var current = ConfigurationDTO.FromSnapshot(await settings.GetAsync(token));
            return Conflict(ResponseHelper.GetErrorResponse(
                "Configuration was changed since it was loaded. Review the current revision before saving again.", current));
        }

        return Ok(ResponseHelper.GetSuccessResponse("Configuration saved.", ConfigurationDTO.FromSnapshot(updated)));
    }
}
