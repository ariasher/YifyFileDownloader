namespace YifyCommon.Models.DataModels;

// A single versioned document; deliberately not part of the metadata soft-delete hierarchy.
public sealed class ApplicationSettingsRow
{
    public int Id { get; set; }
    public int SchemaVersion { get; set; }
    public long Revision { get; set; }
    public DateTime UpdatedAt { get; set; }
    public string Payload { get; set; } = "";
}
