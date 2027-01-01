using AutoMapper;
using Microsoft.AspNetCore.Mvc;
using System.Xml;
using YifyApi.Models.DTOs;
using YifyApi.Models.Transit.Request;
using YifyApi.Utilities.Helpers;
using YifyApi.Utilities.Helpers.ControllerHelpers;
using YifyApi.Validations;
using YifyCommon.Models.Utilities;
using YifyCommon.Services.Contracts;

namespace YifyApi.Controllers;

[ApiController]
[Route("api/v{version:apiVersion}/Data")]
public sealed class ExportController(DataControllerHelper helper, ITorrentDetailsService torrents, IMapper mapper) : ControllerBase
{
    [HttpPost("Movies/Export")]
    public async Task<IActionResult> Movies([FromBody] MovieExportRequest request, CancellationToken token)
    {
        if (request.Filter is not null)
        {
            var validation = new ValidateMovieFilter(request.Filter);
            var result = validation.Validate();
            if (!result.Status)
                return BadRequest(ResponseHelper.GetErrorResponse("Filter validation error.", result.Errors));
            validation.CleanUp();
        }

        var rows = await helper.ExportMovies(request.Scope, request.Filter, request.Ids, token);
        return Export(rows, request, "movies", MetadataExportFile.MovieColumns, token);
    }

    [HttpPost("Torrents/Export")]
    public async Task<IActionResult> Torrents([FromBody] TorrentExportRequest request, CancellationToken token)
    {
        var rows = await torrents.ExportAsync(request.Scope,
            new TorrentSearchCriteria(request.MovieId, request.Hash, request.Quality, request.Type, request.Sort, request.Order),
            request.Ids, token);
        return Export(mapper.Map<List<TorrentDTO>>(rows), request, "torrents", MetadataExportFile.TorrentColumns, token);
    }

    private IActionResult Export<T>(IReadOnlyList<T> rows, MetadataExportRequest request, string resource,
        string[] columns, CancellationToken token)
    {
        if (rows.Count > MetadataExportLimits.MaxRecords)
            return BadRequest(ResponseHelper.GetErrorResponse("Export exceeds 10000 records; narrow the selection or filters."));
        if (request.Ids is { } ids && rows.Count != ids.Length)
            return Conflict(ResponseHelper.GetErrorResponse("One or more selected records are missing or outside the requested scope/filter. No file was generated."));

        try
        {
            var file = MetadataExportFile.Create(rows, request.Format!.Value, resource, columns, token);
            return File(file.Bytes, file.ContentType, file.FileName);
        }
        catch (XmlException)
        {
            return UnprocessableEntity(ResponseHelper.GetErrorResponse("A record contains a character that XML cannot represent. Export as JSON instead."));
        }
    }
}
