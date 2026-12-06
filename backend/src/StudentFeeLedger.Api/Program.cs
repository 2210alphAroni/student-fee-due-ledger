using StudentFeeLedger.Application;
using StudentFeeLedger.Infrastructure;

var builder = WebApplication.CreateBuilder(args);

// Layer composition: Api depends on Application and Infrastructure only
// through their public DependencyInjection entry points.
builder.Services.AddApplication();
builder.Services.AddInfrastructure();

var app = builder.Build();

// Liveness probe. Returns 200 with a fixed payload; no business data.
app.MapGet("/health", () => Results.Ok(new { status = "ok", service = "student-fee-due-ledger" }));

app.Run();
