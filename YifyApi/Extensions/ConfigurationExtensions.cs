using YifyCommon.Models.Utilities;

namespace YifyApi.Extensions;

public static class ConfigurationExtensions
{
    // Bootstrap is a separate local source until a persisted logging configuration is saved.
    public static FileLoggingSettings GetBootstrapLoggingSettings(this IConfiguration configuration) => new()
    {
        MinimumLevel = configuration.GetValue("Serilog:MinimumLevel", FileLogLevel.Information),
        RollingInterval = configuration.GetValue("Serilog:RollingInterval", FileLogRollingInterval.Day),
        RetainedFileCount = configuration.GetValue("Serilog:RetainedFileCount", 14),
        FileSizeLimitBytes = configuration.GetValue("Serilog:FileSizeLimitBytes", 16L * 1024 * 1024)
    };
}
