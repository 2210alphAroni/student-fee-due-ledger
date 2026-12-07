using StudentFeeLedger.Domain.Branches;

namespace StudentFeeLedger.Tests;

/// <summary>
/// Unit tests for the Branch entity's invariants: code range, name
/// rules, trimming and normalization. No database involved.
/// </summary>
public sealed class BranchTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 7, 0, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Create_SetsFields_TrimsName_AndNormalizesIt()
    {
        var branch = Branch.Create(3, "  Dhanmondi  ", Now);

        Assert.Equal(3, branch.Code);
        Assert.Equal("Dhanmondi", branch.Name);
        Assert.Equal("DHANMONDI", branch.NormalizedName);
        Assert.Equal(Now, branch.CreatedAtUtc);
        Assert.NotEqual(Guid.Empty, branch.Id);
    }

    [Fact]
    public void Create_AcceptsBoundaryCodes_1_And_99()
    {
        Assert.Equal(1, Branch.Create(1, "A", Now).Code);
        Assert.Equal(99, Branch.Create(99, "B", Now).Code);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(100)]
    [InlineData(-1)]
    public void Create_Throws_WhenCodeOutOfRange(int code)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => Branch.Create(code, "Dhanmondi", Now));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Create_Throws_WhenNameMissingOrBlank(string? name)
    {
        Assert.Throws<ArgumentException>(() => Branch.Create(1, name!, Now));
    }

    [Fact]
    public void Create_Throws_WhenNameLongerThan100Characters()
    {
        var name = new string('a', 101);
        Assert.Throws<ArgumentException>(() => Branch.Create(1, name, Now));
    }

    [Fact]
    public void Create_AcceptsName_OfExactly100Characters()
    {
        var name = new string('a', 100);
        Assert.Equal(name, Branch.Create(1, name, Now).Name);
    }
}
