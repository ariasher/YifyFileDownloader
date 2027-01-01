using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using YifyCommon.Models.Constants;

namespace YifyCommon.Models.Utilities;

public enum FileLogLevel { Verbose, Debug, Information, Warning, Error, Fatal }
public enum FileLogRollingInterval { Day, Hour, Month }

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record CollectionSettings
{
    [JsonRequired] public string Endpoint { get; init; } = "";
    [JsonRequired] public int MinimumYear { get; init; } = 1980;
    [JsonRequired] public int MinimumRating { get; init; } = 5;
    [JsonRequired] public int PageSize { get; init; } = 20;
    [JsonRequired] public int StartPage { get; init; } = 1;
    [JsonRequired] public int DelayMilliseconds { get; init; } = 5000;
    [JsonRequired] public int TimeoutSeconds { get; init; } = 30;
    [JsonRequired] public string Qualities { get; init; } = "1080p,720p";
    [JsonRequired] public MovieGenre Genre { get; init; } = MovieGenre.All;
    [JsonRequired] public bool BypassTlsValidation { get; init; }
}

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record FileLoggingSettings
{
    [JsonRequired] public FileLogLevel MinimumLevel { get; init; } = FileLogLevel.Information;
    [JsonRequired] public string Directory { get; init; } = "";
    [JsonRequired] public FileLogRollingInterval RollingInterval { get; init; } = FileLogRollingInterval.Day;
    [JsonRequired] public int RetainedFileCount { get; init; } = 14;
    [JsonRequired] public long FileSizeLimitBytes { get; init; } = 16 * 1024 * 1024;
}

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record ApplicationSettings
{
    [JsonRequired] public CollectionSettings Collection { get; init; } = new();
    [JsonRequired] public FileLoggingSettings Logging { get; init; } = new();

    public IReadOnlyList<string> Validate(bool forExecution = false)
    {
        var errors = new List<string>();
        if (Collection is null) errors.Add("Collection settings are required.");
        else
        {
            var c = Collection;
            if (c.Endpoint is null || c.Endpoint.Length > 200 ||
                (c.Endpoint.Length > 0 && (!Uri.TryCreate(c.Endpoint, UriKind.Absolute, out var uri) ||
                    (uri.Scheme != Uri.UriSchemeHttps && uri.Scheme != Uri.UriSchemeHttp) ||
                    string.IsNullOrEmpty(uri.Host) || uri.UserInfo.Length != 0 || uri.Query.Length != 0 ||
                    uri.Fragment.Length != 0 || c.Endpoint != c.Endpoint.Trim())))
                errors.Add("Endpoint must be empty or an absolute HTTP(S) URL (maximum 200 characters) without credentials, query or fragment.");
            else if (forExecution && string.IsNullOrEmpty(c.Endpoint))
                errors.Add("Configure the metadata endpoint before starting an execution.");
            if (c.MinimumYear is < 1900 or > 2100) errors.Add("Minimum year must be between 1900 and 2100.");
            if (c.MinimumRating is < 0 or > 10) errors.Add("Minimum rating must be between 0 and 10.");
            if (c.PageSize is < 1 or > 50) errors.Add("Page size must be between 1 and 50.");
            if (c.StartPage < 1) errors.Add("Start page must be positive.");
            if (c.DelayMilliseconds is < 0 or > 600000) errors.Add("Delay must be between 0 and 600000 milliseconds.");
            if (c.TimeoutSeconds is < 1 or > 300) errors.Add("Timeout must be between 1 and 300 seconds.");
            if (!Enum.IsDefined(c.Genre)) errors.Add("Invalid genre.");
            var qualities = c.Qualities?.Split(',', StringSplitOptions.TrimEntries) ?? [];
            if (qualities.Length == 0 || qualities.Distinct(StringComparer.OrdinalIgnoreCase).Count() != qualities.Length ||
                qualities.Any(q => q is not ("720p" or "1080p" or "2160p" or "3D" or "All")) ||
                (qualities.Contains("All") && qualities.Length != 1))
                errors.Add("Qualities must be a distinct comma-separated selection of 720p, 1080p, 2160p, 3D or All alone.");
        }
        if (Logging is null) errors.Add("Logging settings are required.");
        else
        {
            var log = Logging;
            if (!Enum.IsDefined(log.MinimumLevel)) errors.Add("Invalid logging level.");
            if (!Enum.IsDefined(log.RollingInterval)) errors.Add("Invalid log rolling interval.");
            if (log.Directory is null || log.Directory.Length > 1000 ||
                (log.Directory.Length > 0 && (!Path.IsPathFullyQualified(log.Directory) ||
                    log.Directory.IndexOfAny(Path.GetInvalidPathChars()) >= 0 || log.Directory != log.Directory.Trim())))
                errors.Add("Log directory must be empty (host default) or a valid absolute directory path.");
            if (log.RetainedFileCount is < 1 or > 365) errors.Add("Retained log file count must be between 1 and 365.");
            if (log.FileSizeLimitBytes is < 1048576 or > 1073741824)
                errors.Add("Log file size limit must be between 1 MiB and 1 GiB.");
        }
        return errors;
    }

    public void EnsureValid(bool forExecution = false)
    {
        var errors = Validate(forExecution);
        if (errors.Count > 0) throw new ValidationException(string.Join(" ", errors));
    }
}

public sealed record SettingsSnapshot(long Revision, DateTime? UpdatedAt, ApplicationSettings Settings);
