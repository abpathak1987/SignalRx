using System.Text.RegularExpressions;

namespace SignalRx.Api.Clients;

/// <summary>The "Clients" section of the configuration. The README explains how to add a client.</summary>
public class ClientsOptions
{
    /// <summary>Such as https://signalrx.example. Each client's address has its slug in front of the domain.</summary>
    public Uri? BaseUrl { get; init; }

    /// <summary>The slug of the client to show on the base domain itself. For development.</summary>
    public string? Default { get; init; }

    /// <summary>The clients by slug.</summary>
    public Dictionary<string, ClientOptions> Items { get; init; } = [];
}

public class ClientOptions
{
    public string Name { get; init; } = "";

    /// <summary>For the login page.</summary>
    public string? LogoUrl { get; init; }

    /// <summary>A square version for the navigation panel.</summary>
    public string? IconUrl { get; init; }

    /// <summary>
    /// Offers the client's admins the assistant. It sends what they ask, and the lists it reads for that, to Anthropic,
    /// so the client has to agree first.
    /// </summary>
    public bool HasIndeo { get; init; }

    /// <summary>Null if the client has no single sign-on.</summary>
    public SsoOptions? Sso { get; init; }
}

/// <summary>The client's OpenID Connect identity provider.</summary>
public class SsoOptions
{
    public string Authority { get; init; } = "";

    public string ClientId { get; init; } = "";

    public string ClientSecret { get; init; } = "";

    /// <summary>
    /// Lets everyone whom the identity provider admits create an account without an invitation.
    /// For clients whose IT team decides who may use Signal Rx.
    /// </summary>
    public bool AnyoneCanJoin { get; init; }
}

public record Client(string Slug, string Name, string? LogoUrl, string? IconUrl, SsoOptions? Sso, bool HasIndeo = false);

/// <summary>Finds the client that a web address belongs to.</summary>
public partial class ClientDirectory
{
    private readonly Dictionary<string, Client> _clients;
    private readonly Uri? _baseUrl;
    private readonly string? _default;

    public ClientDirectory(ClientsOptions options)
    {
        _baseUrl = options.BaseUrl;
        _default = options.Default;
        _clients = options.Items.ToDictionary(
            item => item.Key,
            item => new Client(item.Key, item.Value.Name, item.Value.LogoUrl, item.Value.IconUrl, item.Value.Sso, item.Value.HasIndeo),
            StringComparer.OrdinalIgnoreCase);

        // A mistake here should stop the deployment, not the client's first login.
        foreach (var client in _clients.Values)
        {
            Require(SlugPattern().IsMatch(client.Slug), client, "the slug must be lower-case letters, digits and hyphens");
            Require(client.Name is { Length: > 0 and <= 150 }, client, "Name must have 1 to 150 characters");
            Require(client.Sso is null or { Authority.Length: > 0, ClientId.Length: > 0, ClientSecret.Length: > 0 },
                client, "Sso needs Authority, ClientId and ClientSecret");
        }
    }

    public IEnumerable<Client> All => _clients.Values;

    public Client? Find(string? slug) => slug is null ? null : _clients.GetValueOrDefault(slug);

    public Client? Find(HostString host)
    {
        if (_baseUrl is null)
        {
            return null;
        }

        if (host.Host.Equals(_baseUrl.Host, StringComparison.OrdinalIgnoreCase))
        {
            return _default is null ? null : _clients.GetValueOrDefault(_default);
        }

        var suffix = $".{_baseUrl.Host}";
        return host.Host.EndsWith(suffix, StringComparison.OrdinalIgnoreCase)
            ? _clients.GetValueOrDefault(host.Host[..^suffix.Length])
            : null;
    }

    /// <summary>The client's web address, without a slash at the end.</summary>
    public string Address(Client client)
    {
        var baseUrl = _baseUrl ?? throw new InvalidOperationException("Clients:BaseUrl is not configured.");
        return new UriBuilder(baseUrl) { Host = $"{client.Slug}.{baseUrl.Host}" }.Uri.GetLeftPart(UriPartial.Authority);
    }

    private static void Require(bool valid, Client client, string problem)
    {
        if (!valid)
        {
            throw new InvalidOperationException($"Client '{client.Slug}' is not configured correctly: {problem}.");
        }
    }

    [GeneratedRegex("^[a-z0-9]([a-z0-9-]{0,61}[a-z0-9])?$")]
    private static partial Regex SlugPattern();
}
