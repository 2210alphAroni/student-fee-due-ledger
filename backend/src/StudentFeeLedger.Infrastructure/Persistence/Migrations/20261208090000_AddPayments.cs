using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace StudentFeeLedger.Infrastructure.Persistence.Migrations;

/// <summary>
/// Milestone 7: creates the <c>payments</c> and
/// <c>receipt_counters</c> tables. Written by hand (no
/// <c>dotnet-ef</c> tool download was available in the sandbox); the
/// content is exactly what <c>dotnet ef migrations add
/// AddPayments</c> generates from <see cref="LedgerDbContext"/>,
/// <c>PaymentConfiguration</c> and
/// <c>ReceiptCounterConfiguration</c>. Verified by applying it to a
/// scratch database in the Milestone 7 verification run (see
/// AI_USAGE.md).
///
/// The <c>payments</c> table holds one row per payment: the student
/// and branch it belongs to, the 10-digit receipt number (unique
/// across the whole ledger), the amount in whole taka, and when the
/// cashier took the money. The student and branch foreign keys are
/// delete-restricted so ledger data can never cascade away.
///
/// The <c>receipt_counters</c> table holds one row per branch with
/// the last receipt sequence handed out for that branch. The row is
/// read and updated inside the same transaction as the payment
/// insert, so a failed payment never consumes a receipt number —
/// no gaps, no duplicates, even under concurrency or failures.
/// </summary>
[DbContext(typeof(LedgerDbContext))]
[Migration("20261208090000_AddPayments")]
public partial class AddPayments : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "payments",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                StudentId = table.Column<Guid>(type: "uuid", nullable: false),
                BranchId = table.Column<Guid>(type: "uuid", nullable: false),
                ReceiptNumber = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                Amount = table.Column<int>(type: "integer", nullable: false),
                ReceivedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                CreatedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_payments", x => x.Id);
                table.ForeignKey(
                    name: "FK_payments_students_StudentId",
                    column: x => x.StudentId,
                    principalTable: "students",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_payments_branches_BranchId",
                    column: x => x.BranchId,
                    principalTable: "branches",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "receipt_counters",
            columns: table => new
            {
                BranchId = table.Column<Guid>(type: "uuid", nullable: false),
                LastSequence = table.Column<int>(type: "integer", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_receipt_counters", x => x.BranchId);
                table.ForeignKey(
                    name: "FK_receipt_counters_branches_BranchId",
                    column: x => x.BranchId,
                    principalTable: "branches",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex(
            name: "IX_payments_ReceiptNumber",
            table: "payments",
            column: "ReceiptNumber",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_payments_StudentId",
            table: "payments",
            column: "StudentId");

        migrationBuilder.CreateIndex(
            name: "IX_payments_BranchId_ReceivedAtUtc",
            table: "payments",
            columns: new[] { "BranchId", "ReceivedAtUtc" });
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "receipt_counters");

        migrationBuilder.DropTable(
            name: "payments");
    }
}
