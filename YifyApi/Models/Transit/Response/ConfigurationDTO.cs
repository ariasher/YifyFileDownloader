using YifyCommon.Models.Utilities;

namespace YifyApi.Models.Transit.Response;

public sealed record ConfigurationDTO(long Revision, DateTime? UpdatedAt, ApplicationSettings Settings,
    bool ExecutionSettingsValid, IReadOnlyList<string> ExecutionValidationErrors)
{
    public static ConfigurationDTO FromSnapshot(SettingsSnapshot snapshot)
    {
        var errors = snapshot.Settings.Validate(forExecution: true);
        return new(snapshot.Revision, snapshot.UpdatedAt, snapshot.Settings, errors.Count == 0, errors);
    }
}
