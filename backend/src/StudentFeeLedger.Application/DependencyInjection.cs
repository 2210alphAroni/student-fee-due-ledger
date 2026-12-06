using Microsoft.Extensions.DependencyInjection;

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
        // No application services registered yet (Milestone 1: skeleton only).
        return services;
    }
}
