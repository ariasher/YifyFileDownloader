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

        this.AutoTruncateStringToMaxLength();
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

    public DbSet<API> APIs { get; set; }
    public DbSet<MovieDetails> MovieDetails { get; set; }
    public DbSet<TorrentDetails> TorrentDetails { get; set; }
    public DbSet<InstanceLogs> InstanceLogs { get; set; }
}
