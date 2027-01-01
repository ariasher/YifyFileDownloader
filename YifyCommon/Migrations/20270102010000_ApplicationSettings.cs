using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace YifyCommon.Migrations;

public partial class ApplicationSettings : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "APPLICATION_SETTINGS",
            columns: table => new
            {
                ID = table.Column<int>(type: "INTEGER", nullable: false),
                SCHEMA_VERSION = table.Column<int>(type: "INTEGER", nullable: false),
                REVISION = table.Column<long>(type: "INTEGER", nullable: false),
                UPDATED_AT = table.Column<DateTime>(type: "TEXT", nullable: false),
                PAYLOAD = table.Column<string>(type: "TEXT", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_APPLICATION_SETTINGS", row => row.ID);
                table.CheckConstraint("CK_APPLICATION_SETTINGS_SINGLETON", "ID = 1");
                table.CheckConstraint("CK_APPLICATION_SETTINGS_REVISION", "REVISION > 0");
                table.CheckConstraint("CK_APPLICATION_SETTINGS_SCHEMA", "SCHEMA_VERSION > 0");
            });
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(name: "APPLICATION_SETTINGS");
    }
}
