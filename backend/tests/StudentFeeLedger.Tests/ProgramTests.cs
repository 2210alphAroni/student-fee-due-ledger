using StudentFeeLedger.Domain.Programs;

// The domain entity is aliased: the bare name `Program` resolves to
// the API's global entry-point class (`Program` in the global
// namespace), which shadows this using directive, and an alias named
// `Program` itself is illegal for the same reason (CS0576).
using DomainProgram = StudentFeeLedger.Domain.Programs.Program;

namespace StudentFeeLedger.Tests;

/// <summary>
/// Unit tests for the <see cref="DomainProgram"/> and <see cref="Course"/>
/// invariants: name rules, course rules, fee rules, and the fee-change
/// rule. No database involved.
/// </summary>
public sealed class ProgramTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 7, 0, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Create_SetsFields_TrimsNames_AndNormalizesThem()
    {
        var program = DomainProgram.Create(
            "  Web Development — Spring 2027  ",
            [("  Frontend  ", 15000), ("Backend", 20000)],
            Now);

        Assert.Equal("Web Development — Spring 2027", program.Name);
        Assert.Equal("WEB DEVELOPMENT — SPRING 2027", program.NormalizedName);
        Assert.Equal(Now, program.CreatedAtUtc);
        Assert.NotEqual(Guid.Empty, program.Id);
        Assert.Equal(2, program.Courses.Count);
        Assert.Equal("Frontend", program.Courses[0].Name);
        Assert.Equal("FRONTEND", program.Courses[0].NormalizedName);
        Assert.Equal(15000, program.Courses[0].Fee);
        Assert.Equal(0, program.Courses[0].Position);
        Assert.Equal(program.Id, program.Courses[0].ProgramId);
        Assert.Equal("Backend", program.Courses[1].Name);
        Assert.Equal(20000, program.Courses[1].Fee);
        Assert.Equal(1, program.Courses[1].Position);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Create_Throws_WhenNameMissingOrBlank(string? name)
    {
        Assert.Throws<ArgumentException>(() => DomainProgram.Create(name!, [("Frontend", 1000)], Now));
    }

    [Fact]
    public void Create_Throws_WhenNameLongerThan100Characters()
    {
        var name = new string('a', 101);
        Assert.Throws<ArgumentException>(() => DomainProgram.Create(name, [("Frontend", 1000)], Now));
    }

    [Fact]
    public void Create_AcceptsName_OfExactly100Characters()
    {
        var name = new string('a', 100);
        Assert.Equal(name, DomainProgram.Create(name, [("Frontend", 1000)], Now).Name);
    }

    [Fact]
    public void Create_Throws_WhenCoursesNull()
    {
        Assert.Throws<ArgumentNullException>(() => DomainProgram.Create("Web Development", null!, Now));
    }

    [Fact]
    public void Create_Throws_WhenCoursesEmpty()
    {
        Assert.Throws<ArgumentException>(() => DomainProgram.Create("Web Development", [], Now));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Create_Throws_WhenCourseNameMissingOrBlank(string? courseName)
    {
        Assert.Throws<ArgumentException>(() => DomainProgram.Create("Web Development", [(courseName!, 1000)], Now));
    }

    [Fact]
    public void Create_Throws_WhenCourseNameLongerThan100Characters()
    {
        var courseName = new string('a', 101);
        Assert.Throws<ArgumentException>(() => DomainProgram.Create("Web Development", [(courseName, 1000)], Now));
    }

    [Fact]
    public void Create_Throws_WhenCourseFeeNegative()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => DomainProgram.Create("Web Development", [("Frontend", -1)], Now));
    }

    [Fact]
    public void Create_AcceptsCourseFee_OfZero()
    {
        var program = DomainProgram.Create("Web Development", [("Frontend", 0)], Now);
        Assert.Equal(0, program.Courses[0].Fee);
    }

    [Fact]
    public void Create_Throws_WhenCourseNamesDuplicated_CaseInsensitive()
    {
        Assert.Throws<ArgumentException>(() => DomainProgram.Create(
            "Web Development",
            [("Frontend", 1000), ("  FRONTEND ", 2000)],
            Now));
    }

    [Fact]
    public void ChangeFee_SetsNewFee()
    {
        var program = DomainProgram.Create("Web Development", [("Frontend", 1000)], Now);

        program.Courses[0].ChangeFee(1500);

        Assert.Equal(1500, program.Courses[0].Fee);
    }

    [Fact]
    public void ChangeFee_Throws_WhenFeeNegative()
    {
        var program = DomainProgram.Create("Web Development", [("Frontend", 1000)], Now);

        Assert.Throws<ArgumentOutOfRangeException>(() => program.Courses[0].ChangeFee(-1));
        Assert.Equal(1000, program.Courses[0].Fee);
    }
}
