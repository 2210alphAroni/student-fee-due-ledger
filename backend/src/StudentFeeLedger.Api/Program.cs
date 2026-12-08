using StudentFeeLedger.Api.Endpoints;
using StudentFeeLedger.Application;
using StudentFeeLedger.Infrastructure;

var builder = WebApplication.CreateBuilder(args);

// Layer composition: Api depends on Application and Infrastructure only
// through their public DependencyInjection entry points.
builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration);

// CORS (M12 audit fix): the React frontend runs on its own origin
// (Vite dev server, http://localhost:5173) and calls this API directly,
// so without an Access-Control-Allow-Origin header the browser blocks
// every request and no screen can work. The allowed origins come from
// configuration (App:FrontendOrigins, comma-separated) so a deployed
// frontend origin can be added without a code change; the defaults
// cover the local Vite dev and preview servers.
var frontendOrigins = (builder.Configuration["App:FrontendOrigins"] ?? "http://localhost:5173,http://localhost:4173")
    .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
builder.Services.AddCors(options =>
    options.AddPolicy("Frontend", policy => policy
        .WithOrigins(frontendOrigins)
        .AllowAnyHeader()
        .AllowAnyMethod()));

var app = builder.Build();

app.UseCors("Frontend");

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
