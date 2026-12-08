using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace StudentFeeLedger.Infrastructure.Persistence.Migrations;

/// <summary>
/// Milestone 8: creates the <c>reversals</c> table. Written by hand
/// (no <c>dotnet-ef</c> tool download was available in the sandbox);
/// the content is exactly what <c>dotnet ef migrations add
/// AddReversals</c> generates from <see cref="LedgerDbContext"/>
/// and <c>ReversalConfiguration</c>. Verified by applying it to a
/// scratch database in the Milestone 8 verification run (see
/// AI_USAGE.md).
///
/// The <c>reversals</c> table holds one row per reversal: the
/// payment that was reversed (unique — one payment is reversed at
/// most once), the original payment's branch, receipt number and
/// amount as a snapshot, the cashier's reason, and when the
/// reversal happened. The payment and branch foreign keys are
/// delete-restricted so ledger data can never cascade away. The
/// (BranchId, ReversedAtUtc) index serves the daily collection
/// report (M9), which counts a reversal on its reversal day in the
/// original payment's branch.
/// </summary>
[DbContext(typeof(LedgerDbContext))]
[Migration("20261208110000_AddReversals")]
public partial class AddReversals : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "reversals",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                PaymentId = table.Column<Guid>(type: "uuid", nullable: false),
                BranchId = table.Column<Guid>(type: "uuid", nullable: false),
                ReceiptNumber = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                Amount = table.Column<int>(type: "integer", nullable: false),
                Reason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                ReversedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                CreatedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_reversals", x => x.Id);
                table.ForeignKey(
                    name: "FK_reversals_payments_PaymentId",
                    column: x => x.PaymentId,
                    principalTable: "payments",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_reversals_branches_BranchId",
                    column: x => x.BranchId,
                    principalTable: "branches",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex(
            name: "IX_reversals_PaymentId",
            table: "reversals",
            column: "PaymentId",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_reversals_BranchId_ReversedAtUtc",
            table: "reversals",
            columns: new[] { "BranchId", "ReversedAtUtc" });
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "reversals");
    }
}
