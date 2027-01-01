using Microsoft.Extensions.Hosting;
using Serilog;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using System.Configuration;
using YifyCommon.Persistence;
using YifyFileDownloader.Models.HelperModels;
using Serilog.Events;

namespace YifyFileDownloader.Utilities
{
    internal class Startup
    {

        // check whether db file exists
        // if not create db file and generate tables

        public static IHost BuildHost(Serilog.ILogger Logger)
        {
            string connectionString = DatabaseBootstrap.ResolveConnectionString(
                ConfigurationManager.ConnectionStrings[Utility.ConnectionStringName]?.ConnectionString,
                Environment.GetEnvironmentVariable(DatabaseBootstrap.DatabasePathVariable));

            var builder = new HostBuilder()
              .ConfigureServices((hostContext, services) =>
              {
                  services.AddDbContextFactory<YTSDbContext>(options =>
                  {
                      options.UseSqlite(connectionString);
                      //options.UseSqlServer(connectionString);
                  });

                  var serilogLogger = BuildLogger();
                  Logger = serilogLogger;

                  services.AddLogging(x =>
                  {
                      //x.SetMinimumLevel(LogLevel.Information);
                      x.ClearProviders();
                      x.AddSerilog(logger: serilogLogger, dispose: true);
                  });
              });

            return builder.Build();
        }

        private static Serilog.Core.Logger BuildLogger()
        {
            var configuredPath = ConfigurationManager.AppSettings[Utility.SerilogFilePath];
            var filePath = string.IsNullOrWhiteSpace(configuredPath) ? DatabaseBootstrap.DefaultLogPath("desktop") : configuredPath;
            var minLevel = ConfigurationManager.AppSettings[Utility.SerilogMinimumLevel];
            var restrictedToLevel = (LogEventLevel)Enum.Parse(typeof(LogEventLevel), minLevel);
            var rollingInterval = ConfigurationManager.AppSettings[Utility.SerilogRollingInterval];
            var rollingIntervalValue = (RollingInterval)Enum.Parse(typeof(RollingInterval), rollingInterval);
            var fileShared = Convert.ToBoolean(ConfigurationManager.AppSettings[Utility.SerilogFileShared]);
            var fileRollOn = Convert.ToBoolean(ConfigurationManager.AppSettings[Utility.SerilogRollOnFileSizeLimit]);
            var fileSize = Convert.ToInt64(ConfigurationManager.AppSettings[Utility.SerilogFileSizeLimitBytes]);


            return new LoggerConfiguration()
            // add a rolling file for all logs
                            .WriteTo.File(filePath,
                                          restrictedToMinimumLevel: restrictedToLevel,
                                          rollingInterval: rollingIntervalValue,
                                          shared: fileShared,
                                          fileSizeLimitBytes: fileSize,
                                          rollOnFileSizeLimit: fileRollOn)
                            // set default minimum level
                            .MinimumLevel.Debug()
                            .CreateLogger();
        }

        public static ApiSettings GetApiSettings()
        {
            ApiSettings settings = new ApiSettings(ConfigurationManager.AppSettings);
            return settings;
        }
    }
}
