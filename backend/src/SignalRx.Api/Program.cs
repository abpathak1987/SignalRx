using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Mvc.ModelBinding.Metadata;
using Microsoft.EntityFrameworkCore;
using SignalRx.Api;
using SignalRx.Api.Clients;
using SignalRx.Infrastructure;
using SignalRx.Infrastructure.Accounts;
using SignalRx.Infrastructure.Persistence;

var builder = WebApplication.CreateBuilder(args);

var isInviteAdmin = args is [InviteAdminCommand.Name, ..];
if (isInviteAdmin)
{
    builder.Logging.ClearProviders();
}

// Reports validation errors under the JSON field name, such as "email".
builder.Services.AddControllers(options =>
    options.ModelMetadataDetailsProviders.Add(new SystemTextJsonValidationMetadataProvider()))
    .AddJsonOptions(options =>
    {
        options.JsonSerializerOptions.Converters.Add(
            new JsonStringEnumConverter(JsonNamingPolicy.CamelCase, allowIntegerValues: false));
        // The "type" of a pattern's element may come after its other properties.
        options.JsonSerializerOptions.AllowOutOfOrderMetadataProperties = true;
    });

var clients = new ClientDirectory(builder.Configuration.GetSection("Clients").Get<ClientsOptions>() ?? new());
builder.Services.AddSingleton(clients);

builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.Cookie.Name = "signalrx-session";
        options.Cookie.HttpOnly = true;
        options.Cookie.SameSite = SameSiteMode.Lax;
        options.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;

        // This is an API: answer with a status instead of redirecting to a login page.
        options.Events.OnRedirectToLogin = context =>
        {
            context.Response.StatusCode = StatusCodes.Status401Unauthorized;
            return Task.CompletedTask;
        };
        options.Events.OnRedirectToAccessDenied = context =>
        {
            context.Response.StatusCode = StatusCodes.Status403Forbidden;
            return Task.CompletedTask;
        };
    })
    .AddClientSso(clients, requireHttps: !builder.Environment.IsDevelopment());
builder.Services.AddAuthorizationBuilder()
    .AddPolicy(AdminOnly.Policy, policy => policy.RequireAuthenticatedUser().AddRequirements(new AdminOnly()));
builder.Services.AddScoped<IAuthorizationHandler, AdminOnly.Handler>();
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<CurrentUser>();

// The web server in front of the API says whether the browser used HTTPS. Single sign-on return addresses need it.
builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders = ForwardedHeaders.XForwardedProto;
    options.KnownProxies.Clear();
    options.KnownIPNetworks.Clear();
});
builder.Services.AddOpenApi();
builder.Services.AddInfrastructure(builder.Configuration);

var app = builder.Build();

if (isInviteAdmin)
{
    return await InviteAdminCommand.RunAsync(app.Services, args);
}

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.UseSwaggerUI(options => options.SwaggerEndpoint("/openapi/v1.json", "Signal Rx"));

    // Development only: creates the database and applies migrations.
    // Other environments should apply migrations as an explicit deployment step.
    await using var scope = app.Services.CreateAsyncScope();
    var db = scope.ServiceProvider.GetRequiredService<SignalRxDbContext>();
    await db.Database.MigrateAsync();
    await DemoAccounts.SeedAsync(db, scope.ServiceProvider.GetRequiredService<AccountService>());
}

app.UseForwardedHeaders();
app.UseAuthentication();
app.UseAuthorization();

// Every endpoint needs a login unless it is marked [AllowAnonymous].
app.MapControllers().RequireAuthorization();

// Live: the process is up. Ready: it can also reach SQL Server.
app.MapHealthChecks("/health/live", new HealthCheckOptions { Predicate = _ => false });
app.MapHealthChecks("/health/ready", new HealthCheckOptions
{
    Predicate = check => check.Tags.Contains(DependencyInjection.ReadyTag),
});

app.Run();
return 0;
