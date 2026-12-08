using Anthropic;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using SignalRx.Domain.Accounts;
using SignalRx.Infrastructure.Accounts;
using SignalRx.Infrastructure.Indeo;
using SignalRx.Infrastructure.Persistence;

namespace SignalRx.Infrastructure;

public static class DependencyInjection
{
    public const string ReadyTag = "ready";

    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddDbContext<SignalRxDbContext>(options =>
        {
            var connectionString = configuration.GetConnectionString("SignalRx")
                ?? throw new InvalidOperationException("Connection string 'SignalRx' is not configured. See README.md.");
            options.UseSqlServer(connectionString, sql => sql.EnableRetryOnFailure());
        });

        services.AddSingleton<IPasswordHasher<User>, PasswordHasher<User>>();
        services.AddScoped<AccountService>();
        services.AddScoped<InvitationService>();

        var indeo = configuration.GetSection("Indeo").Get<IndeoOptions>() ?? new();
        services.AddSingleton(indeo);
        services.AddSingleton(_ => indeo.BaseUrl is { } baseUrl
            ? new AnthropicClient { ApiKey = indeo.ApiKey, BaseUrl = baseUrl }
            : new AnthropicClient { ApiKey = indeo.ApiKey });
        services.AddScoped<IndeoAgent>();

        services.AddHealthChecks()
            .AddDbContextCheck<SignalRxDbContext>("sqlserver", tags: [ReadyTag]);

        // Connection retries can outlast a probe, so report unhealthy quickly instead of hanging.
        services.Configure<HealthCheckServiceOptions>(options =>
        {
            foreach (var registration in options.Registrations)
            {
                registration.Timeout = TimeSpan.FromSeconds(5);
            }
        });

        return services;
    }
}
