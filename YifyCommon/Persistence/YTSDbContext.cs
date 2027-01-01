using Microsoft.EntityFrameworkCore;
using YifyCommon.Extensions;
using YifyCommon.Models.DataModels;

namespace YifyCommon.Persistence;

public class YTSDbContext : DbContext
{
    public YTSDbContext(DbContextOptions<YTSDbContext> options) : base(options)
    {
    }
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<MovieDetails>()
            .HasMany(m => m.Torrents)
            .WithOne(t => t.MovieDetails)
            .HasForeignKey(t => t.MovieId)
            .HasPrincipalKey(m => m.Id)
            .OnDelete(DeleteBehavior.Restrict);

        modelBuilder.Entity<API>().Property(b => b.IsActive).HasDefaultValue(true);
        modelBuilder.Entity<MovieDetails>().Property(b => b.IsActive).HasDefaultValue(true);
        modelBuilder.Entity<TorrentDetails>().Property(b => b.IsActive).HasDefaultValue(true);
        modelBuilder.Entity<InstanceLogs>().Property(b => b.IsActive).HasDefaultValue(true);

        modelBuilder.Entity<TorrentDetails>().Property(t => t.DeletedByMovie).HasDefaultValue(false);
        modelBuilder.Entity<TorrentDetails>().ToTable(table => table.HasCheckConstraint(
            "CK_TORRENT_DETAILS_CASCADE_DELETE",
            "DELETED_BY_MOVIE = 0 OR DELETED_AT IS NOT NULL"));

        modelBuilder.Entity<API>().Property(b => b.Response).HasColumnType("blob");

        var settings = modelBuilder.Entity<ApplicationSettingsRow>();
        settings.ToTable("APPLICATION_SETTINGS", table =>
        {
            table.HasCheckConstraint("CK_APPLICATION_SETTINGS_SINGLETON", "ID = 1");
            table.HasCheckConstraint("CK_APPLICATION_SETTINGS_REVISION", "REVISION > 0");
            table.HasCheckConstraint("CK_APPLICATION_SETTINGS_SCHEMA", "SCHEMA_VERSION > 0");
        });
        settings.HasKey(row => row.Id);
        settings.Property(row => row.Id).HasColumnName("ID").ValueGeneratedNever();
        settings.Property(row => row.SchemaVersion).HasColumnName("SCHEMA_VERSION");
        settings.Property(row => row.Revision).HasColumnName("REVISION").IsConcurrencyToken();
        settings.Property(row => row.UpdatedAt).HasColumnName("UPDATED_AT");
        settings.Property(row => row.Payload).HasColumnName("PAYLOAD").IsRequired();

        modelBuilder.Entity<CollectionExecutionRow>().ToTable(table =>
        {
            table.HasCheckConstraint("CK_COLLECTION_EXECUTION_COUNTERS",
                "NEXT_PAGE >= 1 AND PAGES_COMMITTED >= 0 AND MOVIES_COMMITTED >= 0 AND TORRENTS_COMMITTED >= 0");
            table.HasCheckConstraint("CK_COLLECTION_EXECUTION_STATE", "STATE BETWEEN 0 AND 5");
            table.HasCheckConstraint("CK_COLLECTION_EXECUTION_SOURCE", "SOURCE BETWEEN 0 AND 2");
        });
    }

    // Movie/torrent data must be removed logically through lifecycle services.
    // Restrict the relationship as well, so the database does not cascade a hard delete.
    private void PrepareSave()
    {
        if (ChangeTracker.Entries().Any(entry =>
            entry.State == EntityState.Deleted &&
            entry.Entity is global::YifyCommon.Models.DataModels.MovieDetails or global::YifyCommon.Models.DataModels.TorrentDetails))
        {
            throw new InvalidOperationException("Hard deletion of movie or torrent metadata is not permitted.");
        }

        this.EnsureStringLengths();
    }

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        PrepareSave();
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    public override Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        PrepareSave();
        return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
    }

    public DbSet<CollectionExecutionRow> CollectionExecutions { get; set; }
    public DbSet<ApplicationSettingsRow> ApplicationSettings { get; set; }
    public DbSet<API> APIs { get; set; }
    public DbSet<MovieDetails> MovieDetails { get; set; }
    public DbSet<TorrentDetails> TorrentDetails { get; set; }
    public DbSet<InstanceLogs> InstanceLogs { get; set; }
}
