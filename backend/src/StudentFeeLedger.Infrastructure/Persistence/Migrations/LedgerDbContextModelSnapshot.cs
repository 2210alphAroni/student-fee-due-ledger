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
#pragma warning restore 612, 618
    }
}
