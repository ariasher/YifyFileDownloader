using Asp.Versioning;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Serilog;
using Serilog.Events;
using System.Net;
using System.Text.Json.Serialization;
using YifyApi.Extensions;
using YifyApi.Utilities.Helpers;
using YifyCommon.Extensions;
using YifyCommon.Persistence;

var builder = WebApplication.CreateBuilder(args);

// Use a single explicit URL configuration path; Kestrel endpoint overrides could bypass it.
if (builder.Configuration.GetSection("Kestrel:Endpoints").GetChildren().Any())
    throw new InvalidOperationException("Use loopback URLs instead of Kestrel endpoint overrides for the local API.");

builder.WebHost.UseUrls(LocalApiBinding.ResolveUrls(builder.Configuration["urls"]));
Log.Logger = BuildLogger(builder.Configuration);
builder.Logging.ClearProviders();
builder.Logging.AddSerilog(Log.Logger);

builder.Services
    .AddControllers()
    .AddJsonOptions(options =>
        options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()))
    .ConfigureApiBehaviorOptions(options =>
    {
        options.InvalidModelStateResponseFactory = context =>
        {
            var errors = context.ModelState.Values
                .SelectMany(value => value.Errors)
                .Select(error => string.IsNullOrWhiteSpace(error.ErrorMessage)
                    ? "Invalid request value." : error.ErrorMessage)
                .ToArray();
            return new BadRequestObjectResult(ResponseHelper.GetErrorResponse("Validation error.", errors));
        };
    });

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options => options.EnableAnnotations());
builder.Services.AddApiVersioning(config =>
{
    config.DefaultApiVersion = new ApiVersion(1, 0);
    config.AssumeDefaultVersionWhenUnspecified = true;
    config.ReportApiVersions = true;
    config.ApiVersionReader = ApiVersionReader.Combine(
        new UrlSegmentApiVersionReader(),
        new HeaderApiVersionReader("api-version"));
}).AddMvc();

var connectionString = DatabaseBootstrap.ResolveConnectionString(
    builder.Configuration.GetConnectionString("LocalDb"),
    Environment.GetEnvironmentVariable(DatabaseBootstrap.DatabasePathVariable));
builder.Services.AddDbContextFactory<YTSDbContext>(options => options.UseSqlite(connectionString));

builder.Services.AddServices();
// AutoMapper discovers its license from AUTOMAPPER_LICENSE_KEY or LUCKYPENNY_LICENSE_KEY.
builder.Services.AddAutoMapper(_ => { }, AppDomain.CurrentDomain.GetAssemblies());

var app = builder.Build();

app.UseExceptionHandler(errorApp => errorApp.Run(async context =>
{
    context.Response.StatusCode = StatusCodes.Status500InternalServerError;
    await context.Response.WriteAsJsonAsync(ResponseHelper.GetErrorResponse("An unexpected error occurred."));
}));

// Defense in depth: do not serve non-loopback network clients even if server configuration changes.
app.Use(async (context, next) =>
{
    var remote = context.Connection.RemoteIpAddress;
    if (remote is not null && !IPAddress.IsLoopback(remote))
    {
        context.Response.StatusCode = StatusCodes.Status403Forbidden;
        await context.Response.WriteAsJsonAsync(ResponseHelper.GetErrorResponse("Local access only."));
        return;
    }
    await next(context);
});

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

// HTTP on loopback is supported; HTTPS is available when explicitly configured locally.
app.UseAuthorization();
app.MapControllers();
app.Run();

Serilog.Core.Logger BuildLogger(IConfiguration configuration)
{
    var settings = configuration.GetSerilogSettings();
    return new LoggerConfiguration()
        .WriteTo.File(settings.SerilogFilePath,
            restrictedToMinimumLevel: settings.SerilogMinimumLevel.ToEnum<LogEventLevel>(),
            rollingInterval: settings.SerilogRollingInterval.ToEnum<RollingInterval>(),
            shared: settings.SerilogFileSharedBoolean,
            fileSizeLimitBytes: settings.SerilogFileSizeLimitBytesLong,
            rollOnFileSizeLimit: settings.SerilogRollOnFileSizeLimitBoolean)
        .MinimumLevel.Information()
        .CreateLogger();
}

// Expose the application entry point to ASP.NET Core integration tests.
public partial class Program { }
