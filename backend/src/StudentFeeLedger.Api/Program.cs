using StudentFeeLedger.Api.Endpoints;
using StudentFeeLedger.Application;
using StudentFeeLedger.Infrastructure;

var builder = WebApplication.CreateBuilder(args);

// Layer composition: Api depends on Application and Infrastructure only
// through their public DependencyInjection entry points.
builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration);

var app = builder.Build();

// Liveness probe. Returns 200 with a fixed payload; no business data.
app.MapGet("/health", () => Results.Ok(new { status = "ok", service = "student-fee-due-ledger" }));

app.MapBranchEndpoints();
app.MapProgramEndpoints();
app.MapStudentEndpoints();
app.MapPaymentEndpoints();

app.Run();

// Public entry point so WebApplicationFactory can boot the app in tests.
public partial class Program
{
}
