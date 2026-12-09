using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using SignalRx.Api.Clients;

namespace SignalRx.Api.Tests;

public class ClientTests(WebApplicationFactory<Program> factory) : IClassFixture<WebApplicationFactory<Program>>
{
    [Theory]
    [InlineData("acme.signalrx.test", "acme")]
    [InlineData("ACME.SignalRx.test:8443", "acme")]
    [InlineData("signalrx.test", null)]
    [InlineData("other.signalrx.test", null)]
    [InlineData("x.acme.signalrx.test", null)]
    [InlineData("acme.evilsignalrx.test", null)]
    [InlineData("acme.signalrx.test.evil.test", null)]
    public void The_address_decides_the_client(string host, string? slug)
    {
        var clients = new ClientDirectory(new ClientsOptions
        {
            BaseUrl = new Uri("https://signalrx.test"),
            Items = { ["acme"] = new ClientOptions { Name = "Acme" } },
        });

        Assert.Equal(slug, clients.Find(new HostString(host))?.Slug);
    }

    [Fact]
    public void A_clients_address_keeps_the_port()
    {
        var clients = new ClientDirectory(new ClientsOptions { BaseUrl = new Uri("http://localhost:4200") });

        Assert.Equal("http://acme.localhost:4200", clients.Address(new Client("acme", "Acme", null, null, null)));
    }

    [Fact]
    public void Incomplete_single_sign_on_settings_are_refused_at_startup()
    {
        var options = new ClientsOptions
        {
            Items = { ["acme"] = new ClientOptions { Name = "Acme", Sso = new SsoOptions { Authority = "https://idp.test" } } },
        };

        Assert.Contains("acme", Assert.Throws<InvalidOperationException>(() => new ClientDirectory(options)).Message);
    }

    [Fact]
    public async Task The_login_page_learns_the_client_but_not_its_settings()
    {
        var client = CreateClient("http://acme.signalrx.test");

        var body = await client.GetFromJsonAsync<JsonElement>("/api/auth/client");

        Assert.Equal("Acme", body.GetProperty("name").GetString());
        Assert.False(body.GetProperty("hasSso").GetBoolean());
        Assert.Equal(["hasSso", "logoUrl", "name"], body.EnumerateObject().Select(property => property.Name).Order());
    }

    [Fact]
    public async Task Single_sign_on_returns_to_the_login_page_where_the_client_has_none()
    {
        var response = await CreateClient("http://acme.signalrx.test").GetAsync("/api/auth/sso");

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal(Sso.FailedUrl, response.Headers.Location?.OriginalString);
    }

    [Fact]
    public async Task An_unknown_address_has_no_client()
    {
        var response = await CreateClient("http://other.signalrx.test").GetAsync("/api/auth/client");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public void An_identity_uses_the_user_name_when_there_is_no_email_claim()
    {
        var identity = Sso.ReadIdentity(Principal(("iss", "i"), ("sub", "s"), ("preferred_username", "ana@acme.test")));

        Assert.Equal(new("i", "s", "ana@acme.test", "ana@acme.test"), identity);
    }

    [Fact]
    public void An_identity_without_a_subject_or_an_email_is_refused()
    {
        Assert.Null(Sso.ReadIdentity(Principal(("iss", "i"), ("email", "ana@acme.test"))));
        Assert.Null(Sso.ReadIdentity(Principal(("iss", "i"), ("sub", "s"), ("preferred_username", "ana"))));
    }

    private static ClaimsPrincipal Principal(params (string Type, string Value)[] claims) =>
        new(new ClaimsIdentity(claims.Select(claim => new Claim(claim.Type, claim.Value))));

    private HttpClient CreateClient(string address) =>
        factory.WithWebHostBuilder(builder => builder
                .UseEnvironment("Testing")
                // Never opened: these endpoints do not use the database.
                .UseSetting("ConnectionStrings:SignalRx", "Server=unused")
                .UseSetting("Clients:BaseUrl", "http://signalrx.test")
                .UseSetting("Clients:Items:acme:Name", "Acme"))
            .CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri(address), AllowAutoRedirect = false });
}
