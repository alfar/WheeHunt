using Access.Infrastructure.Queries;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Access.Infrastructure;

internal static class AccessContextOptions
{
    /// <summary>Keeps this context's migration history in its own schema, separate from other contexts.</summary>
    public static void Configure(Npgsql.EntityFrameworkCore.PostgreSQL.Infrastructure.NpgsqlDbContextOptionsBuilder npgsql) =>
        npgsql.MigrationsHistoryTable("__EFMigrationsHistory", AccessContext.Schema);
}

public static class ServiceExtensions
{
    /// <summary>
    /// The connection string is resolved when the context is first created, not when services are
    /// registered, so configuration supplied later (user-secrets, environment, tests) is honoured.
    /// </summary>
    public static IServiceCollection AddAccessRepository(
        this IServiceCollection services, Func<IServiceProvider, string> connectionString)
    {
        services.AddDbContext<AccessContext>((sp, options) =>
            options.UseNpgsql(connectionString(sp), AccessContextOptions.Configure));

        services.AddScoped<IAccessUnitOfWork>(sp => sp.GetRequiredService<AccessContext>());
        services.AddScoped<IUserQueries, UserQueries>();

        return services;
    }
}
