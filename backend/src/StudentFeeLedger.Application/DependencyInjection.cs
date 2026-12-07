using Microsoft.Extensions.DependencyInjection;

using StudentFeeLedger.Application.Branches;
using StudentFeeLedger.Application.Programs;
using StudentFeeLedger.Application.Students;

namespace StudentFeeLedger.Application;

/// <summary>
/// Composition root for the Application layer. Service registrations for
/// application services (use cases, validators, mappings) are added here
/// milestone by milestone. The Api layer calls this method only; it never
/// references Application internals directly.
/// </summary>
public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddScoped<BranchService>();
        services.AddScoped<ProgramService>();
        services.AddScoped<StudentService>();
        return services;
    }
}
