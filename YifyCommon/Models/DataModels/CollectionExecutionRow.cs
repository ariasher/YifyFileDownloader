using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;
using YifyCommon.Collection;

namespace YifyCommon.Models.DataModels;

[Table("COLLECTION_EXECUTION")]
[Index(nameof(State), nameof(StartedAt))]
public sealed class CollectionExecutionRow
{
    [Key, DatabaseGenerated(DatabaseGeneratedOption.None), Column("ID")] public Guid Id { get; set; }
    [Column("SOURCE")] public CollectionSource Source { get; set; }
    [Column("STATE")] public CollectionExecutionState State { get; set; }
    [Column("STARTED_AT")] public DateTime StartedAt { get; set; }
    [Column("UPDATED_AT")] public DateTime UpdatedAt { get; set; }
    [Column("FINISHED_AT")] public DateTime? FinishedAt { get; set; }
    [Column("SETTINGS_REVISION")] public long SettingsRevision { get; set; }
    [Column("SETTINGS_UPDATED_AT")] public DateTime? SettingsUpdatedAt { get; set; }
    [Column("SETTINGS_SCHEMA_VERSION")] public int SettingsSchemaVersion { get; set; }
    [Column("SETTINGS_JSON")] public string SettingsJson { get; set; } = "";
    [Column("NEXT_PAGE")] public long NextPage { get; set; }
    [Column("PAGES_COMMITTED")] public long PagesCommitted { get; set; }
    [Column("MOVIES_COMMITTED")] public long MoviesCommitted { get; set; }
    [Column("TORRENTS_COMMITTED")] public long TorrentsCommitted { get; set; }
    [Column("HAS_MORE")] public bool HasMore { get; set; }
    [MaxLength(500), Column("ERROR")] public string? Error { get; set; }
}
