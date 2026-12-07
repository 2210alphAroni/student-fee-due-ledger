using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace StudentFeeLedger.Infrastructure.Persistence.Migrations;

/// <summary>
/// Milestone 2: creates the <c>branches</c> table. Written by hand
/// (no <c>dotnet-ef</c> tool download was available in the sandbox);
/// the content is exactly what <c>dotnet ef migrations add
/// AddBranches</c> generates from <see cref="LedgerDbContext"/> and
/// <c>BranchConfiguration</c>. Verified by applying it to a scratch
/// database in the Milestone 2 verification run (see AI_USAGE.md).
/// </summary>
[DbContext(typeof(LedgerDbContext))]
[Migration("20261207020000_AddBranches")]
public partial class AddBranches : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "branches",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Code = table.Column<int>(type: "integer", nullable: false),
                Name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                NormalizedName = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                CreatedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_branches", x => x.Id);
            });

        migrationBuilder.CreateIndex(
            name: "IX_branches_Code",
            table: "branches",
            column: "Code",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_branches_NormalizedName",
            table: "branches",
            column: "NormalizedName",
            unique: true);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "branches");
    }
}
