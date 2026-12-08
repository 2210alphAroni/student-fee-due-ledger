using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;
using StudentFeeLedger.Infrastructure.Persistence;

#nullable disable

namespace StudentFeeLedger.Infrastructure.Persistence.Migrations;

[DbContext(typeof(LedgerDbContext))]
partial class LedgerDbContextModelSnapshot : ModelSnapshot
{
    protected override void BuildModel(ModelBuilder modelBuilder)
    {
#pragma warning disable 612, 618
        modelBuilder
            .HasAnnotation("ProductVersion", "8.0.11")
            .HasAnnotation("Relational:MaxIdentifierLength", 63);

        NpgsqlModelBuilderExtensions.UseIdentityByDefaultColumns(modelBuilder);

        modelBuilder.Entity("StudentFeeLedger.Domain.Branches.Branch", b =>
            {
                b.Property<Guid>("Id")
                    .HasColumnType("uuid");

                b.Property<int>("Code")
                    .HasColumnType("integer");

                b.Property<DateTimeOffset>("CreatedAtUtc")
                    .HasColumnType("timestamp with time zone");

                b.Property<string>("Name")
                    .IsRequired()
                    .HasMaxLength(100)
                    .HasColumnType("character varying(100)");

                b.Property<string>("NormalizedName")
                    .IsRequired()
                    .HasMaxLength(100)
                    .HasColumnType("character varying(100)");

                b.HasKey("Id");

                b.HasIndex("Code")
                    .IsUnique();

                b.HasIndex("NormalizedName")
                    .IsUnique();

                b.ToTable("branches", (string)null);
            });

        modelBuilder.Entity("StudentFeeLedger.Domain.Programs.Course", b =>
            {
                b.Property<Guid>("Id")
                    .HasColumnType("uuid");

                b.Property<DateTimeOffset>("CreatedAtUtc")
                    .HasColumnType("timestamp with time zone");

                b.Property<int>("Fee")
                    .HasColumnType("integer");

                b.Property<int>("Position")
                    .HasColumnType("integer");

                b.Property<string>("Name")
                    .IsRequired()
                    .HasMaxLength(100)
                    .HasColumnType("character varying(100)");

                b.Property<string>("NormalizedName")
                    .IsRequired()
                    .HasMaxLength(100)
                    .HasColumnType("character varying(100)");

                b.Property<Guid>("ProgramId")
                    .HasColumnType("uuid");

                b.HasKey("Id");

                b.HasIndex("ProgramId");

                b.HasIndex("ProgramId", "NormalizedName")
                    .IsUnique();

                b.ToTable("courses", (string)null);
            });

        modelBuilder.Entity("StudentFeeLedger.Domain.Programs.Program", b =>
            {
                b.Property<Guid>("Id")
                    .HasColumnType("uuid");

                b.Property<DateTimeOffset>("CreatedAtUtc")
                    .HasColumnType("timestamp with time zone");

                b.Property<string>("Name")
                    .IsRequired()
                    .HasMaxLength(100)
                    .HasColumnType("character varying(100)");

                b.Property<string>("NormalizedName")
                    .IsRequired()
                    .HasMaxLength(100)
                    .HasColumnType("character varying(100)");

                b.HasKey("Id");

                b.HasIndex("NormalizedName")
                    .IsUnique();

                b.ToTable("programs", (string)null);
            });

        modelBuilder.Entity("StudentFeeLedger.Domain.Students.Student", b =>
            {
                b.Property<Guid>("Id")
                    .HasColumnType("uuid");

                b.Property<Guid>("BranchId")
                    .HasColumnType("uuid");

                b.Property<DateTimeOffset>("CreatedAtUtc")
                    .HasColumnType("timestamp with time zone");

                b.Property<decimal>("DiscountPercent")
                    .HasColumnType("numeric(5,2)");

                b.Property<string>("Mobile")
                    .IsRequired()
                    .HasMaxLength(20)
                    .HasColumnType("character varying(20)");

                b.Property<string>("Name")
                    .IsRequired()
                    .HasMaxLength(100)
                    .HasColumnType("character varying(100)");

                b.Property<Guid>("ProgramId")
                    .HasColumnType("uuid");

                b.Property<int>("TotalDiscount")
                    .HasColumnType("integer");

                b.Property<int>("TotalFee")
                    .HasColumnType("integer");

                b.Property<int>("TotalPayable")
                    .HasColumnType("integer");

                b.HasKey("Id");

                b.HasIndex("BranchId");

                b.HasIndex("Mobile");

                b.HasIndex("ProgramId");

                b.ToTable("students", (string)null);
            });

        modelBuilder.Entity("StudentFeeLedger.Domain.Payments.Payment", b =>
            {
                b.Property<Guid>("Id")
                    .HasColumnType("uuid");

                b.Property<int>("Amount")
                    .HasColumnType("integer");

                b.Property<Guid>("BranchId")
                    .HasColumnType("uuid");

                b.Property<DateTimeOffset>("CreatedAtUtc")
                    .HasColumnType("timestamp with time zone");

                b.Property<DateTimeOffset>("ReceivedAtUtc")
                    .HasColumnType("timestamp with time zone");

                b.Property<string>("ReceiptNumber")
                    .IsRequired()
                    .HasMaxLength(10)
                    .HasColumnType("character varying(10)");

                b.Property<Guid>("StudentId")
                    .HasColumnType("uuid");

                b.HasKey("Id");

                b.HasIndex("BranchId", "ReceivedAtUtc");

                b.HasIndex("ReceiptNumber")
                    .IsUnique();

                b.HasIndex("StudentId");

                b.ToTable("payments", (string)null);
            });

        modelBuilder.Entity("StudentFeeLedger.Domain.Payments.ReceiptCounter", b =>
            {
                b.Property<Guid>("BranchId")
                    .HasColumnType("uuid");

                b.Property<int>("LastSequence")
                    .HasColumnType("integer");

                b.HasKey("BranchId");

                b.ToTable("receipt_counters", (string)null);
            });

        modelBuilder.Entity("StudentFeeLedger.Domain.Payments.Reversal", b =>
            {
                b.Property<Guid>("Id")
                    .HasColumnType("uuid");

                b.Property<int>("Amount")
                    .HasColumnType("integer");

                b.Property<Guid>("BranchId")
                    .HasColumnType("uuid");

                b.Property<DateTimeOffset>("CreatedAtUtc")
                    .HasColumnType("timestamp with time zone");

                b.Property<Guid>("PaymentId")
                    .HasColumnType("uuid");

                b.Property<string>("Reason")
                    .IsRequired()
                    .HasMaxLength(500)
                    .HasColumnType("character varying(500)");

                b.Property<DateTimeOffset>("ReversedAtUtc")
                    .HasColumnType("timestamp with time zone");

                b.Property<string>("ReceiptNumber")
                    .IsRequired()
                    .HasMaxLength(10)
                    .HasColumnType("character varying(10)");

                b.HasKey("Id");

                b.HasIndex("BranchId", "ReversedAtUtc");

                b.HasIndex("PaymentId")
                    .IsUnique();

                b.ToTable("reversals", (string)null);
            });

        modelBuilder.Entity("StudentFeeLedger.Domain.Students.StudentCourse", b =>
            {
                b.Property<Guid>("Id")
                    .HasColumnType("uuid");

                b.Property<Guid>("CourseId")
                    .HasColumnType("uuid");

                b.Property<string>("CourseName")
                    .IsRequired()
                    .HasMaxLength(100)
                    .HasColumnType("character varying(100)");

                b.Property<int>("Discount")
                    .HasColumnType("integer");

                b.Property<int>("Fee")
                    .HasColumnType("integer");

                b.Property<int>("Payable")
                    .HasColumnType("integer");

                b.Property<int>("Position")
                    .HasColumnType("integer");

                b.Property<Guid>("StudentId")
                    .HasColumnType("uuid");

                b.HasKey("Id");

                b.HasIndex("StudentId");

                b.ToTable("student_courses", (string)null);
            });

        modelBuilder.Entity("StudentFeeLedger.Domain.Payments.Payment", b =>
            {
                b.HasOne("StudentFeeLedger.Domain.Branches.Branch", null)
                    .WithMany()
                    .HasForeignKey("BranchId")
                    .OnDelete(DeleteBehavior.Restrict)
                    .IsRequired();

                b.HasOne("StudentFeeLedger.Domain.Students.Student", null)
                    .WithMany()
                    .HasForeignKey("StudentId")
                    .OnDelete(DeleteBehavior.Restrict)
                    .IsRequired();
            });

        modelBuilder.Entity("StudentFeeLedger.Domain.Payments.ReceiptCounter", b =>
            {
                b.HasOne("StudentFeeLedger.Domain.Branches.Branch", null)
                    .WithMany()
                    .HasForeignKey("BranchId")
                    .OnDelete(DeleteBehavior.Restrict)
                    .IsRequired();
            });

        modelBuilder.Entity("StudentFeeLedger.Domain.Payments.Reversal", b =>
            {
                b.HasOne("StudentFeeLedger.Domain.Branches.Branch", null)
                    .WithMany()
                    .HasForeignKey("BranchId")
                    .OnDelete(DeleteBehavior.Restrict)
                    .IsRequired();

                b.HasOne("StudentFeeLedger.Domain.Payments.Payment", null)
                    .WithMany()
                    .HasForeignKey("PaymentId")
                    .OnDelete(DeleteBehavior.Restrict)
                    .IsRequired();
            });

        modelBuilder.Entity("StudentFeeLedger.Domain.Programs.Course", b =>
            {
                b.HasOne("StudentFeeLedger.Domain.Programs.Program", "Program")
                    .WithMany("Courses")
                    .HasForeignKey("ProgramId")
                    .OnDelete(DeleteBehavior.Cascade)
                    .IsRequired();

                b.Navigation("Program");
            });

        modelBuilder.Entity("StudentFeeLedger.Domain.Programs.Program", b =>
            {
                b.Navigation("Courses");
            });

        modelBuilder.Entity("StudentFeeLedger.Domain.Students.StudentCourse", b =>
            {
                b.HasOne("StudentFeeLedger.Domain.Students.Student", "Student")
                    .WithMany("Courses")
                    .HasForeignKey("StudentId")
                    .OnDelete(DeleteBehavior.Cascade)
                    .IsRequired();

                b.Navigation("Student");
            });

        modelBuilder.Entity("StudentFeeLedger.Domain.Students.Student", b =>
            {
                b.HasOne("StudentFeeLedger.Domain.Branches.Branch", null)
                    .WithMany()
                    .HasForeignKey("BranchId")
                    .OnDelete(DeleteBehavior.Restrict)
                    .IsRequired();

                b.HasOne("StudentFeeLedger.Domain.Programs.Program", null)
                    .WithMany()
                    .HasForeignKey("ProgramId")
                    .OnDelete(DeleteBehavior.Restrict)
                    .IsRequired();

                b.Navigation("Courses");
            });
#pragma warning restore 612, 618
    }
}
