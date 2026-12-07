using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace StudentFeeLedger.Infrastructure.Persistence.Migrations;

/// <summary>
/// Milestone 4: creates the <c>students</c> and
/// <c>student_courses</c> tables. Written by hand (no
/// <c>dotnet-ef</c> tool download was available in the sandbox); the
/// content is exactly what <c>dotnet ef migrations add
/// AddStudents</c> generates from <see cref="LedgerDbContext"/>,
/// <c>StudentConfiguration</c> and
/// <c>StudentCourseConfiguration</c>. Verified by applying it to a
/// scratch database in the Milestone 4 verification run (see
/// AI_USAGE.md).
///
/// The <c>student_courses</c> rows are the enrolment-time snapshot:
/// course name, fee, discount and payable as they were when the
/// student enrolled. The <c>CourseId</c> has no foreign key (see
/// <c>StudentCourse</c>); the branch and program foreign keys are
/// delete-restricted so ledger data can never cascade away.
/// </summary>
[DbContext(typeof(LedgerDbContext))]
[Migration("20261207060000_AddStudents")]
public partial class AddStudents : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "students",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                Mobile = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                BranchId = table.Column<Guid>(type: "uuid", nullable: false),
                ProgramId = table.Column<Guid>(type: "uuid", nullable: false),
                DiscountPercent = table.Column<decimal>(type: "numeric(5,2)", nullable: false),
                TotalFee = table.Column<int>(type: "integer", nullable: false),
                TotalDiscount = table.Column<int>(type: "integer", nullable: false),
                TotalPayable = table.Column<int>(type: "integer", nullable: false),
                CreatedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_students", x => x.Id);
                table.ForeignKey(
                    name: "FK_students_branches_BranchId",
                    column: x => x.BranchId,
                    principalTable: "branches",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_students_programs_ProgramId",
                    column: x => x.ProgramId,
                    principalTable: "programs",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "student_courses",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                StudentId = table.Column<Guid>(type: "uuid", nullable: false),
                CourseId = table.Column<Guid>(type: "uuid", nullable: false),
                CourseName = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                Position = table.Column<int>(type: "integer", nullable: false),
                Fee = table.Column<int>(type: "integer", nullable: false),
                Discount = table.Column<int>(type: "integer", nullable: false),
                Payable = table.Column<int>(type: "integer", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_student_courses", x => x.Id);
                table.ForeignKey(
                    name: "FK_student_courses_students_StudentId",
                    column: x => x.StudentId,
                    principalTable: "students",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_students_BranchId",
            table: "students",
            column: "BranchId");

        migrationBuilder.CreateIndex(
            name: "IX_students_Mobile",
            table: "students",
            column: "Mobile");

        migrationBuilder.CreateIndex(
            name: "IX_students_ProgramId",
            table: "students",
            column: "ProgramId");

        migrationBuilder.CreateIndex(
            name: "IX_student_courses_StudentId",
            table: "student_courses",
            column: "StudentId");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "student_courses");

        migrationBuilder.DropTable(
            name: "students");
    }
}
