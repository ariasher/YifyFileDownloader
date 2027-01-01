using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace YifyCommon.Migrations;

/// <summary>Adds metadata lifecycle provenance, lookup indexes and restrictive foreign key.</summary>
public partial class MetadataLifecycle : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropForeignKey(
            name: "FK_TORRENT_DETAILS_MOVIE_DETAILS_MOVIE_ID",
            table: "TORRENT_DETAILS");

        migrationBuilder.AddColumn<bool>(
            name: "DELETED_BY_MOVIE",
            table: "TORRENT_DETAILS",
            type: "INTEGER",
            nullable: false,
            defaultValue: false);

        migrationBuilder.AddCheckConstraint(
            name: "CK_TORRENT_DETAILS_CASCADE_DELETE",
            table: "TORRENT_DETAILS",
            sql: "DELETED_BY_MOVIE = 0 OR DELETED_AT IS NOT NULL");

        migrationBuilder.AddForeignKey(
            name: "FK_TORRENT_DETAILS_MOVIE_DETAILS_MOVIE_ID",
            table: "TORRENT_DETAILS",
            column: "MOVIE_ID",
            principalTable: "MOVIE_DETAILS",
            principalColumn: "ID",
            onDelete: ReferentialAction.Restrict);

        migrationBuilder.CreateIndex(
            name: "IX_MOVIE_DETAILS_IMDB_CODE",
            table: "MOVIE_DETAILS",
            column: "IMDB_CODE");

        migrationBuilder.CreateIndex(
            name: "IX_MOVIE_DETAILS_DELETED_AT_IS_ACTIVE_ID",
            table: "MOVIE_DETAILS",
            columns: new[] { "DELETED_AT", "IS_ACTIVE", "ID" });

        migrationBuilder.CreateIndex(
            name: "IX_TORRENT_DETAILS_TORRENT_HASH",
            table: "TORRENT_DETAILS",
            column: "TORRENT_HASH");

        migrationBuilder.CreateIndex(
            name: "IX_TORRENT_DETAILS_MOVIE_ID_DELETED_AT_IS_ACTIVE_ID",
            table: "TORRENT_DETAILS",
            columns: new[] { "MOVIE_ID", "DELETED_AT", "IS_ACTIVE", "ID" });
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(name: "IX_MOVIE_DETAILS_IMDB_CODE", table: "MOVIE_DETAILS");
        migrationBuilder.DropIndex(name: "IX_MOVIE_DETAILS_DELETED_AT_IS_ACTIVE_ID", table: "MOVIE_DETAILS");
        migrationBuilder.DropIndex(name: "IX_TORRENT_DETAILS_TORRENT_HASH", table: "TORRENT_DETAILS");
        migrationBuilder.DropIndex(name: "IX_TORRENT_DETAILS_MOVIE_ID_DELETED_AT_IS_ACTIVE_ID", table: "TORRENT_DETAILS");

        migrationBuilder.DropForeignKey(
            name: "FK_TORRENT_DETAILS_MOVIE_DETAILS_MOVIE_ID",
            table: "TORRENT_DETAILS");

        migrationBuilder.DropCheckConstraint(
            name: "CK_TORRENT_DETAILS_CASCADE_DELETE",
            table: "TORRENT_DETAILS");

        migrationBuilder.DropColumn(name: "DELETED_BY_MOVIE", table: "TORRENT_DETAILS");

        migrationBuilder.AddForeignKey(
            name: "FK_TORRENT_DETAILS_MOVIE_DETAILS_MOVIE_ID",
            table: "TORRENT_DETAILS",
            column: "MOVIE_ID",
            principalTable: "MOVIE_DETAILS",
            principalColumn: "ID",
            onDelete: ReferentialAction.Cascade);
    }
}
