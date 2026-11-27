using Microsoft.Extensions.DependencyInjection;

namespace Wusool.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        // Register application use cases here when their contracts are approved.
        return services;
    }
}
