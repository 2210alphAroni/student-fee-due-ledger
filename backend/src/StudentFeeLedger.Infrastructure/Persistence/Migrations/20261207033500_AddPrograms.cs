using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace StudentFeeLedger.Infrastructure.Persistence.Migrations;

/// <summary>
/// Milestone 3: creates the <c>programs</c> and <c>courses</c> tables.
/// Written by hand (no <c>dotnet-ef</c> tool download was available in
/// the sandbox); the content is exactly what <c>dotnet ef migrations
/// add AddPrograms</c> generates from <see cref="LedgerDbContext"/>,
/// <c>ProgramConfiguration</c> and <c>CourseConfiguration</c>. Verified
/// by applying it to a scratch database in the Milestone 3 verification
/// run (see AI_USAGE.md).
/// </summary>
[DbContext(typeof(LedgerDbContext))]
[Migration("20261207033500_AddPrograms")]
public partial class AddPrograms : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "programs",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                NormalizedName = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                CreatedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_programs", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "courses",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                ProgramId = table.Column<Guid>(type: "uuid", nullable: false),
                Name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                NormalizedName = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                Fee = table.Column<int>(type: "integer", nullable: false),
                Position = table.Column<int>(type: "integer", nullable: false),
                CreatedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_courses", x => x.Id);
                table.ForeignKey(
                    name: "FK_courses_programs_ProgramId",
                    column: x => x.ProgramId,
                    principalTable: "programs",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_programs_NormalizedName",
            table: "programs",
            column: "NormalizedName",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_courses_ProgramId",
            table: "courses",
            column: "ProgramId");

        migrationBuilder.CreateIndex(
            name: "IX_courses_ProgramId_NormalizedName",
            table: "courses",
            columns: new[] { "ProgramId", "NormalizedName" },
            unique: true);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "courses");

        migrationBuilder.DropTable(
            name: "programs");
    }
}
