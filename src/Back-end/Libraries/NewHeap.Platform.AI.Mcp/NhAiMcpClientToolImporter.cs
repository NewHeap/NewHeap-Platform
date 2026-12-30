using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Microsoft.Extensions.AI;
using ModelContextProtocol;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;
using NewHeap.Platform.Common.Models;

namespace NewHeap.Platform.AI.Mcp;

public sealed record NhAiMcpImportedToolPolicy(
    string RemoteName,
    string Id,
    string Description,
    NhAiToolEffect Effect,
    NhAiToolExposure Exposure,
    IReadOnlyList<string> AuthorizationPolicies)
{
    public int Version { get; init; } = 1;
    public NhAiApprovalRequirement Approval { get; init; } = NhAiApprovalRequirement.Required;
    public NhAiIdempotencySupport Idempotency { get; init; } = NhAiIdempotencySupport.None;
    public string? VerifierId { get; init; }
    public TimeSpan Timeout { get; init; } = TimeSpan.FromSeconds(30);
    public int MaxConcurrency { get; init; } = 1;
    public int MaxInputBytes { get; init; } = 65_536;
    public int MaxResultBytes { get; init; } = 65_536;
    public NhAiDataClassification DataClassification { get; init; } = NhAiDataClassification.Internal;
    public NhAiRetentionCategory RetentionCategory { get; init; } = NhAiRetentionCategory.Operational;
    public IReadOnlyList<string> RequiredCapabilities { get; init; } = [];

    /// <summary>
    /// Opts this tool in to the invocation binder registered for its server and remote name with
    /// <see cref="NhAiMcpInvocationBinderServiceCollectionExtensions.AddNewHeapPlatformAIMcpInvocationBinder{TBinder}"/>.
    /// The import fails when no matching binder is registered.
    /// </summary>
    public string? InvocationBinderId { get; init; }

    /// <summary>
    /// Lets a code grant of an agent registration allow this tool for an agent that acts without a
    /// person (<see cref="NhAiToolDescriptor.AllowAgentGrant"/>). Set it only when the server's
    /// credential belongs to the organization rather than to a person. Defaults to <see langword="false"/>;
    /// a tool that allows agent grants has a different contract hash than one that does not.
    /// </summary>
    public bool AllowAgentGrant { get; init; }

    /// <summary>
    /// Only for the assistant's export of a mutating imported tool to a person's own MCP client, where
    /// the host declares that the client's confirmation is the approval: the tool declares
    /// consumer-authoritative approval and idempotency, needs an invocation binder that names the person
    /// and the operation to the remote server, and never serves an agent. Part of the contract hash.
    /// </summary>
    internal bool ClientConfirmationIsApproval { get; init; }
}

public sealed record NhAiMcpImportOptions(
    string ServerId,
    string Namespace,
    IReadOnlyList<NhAiMcpImportedToolPolicy> Tools)
{
    public int MaxInputSchemaBytes { get; init; } = 65_536;
    public int MaxOutputSchemaBytes { get; init; } = 65_536;

    /// <summary>
    /// Invocation binders that the importing NewHeap host checked for a server and tool pair of this
    /// import itself, at run time, next to the registrations of
    /// <see cref="NhAiMcpInvocationBinderServiceCollectionExtensions.AddNewHeapPlatformAIMcpInvocationBinder{TBinder}"/>:
    /// the assistant's context binder for an administrator-connected server whose binding the application
    /// stores. A policy still opts in with <see cref="NhAiMcpImportedToolPolicy.InvocationBinderId"/>, and
    /// a pair this list does not name still needs a registration.
    /// </summary>
    internal IReadOnlyList<NhAiMcpInvocationBinderRegistration> HostInvocationBinders { get; init; } = [];

    /// <summary>
    /// What the importing host answers when the server refuses a call until a person finished a page of
    /// its own (<c>URL_ELICITATION_REQUIRED</c>): the host's handler of the server's requests for input,
    /// which shows the page to the person of the call and says whether they finished it. The call is
    /// then made again, within the same governed execution. Without one such a refusal fails the call.
    /// The handler runs within the call (<see cref="NhAiMcpCallContext.Current"/>), so it can stop the
    /// clock of the tool's own timeout and let the call's concurrency slot go while the person works on
    /// the page.
    /// </summary>
    internal Func<ElicitRequestParams?, CancellationToken, ValueTask<ElicitResult>>? UrlElicitationHandler { get; init; }

    /// <summary>
    /// How the importing NewHeap host calls a remote tool after every invoker check, such as the
    /// assistant's call as an MCP task where the server offers tasks; <see langword="null"/> calls
    /// <see cref="McpClientTool.CallAsync"/>.
    /// </summary>
    internal NhAiMcpRemoteCall? RemoteCall { get; init; }
}

/// <summary>
/// Calls one remote tool for a governed imported tool, within the invocation's cancellation, which
/// carries the tool's timeout and the turn's budget.
/// </summary>
internal delegate ValueTask<CallToolResult> NhAiMcpRemoteCall(
    McpClientTool remote,
    IReadOnlyDictionary<string, object?> arguments,
    RequestOptions? options,
    CancellationToken cancellationToken);

/// <summary>
/// Stable result codes of imported MCP tools.
/// </summary>
public static class NhAiMcpImportedToolCodes
{
    /// <summary>
    /// The remote tool ran and reported an execution error (<c>isError</c>). The remote result is
    /// the failure's <c>data</c>, so the model can read what the server said.
    /// </summary>
    public const string RemoteError = "ai-mcp-remote-tool-error";

    /// <summary>
    /// The remote server refused the call until a person finished a page of its own
    /// (<c>URL_ELICITATION_REQUIRED</c>), and nobody did: the person declined or cancelled, nobody could be
    /// asked, or the server kept refusing. The remote tool did not run.
    /// </summary>
    public const string UrlElicitationRequired = "ai-mcp-url-elicitation-required";
}

public interface INhAiMcpClientToolImporter
{
    INhAiToolCatalog Import(
        IEnumerable<McpClientTool> remoteTools,
        NhAiMcpImportOptions options);
}

internal sealed partial class NhAiMcpClientToolImporter(
    NhAiMcpInvocationBinderRegistry binders) : INhAiMcpClientToolImporter
{
    public NhAiMcpClientToolImporter()
        : this(new NhAiMcpInvocationBinderRegistry())
    {
    }

    [GeneratedRegex("^[a-z0-9]+(?:-[a-z0-9]+)*$", RegexOptions.CultureInvariant)]
    private static partial Regex SegmentPattern();

    public INhAiToolCatalog Import(
        IEnumerable<McpClientTool> remoteTools,
        NhAiMcpImportOptions options)
    {
        ArgumentNullException.ThrowIfNull(remoteTools);
        ArgumentNullException.ThrowIfNull(options);
        ValidateSegment(options.ServerId, nameof(options.ServerId));
        ValidateSegment(options.Namespace, nameof(options.Namespace));
        if (options.MaxInputSchemaBytes is < 2 or > 1_048_576
            || options.MaxOutputSchemaBytes is < 2 or > 1_048_576)
        {
            throw new ArgumentOutOfRangeException(
                nameof(options),
                "MCP import schema limits must be between 2 bytes and 1 MiB.");
        }

        var toolsByRemoteName = remoteTools
            .GroupBy(tool => tool.ProtocolTool.Name, StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => group.ToArray(), StringComparer.Ordinal);
        var imported = new List<NhAiImportedMcpTool>(options.Tools.Count);
        var localIds = new HashSet<string>(StringComparer.Ordinal);
        var remoteNames = new HashSet<string>(StringComparer.Ordinal);
        foreach (var policy in options.Tools)
        {
            ValidatePolicy(policy);
            if (!localIds.Add(policy.Id))
            {
                throw new InvalidOperationException(
                    $"MCP import policy contains duplicate local tool id '{policy.Id}'.");
            }
            if (!remoteNames.Add(policy.RemoteName))
            {
                throw new InvalidOperationException(
                    $"MCP import policy contains duplicate remote tool name '{policy.RemoteName}'.");
            }
            if (!toolsByRemoteName.TryGetValue(policy.RemoteName, out var matches)
                || matches.Length != 1)
            {
                throw new InvalidOperationException(
                    $"Allowlisted MCP tool '{policy.RemoteName}' was not discovered exactly once.");
            }

            var remote = matches[0];
            var inputSchema = ValidateSchema(
                remote.JsonSchema,
                options.MaxInputSchemaBytes,
                policy.RemoteName,
                "input");
            var outputSchema = remote.ReturnJsonSchema is { } returnSchema
                ? ValidateSchema(
                    returnSchema,
                    options.MaxOutputSchemaBytes,
                    policy.RemoteName,
                    "output")
                : "{}";
            var binder = policy.InvocationBinderId is { } binderId
                ? binders.Resolve(options.ServerId, policy.RemoteName, binderId, options.HostInvocationBinders)
                : null;
            imported.Add(new NhAiImportedMcpTool(
                options.ServerId,
                options.Namespace,
                policy,
                remote,
                inputSchema,
                outputSchema,
                binder,
                options.RemoteCall)
            {
                UrlElicitationHandler = options.UrlElicitationHandler
            });
        }

        return new NhAiImportedMcpCatalog(options.ServerId, options.Namespace, imported);
    }

    private static void ValidatePolicy(NhAiMcpImportedToolPolicy policy)
    {
        ArgumentNullException.ThrowIfNull(policy);
        ValidateSegment(policy.Id, nameof(policy.Id));
        if (string.IsNullOrWhiteSpace(policy.RemoteName)
            || policy.RemoteName.Length > 128
            || string.IsNullOrWhiteSpace(policy.Description)
            || policy.Description.Length > 512
            || policy.Version < 1
            || policy.Timeout <= TimeSpan.Zero
            || policy.Timeout > TimeSpan.FromMinutes(15)
            || policy.MaxConcurrency is < 1 or > 1_000
            || policy.MaxInputBytes is < 1 or > 16_777_216
            || policy.MaxResultBytes is < 1 or > 16_777_216
            || policy.Exposure == NhAiToolExposure.None
            || (policy.Exposure & NhAiToolExposure.Mcp) != 0)
        {
            throw new InvalidOperationException(
                $"MCP import policy for '{policy.RemoteName}' contains invalid local governance metadata.");
        }
        if (policy.ClientConfirmationIsApproval)
        {
            // The person's client confirms each call; the remote server reconciles replays with the
            // operation key the binder sends. Never for a read, a destructive tool or an agent.
            if (policy.Effect is not (NhAiToolEffect.Mutation or NhAiToolEffect.IdempotentMutation)
                || policy.Approval != NhAiApprovalRequirement.ConsumerAuthoritative
                || policy.Idempotency != NhAiIdempotencySupport.ConsumerAuthoritative
                || string.IsNullOrWhiteSpace(policy.InvocationBinderId)
                || policy.AllowAgentGrant
                || policy.Exposure != NhAiToolExposure.Agent)
            {
                throw new InvalidOperationException(
                    $"Imported MCP mutation '{policy.RemoteName}' that a client's confirmation approves needs consumer-authoritative approval and idempotency, an invocation binder and no agent grant.");
            }
        }
        else if (policy.Effect != NhAiToolEffect.ReadOnly
            && policy.Approval == NhAiApprovalRequirement.NotRequired)
        {
            throw new InvalidOperationException(
                $"Imported MCP mutation '{policy.RemoteName}' cannot opt out of approval.");
        }
        if (!policy.ClientConfirmationIsApproval
            && policy.Effect != NhAiToolEffect.ReadOnly
            && policy.Idempotency != NhAiIdempotencySupport.Required)
        {
            throw new InvalidOperationException(
                $"Imported MCP side effect '{policy.RemoteName}' must require idempotency.");
        }
        if (!policy.ClientConfirmationIsApproval
            && policy.Effect is NhAiToolEffect.Mutation
                or NhAiToolEffect.ExternalSideEffect
                or NhAiToolEffect.Destructive
            && policy.Approval != NhAiApprovalRequirement.Required)
        {
            throw new InvalidOperationException(
                $"Imported MCP side effect '{policy.RemoteName}' must require approval.");
        }
        if (policy.Effect == NhAiToolEffect.Destructive
            && string.IsNullOrWhiteSpace(policy.VerifierId))
        {
            throw new InvalidOperationException(
                $"Imported destructive MCP tool '{policy.RemoteName}' must declare a verifier.");
        }
        if (policy.AuthorizationPolicies.Count == 0
            || policy.AuthorizationPolicies.Any(string.IsNullOrWhiteSpace)
            || policy.RequiredCapabilities.Any(capability =>
                string.IsNullOrWhiteSpace(capability)
                || capability.Length > 64
                || !SegmentPattern().IsMatch(capability)))
        {
            throw new InvalidOperationException(
                $"Imported MCP tool '{policy.RemoteName}' requires explicit local authorization policies and valid capabilities.");
        }
    }

    private static string ValidateSchema(
        JsonElement schema,
        int maxBytes,
        string toolName,
        string direction)
    {
        if (schema.ValueKind != JsonValueKind.Object)
        {
            throw new InvalidOperationException(
                $"MCP tool '{toolName}' returned a non-object {direction} schema.");
        }
        var json = schema.GetRawText();
        if (Encoding.UTF8.GetByteCount(json) > maxBytes)
        {
            throw new InvalidOperationException(
                $"MCP tool '{toolName}' exceeded the configured {direction} schema limit.");
        }
        return json;
    }

    private static void ValidateSegment(string value, string parameterName)
    {
        if (string.IsNullOrWhiteSpace(value)
            || value.Length > 64
            || !SegmentPattern().IsMatch(value))
        {
            throw new ArgumentException(
                "The value must be a dash-case identifier of at most 64 characters.",
                parameterName);
        }
    }
}

internal sealed class NhAiImportedMcpCatalog : INhAiToolCatalog
{
    private readonly IReadOnlyList<NhAiImportedMcpTool> _tools;

    public NhAiImportedMcpCatalog(
        string serverId,
        string toolNamespace,
        IReadOnlyList<NhAiImportedMcpTool> tools)
    {
        _tools = tools;
        Descriptors = tools.Select(tool => tool.Descriptor).ToArray();
        var entries = Descriptors
            .Select(descriptor => new NhAiToolManifestEntry(
                descriptor.Id,
                descriptor.Version,
                descriptor.SchemaHash,
                descriptor.ContractHash))
            .ToArray();
        Manifest = new NhAiToolCatalogManifest(
            $"mcp-{toolNamespace}",
            1,
            NhAiCanonicalJson.ComputeHash(new
            {
                serverId,
                toolNamespace,
                Tools = entries
            }),
            entries);
    }

    public IReadOnlyList<NhAiToolDescriptor> Descriptors { get; }

    public NhAiToolCatalogGovernance Governance => NhAiToolCatalogGovernance.SharedInvoker;

    public NhAiToolCatalogManifest Manifest { get; }

    public IReadOnlyList<AIFunction> CreateFunctions(IServiceProvider services)
    {
        ArgumentNullException.ThrowIfNull(services);
        var invoker = services.GetService(typeof(INhAiToolInvoker)) as INhAiToolInvoker
            ?? throw new InvalidOperationException(
                "INhAiToolInvoker is not registered. Imported MCP execution remains disabled.");
        return _tools
            .Select(tool => (AIFunction)new NhAiGovernedMcpClientFunction(tool, invoker, ResolveBinder(tool, services)))
            .ToArray();
    }

    private static INhAiMcpInvocationBinder? ResolveBinder(NhAiImportedMcpTool tool, IServiceProvider services)
    {
        if (tool.Binder is null)
        {
            return null;
        }
        return services.GetService(tool.Binder.BinderType) as INhAiMcpInvocationBinder
            ?? throw new InvalidOperationException(
                $"Invocation binder '{tool.Binder.Binding.BinderId}' could not be resolved. Imported MCP execution remains disabled.");
    }
}

internal sealed record NhAiImportedMcpTool(
    string ServerId,
    string Namespace,
    NhAiMcpImportedToolPolicy Policy,
    McpClientTool Remote,
    string InputSchema,
    string OutputSchema,
    NhAiMcpInvocationBinderRegistration? Binder = null,
    NhAiMcpRemoteCall? RemoteCall = null)
{
    /// <summary>
    /// The host's handler of the server's requests for input, for a call the server refuses until a
    /// person finished a page of its own; see <see cref="NhAiMcpImportOptions.UrlElicitationHandler"/>.
    /// </summary>
    public Func<ElicitRequestParams?, CancellationToken, ValueTask<ElicitResult>>? UrlElicitationHandler { get; init; }

    public NhAiToolDescriptor Descriptor { get; } = CreateDescriptor(
        ServerId,
        Namespace,
        Policy,
        InputSchema,
        OutputSchema,
        Binder?.Binding);

    private static NhAiToolDescriptor CreateDescriptor(
        string serverId,
        string toolNamespace,
        NhAiMcpImportedToolPolicy policy,
        string inputSchema,
        string outputSchema,
        NhAiMcpInvocationBinding? binding)
    {
        var schemaHash = NhAiCanonicalJson.ComputeHash(new
        {
            Input = JsonSerializer.Deserialize<JsonElement>(inputSchema),
            Output = JsonSerializer.Deserialize<JsonElement>(outputSchema)
        });
        var id = $"mcp.{toolNamespace}.{policy.Id}";
        var contractHash = NhAiCanonicalJson.ComputeHash(new
        {
            id,
            policy.Version,
            serverId,
            policy.RemoteName,
            policy.Description,
            policy.Effect,
            policy.Exposure,
            policy.Approval,
            policy.Idempotency,
            policy.VerifierId,
            policy.Timeout,
            policy.MaxConcurrency,
            policy.MaxInputBytes,
            policy.MaxResultBytes,
            policy.DataClassification,
            policy.RetentionCategory,
            AuthorizationPolicies = policy.AuthorizationPolicies.Order(StringComparer.Ordinal),
            RequiredCapabilities = policy.RequiredCapabilities.Order(StringComparer.Ordinal),
            schemaHash
        });
        if (binding is not null)
        {
            // Approvals and audit bind to the binder; tools without one keep their existing contract.
            contractHash = NhAiCanonicalJson.ComputeHash(new
            {
                contractHash,
                InvocationBinder = new { binding.BinderId, binding.Version }
            });
        }
        if (policy.ClientConfirmationIsApproval)
        {
            // Who approves is part of the contract: a person's client, not a NewHeap proposal.
            contractHash = NhAiCanonicalJson.ComputeHash(new
            {
                contractHash,
                policy.ClientConfirmationIsApproval
            });
        }
        if (policy.AllowAgentGrant)
        {
            // Who may allow the tool is part of its contract; tools without agent grants keep theirs.
            contractHash = NhAiCanonicalJson.ComputeHash(new
            {
                contractHash,
                policy.AllowAgentGrant
            });
        }
        return new NhAiToolDescriptor(
            id,
            policy.Version,
            policy.Description,
            typeof(IReadOnlyDictionary<string, object?>),
            typeof(CallToolResult),
            policy.Effect,
            policy.Exposure,
            true,
            policy.AuthorizationPolicies.ToArray())
        {
            CatalogId = $"mcp-{toolNamespace}",
            CatalogVersion = 1,
            DeclaringAssembly = typeof(NhAiMcpClientToolImporter).Assembly.GetName().Name ?? string.Empty,
            InputSchemaJson = inputSchema,
            OutputSchemaJson = outputSchema,
            SchemaHash = schemaHash,
            ContractHash = contractHash,
            Approval = policy.Approval,
            Idempotency = policy.Idempotency,
            VerifierId = policy.VerifierId,
            Timeout = policy.Timeout,
            MaxConcurrency = policy.MaxConcurrency,
            MaxInputBytes = policy.MaxInputBytes,
            MaxResultBytes = policy.MaxResultBytes,
            DataClassification = policy.DataClassification,
            RetentionCategory = policy.RetentionCategory,
            RequiredCapabilities = policy.RequiredCapabilities.ToArray(),
            AllowAgentGrant = policy.AllowAgentGrant
        };
    }
}

/// <summary>
/// The governed function of one imported MCP tool. Arguments keep the remote schema; the result is
/// the shared <see cref="NhAiToolResult"/> shape with the remote <see cref="CallToolResult"/> as
/// <c>data</c>, so a remote error reaches the model as <see cref="NhAiMcpImportedToolCodes.RemoteError"/>
/// next to what the server returned.
/// </summary>
internal sealed class NhAiGovernedMcpClientFunction(
    NhAiImportedMcpTool imported,
    INhAiToolInvoker invoker,
    INhAiMcpInvocationBinder? binder = null) : AIFunction, INhAiGovernedAIFunction
{
    private readonly JsonElement _inputSchema = JsonDocument.Parse(imported.InputSchema).RootElement.Clone();
    private readonly JsonElement _returnSchema = CreateReturnSchema(imported.OutputSchema);

    public override string Name => FunctionNameOf(imported.Namespace, imported.Policy.Id);

    public NhAiToolDescriptor Descriptor => imported.Descriptor;

    public override string Description => imported.Policy.Description;

    public override JsonElement JsonSchema => _inputSchema;

    public override JsonElement? ReturnJsonSchema => _returnSchema;

    public override JsonSerializerOptions JsonSerializerOptions => imported.Remote.JsonSerializerOptions;

    protected override async ValueTask<object?> InvokeCoreAsync(
        AIFunctionArguments arguments,
        CancellationToken cancellationToken)
    {
        var remoteArguments = arguments.ToDictionary(
            item => item.Key,
            item => item.Value,
            StringComparer.Ordinal);
        var outcome = await invoker.InvokeAsync(
            imported.Descriptor,
            remoteArguments,
            async (context, invocationCancellationToken) =>
            {
                var meta = new JsonObject();
                if (binder is not null)
                {
                    // Runs after every invoker check, so only an authorized, approved call is bound.
                    var bound = await NhAiMcpInvocationBinderRunner.BindAsync(
                        binder,
                        new NhAiMcpInvocationBindingContext(
                            imported.ServerId,
                            imported.Namespace,
                            imported.Policy.RemoteName,
                            imported.Descriptor,
                            remoteArguments,
                            context),
                        invocationCancellationToken);
                    if (!bound.Success)
                    {
                        return TaskResult<CallToolResult>.Failed(bound);
                    }
                    meta = bound.Data ?? meta;
                }

                // How much this call may return, so a server can answer with what fits.
                meta[NhAiMcpRequestMetadata.MaxResultBytesKey] = imported.Descriptor.MaxResultBytes;
                var requestOptions = new RequestOptions { Meta = meta };
                CallToolResult? result;
                using (NhAiMcpCallContext.Enter(imported.ServerId, imported.Policy.RemoteName, imported.Descriptor, context))
                {
                    result = await CallRemoteAsync(remoteArguments, requestOptions, invocationCancellationToken);
                }
                if (result is null)
                {
                    return TaskResult<CallToolResult>.Failed(
                        NhAiMcpImportedToolCodes.UrlElicitationRequired,
                        "The imported MCP server needs a person to finish a page of its own first.");
                }
                return result.IsError is true
                    ? TaskResult<CallToolResult>
                        .Failed(NhAiMcpImportedToolCodes.RemoteError, "The imported MCP tool reported an execution error.")
                        .WithData(result)
                    : TaskResult<CallToolResult>.Succeeded(result);
            },
            cancellationToken);

        // The remote result is a protocol type; the SDK's options own its wire format.
        return NhAiToolResult.Create(outcome, McpJsonUtilities.DefaultOptions);
    }

    /// <summary>
    /// The most times a call is made again after the server refused it until a person finished a page
    /// of its own.
    /// </summary>
    internal const int MaxUrlElicitationRounds = 2;

    /// <summary>
    /// Calls the remote tool. When the server refuses the call until a person finished a page of its
    /// own (<c>URL_ELICITATION_REQUIRED</c>), the host's handler shows each page to the person of the
    /// call, and the call is made again once they finished every page, at most
    /// <see cref="MaxUrlElicitationRounds"/> times. Returns <see langword="null"/> when they did not, or
    /// nobody could be asked; the remote tool then did not run.
    /// </summary>
    private async Task<CallToolResult?> CallRemoteAsync(
        IReadOnlyDictionary<string, object?> remoteArguments,
        RequestOptions requestOptions,
        CancellationToken cancellationToken)
    {
        for (var round = 0; ; round++)
        {
            try
            {
                // A server that offers MCP tasks runs the tool as a task (RemoteCall); others take a plain call.
                if (imported.RemoteCall is { } remoteCall)
                {
                    return await remoteCall(imported.Remote, remoteArguments, requestOptions, cancellationToken);
                }

                return await imported.Remote.CallAsync(
                    remoteArguments,
                    progress: null,
                    options: requestOptions,
                    cancellationToken: cancellationToken);
            }
            catch (UrlElicitationRequiredException required)
            {
                if (imported.UrlElicitationHandler is not { } handler || round >= MaxUrlElicitationRounds)
                {
                    return null;
                }

                foreach (var elicitation in required.Elicitations)
                {
                    var answered = await handler(elicitation, cancellationToken);
                    if (!answered.IsAccepted)
                    {
                        return null;
                    }
                }
            }
        }
    }

    /// <summary>
    /// The function name the model sees for a tool of <paramref name="toolNamespace"/>:
    /// <c>mcp_&lt;namespace&gt;_&lt;tool id&gt;</c>, the namespace with its dashes and the dashes of the tool
    /// id as underscores. Namespaces and tool ids are dash-case and never contain an underscore, so the
    /// first underscore after the prefix ends the namespace: tools of two namespaces, or two tools of
    /// one, never share a name, such as <c>mcp_acme_billing_refund</c> and
    /// <c>mcp_acme-billing_refund</c>.
    /// </summary>
    internal static string FunctionNameOf(string toolNamespace, string toolId)
    {
        return "mcp_" + toolNamespace + "_" + toolId.Replace('-', '_');
    }

    /// <summary>
    /// The shared result schema with the remote <see cref="CallToolResult"/> as <c>data</c>, whose
    /// structured content follows the remote output schema.
    /// </summary>
    private static JsonElement CreateReturnSchema(string remoteOutputSchema)
    {
        var data = new JsonObject
        {
            ["type"] = "object",
            ["properties"] = new JsonObject
            {
                ["content"] = new JsonObject
                {
                    ["type"] = "array",
                    ["description"] = "The content blocks the remote tool returned."
                },
                ["structuredContent"] = JsonNode.Parse(remoteOutputSchema),
                ["isError"] = new JsonObject
                {
                    ["type"] = "boolean"
                }
            },
            ["required"] = new JsonArray("content")
        };
        return NhAiToolResult.CreateJsonSchema(data.ToJsonString());
    }
}
