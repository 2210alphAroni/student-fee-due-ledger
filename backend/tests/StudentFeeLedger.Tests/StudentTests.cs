using StudentFeeLedger.Domain.Students;

namespace StudentFeeLedger.Tests;

/// <summary>
/// Unit tests for the enrolment domain: the discount formula
/// (<see cref="EnrollmentPricing"/>) and the
/// <see cref="Student.Enrol"/> factory. No database, no HTTP — the
/// money rules are pure functions of their inputs.
/// </summary>
public sealed class StudentTests
{
    [Theory]
    [InlineData(87.5, 88)] // the brief's own example: 87.5 → 88
    [InlineData(87.4, 87)]
    [InlineData(87.6, 88)]
    [InlineData(0, 0)]
    [InlineData(100, 100)]
    public void RoundHalfUp_RoundsHalfUp(decimal value, int expected)
    {
        Assert.Equal(expected, EnrollmentPricing.RoundHalfUpToWholeTaka(value));
    }

    [Theory]
    [InlineData(175, 50, 88)] // 175 × 50% = 87.5 → 88
    [InlineData(200, 12.5, 25)]
    [InlineData(100, 0, 0)]
    [InlineData(100, 100, 100)]
    [InlineData(35000, 15, 5250)]
    [InlineData(999, 33.33, 333)] // 999 × 33.33% = 332.9967 → 333
    public void TotalDiscount_FollowsBriefFormula(long totalFee, decimal percent, int expected)
    {
        Assert.Equal(expected, EnrollmentPricing.TotalDiscount(totalFee, percent));
    }

    [Fact]
    public void SplitDiscount_SumsToTotalDiscount()
    {
        // 100 + 100 at 12.5%: exact shares 12.5 and 12.5, total 25.
        // The leftover taka goes to the first course (tie-break:
        // course order), so the split is 13 and 12 — never 13 and 13,
        // which would overstate the defined total by a taka.
        var split = EnrollmentPricing.SplitDiscount([100, 100], 12.5m);

        Assert.Equal(new List<int> { 13, 12 }, split);
        Assert.Equal(25, split.Sum());
    }

    [Fact]
    public void SplitDiscount_WholeSharesNeedNoRemainder()
    {
        var split = EnrollmentPricing.SplitDiscount([15000, 20000], 15m);

        Assert.Equal(new List<int> { 2250, 3000 }, split);
        Assert.Equal(5250, split.Sum());
    }

    [Fact]
    public void SplitDiscount_DistributesLeftoverToLargestRemainders()
    {
        // 101 × 3 at 50%: exact shares 50.5 each, total 152.
        // Floors are 50 each; the 2 leftover taka go to the first
        // two courses (equal remainders, course order).
        var split = EnrollmentPricing.SplitDiscount([101, 101, 101], 50m);

        Assert.Equal(new List<int> { 51, 51, 50 }, split);
        Assert.Equal(152, split.Sum());
    }

    [Fact]
    public void SplitDiscount_ZeroFeeCourseGetsZeroDiscount()
    {
        var split = EnrollmentPricing.SplitDiscount([0, 100], 50m);

        Assert.Equal(new List<int> { 0, 50 }, split);
    }

    [Fact]
    public void SplitDiscount_FullDiscountEqualsFees()
    {
        var split = EnrollmentPricing.SplitDiscount([15000, 20000], 100m);

        Assert.Equal(new List<int> { 15000, 20000 }, split);
    }

    [Fact]
    public void SplitDiscount_ZeroPercentGivesZeroDiscounts()
    {
        var split = EnrollmentPricing.SplitDiscount([15000, 20000], 0m);

        Assert.Equal(new List<int> { 0, 0 }, split);
    }

    [Fact]
    public void Enrol_ComputesTotalsAndSnapshot()
    {
        var branchId = Guid.NewGuid();
        var programId = Guid.NewGuid();
        var course1 = Guid.NewGuid();
        var course2 = Guid.NewGuid();

        var student = Student.Enrol(
            "  Rahim Uddin  ",
            "0171 234-5678",
            branchId,
            programId,
            [
                (course1, "Frontend", 15000, 0),
                (course2, "Backend", 20000, 1),
            ],
            15m,
            DateTimeOffset.UtcNow);

        Assert.Equal("Rahim Uddin", student.Name);
        Assert.Equal("01712345678", student.Mobile);
        Assert.Equal(branchId, student.BranchId);
        Assert.Equal(programId, student.ProgramId);
        Assert.Equal(15m, student.DiscountPercent);
        Assert.Equal(35000, student.TotalFee);
        Assert.Equal(5250, student.TotalDiscount);
        Assert.Equal(29750, student.TotalPayable);
        Assert.Equal(2, student.Courses.Count);
        Assert.Equal(course1, student.Courses[0].CourseId);
        Assert.Equal("Frontend", student.Courses[0].CourseName);
        Assert.Equal(15000, student.Courses[0].Fee);
        Assert.Equal(2250, student.Courses[0].Discount);
        Assert.Equal(12750, student.Courses[0].Payable);
        Assert.Equal(course2, student.Courses[1].CourseId);
        Assert.Equal(20000, student.Courses[1].Fee);
        Assert.Equal(3000, student.Courses[1].Discount);
        Assert.Equal(17000, student.Courses[1].Payable);
    }

    [Fact]
    public void Enrol_WithoutDiscount_PayableEqualsFee()
    {
        var student = Student.Enrol(
            "Rahim",
            "01712345678",
            Guid.NewGuid(),
            Guid.NewGuid(),
            [(Guid.NewGuid(), "Frontend", 15000, 0)],
            0m,
            DateTimeOffset.UtcNow);

        Assert.Equal(0, student.TotalDiscount);
        Assert.Equal(15000, student.TotalPayable);
        Assert.Equal(0, student.Courses[0].Discount);
        Assert.Equal(15000, student.Courses[0].Payable);
    }

    [Fact]
    public void Enrol_SnapshotIsIndependentOfLaterFeeChanges()
    {
        // The snapshot holds copied values: changing the live course
        // afterwards cannot change the enrolled student's numbers.
        // (The end-to-end proof is the API test, which enrols, then
        // PATCHes the live fee and re-reads the student.)
        var program = Domain.Programs.Program.Create(
            "Web Development", [("Frontend", 15000)], DateTimeOffset.UtcNow);
        var course = program.Courses[0];

        var student = Student.Enrol(
            "Rahim",
            "01712345678",
            Guid.NewGuid(),
            program.Id,
            [(course.Id, course.Name, course.Fee, course.Position)],
            0m,
            DateTimeOffset.UtcNow);

        course.ChangeFee(99999);

        Assert.Equal(15000, student.Courses[0].Fee);
        Assert.Equal(15000, student.TotalPayable);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Enrol_Throws_WhenNameMissingOrBlank(string? name)
    {
        Assert.ThrowsAny<ArgumentException>(() => Student.Enrol(
            name!,
            "01712345678",
            Guid.NewGuid(),
            Guid.NewGuid(),
            [(Guid.NewGuid(), "Frontend", 15000, 0)],
            0m,
            DateTimeOffset.UtcNow));
    }

    [Fact]
    public void Enrol_Throws_WhenNameTooLong()
    {
        Assert.ThrowsAny<ArgumentException>(() => Student.Enrol(
            new string('a', 101),
            "01712345678",
            Guid.NewGuid(),
            Guid.NewGuid(),
            [(Guid.NewGuid(), "Frontend", 15000, 0)],
            0m,
            DateTimeOffset.UtcNow));
    }

    [Theory]
    [InlineData("123")]
    [InlineData("01712abc678")]
    [InlineData("017123456789012345")]
    [InlineData("+880")]
    public void Enrol_Throws_WhenMobileInvalid(string mobile)
    {
        Assert.ThrowsAny<ArgumentException>(() => Student.Enrol(
            "Rahim",
            mobile,
            Guid.NewGuid(),
            Guid.NewGuid(),
            [(Guid.NewGuid(), "Frontend", 15000, 0)],
            0m,
            DateTimeOffset.UtcNow));
    }

    [Fact]
    public void Enrol_Throws_WhenBranchOrProgramMissing()
    {
        Assert.ThrowsAny<ArgumentException>(() => Student.Enrol(
            "Rahim", "01712345678", Guid.Empty, Guid.NewGuid(),
            [(Guid.NewGuid(), "Frontend", 15000, 0)], 0m, DateTimeOffset.UtcNow));
        Assert.ThrowsAny<ArgumentException>(() => Student.Enrol(
            "Rahim", "01712345678", Guid.NewGuid(), Guid.Empty,
            [(Guid.NewGuid(), "Frontend", 15000, 0)], 0m, DateTimeOffset.UtcNow));
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(100.01)]
    [InlineData(12.345)]
    public void Enrol_Throws_WhenDiscountOutOfRangeOrTooPrecise(decimal percent)
    {
        Assert.ThrowsAny<ArgumentException>(() => Student.Enrol(
            "Rahim",
            "01712345678",
            Guid.NewGuid(),
            Guid.NewGuid(),
            [(Guid.NewGuid(), "Frontend", 15000, 0)],
            percent,
            DateTimeOffset.UtcNow));
    }

    [Fact]
    public void Enrol_Throws_WhenNoCourses()
    {
        Assert.ThrowsAny<ArgumentException>(() => Student.Enrol(
            "Rahim",
            "01712345678",
            Guid.NewGuid(),
            Guid.NewGuid(),
            [],
            0m,
            DateTimeOffset.UtcNow));
    }

    [Fact]
    public void Enrol_Throws_WhenCourseChosenTwice()
    {
        var courseId = Guid.NewGuid();
        Assert.ThrowsAny<ArgumentException>(() => Student.Enrol(
            "Rahim",
            "01712345678",
            Guid.NewGuid(),
            Guid.NewGuid(),
            [
                (courseId, "Frontend", 15000, 0),
                (courseId, "Frontend", 15000, 1),
            ],
            0m,
            DateTimeOffset.UtcNow));
    }

    [Fact]
    public void Enrol_Throws_WhenCourseFeeNegative()
    {
        Assert.ThrowsAny<ArgumentException>(() => Student.Enrol(
            "Rahim",
            "01712345678",
            Guid.NewGuid(),
            Guid.NewGuid(),
            [(Guid.NewGuid(), "Frontend", -1, 0)],
            0m,
            DateTimeOffset.UtcNow));
    }
}
