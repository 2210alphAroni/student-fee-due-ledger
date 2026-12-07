using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using StudentFeeLedger.Application.Branches;
using StudentFeeLedger.Application.Programs;
using StudentFeeLedger.Application.Students;
using StudentFeeLedger.Infrastructure.Persistence;
using StudentFeeLedger.Infrastructure.Persistence.Repositories;

namespace StudentFeeLedger.Infrastructure;

/// <summary>
/// Composition root for the Infrastructure layer. Registrations for the
/// database context, repositories, Redis clients and other external
/// concerns are added here milestone by milestone. Connection strings are
/// read from environment variables (see appsettings.json); no credential
/// is ever hard-coded here or in any configuration file.
/// </summary>
public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddDbContext<LedgerDbContext>(options =>
            options.UseNpgsql(configuration.GetConnectionString("DefaultConnection")));

        services.AddScoped<IBranchRepository, BranchRepository>();
        services.AddScoped<IProgramRepository, ProgramRepository>();
        services.AddScoped<IStudentRepository, StudentRepository>();

        return services;
    }
}
