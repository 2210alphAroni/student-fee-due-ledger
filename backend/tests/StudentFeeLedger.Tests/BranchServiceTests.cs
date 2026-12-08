using StudentFeeLedger.Application.Branches;
using StudentFeeLedger.Application.Common;
using StudentFeeLedger.Domain.Branches;

namespace StudentFeeLedger.Tests;

/// <summary>
/// Unit tests for <see cref="BranchService"/> against an in-memory fake
/// repository. The service owns input validation; uniqueness and code
/// allocation belong to the repository and are covered by the fake's
/// contract (duplicate → <see cref="DuplicateBranchNameException"/>).
/// </summary>
public sealed class BranchServiceTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 7, 0, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task CreateBranch_ReturnsResponse_WithNextCode()
    {
        var repo = new FakeBranchRepository();
        await repo.CreateAsync("Dhanmondi", Now, CancellationToken.None);
        var service = new BranchService(repo);

        var created = await service.CreateBranchAsync("Chattogram");

        Assert.Equal(2, created.Code);
        Assert.Equal("Chattogram", created.Name);
        Assert.NotEqual(Guid.Empty, created.Id);
    }

    [Fact]
    public async Task CreateBranch_TrimsName_BeforeSaving()
    {
        var service = new BranchService(new FakeBranchRepository());

        var created = await service.CreateBranchAsync("  Sylhet  ");

        Assert.Equal("Sylhet", created.Name);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task CreateBranch_ThrowsValidationException_WhenNameMissingOrBlank(string? name)
    {
        var service = new BranchService(new FakeBranchRepository());

        var ex = await Assert.ThrowsAsync<ValidationException>(() => service.CreateBranchAsync(name));
        Assert.True(ex.Errors.ContainsKey("name"));
    }

    [Fact]
    public async Task CreateBranch_ThrowsValidationException_WhenNameTooLong()
    {
        var service = new BranchService(new FakeBranchRepository());

        var ex = await Assert.ThrowsAsync<ValidationException>(() => service.CreateBranchAsync(new string('a', 101)));
        Assert.True(ex.Errors.ContainsKey("name"));
    }

    [Fact]
    public async Task CreateBranch_PropagatesDuplicateName_AsDuplicateBranchNameException()
    {
        var service = new BranchService(new FakeBranchRepository());
        await service.CreateBranchAsync("Dhanmondi");

        await Assert.ThrowsAsync<DuplicateBranchNameException>(() => service.CreateBranchAsync("  DHANMONDI "));
    }

    [Fact]
    public async Task ListBranches_ReturnsAll_OrderedByCode()
    {
        var service = new BranchService(new FakeBranchRepository());
        await service.CreateBranchAsync("Dhanmondi");
        await service.CreateBranchAsync("Chattogram");
        await service.CreateBranchAsync("Sylhet");

        var list = await service.ListBranchesAsync();

        Assert.Equal(new[] { "Dhanmondi", "Chattogram", "Sylhet" }, list.Select(b => b.Name));
        Assert.Equal(new[] { 1, 2, 3 }, list.Select(b => b.Code));
    }

    /// <summary>In-memory stand-in for the EF Core repository.</summary>
    private sealed class FakeBranchRepository : IBranchRepository
    {
        private readonly List<Branch> _branches = [];

        public Task<Branch> CreateAsync(string name, DateTimeOffset createdAtUtc, CancellationToken cancellationToken)
        {
            var normalized = name.Trim().ToUpperInvariant();

            if (_branches.Any(b => b.NormalizedName == normalized))
            {
                throw new DuplicateBranchNameException(name);
            }

            var code = (_branches.Count == 0 ? 0 : _branches.Max(b => b.Code)) + 1;

            if (code > Branch.MaxCode)
            {
                throw new BranchCodeSpaceExhaustedException();
            }

            var branch = Branch.Create(code, name, createdAtUtc);
            _branches.Add(branch);
            return Task.FromResult(branch);
        }

        public Task<IReadOnlyList<Branch>> ListAsync(CancellationToken cancellationToken)
        {
            var ordered = _branches.OrderBy(b => b.Code).ToList();
            return Task.FromResult<IReadOnlyList<Branch>>(ordered);
        }
    }
}
