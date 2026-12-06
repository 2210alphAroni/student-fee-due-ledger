using Microsoft.Extensions.DependencyInjection;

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
    public static IServiceCollection AddInfrastructure(this IServiceCollection services)
    {
        // No infrastructure services registered yet (Milestone 1: skeleton only).
        return services;
    }
}
