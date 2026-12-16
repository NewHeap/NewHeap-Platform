using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using NewHeap.Platform.AI.Chat.AspNet.Mcp;

namespace NewHeap.Platform.AI.Chat.AspNet.Http;

/// <summary>
/// The governed HTTP tool on named connections (AO-8): an opt-in of the assistant that gives agents
/// <c>http.get</c> and <c>http.send</c> over connections administrators set up, without the MCP protocol. Without
/// <see cref="AddHttpConnections"/> nothing changes: no tool, no endpoint and no use of the connections' rows.
/// </summary>
public static class NhAssistantHttpConnections
{
    /// <summary>The id of the read tool.</summary>
    public const string GetToolId = "http.get";

    /// <summary>The id of the tool that sends a change, an external side effect with approval.</summary>
    public const string SendToolId = "http.send";

    /// <summary>The function name of <see cref="GetToolId"/> for a model and in a rule script (<c>tools.http_get_v1</c>).</summary>
    public const string GetExportName = "http_get_v1";

    /// <summary>The function name of <see cref="SendToolId"/> for a model and in a rule script (<c>tools.http_send_v1</c>).</summary>
    public const string SendExportName = "http_send_v1";

    /// <summary>The version of both tools' contract.</summary>
    public const int ContractVersion = 1;

    /// <summary>The id of the tools' catalog.</summary>
    public const string CatalogId = "assistant-http-connections";

    /// <summary>The longest relative path a tool takes.</summary>
    public const int MaxPathLength = 2_048;

    /// <summary>The most query parameters one request has.</summary>
    public const int MaxQueryParameters = 32;

    /// <summary>The longest name of a query parameter.</summary>
    public const int MaxQueryNameLength = 128;

    /// <summary>The longest value of a query parameter.</summary>
    public const int MaxQueryValueLength = 1_024;

    /// <summary>
    /// The authentication modes administrators may choose by default: the credentials of the organization that
    /// MCP servers use too, <c>none</c>, <c>bearer</c>, <c>api-key</c> and <c>basic</c>.
    /// </summary>
    public static IReadOnlyList<string> DefaultAuthModes { get; } =
    [
        NhAssistantMcpAuthModes.None,
        NhAssistantMcpAuthModes.Bearer,
        NhAssistantMcpAuthModes.ApiKeyHeader,
        NhAssistantMcpAuthModes.Basic
    ];

    /// <summary>
    /// Registers the HTTP connections: the tools <c>http.get</c> (a read) and, unless
    /// <see cref="NhAssistantHttpConnectionsBuilder.ReadOnly"/>, <c>http.send</c> (an external side effect that a
    /// person approves and decides on its own), the administration's <c>admin/http-connections</c> endpoints behind
    /// the admin policy and <see cref="INhAssistantHttpConnections"/>. Agents use the tools only through their tool
    /// selectors (<c>http.*</c>) and, for work on their own, a grant (<c>Grant("http.get")</c>); a rule script needs
    /// <c>http.send</c> in <c>AllowWrites</c>, and its write becomes a proposal. The hosts come from
    /// <c>NewHeap:AI:Assistant:HttpConnections:AllowedHosts</c>, which allows none until it names them. Call it once.
    /// </summary>
    /// <exception cref="InvalidOperationException">The HTTP connections are already registered.</exception>
    public static NhAssistantBuilder AddHttpConnections(
        this NhAssistantBuilder builder,
        Action<NhAssistantHttpConnectionsBuilder>? configure = null)
    {
        ArgumentNullException.ThrowIfNull(builder);
        if (builder.Services.Any(descriptor => descriptor.ServiceType == typeof(NhAssistantHttpConnectionRegistration)))
        {
            throw new InvalidOperationException("The HTTP connections are already registered; call AddHttpConnections once.");
        }

        var setup = new NhAssistantHttpConnectionsBuilder();
        configure?.Invoke(setup);
        builder.Services.AddSingleton(setup.Build());
        builder.Services.TryAddScoped<NhAssistantHttpConnectionClient>();
        builder.Services.TryAddScoped<NhAssistantHttpToolHandler>();
        builder.Services.TryAddScoped<NhAssistantHttpConnectionService>();
        builder.Services.TryAddScoped<INhAssistantHttpConnections>(provider => provider.GetRequiredService<NhAssistantHttpConnectionService>());
        builder.Services.TryAddEnumerable(ServiceDescriptor.Singleton<INhAiToolCatalog, NhAssistantHttpToolCatalog>());
        builder.Services.TryAddEnumerable(ServiceDescriptor.Singleton<IHostedService, NhAssistantHttpConnectionStartupCheck>());
        return builder;
    }
}

/// <summary>
/// What the code allows for HTTP connections, the ceiling that configuration and administrators choose within.
/// </summary>
public sealed class NhAssistantHttpConnectionsBuilder
{
    private readonly List<string> _authModes = [.. NhAssistantHttpConnections.DefaultAuthModes];
    private string? _policy;
    private string? _approvalPolicy;
    private bool _readOnly;
    private NhAiDataClassification _classification = NhAiDataClassification.Internal;

    internal NhAssistantHttpConnectionsBuilder()
    {
    }

    /// <summary>
    /// The authentication modes administrators may choose, instead of <see cref="NhAssistantHttpConnections.DefaultAuthModes"/>:
    /// <c>none</c>, <c>bearer</c>, <c>api-key</c>, <c>basic</c> and modes the application registered with
    /// <c>AddMcpCredentialProvider</c> for the organization's credential. A person's credential
    /// (<c>forward-user-token</c>) and OAuth are not offered for HTTP connections.
    /// </summary>
    /// <exception cref="ArgumentException">No mode, a blank mode or a mode that HTTP connections do not offer.</exception>
    public NhAssistantHttpConnectionsBuilder AllowAuthModes(params string[] modes)
    {
        ArgumentNullException.ThrowIfNull(modes);
        if (modes.Length == 0 || modes.Any(string.IsNullOrWhiteSpace))
        {
            throw new ArgumentException("Name at least one authentication mode, none of them blank.", nameof(modes));
        }
        var refused = modes.FirstOrDefault(mode => mode is NhAssistantMcpAuthModes.ForwardUserToken or NhAssistantMcpAuthModes.OAuth or NhAssistantMcpAuthModes.OAuthClientCredentials);
        if (refused is not null)
        {
            throw new ArgumentException(
                $"HTTP connections carry the organization's credential; '{refused}' is not offered for them. Register a credential provider with AddMcpCredentialProvider for another kind of credential.",
                nameof(modes));
        }

        _authModes.Clear();
        _authModes.AddRange(modes.Distinct(StringComparer.Ordinal));
        return this;
    }

    /// <summary>
    /// The authorization policy a person must pass to use the tools, and that an agent's grant stands in for;
    /// the assistant's access policy by default. The application registers it.
    /// </summary>
    public NhAssistantHttpConnectionsBuilder RequirePolicy(string policy)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(policy);
        _policy = policy;
        return this;
    }

    /// <summary>
    /// The policy a person must pass to approve a request of <c>http.send</c>, instead of the tools' policy.
    /// </summary>
    public NhAssistantHttpConnectionsBuilder UseApprovalPolicy(string policy)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(policy);
        _approvalPolicy = policy;
        return this;
    }

    /// <summary>Registers <c>http.get</c> only: no agent can send anything through a connection.</summary>
    public NhAssistantHttpConnectionsBuilder ReadOnly()
    {
        _readOnly = true;
        return this;
    }

    /// <summary>
    /// The classification of what the tools return, which the model profiles of the agents that use them must
    /// permit; <see cref="NhAiDataClassification.Internal"/> by default.
    /// </summary>
    public NhAssistantHttpConnectionsBuilder WithDataClassification(NhAiDataClassification classification)
    {
        if (!Enum.IsDefined(classification))
        {
            throw new ArgumentOutOfRangeException(nameof(classification), classification, "Unknown data classification.");
        }
        _classification = classification;
        return this;
    }

    internal NhAssistantHttpConnectionRegistration Build()
    {
        return new NhAssistantHttpConnectionRegistration(_authModes.ToArray(), _policy, _approvalPolicy, !_readOnly, _classification);
    }
}

/// <summary>
/// The code's ceiling of the HTTP connections, registered once by <see cref="NhAssistantHttpConnections.AddHttpConnections"/>.
/// </summary>
internal sealed record NhAssistantHttpConnectionRegistration(
    IReadOnlyList<string> AuthModes,
    string? Policy,
    string? ApprovalPolicy,
    bool SendEnabled,
    NhAiDataClassification DataClassification)
{
    public bool AllowsAuthMode(string? mode)
    {
        return mode is not null && AuthModes.Contains(mode, StringComparer.Ordinal);
    }
}

/// <summary>
/// Fails host start when the HTTP connections are set up wrongly: bounds out of range, a policy that is not
/// registered, an allowed mode that is neither built in nor an application's credential of the organization, or
/// a tool catalog that does not run every call through the shared invoker.
/// </summary>
internal sealed class NhAssistantHttpConnectionStartupCheck(
    IServiceScopeFactory scopes,
    NhAssistantHttpConnectionRegistration registration,
    NhAssistantMcpAuthModeCatalog modes,
    IAuthorizationPolicyProvider policies,
    IOptions<NhAssistantOptions> options) : IHostedService
{
    public async Task StartAsync(CancellationToken cancellationToken)
    {
        options.Value.HttpConnections.Validate();
        foreach (var mode in registration.AuthModes)
        {
            var builtIn = NhAssistantHttpConnections.DefaultAuthModes.Contains(mode, StringComparer.Ordinal);
            var organization = modes.Find(mode) is { Ownership: NhAssistantMcpCredentialOwnership.Organization };
            if (!builtIn && !organization)
            {
                throw new InvalidOperationException(
                    $"HTTP connections allow the authentication mode '{mode}', which is neither none, bearer, api-key or basic nor a mode registered with AddMcpCredentialProvider for the organization's credential.");
            }
        }

        foreach (var policy in new[] { registration.Policy, registration.ApprovalPolicy }.OfType<string>())
        {
            if (await policies.GetPolicyAsync(policy) is null)
            {
                throw new InvalidOperationException($"The HTTP connections' policy '{policy}' is not registered.");
            }
        }

        await using var scope = scopes.CreateAsyncScope();
        var catalog = scope.ServiceProvider.GetServices<INhAiToolCatalog>().OfType<NhAssistantHttpToolCatalog>().Single();
        NhAiToolCatalogAttestation.Validate(catalog, scope.ServiceProvider);
    }

    public Task StopAsync(CancellationToken cancellationToken)
    {
        return Task.CompletedTask;
    }
}
