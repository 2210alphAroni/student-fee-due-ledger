using StudentFeeLedger.Application.Common;
using StudentFeeLedger.Application.Students;
using StudentFeeLedger.Domain.Branches;
using StudentFeeLedger.Domain.Payments;
using StudentFeeLedger.Domain.Students;

namespace StudentFeeLedger.Tests;

/// <summary>
/// Unit tests for <see cref="StudentService"/> against an in-memory
/// fake repository. The service owns input validation and the
/// enrolment orchestration; the money math itself is covered by
/// <see cref="StudentTests"/> and the persistence by
/// <see cref="StudentApiTests"/>.
/// </summary>
public sealed class StudentServiceTests
{
    private static EnrollStudentRequest ValidRequest(Guid branchId, Guid programId, List<Guid> courseIds) => new(
        "Rahim Uddin",
        "01712345678",
        branchId,
        programId,
        courseIds,
        15m);

    private static FakeStudentRepository SeededRepository()
    {
        var repo = new FakeStudentRepository();
        repo.SeedBranch(Branch.Create(1, "Dhanmondi", DateTimeOffset.UtcNow));
        repo.SeedProgram(Domain.Programs.Program.Create(
            "Web Development — Spring 2027",
            [("Frontend", 15000), ("Backend", 20000)],
            DateTimeOffset.UtcNow));
        return repo;
    }

    [Fact]
    public async Task EnrollStudent_ReturnsResponse_WithSnapshotAndTotals()
    {
        var repo = SeededRepository();
        var service = new StudentService(repo, new FakeStudentOperationLock());
        var program = await repo.GetProgramByNameAsync("Web Development — Spring 2027");

        var created = await service.EnrollStudentAsync(ValidRequest(
            repo.BranchId,
            program!.Id,
            program.Courses.Select(c => c.Id).ToList()));

        Assert.Equal("Rahim Uddin", created.Name);
        Assert.Equal("01712345678", created.Mobile);
        Assert.NotEqual(Guid.Empty, created.Id);
        Assert.Equal(15m, created.DiscountPercent);
        Assert.Equal(35000, created.TotalFee);
        Assert.Equal(5250, created.TotalDiscount);
        Assert.Equal(29750, created.TotalPayable);
        Assert.Equal(0, created.TotalPaid);
        Assert.Equal(29750, created.Due);
        Assert.Equal(2, created.Courses.Count);
        Assert.Equal("Frontend", created.Courses[0].CourseName);
        Assert.Equal(15000, created.Courses[0].Fee);
        Assert.Equal(2250, created.Courses[0].Discount);
        Assert.Equal(12750, created.Courses[0].Payable);
        Assert.Equal("Backend", created.Courses[1].CourseName);
        Assert.Equal(20000, created.Courses[1].Fee);
        Assert.Equal(3000, created.Courses[1].Discount);
        Assert.Equal(17000, created.Courses[1].Payable);
    }

    [Fact]
    public async Task EnrollStudent_TrimsName_AndNormalizesMobile()
    {
        var repo = SeededRepository();
        var service = new StudentService(repo, new FakeStudentOperationLock());
        var program = await repo.GetProgramByNameAsync("Web Development — Spring 2027");

        var created = await service.EnrollStudentAsync(new(
            "  Rahim Uddin  ",
            "0171 234-5678",
            repo.BranchId,
            program!.Id,
            program.Courses.Select(c => c.Id).ToList(),
            null));

        Assert.Equal("Rahim Uddin", created.Name);
        Assert.Equal("01712345678", created.Mobile);
        Assert.Equal(0m, created.DiscountPercent);
        Assert.Equal(35000, created.TotalPayable);
    }

    [Fact]
    public async Task EnrollStudent_ThrowsValidationException_WhenRequestNull()
    {
        var service = new StudentService(SeededRepository(), new FakeStudentOperationLock());

        await Assert.ThrowsAsync<ValidationException>(() => service.EnrollStudentAsync(null));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task EnrollStudent_ThrowsValidationException_WhenNameMissingOrBlank(string? name)
    {
        var repo = SeededRepository();
        var service = new StudentService(repo, new FakeStudentOperationLock());
        var program = await repo.GetProgramByNameAsync("Web Development — Spring 2027");

        var ex = await Assert.ThrowsAsync<ValidationException>(() =>
            service.EnrollStudentAsync(new(
                name,
                "01712345678",
                repo.BranchId,
                program!.Id,
                program.Courses.Select(c => c.Id).ToList(),
                null)));
        Assert.True(ex.Errors.ContainsKey("name"));
    }

    [Fact]
    public async Task EnrollStudent_ThrowsValidationException_WhenNameTooLong()
    {
        var repo = SeededRepository();
        var service = new StudentService(repo, new FakeStudentOperationLock());
        var program = await repo.GetProgramByNameAsync("Web Development — Spring 2027");

        var ex = await Assert.ThrowsAsync<ValidationException>(() =>
            service.EnrollStudentAsync(new(
                new string('a', 101),
                "01712345678",
                repo.BranchId,
                program!.Id,
                program.Courses.Select(c => c.Id).ToList(),
                null)));
        Assert.True(ex.Errors.ContainsKey("name"));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("123")]
    [InlineData("01712abc678")]
    public async Task EnrollStudent_ThrowsValidationException_WhenMobileMissingOrInvalid(string? mobile)
    {
        var repo = SeededRepository();
        var service = new StudentService(repo, new FakeStudentOperationLock());
        var program = await repo.GetProgramByNameAsync("Web Development — Spring 2027");

        var ex = await Assert.ThrowsAsync<ValidationException>(() =>
            service.EnrollStudentAsync(new(
                "Rahim",
                mobile,
                repo.BranchId,
                program!.Id,
                program.Courses.Select(c => c.Id).ToList(),
                null)));
        Assert.True(ex.Errors.ContainsKey("mobile"));
    }

    [Fact]
    public async Task EnrollStudent_ThrowsValidationException_WhenBranchMissing()
    {
        var repo = SeededRepository();
        var service = new StudentService(repo, new FakeStudentOperationLock());
        var program = await repo.GetProgramByNameAsync("Web Development — Spring 2027");

        var ex = await Assert.ThrowsAsync<ValidationException>(() =>
            service.EnrollStudentAsync(new(
                "Rahim",
                "01712345678",
                null,
                program!.Id,
                program.Courses.Select(c => c.Id).ToList(),
                null)));
        Assert.True(ex.Errors.ContainsKey("branchId"));
    }

    [Fact]
    public async Task EnrollStudent_ThrowsBranchNotFound_WhenBranchUnknown()
    {
        var repo = SeededRepository();
        var service = new StudentService(repo, new FakeStudentOperationLock());
        var program = await repo.GetProgramByNameAsync("Web Development — Spring 2027");

        await Assert.ThrowsAsync<BranchNotFoundException>(() =>
            service.EnrollStudentAsync(new(
                "Rahim",
                "01712345678",
                Guid.NewGuid(),
                program!.Id,
                program.Courses.Select(c => c.Id).ToList(),
                null)));
    }

    [Fact]
    public async Task EnrollStudent_ThrowsValidationException_WhenProgramMissing()
    {
        var repo = SeededRepository();
        var service = new StudentService(repo, new FakeStudentOperationLock());

        var ex = await Assert.ThrowsAsync<ValidationException>(() =>
            service.EnrollStudentAsync(new(
                "Rahim",
                "01712345678",
                repo.BranchId,
                null,
                [Guid.NewGuid()],
                null)));
        Assert.True(ex.Errors.ContainsKey("programId"));
    }

    [Fact]
    public async Task EnrollStudent_ThrowsProgramNotFound_WhenProgramUnknown()
    {
        var repo = SeededRepository();
        var service = new StudentService(repo, new FakeStudentOperationLock());

        await Assert.ThrowsAsync<ProgramNotFoundException>(() =>
            service.EnrollStudentAsync(new(
                "Rahim",
                "01712345678",
                repo.BranchId,
                Guid.NewGuid(),
                [Guid.NewGuid()],
                null)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task EnrollStudent_ThrowsValidationException_WhenCoursesMissingOrEmpty(bool nullCourses)
    {
        var repo = SeededRepository();
        var service = new StudentService(repo, new FakeStudentOperationLock());
        var program = await repo.GetProgramByNameAsync("Web Development — Spring 2027");

        var ex = await Assert.ThrowsAsync<ValidationException>(() =>
            service.EnrollStudentAsync(new(
                "Rahim",
                "01712345678",
                repo.BranchId,
                program!.Id,
                nullCourses ? null : [],
                null)));
        Assert.True(ex.Errors.ContainsKey("courses"));
    }

    [Fact]
    public async Task EnrollStudent_ThrowsValidationException_WhenCourseChosenTwice()
    {
        var repo = SeededRepository();
        var service = new StudentService(repo, new FakeStudentOperationLock());
        var program = await repo.GetProgramByNameAsync("Web Development — Spring 2027");
        var courseId = program!.Courses[0].Id;

        var ex = await Assert.ThrowsAsync<ValidationException>(() =>
            service.EnrollStudentAsync(new(
                "Rahim",
                "01712345678",
                repo.BranchId,
                program.Id,
                [courseId, courseId],
                null)));
        Assert.True(ex.Errors.ContainsKey("courses[1]"));
    }

    [Fact]
    public async Task EnrollStudent_ThrowsValidationException_WhenCourseNotInProgram()
    {
        var repo = SeededRepository();
        var service = new StudentService(repo, new FakeStudentOperationLock());
        var program = await repo.GetProgramByNameAsync("Web Development — Spring 2027");

        var ex = await Assert.ThrowsAsync<ValidationException>(() =>
            service.EnrollStudentAsync(new(
                "Rahim",
                "01712345678",
                repo.BranchId,
                program!.Id,
                [Guid.NewGuid()],
                null)));
        Assert.True(ex.Errors.ContainsKey("courses[0]"));
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(100.01)]
    [InlineData(12.345)]
    public async Task EnrollStudent_ThrowsValidationException_WhenDiscountInvalid(decimal percent)
    {
        var repo = SeededRepository();
        var service = new StudentService(repo, new FakeStudentOperationLock());
        var program = await repo.GetProgramByNameAsync("Web Development — Spring 2027");

        var ex = await Assert.ThrowsAsync<ValidationException>(() =>
            service.EnrollStudentAsync(new(
                "Rahim",
                "01712345678",
                repo.BranchId,
                program!.Id,
                program.Courses.Select(c => c.Id).ToList(),
                percent)));
        Assert.True(ex.Errors.ContainsKey("discountPercent"));
    }

    [Fact]
    public async Task EnrollStudent_CollectsAllErrors_AtOnce()
    {
        var repo = SeededRepository();
        var service = new StudentService(repo, new FakeStudentOperationLock());

        var ex = await Assert.ThrowsAsync<ValidationException>(() =>
            service.EnrollStudentAsync(new("", "123", null, null, null, 150m)));
        Assert.True(ex.Errors.ContainsKey("name"));
        Assert.True(ex.Errors.ContainsKey("mobile"));
        Assert.True(ex.Errors.ContainsKey("branchId"));
        Assert.True(ex.Errors.ContainsKey("programId"));
        Assert.True(ex.Errors.ContainsKey("courses"));
        Assert.True(ex.Errors.ContainsKey("discountPercent"));
    }

    private static async Task EnrollViaServiceAsync(StudentService service, FakeStudentRepository repo, string name, string mobile, decimal? discountPercent)
    {
        var program = await repo.GetProgramByNameAsync("Web Development — Spring 2027");
        await service.EnrollStudentAsync(new(
            name,
            mobile,
            repo.BranchId,
            program!.Id,
            program.Courses.Select(c => c.Id).ToList(),
            discountPercent));
    }

    [Fact]
    public async Task ListStudents_ReturnsAll_WithNamesTotalsAndDue()
    {
        var repo = SeededRepository();
        var service = new StudentService(repo, new FakeStudentOperationLock());
        await EnrollViaServiceAsync(service, repo, "Rahim Uddin", "01712345678", 15m);
        await EnrollViaServiceAsync(service, repo, "Karim Ali", "01898765432", null);

        var list = await service.ListStudentsAsync(null);

        Assert.Equal(2, list.Count);
        // Ordered by name: Karim before Rahim.
        Assert.Equal("Karim Ali", list[0].Name);
        Assert.Equal("01898765432", list[0].Mobile);
        Assert.Equal("Dhanmondi", list[0].BranchName);
        Assert.Equal("Web Development — Spring 2027", list[0].ProgramName);
        Assert.Equal(35000, list[0].TotalFee);
        Assert.Equal(0, list[0].TotalDiscount);
        Assert.Equal(35000, list[0].TotalPayable);
        Assert.Equal(0, list[0].TotalPaid);
        Assert.Equal(35000, list[0].Due);
        Assert.Equal("Rahim Uddin", list[1].Name);
        Assert.Equal(35000, list[1].TotalFee);
        Assert.Equal(5250, list[1].TotalDiscount);
        Assert.Equal(29750, list[1].TotalPayable);
        Assert.Equal(29750, list[1].Due);
    }

    [Theory]
    [InlineData("rah")]
    [InlineData("RAHIM")]
    [InlineData("Uddin")]
    public async Task ListStudents_SearchByName_IsPartialAndCaseInsensitive(string search)
    {
        var repo = SeededRepository();
        var service = new StudentService(repo, new FakeStudentOperationLock());
        await EnrollViaServiceAsync(service, repo, "Rahim Uddin", "01712345678", 15m);
        await EnrollViaServiceAsync(service, repo, "Karim Ali", "01898765432", null);

        var list = await service.ListStudentsAsync(search);

        Assert.Single(list);
        Assert.Equal("Rahim Uddin", list[0].Name);
    }

    [Theory]
    [InlineData("0171234")]
    [InlineData("0171 234")]
    [InlineData("0171-234")]
    public async Task ListStudents_SearchByMobile_IsPartialAndIgnoresSpacesAndHyphens(string search)
    {
        var repo = SeededRepository();
        var service = new StudentService(repo, new FakeStudentOperationLock());
        await EnrollViaServiceAsync(service, repo, "Rahim Uddin", "01712345678", 15m);
        await EnrollViaServiceAsync(service, repo, "Karim Ali", "01898765432", null);

        var list = await service.ListStudentsAsync(search);

        Assert.Single(list);
        Assert.Equal("Rahim Uddin", list[0].Name);
    }

    [Fact]
    public async Task ListStudents_SearchNoMatch_ReturnsEmpty()
    {
        var repo = SeededRepository();
        var service = new StudentService(repo, new FakeStudentOperationLock());
        await EnrollViaServiceAsync(service, repo, "Rahim Uddin", "01712345678", 15m);

        var list = await service.ListStudentsAsync("Zubair");

        Assert.Empty(list);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("   ")]
    public async Task ListStudents_BlankSearch_PassesNullToRepository(string? search)
    {
        var repo = SeededRepository();
        var service = new StudentService(repo, new FakeStudentOperationLock());

        await service.ListStudentsAsync(search);

        Assert.Null(repo.LastSearch);
    }

    [Fact]
    public async Task ListStudents_TrimsSearch_BeforeRepository()
    {
        var repo = SeededRepository();
        var service = new StudentService(repo, new FakeStudentOperationLock());

        await service.ListStudentsAsync("  rahim  ");

        Assert.Equal("rahim", repo.LastSearch);
    }

    [Fact]
    public async Task GetStudentDetails_ReturnsSnapshotBreakdownTotalsAndNames()
    {
        var repo = SeededRepository();
        var service = new StudentService(repo, new FakeStudentOperationLock());
        var program = await repo.GetProgramByNameAsync("Web Development — Spring 2027");
        var created = await service.EnrollStudentAsync(ValidRequest(
            repo.BranchId,
            program!.Id,
            program.Courses.Select(c => c.Id).ToList()));

        var details = await service.GetStudentDetailsAsync(created.Id);

        Assert.Equal(created.Id, details.Id);
        Assert.Equal("Rahim Uddin", details.Name);
        Assert.Equal("01712345678", details.Mobile);
        Assert.Equal(repo.BranchId, details.BranchId);
        Assert.Equal("Dhanmondi", details.BranchName);
        Assert.Equal(program.Id, details.ProgramId);
        Assert.Equal("Web Development — Spring 2027", details.ProgramName);
        Assert.Equal(15m, details.DiscountPercent);
        Assert.Equal(35000, details.TotalFee);
        Assert.Equal(5250, details.TotalDiscount);
        Assert.Equal(29750, details.TotalPayable);
        Assert.Equal(0, details.TotalPaid);
        Assert.Equal(29750, details.Due);
        Assert.Equal(2, details.Courses.Count);
        Assert.Equal("Frontend", details.Courses[0].CourseName);
        Assert.Equal(15000, details.Courses[0].Fee);
        Assert.Equal(2250, details.Courses[0].Discount);
        Assert.Equal(12750, details.Courses[0].Payable);
        Assert.Equal("Backend", details.Courses[1].CourseName);
        Assert.Equal(20000, details.Courses[1].Fee);
        Assert.Equal(3000, details.Courses[1].Discount);
        Assert.Equal(17000, details.Courses[1].Payable);
        // No payments were taken in this test (reversals arrive in M8).
        Assert.Empty(details.Payments);
        Assert.Empty(details.Reversals);
    }

    [Fact]
    public async Task GetStudentDetails_ThrowsStudentNotFoundException_WhenUnknownId()
    {
        var service = new StudentService(SeededRepository(), new FakeStudentOperationLock());

        var ex = await Assert.ThrowsAsync<StudentNotFoundException>(() =>
            service.GetStudentDetailsAsync(Guid.NewGuid()));
        Assert.Contains("No student exists", ex.Message);
    }

    /// <summary>
    /// In-memory stand-in for the EF Core repository. The domain
    /// types are fully qualified here because the bare name
    /// <c>Program</c> would resolve to the API's global entry-point
    /// class inside this nested class, not to the domain entity
    /// (same trap as in <c>ProgramServiceTests</c>).
    /// </summary>
    // ---- Milestone 7: take payment ----

    /// <summary>Enrols the standard student (total payable 29,750 taka) and returns the id.</summary>
    private static async Task<Guid> EnrollStandardStudentAsync(FakeStudentRepository repo, StudentService service)
    {
        var program = await repo.GetProgramByNameAsync("Web Development — Spring 2027");
        var created = await service.EnrollStudentAsync(ValidRequest(
            repo.BranchId,
            program!.Id,
            program.Courses.Select(c => c.Id).ToList()));
        return created.Id;
    }

    [Fact]
    public async Task TakePayment_ReturnsReceiptNumber_AndUpdatedTotals()
    {
        var repo = SeededRepository();
        var service = new StudentService(repo, new FakeStudentOperationLock());
        var studentId = await EnrollStandardStudentAsync(repo, service);

        var payment = await service.TakePaymentAsync(studentId, new TakePaymentRequest(10000, null, repo.BranchId));

        Assert.Equal("0100000001", payment.ReceiptNumber);
        Assert.Equal(10000, payment.Amount);
        Assert.Equal(studentId, payment.StudentId);
        Assert.Equal(repo.BranchId, payment.BranchId);
        Assert.Equal("Dhanmondi", payment.BranchName);
        Assert.Equal(10000, payment.TotalPaid);
        Assert.Equal(19750, payment.Due);
    }

    [Fact]
    public async Task TakePayment_ReceiptNumbers_AreSequentialPerBranch()
    {
        var repo = SeededRepository();
        var service = new StudentService(repo, new FakeStudentOperationLock());
        var studentId = await EnrollStandardStudentAsync(repo, service);

        var first = await service.TakePaymentAsync(studentId, new TakePaymentRequest(5000, null, repo.BranchId));
        var second = await service.TakePaymentAsync(studentId, new TakePaymentRequest(5000, null, repo.BranchId));

        Assert.Equal("0100000001", first.ReceiptNumber);
        Assert.Equal("0100000002", second.ReceiptNumber);
        Assert.Equal(10000, second.TotalPaid);
        Assert.Equal(19750, second.Due);
    }

    [Fact]
    public async Task TakePayment_AtDifferentBranch_UsesThatBranchCode()
    {
        var repo = SeededRepository();
        var mirpur = Branch.Create(2, "Mirpur", DateTimeOffset.UtcNow);
        repo.SeedBranch(mirpur);
        var service = new StudentService(repo, new FakeStudentOperationLock());
        var studentId = await EnrollStandardStudentAsync(repo, service);

        var payment = await service.TakePaymentAsync(studentId, new TakePaymentRequest(5000, null, mirpur.Id));

        Assert.Equal("0200000001", payment.ReceiptNumber);
        Assert.Equal("Mirpur", payment.BranchName);
    }

    [Fact]
    public async Task TakePayment_AboveDue_ThrowsPaymentExceedsDueException()
    {
        var repo = SeededRepository();
        var service = new StudentService(repo, new FakeStudentOperationLock());
        var studentId = await EnrollStandardStudentAsync(repo, service);

        var ex = await Assert.ThrowsAsync<PaymentExceedsDueException>(() =>
            service.TakePaymentAsync(studentId, new TakePaymentRequest(29751, null, repo.BranchId)));
        Assert.Equal(29751, ex.Amount);
        Assert.Equal(29750, ex.Due);
    }

    [Fact]
    public async Task TakePayment_ExactlyDue_Succeeds_AndFurtherPaymentFails()
    {
        var repo = SeededRepository();
        var service = new StudentService(repo, new FakeStudentOperationLock());
        var studentId = await EnrollStandardStudentAsync(repo, service);

        var payment = await service.TakePaymentAsync(studentId, new TakePaymentRequest(29750, null, repo.BranchId));
        Assert.Equal(0, payment.Due);

        var ex = await Assert.ThrowsAsync<PaymentExceedsDueException>(() =>
            service.TakePaymentAsync(studentId, new TakePaymentRequest(1, null, repo.BranchId)));
        Assert.Equal(0, ex.Due);
    }

    [Theory]
    [InlineData(null)]
    [InlineData(0)]
    [InlineData(-100)]
    public async Task TakePayment_InvalidAmount_ThrowsValidationException(int? amount)
    {
        var repo = SeededRepository();
        var service = new StudentService(repo, new FakeStudentOperationLock());
        var studentId = await EnrollStandardStudentAsync(repo, service);

        var ex = await Assert.ThrowsAsync<ValidationException>(() =>
            service.TakePaymentAsync(studentId, new TakePaymentRequest(amount, null, repo.BranchId)));
        Assert.True(ex.Errors.ContainsKey("amount"));
    }

    [Fact]
    public async Task TakePayment_FutureReceivedAt_ThrowsValidationException()
    {
        var repo = SeededRepository();
        var service = new StudentService(repo, new FakeStudentOperationLock());
        var studentId = await EnrollStandardStudentAsync(repo, service);

        var ex = await Assert.ThrowsAsync<ValidationException>(() =>
            service.TakePaymentAsync(studentId, new TakePaymentRequest(
                5000, DateTimeOffset.UtcNow.AddHours(1), repo.BranchId)));
        Assert.True(ex.Errors.ContainsKey("receivedAt"));
    }

    [Fact]
    public async Task TakePayment_ReceivedAtWithinClockSkewTolerance_Succeeds()
    {
        var repo = SeededRepository();
        var service = new StudentService(repo, new FakeStudentOperationLock());
        var studentId = await EnrollStandardStudentAsync(repo, service);

        // 30 seconds ahead is inside the 60-second clock-skew
        // tolerance: the cashier's clock and the server clock can
        // differ by seconds, and a payment "now" must not be
        // rejected for that.
        var payment = await service.TakePaymentAsync(studentId, new TakePaymentRequest(
            5000, DateTimeOffset.UtcNow.AddSeconds(30), repo.BranchId));
        Assert.Equal("0100000001", payment.ReceiptNumber);
    }

    [Fact]
    public async Task TakePayment_MissingBranch_ThrowsValidationException()
    {
        var repo = SeededRepository();
        var service = new StudentService(repo, new FakeStudentOperationLock());
        var studentId = await EnrollStandardStudentAsync(repo, service);

        var ex = await Assert.ThrowsAsync<ValidationException>(() =>
            service.TakePaymentAsync(studentId, new TakePaymentRequest(5000, null, null)));
        Assert.True(ex.Errors.ContainsKey("branchId"));
    }

    [Fact]
    public async Task TakePayment_NullRequest_ThrowsValidationException()
    {
        var repo = SeededRepository();
        var service = new StudentService(repo, new FakeStudentOperationLock());
        var studentId = await EnrollStandardStudentAsync(repo, service);

        var ex = await Assert.ThrowsAsync<ValidationException>(() =>
            service.TakePaymentAsync(studentId, null));
        Assert.True(ex.Errors.ContainsKey("payment"));
    }

    [Fact]
    public async Task TakePayment_UnknownStudent_ThrowsStudentNotFoundException()
    {
        var repo = SeededRepository();
        var service = new StudentService(repo, new FakeStudentOperationLock());

        await Assert.ThrowsAsync<StudentNotFoundException>(() =>
            service.TakePaymentAsync(Guid.NewGuid(), new TakePaymentRequest(5000, null, repo.BranchId)));
    }

    [Fact]
    public async Task TakePayment_UnknownBranch_ThrowsBranchNotFoundException()
    {
        var repo = SeededRepository();
        var service = new StudentService(repo, new FakeStudentOperationLock());
        var studentId = await EnrollStandardStudentAsync(repo, service);

        await Assert.ThrowsAsync<BranchNotFoundException>(() =>
            service.TakePaymentAsync(studentId, new TakePaymentRequest(5000, null, Guid.NewGuid())));
    }

    [Fact]
    public async Task TakePayment_FailedPayment_ConsumesNoReceiptNumber()
    {
        var repo = SeededRepository();
        var service = new StudentService(repo, new FakeStudentOperationLock());
        var studentId = await EnrollStandardStudentAsync(repo, service);

        // This payment fails the due check and must not consume a
        // receipt number — the next successful payment is 00000001,
        // not 00000002 (no gaps).
        await Assert.ThrowsAsync<PaymentExceedsDueException>(() =>
            service.TakePaymentAsync(studentId, new TakePaymentRequest(99999, null, repo.BranchId)));

        var payment = await service.TakePaymentAsync(studentId, new TakePaymentRequest(5000, null, repo.BranchId));
        Assert.Equal("0100000001", payment.ReceiptNumber);
    }

    [Fact]
    public async Task TakePayment_LockBusy_ThrowsStudentOperationInProgressException()
    {
        var repo = SeededRepository();
        var service = new StudentService(repo, new FakeStudentOperationLock(LockAcquisitionOutcome.Busy));
        var studentId = await EnrollStandardStudentAsync(repo, service);

        await Assert.ThrowsAsync<StudentOperationInProgressException>(() =>
            service.TakePaymentAsync(studentId, new TakePaymentRequest(5000, null, repo.BranchId)));

        // Nothing was taken: the due is unchanged.
        var details = await service.GetStudentDetailsAsync(studentId);
        Assert.Equal(0, details.TotalPaid);
        Assert.Equal(29750, details.Due);
    }

    [Fact]
    public async Task TakePayment_LockStoreUnavailable_StillSucceeds()
    {
        var repo = SeededRepository();
        var service = new StudentService(repo, new FakeStudentOperationLock(LockAcquisitionOutcome.StoreUnavailable));
        var studentId = await EnrollStandardStudentAsync(repo, service);

        // The lock store (Redis) is down, so the service falls back
        // to database-only serialization and the payment still goes
        // through — a payment is never refused just because the
        // cache is down.
        var payment = await service.TakePaymentAsync(studentId, new TakePaymentRequest(5000, null, repo.BranchId));
        Assert.Equal("0100000001", payment.ReceiptNumber);
        Assert.Equal(5000, payment.TotalPaid);
    }

    [Fact]
    public async Task TakePayment_ConcurrentPayments_NeverExceedDue_AndReceiptsAreUnique()
    {
        var repo = SeededRepository();
        var service = new StudentService(repo, new FakeStudentOperationLock());
        var studentId = await EnrollStandardStudentAsync(repo, service);

        // Ten cashiers take 5,000 taka each at the same time, but
        // the student only owes 29,750: at most five payments can
        // succeed (5 × 5,000 = 25,000; a sixth would reach 30,000,
        // above the due). The rest fail with 422, and no receipt
        // number is ever handed out twice.
        var tasks = Enumerable.Range(0, 10)
            .Select(_ => TryTakePaymentAsync(service, studentId, repo.BranchId, 5000))
            .ToList();
        var results = await Task.WhenAll(tasks);

        var successes = results.Where(r => r is not null).ToList();
        Assert.Equal(5, successes.Count);
        Assert.Equal(5, successes.Select(r => r!.ReceiptNumber).Distinct().Count());
        Assert.Equal(
            new[] { "0100000001", "0100000002", "0100000003", "0100000004", "0100000005" },
            successes.Select(r => r!.ReceiptNumber).OrderBy(r => r).ToArray());

        var details = await service.GetStudentDetailsAsync(studentId);
        Assert.Equal(25000, details.TotalPaid);
        Assert.Equal(4750, details.Due);
    }

    /// <summary>
    /// Takes one payment, returning the response on success and null
    /// when the payment is refused for exceeding the due. Any other
    /// failure is a test failure, not an expected outcome.
    /// </summary>
    private static async Task<PaymentResponse?> TryTakePaymentAsync(
        StudentService service, Guid studentId, Guid branchId, int amount)
    {
        try
        {
            return await service.TakePaymentAsync(studentId, new TakePaymentRequest(amount, null, branchId));
        }
        catch (PaymentExceedsDueException)
        {
            return null;
        }
    }

    [Fact]
    public async Task GetStudentDetails_AfterPayment_ShowsTotalsAndPayment()
    {
        var repo = SeededRepository();
        var service = new StudentService(repo, new FakeStudentOperationLock());
        var studentId = await EnrollStandardStudentAsync(repo, service);

        await service.TakePaymentAsync(studentId, new TakePaymentRequest(10000, null, repo.BranchId));
        await service.TakePaymentAsync(studentId, new TakePaymentRequest(5000, null, repo.BranchId));

        var details = await service.GetStudentDetailsAsync(studentId);
        Assert.Equal(15000, details.TotalPaid);
        Assert.Equal(14750, details.Due);
        Assert.Equal(2, details.Payments.Count);
        Assert.Equal("0100000001", details.Payments[0].ReceiptNumber);
        Assert.Equal(10000, details.Payments[0].Amount);
        Assert.Equal("0100000002", details.Payments[1].ReceiptNumber);
        Assert.Equal(5000, details.Payments[1].Amount);
        Assert.Empty(details.Reversals);
    }

    [Fact]
    public async Task ListStudents_AfterPayment_ShowsTotals()
    {
        var repo = SeededRepository();
        var service = new StudentService(repo, new FakeStudentOperationLock());
        var studentId = await EnrollStandardStudentAsync(repo, service);

        await service.TakePaymentAsync(studentId, new TakePaymentRequest(10000, null, repo.BranchId));

        var list = await service.ListStudentsAsync(null);
        var row = Assert.Single(list);
        Assert.Equal(10000, row.TotalPaid);
        Assert.Equal(19750, row.Due);
    }

    // ---- Milestone 8: reversal ----

    private static async Task<PaymentResponse> TakeStandardPaymentAsync(
        StudentService service, Guid studentId, FakeStudentRepository repo, int amount = 10000) =>
        await service.TakePaymentAsync(studentId, new TakePaymentRequest(amount, null, repo.BranchId));

    [Fact]
    public async Task ReversePayment_RestoresDue_AndReturnsReversal()
    {
        var repo = SeededRepository();
        var service = new StudentService(repo, new FakeStudentOperationLock());
        var studentId = await EnrollStandardStudentAsync(repo, service);
        var payment = await TakeStandardPaymentAsync(service, studentId, repo);

        var reversal = await service.ReversePaymentAsync(payment.Id, new ReversePaymentRequest("  ভুল স্টুডেন্ট  "));

        Assert.NotEqual(Guid.Empty, reversal.Id);
        Assert.Equal(payment.Id, reversal.PaymentId);
        Assert.Equal(studentId, reversal.StudentId);
        Assert.Equal(repo.BranchId, reversal.BranchId);
        Assert.Equal("Dhanmondi", reversal.BranchName);
        Assert.Equal("0100000001", reversal.ReceiptNumber);
        Assert.Equal(10000, reversal.Amount);
        Assert.Equal("ভুল স্টুডেন্ট", reversal.Reason);
        Assert.True(reversal.ReversedAtUtc <= DateTimeOffset.UtcNow);
        Assert.True(reversal.ReversedAtUtc >= DateTimeOffset.UtcNow.AddMinutes(-1));
        // The reversed amount stops counting: the due is whole again.
        Assert.Equal(0, reversal.TotalPaid);
        Assert.Equal(29750, reversal.Due);
    }

    [Fact]
    public async Task ReversePayment_SecondReversal_ThrowsPaymentAlreadyReversedException()
    {
        var repo = SeededRepository();
        var service = new StudentService(repo, new FakeStudentOperationLock());
        var studentId = await EnrollStandardStudentAsync(repo, service);
        var payment = await TakeStandardPaymentAsync(service, studentId, repo);

        await service.ReversePaymentAsync(payment.Id, new ReversePaymentRequest("wrong student"));

        var ex = await Assert.ThrowsAsync<PaymentAlreadyReversedException>(() =>
            service.ReversePaymentAsync(payment.Id, new ReversePaymentRequest("wrong amount")));
        Assert.Equal(payment.Id, ex.PaymentId);
        Assert.Equal("0100000001", ex.ReceiptNumber);

        // The totals were restored exactly once.
        var details = await service.GetStudentDetailsAsync(studentId);
        Assert.Equal(0, details.TotalPaid);
        Assert.Equal(29750, details.Due);
        Assert.Single(details.Reversals);
    }

    [Fact]
    public async Task ReversePayment_UnknownPayment_ThrowsPaymentNotFoundException()
    {
        var service = new StudentService(SeededRepository(), new FakeStudentOperationLock());

        await Assert.ThrowsAsync<PaymentNotFoundException>(() =>
            service.ReversePaymentAsync(Guid.NewGuid(), new ReversePaymentRequest("wrong student")));
    }

    [Fact]
    public async Task ReversePayment_NullRequest_ThrowsValidationException()
    {
        var repo = SeededRepository();
        var service = new StudentService(repo, new FakeStudentOperationLock());
        var studentId = await EnrollStandardStudentAsync(repo, service);
        var payment = await TakeStandardPaymentAsync(service, studentId, repo);

        var ex = await Assert.ThrowsAsync<ValidationException>(() =>
            service.ReversePaymentAsync(payment.Id, null));
        Assert.True(ex.Errors.ContainsKey("reversal"));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task ReversePayment_MissingOrBlankReason_ThrowsValidationException(string? reason)
    {
        var repo = SeededRepository();
        var service = new StudentService(repo, new FakeStudentOperationLock());
        var studentId = await EnrollStandardStudentAsync(repo, service);
        var payment = await TakeStandardPaymentAsync(service, studentId, repo);

        var ex = await Assert.ThrowsAsync<ValidationException>(() =>
            service.ReversePaymentAsync(payment.Id, new ReversePaymentRequest(reason)));
        Assert.True(ex.Errors.ContainsKey("reason"));
    }

    [Fact]
    public async Task ReversePayment_ReasonTooLong_ThrowsValidationException()
    {
        var repo = SeededRepository();
        var service = new StudentService(repo, new FakeStudentOperationLock());
        var studentId = await EnrollStandardStudentAsync(repo, service);
        var payment = await TakeStandardPaymentAsync(service, studentId, repo);

        var ex = await Assert.ThrowsAsync<ValidationException>(() =>
            service.ReversePaymentAsync(payment.Id, new ReversePaymentRequest(new string('ক', 501))));
        Assert.True(ex.Errors.ContainsKey("reason"));
    }

    [Fact]
    public async Task ReversePayment_LockBusy_ThrowsStudentOperationInProgressException()
    {
        var repo = SeededRepository();
        var service = new StudentService(repo, new FakeStudentOperationLock());
        var studentId = await EnrollStandardStudentAsync(repo, service);
        var payment = await TakeStandardPaymentAsync(service, studentId, repo);

        // The payment was taken with a working lock; only the
        // reversal runs while the lock reports Busy.
        var busyService = new StudentService(repo, new FakeStudentOperationLock(LockAcquisitionOutcome.Busy));
        await Assert.ThrowsAsync<StudentOperationInProgressException>(() =>
            busyService.ReversePaymentAsync(payment.Id, new ReversePaymentRequest("wrong student")));

        // Nothing was reversed: the totals are unchanged.
        var details = await service.GetStudentDetailsAsync(studentId);
        Assert.Equal(10000, details.TotalPaid);
        Assert.Equal(19750, details.Due);
        Assert.Empty(details.Reversals);
    }

    [Fact]
    public async Task ReversePayment_LockStoreUnavailable_StillSucceeds()
    {
        var repo = SeededRepository();
        var service = new StudentService(repo, new FakeStudentOperationLock(LockAcquisitionOutcome.StoreUnavailable));
        var studentId = await EnrollStandardStudentAsync(repo, service);
        var payment = await TakeStandardPaymentAsync(service, studentId, repo);

        // The lock store (Redis) is down, so the service falls back
        // to database-only serialization and the reversal still goes
        // through — a reversal is never refused just because the
        // cache is down.
        var reversal = await service.ReversePaymentAsync(payment.Id, new ReversePaymentRequest("wrong student"));
        Assert.Equal("0100000001", reversal.ReceiptNumber);
        Assert.Equal(0, reversal.TotalPaid);
        Assert.Equal(29750, reversal.Due);
    }

    [Fact]
    public async Task ReversePayment_ConcurrentReversals_ExactlyOneSucceeds()
    {
        var repo = SeededRepository();
        var service = new StudentService(repo, new FakeStudentOperationLock());
        var studentId = await EnrollStandardStudentAsync(repo, service);
        var payment = await TakeStandardPaymentAsync(service, studentId, repo);

        // Two cashiers reverse the same payment at the same time:
        // exactly one reversal happens; the other gets a 409.
        var tasks = new[]
        {
            TryReversePaymentAsync(service, payment.Id, "wrong student"),
            TryReversePaymentAsync(service, payment.Id, "wrong student"),
        };
        var results = await Task.WhenAll(tasks);

        var successes = results.Where(r => r is not null).ToList();
        Assert.Single(successes);
        Assert.Equal("0100000001", successes[0]!.ReceiptNumber);

        var details = await service.GetStudentDetailsAsync(studentId);
        Assert.Equal(0, details.TotalPaid);
        Assert.Equal(29750, details.Due);
        Assert.Single(details.Reversals);
    }

    /// <summary>
    /// Reverses one payment, returning the response on success and
    /// null when the payment was already reversed. Any other
    /// failure is a test failure, not an expected outcome.
    /// </summary>
    private static async Task<ReversalResponse?> TryReversePaymentAsync(
        StudentService service, Guid paymentId, string reason)
    {
        try
        {
            return await service.ReversePaymentAsync(paymentId, new ReversePaymentRequest(reason));
        }
        catch (PaymentAlreadyReversedException)
        {
            return null;
        }
    }

    [Fact]
    public async Task ReversePayment_ReceiptNumberNeverReused()
    {
        var repo = SeededRepository();
        var service = new StudentService(repo, new FakeStudentOperationLock());
        var studentId = await EnrollStandardStudentAsync(repo, service);
        var first = await TakeStandardPaymentAsync(service, studentId, repo, 5000);

        await service.ReversePaymentAsync(first.Id, new ReversePaymentRequest("wrong amount"));

        // The reversed receipt number 0100000001 is never handed
        // out again: the next payment takes the next sequence
        // number, and only its amount counts towards the total.
        var second = await TakeStandardPaymentAsync(service, studentId, repo, 5000);
        Assert.Equal("0100000002", second.ReceiptNumber);
        Assert.Equal(5000, second.TotalPaid);
        Assert.Equal(24750, second.Due);
    }

    [Fact]
    public async Task TakePayment_AfterFullPaymentReversed_CanPayFullAmountAgain()
    {
        var repo = SeededRepository();
        var service = new StudentService(repo, new FakeStudentOperationLock());
        var studentId = await EnrollStandardStudentAsync(repo, service);
        var payment = await TakeStandardPaymentAsync(service, studentId, repo, 29750);
        Assert.Equal(0, payment.Due);

        await service.ReversePaymentAsync(payment.Id, new ReversePaymentRequest("wrong student"));

        var again = await TakeStandardPaymentAsync(service, studentId, repo, 29750);
        Assert.Equal("0100000002", again.ReceiptNumber);
        Assert.Equal(29750, again.TotalPaid);
        Assert.Equal(0, again.Due);
    }

    [Fact]
    public async Task GetStudentDetails_AfterReversal_ShowsReversalAndRestoredDue()
    {
        var repo = SeededRepository();
        var service = new StudentService(repo, new FakeStudentOperationLock());
        var studentId = await EnrollStandardStudentAsync(repo, service);
        var first = await TakeStandardPaymentAsync(service, studentId, repo, 10000);
        await TakeStandardPaymentAsync(service, studentId, repo, 5000);

        await service.ReversePaymentAsync(first.Id, new ReversePaymentRequest("wrong student"));

        var details = await service.GetStudentDetailsAsync(studentId);
        Assert.Equal(5000, details.TotalPaid);
        Assert.Equal(24750, details.Due);
        // Both payments still appear — a reversed payment happened,
        // it is never deleted — but only the live one counts.
        Assert.Equal(2, details.Payments.Count);
        Assert.Single(details.Reversals);
        Assert.Equal(first.Id, details.Reversals[0].PaymentId);
        Assert.Equal("0100000001", details.Reversals[0].ReceiptNumber);
        Assert.Equal(10000, details.Reversals[0].Amount);
        Assert.Equal("wrong student", details.Reversals[0].Reason);
    }

    [Fact]
    public async Task ListStudents_AfterReversal_ShowsRestoredDue()
    {
        var repo = SeededRepository();
        var service = new StudentService(repo, new FakeStudentOperationLock());
        var studentId = await EnrollStandardStudentAsync(repo, service);
        var payment = await TakeStandardPaymentAsync(service, studentId, repo, 10000);

        await service.ReversePaymentAsync(payment.Id, new ReversePaymentRequest("wrong student"));

        var list = await service.ListStudentsAsync(null);
        var row = Assert.Single(list);
        Assert.Equal(0, row.TotalPaid);
        Assert.Equal(29750, row.Due);
    }

    // ---- Milestone 9: daily collection report ----

    /// <summary>A Dhaka time as a DateTimeOffset (Asia/Dhaka is UTC+6, no daylight saving).</summary>
    private static DateTimeOffset Dhaka(int year, int month, int day, int hour, int minute) =>
        new(year, month, day, hour, minute, 0, TimeSpan.FromHours(6));

    private static async Task<Guid> EnrollStudentNamedAsync(
        FakeStudentRepository repo, StudentService service, string name, string mobile)
    {
        var program = await repo.GetProgramByNameAsync("Web Development — Spring 2027");
        var created = await service.EnrollStudentAsync(new EnrollStudentRequest(
            name, mobile, repo.BranchId, program!.Id,
            program.Courses.Select(c => c.Id).ToList(), null));
        return created.Id;
    }

    private static async Task<PaymentResponse> TakePaymentOnAsync(
        StudentService service, Guid studentId, Guid branchId, int amount, DateTimeOffset receivedAt) =>
        await service.TakePaymentAsync(studentId, new TakePaymentRequest(amount, receivedAt, branchId));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task GetDailyCollections_MissingDate_ThrowsValidationException(string? date)
    {
        var repo = SeededRepository();
        var service = new StudentService(repo, new FakeStudentOperationLock());

        var ex = await Assert.ThrowsAsync<ValidationException>(() =>
            service.GetDailyCollectionsAsync(repo.BranchId, date));
        Assert.True(ex.Errors.ContainsKey("date"));
    }

    [Theory]
    [InlineData("not-a-date")]
    [InlineData("2026-13-01")]
    [InlineData("2026-12-01T00:00:00")]
    [InlineData("01-12-2026")]
    [InlineData("2026/12/01")]
    public async Task GetDailyCollections_InvalidDate_ThrowsValidationException(string date)
    {
        var repo = SeededRepository();
        var service = new StudentService(repo, new FakeStudentOperationLock());

        var ex = await Assert.ThrowsAsync<ValidationException>(() =>
            service.GetDailyCollectionsAsync(repo.BranchId, date));
        Assert.True(ex.Errors.ContainsKey("date"));
    }

    [Fact]
    public async Task GetDailyCollections_UnknownBranch_ThrowsBranchNotFoundException()
    {
        var service = new StudentService(SeededRepository(), new FakeStudentOperationLock());

        await Assert.ThrowsAsync<BranchNotFoundException>(() =>
            service.GetDailyCollectionsAsync(Guid.NewGuid(), "2026-12-01"));
    }

    [Fact]
    public async Task GetDailyCollections_EmptyDay_ReturnsZeroTotals()
    {
        var repo = SeededRepository();
        var service = new StudentService(repo, new FakeStudentOperationLock());
        await EnrollStandardStudentAsync(repo, service);

        var report = await service.GetDailyCollectionsAsync(repo.BranchId, "2026-12-01");

        Assert.Equal(repo.BranchId, report.BranchId);
        Assert.Equal("Dhanmondi", report.BranchName);
        Assert.Equal("2026-12-01", report.Date);
        Assert.Equal(0, report.TotalCollected);
        Assert.Equal(0, report.TotalReversed);
        Assert.Equal(0, report.NetCollected);
        Assert.Empty(report.Payments);
        Assert.Empty(report.Reversals);
    }

    [Fact]
    public async Task GetDailyCollections_TotalsAndBreakdown()
    {
        var repo = SeededRepository();
        repo.SeedBranch(Branch.Create(2, "Mirpur", DateTimeOffset.UtcNow));
        var service = new StudentService(repo, new FakeStudentOperationLock());
        var rahimId = await EnrollStandardStudentAsync(repo, service);
        var karimId = await EnrollStudentNamedAsync(repo, service, "Karim Rahman", "01798765432");
        var mirpurId = repo.MirpurBranchId;

        // Two payments at Dhanmondi on 2026-12-01, one at Mirpur
        // the same day, one at Dhanmondi the next day.
        await TakePaymentOnAsync(service, rahimId, repo.BranchId, 10000, Dhaka(2026, 12, 1, 10, 0));
        await TakePaymentOnAsync(service, karimId, repo.BranchId, 5000, Dhaka(2026, 12, 1, 15, 30));
        await TakePaymentOnAsync(service, rahimId, mirpurId, 7000, Dhaka(2026, 12, 1, 11, 0));
        await TakePaymentOnAsync(service, rahimId, repo.BranchId, 3000, Dhaka(2026, 12, 2, 9, 0));

        // A reversal on 2026-12-01 of a payment received the day
        // before: the payment itself is not in this day's payments,
        // but the reversal is.
        var oldPayment = await TakePaymentOnAsync(service, karimId, repo.BranchId, 4000, Dhaka(2026, 11, 30, 10, 0));
        var oldPaymentRow = await repo.GetPaymentAsync(oldPayment.Id, CancellationToken.None);
        repo.SeedReversal(Reversal.Create(oldPaymentRow!, "wrong amount", Dhaka(2026, 12, 1, 16, 0)));

        var report = await service.GetDailyCollectionsAsync(repo.BranchId, "2026-12-01");

        Assert.Equal(15000, report.TotalCollected);
        Assert.Equal(4000, report.TotalReversed);
        Assert.Equal(11000, report.NetCollected);
        Assert.Equal(2, report.Payments.Count);
        Assert.Equal("Rahim Uddin", report.Payments[0].StudentName);
        Assert.Equal("0100000001", report.Payments[0].ReceiptNumber);
        Assert.Equal(10000, report.Payments[0].Amount);
        Assert.Equal("Karim Rahman", report.Payments[1].StudentName);
        Assert.Equal("0100000002", report.Payments[1].ReceiptNumber);
        Assert.Equal(5000, report.Payments[1].Amount);
        var reversal = Assert.Single(report.Reversals);
        Assert.Equal("Karim Rahman", reversal.StudentName);
        // The reversal snapshots the old payment's receipt: that
        // payment was the fourth at Dhanmondi (after the 10000,
        // 5000 and 3000 payments; the Mirpur payment has its own
        // branch counter).
        Assert.Equal("0100000004", reversal.ReceiptNumber);
        Assert.Equal(4000, reversal.Amount);
        Assert.Equal("wrong amount", reversal.Reason);

        // The other branch and the next day see only their own rows.
        var mirpur = await service.GetDailyCollectionsAsync(mirpurId, "2026-12-01");
        Assert.Equal(7000, mirpur.TotalCollected);
        Assert.Equal(0, mirpur.TotalReversed);
        Assert.Single(mirpur.Payments);
        var nextDay = await service.GetDailyCollectionsAsync(repo.BranchId, "2026-12-02");
        Assert.Equal(3000, nextDay.TotalCollected);
        Assert.Equal(0, nextDay.TotalReversed);
        Assert.Single(nextDay.Payments);
    }

    [Fact]
    public async Task GetDailyCollections_LaterReversal_DoesNotChangeEarlierDay()
    {
        var repo = SeededRepository();
        var service = new StudentService(repo, new FakeStudentOperationLock());
        var studentId = await EnrollStandardStudentAsync(repo, service);
        var payment = await TakePaymentOnAsync(service, studentId, repo.BranchId, 10000, Dhaka(2026, 12, 1, 10, 0));
        var paymentRow = await repo.GetPaymentAsync(payment.Id, CancellationToken.None);
        repo.SeedReversal(Reversal.Create(paymentRow!, "wrong student", Dhaka(2026, 12, 3, 10, 0)));

        // The payment's day still shows the money as collected:
        // the reversal belongs to its own day, not the payment's.
        var paymentDay = await service.GetDailyCollectionsAsync(repo.BranchId, "2026-12-01");
        Assert.Equal(10000, paymentDay.TotalCollected);
        Assert.Equal(0, paymentDay.TotalReversed);
        Assert.Equal(10000, paymentDay.NetCollected);
        Assert.Single(paymentDay.Payments);
        Assert.Empty(paymentDay.Reversals);

        // The reversal day shows only the reversal: net negative,
        // because that day gave money back and took none.
        var reversalDay = await service.GetDailyCollectionsAsync(repo.BranchId, "2026-12-03");
        Assert.Equal(0, reversalDay.TotalCollected);
        Assert.Equal(10000, reversalDay.TotalReversed);
        Assert.Equal(-10000, reversalDay.NetCollected);
        Assert.Empty(reversalDay.Payments);
        var reversal = Assert.Single(reversalDay.Reversals);
        Assert.Equal("0100000001", reversal.ReceiptNumber);
    }

    [Fact]
    public async Task GetDailyCollections_DayBoundary_FollowsDhakaDay()
    {
        var repo = SeededRepository();
        var service = new StudentService(repo, new FakeStudentOperationLock());
        var studentId = await EnrollStandardStudentAsync(repo, service);

        // 23:30 Dhaka on 2026-12-01 is still that Dhaka day;
        // 00:30 Dhaka on 2026-12-02 is the next one — even though
        // both are 2026-12-01 in UTC.
        await TakePaymentOnAsync(service, studentId, repo.BranchId, 5000, Dhaka(2026, 12, 1, 23, 30));
        await TakePaymentOnAsync(service, studentId, repo.BranchId, 6000, Dhaka(2026, 12, 2, 0, 30));

        var firstDay = await service.GetDailyCollectionsAsync(repo.BranchId, "2026-12-01");
        Assert.Equal(5000, firstDay.TotalCollected);
        Assert.Single(firstDay.Payments);
        Assert.Equal(5000, firstDay.Payments[0].Amount);

        var secondDay = await service.GetDailyCollectionsAsync(repo.BranchId, "2026-12-02");
        Assert.Equal(6000, secondDay.TotalCollected);
        Assert.Single(secondDay.Payments);
        Assert.Equal(6000, secondDay.Payments[0].Amount);
    }

    [Fact]
    public async Task GetDailyCollections_ReversalCountsInOriginalPaymentBranch()
    {
        var repo = SeededRepository();
        repo.SeedBranch(Branch.Create(2, "Mirpur", DateTimeOffset.UtcNow));
        var service = new StudentService(repo, new FakeStudentOperationLock());
        // Enrolled at Dhanmondi, but paid at the Mirpur counter.
        var studentId = await EnrollStandardStudentAsync(repo, service);
        var payment = await TakePaymentOnAsync(service, studentId, repo.MirpurBranchId, 10000, Dhaka(2026, 12, 1, 10, 0));
        var paymentRow = await repo.GetPaymentAsync(payment.Id, CancellationToken.None);
        repo.SeedReversal(Reversal.Create(paymentRow!, "wrong student", Dhaka(2026, 12, 1, 16, 0)));

        // The enrolment branch sees neither the payment nor the
        // reversal; the payment's branch sees both.
        var enrolledBranch = await service.GetDailyCollectionsAsync(repo.BranchId, "2026-12-01");
        Assert.Equal(0, enrolledBranch.TotalCollected);
        Assert.Equal(0, enrolledBranch.TotalReversed);
        Assert.Empty(enrolledBranch.Payments);
        Assert.Empty(enrolledBranch.Reversals);

        var paymentBranch = await service.GetDailyCollectionsAsync(repo.MirpurBranchId, "2026-12-01");
        Assert.Equal(10000, paymentBranch.TotalCollected);
        Assert.Equal(10000, paymentBranch.TotalReversed);
        Assert.Equal(0, paymentBranch.NetCollected);
        Assert.Single(paymentBranch.Payments);
        Assert.Single(paymentBranch.Reversals);
    }

    // ---- Milestone 10: branch due report (bonus) ----

    /// <summary>Enrols a student in a named program at a named branch, with the given discount, and returns the id.</summary>
    private static async Task<Guid> EnrollStudentInProgramAsync(
        FakeStudentRepository repo, StudentService service, string programName, Guid branchId,
        string name, string mobile, decimal? discountPercent)
    {
        var program = await repo.GetProgramByNameAsync(programName);
        var created = await service.EnrollStudentAsync(new EnrollStudentRequest(
            name, mobile, branchId, program!.Id,
            program.Courses.Select(c => c.Id).ToList(), discountPercent));
        return created.Id;
    }

    [Fact]
    public async Task GetBranchDueReport_GroupsByProgram_WithTotals()
    {
        var repo = SeededRepository();
        repo.SeedProgram(Domain.Programs.Program.Create(
            "Data Science — Spring 2027",
            [("Python", 10000), ("Statistics", 5000)],
            DateTimeOffset.UtcNow));
        var service = new StudentService(repo, new FakeStudentOperationLock());

        // Web Development: Rahim (15% discount → payable 29,750,
        // pays 10,000) and Karim (no discount → payable 35,000,
        // pays nothing). Data Science: Ayesha (payable 15,000,
        // pays 5,000 and then reverses it — the due is back).
        var rahimId = await EnrollStandardStudentAsync(repo, service);
        await EnrollStudentNamedAsync(repo, service, "Karim Rahman", "01798765432");
        var ayeshaId = await EnrollStudentInProgramAsync(
            repo, service, "Data Science — Spring 2027", repo.BranchId,
            "Ayesha Siddika", "01755555555", null);
        await TakeStandardPaymentAsync(service, rahimId, repo, 10000);
        var ayeshaPayment = await TakeStandardPaymentAsync(service, ayeshaId, repo, 5000);
        await service.ReversePaymentAsync(ayeshaPayment.Id, new ReversePaymentRequest("wrong student"));

        var report = await service.GetBranchDueReportAsync(repo.BranchId);

        Assert.Equal(repo.BranchId, report.BranchId);
        Assert.Equal("Dhanmondi", report.BranchName);
        Assert.Equal(3, report.StudentCount);
        Assert.Equal(79750, report.TotalPayable);
        Assert.Equal(10000, report.TotalPaid);
        Assert.Equal(69750, report.TotalDue);
        // Programs ordered alphabetically by name.
        Assert.Equal(2, report.Programs.Count);
        var dataScience = report.Programs[0];
        Assert.Equal("Data Science — Spring 2027", dataScience.ProgramName);
        Assert.Equal(1, dataScience.StudentCount);
        Assert.Equal(15000, dataScience.TotalPayable);
        Assert.Equal(0, dataScience.TotalPaid);
        Assert.Equal(15000, dataScience.TotalDue);
        var webDevelopment = report.Programs[1];
        Assert.Equal("Web Development — Spring 2027", webDevelopment.ProgramName);
        Assert.Equal(2, webDevelopment.StudentCount);
        Assert.Equal(64750, webDevelopment.TotalPayable);
        Assert.Equal(10000, webDevelopment.TotalPaid);
        Assert.Equal(54750, webDevelopment.TotalDue);
    }

    [Fact]
    public async Task GetBranchDueReport_PaymentAtOtherBranch_StillCounts()
    {
        var repo = SeededRepository();
        repo.SeedBranch(Branch.Create(2, "Mirpur", DateTimeOffset.UtcNow));
        var service = new StudentService(repo, new FakeStudentOperationLock());
        var studentId = await EnrollStandardStudentAsync(repo, service);

        // Enrolled at Dhanmondi, but paid at the Mirpur counter:
        // the due belongs to the enrolment, so the Dhanmondi
        // report still shows the money as paid.
        await TakePaymentOnAsync(service, studentId, repo.MirpurBranchId, 10000, Dhaka(2026, 12, 1, 10, 0));

        var report = await service.GetBranchDueReportAsync(repo.BranchId);
        Assert.Equal(1, report.StudentCount);
        Assert.Equal(29750, report.TotalPayable);
        Assert.Equal(10000, report.TotalPaid);
        Assert.Equal(19750, report.TotalDue);
        Assert.Single(report.Programs);

        // Mirpur has no enrolments of its own, so its report is empty.
        var mirpur = await service.GetBranchDueReportAsync(repo.MirpurBranchId);
        Assert.Equal(0, mirpur.StudentCount);
        Assert.Equal(0, mirpur.TotalPayable);
        Assert.Equal(0, mirpur.TotalPaid);
        Assert.Equal(0, mirpur.TotalDue);
        Assert.Empty(mirpur.Programs);
    }

    [Fact]
    public async Task GetBranchDueReport_EmptyBranch_ReturnsZeroTotals()
    {
        var repo = SeededRepository();
        var service = new StudentService(repo, new FakeStudentOperationLock());

        var report = await service.GetBranchDueReportAsync(repo.BranchId);

        Assert.Equal(repo.BranchId, report.BranchId);
        Assert.Equal("Dhanmondi", report.BranchName);
        Assert.Equal(0, report.StudentCount);
        Assert.Equal(0, report.TotalPayable);
        Assert.Equal(0, report.TotalPaid);
        Assert.Equal(0, report.TotalDue);
        Assert.Empty(report.Programs);
    }

    [Fact]
    public async Task GetBranchDueReport_UnknownBranch_ThrowsBranchNotFoundException()
    {
        var service = new StudentService(SeededRepository(), new FakeStudentOperationLock());

        await Assert.ThrowsAsync<BranchNotFoundException>(() =>
            service.GetBranchDueReportAsync(Guid.NewGuid()));
    }

    /// <summary>
    /// Fake per-student lock for service tests. By default it really
    /// serializes (one gate for all students — stricter than the
    /// production per-student lock, still correct), so the
    /// concurrency test exercises the service's lock usage. It can
    /// also be forced to report Busy or StoreUnavailable to test
    /// those paths.
    /// </summary>
    private sealed class FakeStudentOperationLock : IStudentOperationLock
    {
        private readonly LockAcquisitionOutcome _outcome;
        private readonly SemaphoreSlim _gate = new(1, 1);

        public FakeStudentOperationLock(LockAcquisitionOutcome outcome = LockAcquisitionOutcome.Acquired) => _outcome = outcome;

        public async Task<LockAcquisition> AcquireAsync(Guid studentId, CancellationToken cancellationToken = default)
        {
            return _outcome switch
            {
                LockAcquisitionOutcome.Busy => new LockAcquisition(LockAcquisitionOutcome.Busy, Releaser: null),
                LockAcquisitionOutcome.StoreUnavailable => new LockAcquisition(LockAcquisitionOutcome.StoreUnavailable, Releaser: null),
                _ => await AcquireRealAsync(cancellationToken),
            };
        }

        private async Task<LockAcquisition> AcquireRealAsync(CancellationToken cancellationToken)
        {
            if (!await _gate.WaitAsync(TimeSpan.FromSeconds(2), cancellationToken))
            {
                return new LockAcquisition(LockAcquisitionOutcome.Busy, Releaser: null);
            }

            return new LockAcquisition(LockAcquisitionOutcome.Acquired, new Releaser(_gate));
        }

        private sealed class Releaser(SemaphoreSlim gate) : IAsyncDisposable
        {
            public ValueTask DisposeAsync()
            {
                gate.Release();
                return ValueTask.CompletedTask;
            }
        }
    }

    private sealed class FakeStudentRepository : IStudentRepository
    {
        private readonly List<Branch> _branches = [];
        private readonly List<Domain.Programs.Program> _programs = [];
        private readonly List<Student> _students = [];
        private readonly List<Payment> _payments = [];
        private readonly List<Reversal> _reversals = [];
        private readonly Dictionary<Guid, ReceiptCounter> _counters = [];
        private readonly object _paymentGate = new();

        /// <summary>
        /// What a student has actually paid: the sum of their
        /// payments minus the amounts of their reversed payments —
        /// the same rule the real repository enforces.
        /// </summary>
        private int TotalPaidFor(Guid studentId) =>
            _payments.Where(p => p.StudentId == studentId).Sum(p => p.Amount)
            - _reversals
                .Where(r => _payments.Any(p => p.Id == r.PaymentId && p.StudentId == studentId))
                .Sum(r => r.Amount);

        public Guid BranchId => _branches[0].Id;

        /// <summary>The id of the second seeded branch ("Mirpur"), when one was seeded.</summary>
        public Guid MirpurBranchId => _branches.First(b => b.Name == "Mirpur").Id;

        public void SeedBranch(Branch branch) => _branches.Add(branch);

        public void SeedProgram(Domain.Programs.Program program) => _programs.Add(program);

        public Task<Domain.Programs.Program?> GetProgramByNameAsync(string name) =>
            Task.FromResult(_programs.FirstOrDefault(p => p.Name == name));

        public Task<Branch?> GetBranchAsync(Guid branchId, CancellationToken cancellationToken) =>
            Task.FromResult(_branches.FirstOrDefault(b => b.Id == branchId));

        public Task<Domain.Programs.Program?> GetProgramAsync(Guid programId, CancellationToken cancellationToken) =>
            Task.FromResult(_programs.FirstOrDefault(p => p.Id == programId));

        public Task<Student> CreateAsync(Student student, CancellationToken cancellationToken)
        {
            _students.Add(student);
            return Task.FromResult(student);
        }

        public Task<Student?> GetByIdAsync(Guid studentId, CancellationToken cancellationToken) =>
            Task.FromResult(_students.FirstOrDefault(s => s.Id == studentId));

        /// <summary>The search term the service last passed in, so tests can assert its normalization.</summary>
        public string? LastSearch { get; private set; }

        /// <summary>
        /// In-memory mirror of the real list query: name match is
        /// case-insensitive and partial, mobile match ignores spaces
        /// and hyphens in the term; ordered by name, then id.
        /// Total paid is the sum of the student's payments minus
        /// its reversed amounts.
        /// </summary>
        public Task<IReadOnlyList<StudentListRow>> ListAsync(string? search, CancellationToken cancellationToken)
        {
            LastSearch = search;
            IEnumerable<Student> students = _students;
            if (!string.IsNullOrWhiteSpace(search))
            {
                var term = search.Trim();
                var upperTerm = term.ToUpperInvariant();
                var mobileTerm = term.Replace(" ", string.Empty).Replace("-", string.Empty);
                students = students.Where(s =>
                    s.Name.ToUpperInvariant().Contains(upperTerm) ||
                    (mobileTerm.Length > 0 && s.Mobile.Contains(mobileTerm)));
            }

            var rows = students
                .OrderBy(s => s.Name)
                .ThenBy(s => s.Id)
                .Select(s => new StudentListRow(
                    s,
                    _branches.First(b => b.Id == s.BranchId).Name,
                    _programs.First(p => p.Id == s.ProgramId).Name,
                    TotalPaidFor(s.Id)))
                .ToList();
            return Task.FromResult<IReadOnlyList<StudentListRow>>(rows);
        }

        /// <summary>
        /// In-memory mirror of the real payment transaction: the due
        /// check, the receipt allocation and the insert are one
        /// atomic step under a lock, so a failed payment never
        /// consumes a receipt number — exactly the rule the real
        /// serializable transaction enforces.
        /// </summary>
        public Task<PaymentResult> TakePaymentAsync(Guid studentId, Guid branchId, int amount, DateTimeOffset receivedAtUtc, CancellationToken cancellationToken)
        {
            lock (_paymentGate)
            {
                var student = _students.FirstOrDefault(s => s.Id == studentId)
                    ?? throw new StudentNotFoundException(studentId);
                var totalPaid = TotalPaidFor(studentId);
                var due = student.TotalPayable - totalPaid;
                if (amount > due)
                {
                    throw new PaymentExceedsDueException(amount, due);
                }

                var branch = _branches.FirstOrDefault(b => b.Id == branchId)
                    ?? throw new BranchNotFoundException(branchId);

                if (!_counters.TryGetValue(branchId, out var counter))
                {
                    counter = new ReceiptCounter(branchId);
                    _counters[branchId] = counter;
                }

                int sequence;
                try
                {
                    sequence = counter.AllocateNext();
                }
                catch (InvalidOperationException)
                {
                    throw new ReceiptSequenceExhaustedException(branchId);
                }

                var payment = Payment.Create(
                    studentId,
                    branchId,
                    ReceiptNumber.Format(branch.Code, sequence),
                    amount,
                    receivedAtUtc,
                    DateTimeOffset.UtcNow);
                _payments.Add(payment);
                return Task.FromResult(new PaymentResult(payment, branch.Name, totalPaid + amount, due - amount));
            }
        }

        public Task<IReadOnlyList<Payment>> ListPaymentsAsync(Guid studentId, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<Payment>>(_payments
                .Where(p => p.StudentId == studentId)
                .OrderBy(p => p.ReceivedAtUtc)
                .ThenBy(p => p.ReceiptNumber)
                .ToList());

        public Task<Payment?> GetPaymentAsync(Guid paymentId, CancellationToken cancellationToken) =>
            Task.FromResult(_payments.FirstOrDefault(p => p.Id == paymentId));

        /// <summary>
        /// In-memory mirror of the real reversal transaction: the
        /// already-reversed check and the insert are one atomic
        /// step under a lock, so two concurrent reversals of the
        /// same payment can never both succeed — exactly the rule
        /// the real serializable transaction enforces. The reversed
        /// amount stops counting towards the total paid, and the
        /// receipt counter is not touched, so the next payment
        /// takes the next sequence number.
        /// </summary>
        public Task<ReversalResult> ReversePaymentAsync(Guid paymentId, string reason, CancellationToken cancellationToken)
        {
            lock (_paymentGate)
            {
                var payment = _payments.FirstOrDefault(p => p.Id == paymentId)
                    ?? throw new PaymentNotFoundException(paymentId);
                if (_reversals.Any(r => r.PaymentId == paymentId))
                {
                    throw new PaymentAlreadyReversedException(paymentId, payment.ReceiptNumber);
                }

                var student = _students.First(s => s.Id == payment.StudentId);
                var reversal = Reversal.Create(payment, reason, DateTimeOffset.UtcNow);
                _reversals.Add(reversal);
                var totalPaid = TotalPaidFor(payment.StudentId);
                var due = student.TotalPayable - totalPaid;
                var branchName = _branches.First(b => b.Id == payment.BranchId).Name;
                return Task.FromResult(new ReversalResult(reversal, payment.StudentId, branchName, totalPaid, due));
            }
        }

        public Task<IReadOnlyList<Reversal>> ListReversalsAsync(Guid studentId, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<Reversal>>(_reversals
                .Where(r => _payments.Any(p => p.Id == r.PaymentId && p.StudentId == studentId))
                .OrderBy(r => r.ReversedAtUtc)
                .ThenBy(r => r.ReceiptNumber)
                .ToList());

        /// <summary>
        /// Test-only seeding: insert a payment or reversal with a
        /// chosen timestamp, so report tests can place a payment's
        /// receivedAt day and a reversal's reversal day exactly
        /// where the rule needs them (the service always stamps a
        /// reversal "now", so the fake's ReversePaymentAsync cannot
        /// put one on a past day).
        /// </summary>
        public void SeedPayment(Payment payment) => _payments.Add(payment);

        public void SeedReversal(Reversal reversal) => _reversals.Add(reversal);

        /// <summary>
        /// In-memory mirror of the real daily-collection query:
        /// payments by receivedAt in the window, reversals by
        /// reversal time in the window, both for this branch, with
        /// the student's name joined in. DateTimeOffset comparison
        /// here is instant-based, as on PostgreSQL timestamptz.
        /// </summary>
        public Task<DailyCollections> GetDailyCollectionsAsync(Guid branchId, DateTimeOffset dayStartUtc, DateTimeOffset dayEndUtc, CancellationToken cancellationToken)
        {
            var payments = _payments
                .Where(p => p.BranchId == branchId
                    && p.ReceivedAtUtc >= dayStartUtc
                    && p.ReceivedAtUtc < dayEndUtc)
                .OrderBy(p => p.ReceivedAtUtc)
                .ThenBy(p => p.ReceiptNumber)
                .Select(p => new CollectionPaymentRow(
                    p.Id, p.StudentId,
                    _students.First(s => s.Id == p.StudentId).Name,
                    p.ReceiptNumber, p.Amount, p.ReceivedAtUtc))
                .ToList();
            var reversals = _reversals
                .Where(r => r.BranchId == branchId
                    && r.ReversedAtUtc >= dayStartUtc
                    && r.ReversedAtUtc < dayEndUtc)
                .OrderBy(r => r.ReversedAtUtc)
                .ThenBy(r => r.ReceiptNumber)
                .Select(r =>
                {
                    var payment = _payments.First(p => p.Id == r.PaymentId);
                    return new CollectionReversalRow(
                        r.Id, r.PaymentId, payment.StudentId,
                        _students.First(s => s.Id == payment.StudentId).Name,
                        r.ReceiptNumber, r.Amount, r.Reason, r.ReversedAtUtc);
                })
                .ToList();
            return Task.FromResult(new DailyCollections(payments, reversals));
        }

        /// <summary>
        /// In-memory mirror of the real due-report query: the
        /// branch's enrolled students, grouped by program (ordered
        /// by program name), with total paid per student computed
        /// by the same <see cref="TotalPaidFor"/> helper — a
        /// payment taken at another branch still counts here,
        /// because the grouping is by enrolment branch.
        /// </summary>
        public Task<BranchDueReport> GetBranchDueReportAsync(Guid branchId, CancellationToken cancellationToken)
        {
            var rows = _students
                .Where(s => s.BranchId == branchId)
                .GroupBy(s => s.ProgramId)
                .OrderBy(g => _programs.First(p => p.Id == g.Key).Name)
                .Select(g =>
                {
                    var totalPayable = g.Sum(s => s.TotalPayable);
                    var totalPaid = g.Sum(s => TotalPaidFor(s.Id));
                    return new DueReportProgramRow(
                        g.Key,
                        _programs.First(p => p.Id == g.Key).Name,
                        g.Count(),
                        totalPayable,
                        totalPaid,
                        totalPayable - totalPaid);
                })
                .ToList();
            return Task.FromResult(new BranchDueReport(rows));
        }
    }
}
