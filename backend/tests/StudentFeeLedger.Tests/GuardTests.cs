using StudentFeeLedger.Domain.Common;

namespace StudentFeeLedger.Tests;

/// <summary>
/// Skeleton tests for the shared Guard helpers. These are the first unit
/// tests of the project; feature tests are added with each milestone.
/// </summary>
public sealed class GuardTests
{
    [Fact]
    public void AgainstNull_ReturnsValue_WhenNotNull()
    {
        var value = new object();

        var result = Guard.AgainstNull(value, nameof(value));

        Assert.Same(value, result);
    }

    [Fact]
    public void AgainstNull_ThrowsArgumentNullException_WhenNull()
    {
        Assert.Throws<ArgumentNullException>(() => Guard.AgainstNull<object>(null, "value"));
    }

    [Fact]
    public void AgainstNullOrWhiteSpace_ThrowsArgumentException_WhenBlank()
    {
        Assert.Throws<ArgumentException>(() => Guard.AgainstNullOrWhiteSpace("   ", "value"));
        Assert.Throws<ArgumentException>(() => Guard.AgainstNullOrWhiteSpace(null, "value"));
    }

    [Fact]
    public void AgainstNegative_ThrowsArgumentOutOfRangeException_WhenNegative()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => Guard.AgainstNegative(-1, "value"));
        Assert.Throws<ArgumentOutOfRangeException>(() => Guard.AgainstNegative(-0.5m, "value"));
    }

    [Fact]
    public void AgainstNegative_ReturnsValue_WhenZeroOrPositive()
    {
        Assert.Equal(0, Guard.AgainstNegative(0, "value"));
        Assert.Equal(100m, Guard.AgainstNegative(100m, "value"));
    }
}
