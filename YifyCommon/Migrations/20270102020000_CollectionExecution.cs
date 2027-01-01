using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace YifyCommon.Migrations;

public partial class CollectionExecution : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "COLLECTION_EXECUTION",
            columns: table => new
            {
                ID = table.Column<Guid>(type: "TEXT", nullable: false),
                SOURCE = table.Column<int>(type: "INTEGER", nullable: false),
                STATE = table.Column<int>(type: "INTEGER", nullable: false),
                STARTED_AT = table.Column<DateTime>(type: "TEXT", nullable: false),
                UPDATED_AT = table.Column<DateTime>(type: "TEXT", nullable: false),
                FINISHED_AT = table.Column<DateTime>(type: "TEXT", nullable: true),
                SETTINGS_REVISION = table.Column<long>(type: "INTEGER", nullable: false),
                SETTINGS_UPDATED_AT = table.Column<DateTime>(type: "TEXT", nullable: true),
                SETTINGS_SCHEMA_VERSION = table.Column<int>(type: "INTEGER", nullable: false),
                SETTINGS_JSON = table.Column<string>(type: "TEXT", nullable: false),
                NEXT_PAGE = table.Column<long>(type: "INTEGER", nullable: false),
                PAGES_COMMITTED = table.Column<long>(type: "INTEGER", nullable: false),
                MOVIES_COMMITTED = table.Column<long>(type: "INTEGER", nullable: false),
                TORRENTS_COMMITTED = table.Column<long>(type: "INTEGER", nullable: false),
                HAS_MORE = table.Column<bool>(type: "INTEGER", nullable: false),
                ERROR = table.Column<string>(type: "TEXT", maxLength: 500, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_COLLECTION_EXECUTION", row => row.ID);
                table.CheckConstraint("CK_COLLECTION_EXECUTION_COUNTERS",
                    "NEXT_PAGE >= 1 AND PAGES_COMMITTED >= 0 AND MOVIES_COMMITTED >= 0 AND TORRENTS_COMMITTED >= 0");
                table.CheckConstraint("CK_COLLECTION_EXECUTION_SOURCE", "SOURCE BETWEEN 0 AND 2");
                table.CheckConstraint("CK_COLLECTION_EXECUTION_STATE", "STATE BETWEEN 0 AND 5");
            });
        migrationBuilder.CreateIndex(
            name: "IX_COLLECTION_EXECUTION_STATE_STARTED_AT",
            table: "COLLECTION_EXECUTION", columns: new[] { "STATE", "STARTED_AT" });
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(name: "COLLECTION_EXECUTION");
    }
}
