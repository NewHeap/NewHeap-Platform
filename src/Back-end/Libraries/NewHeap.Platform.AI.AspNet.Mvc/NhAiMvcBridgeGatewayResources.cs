using System.Text.Json;
using System.Text.Json.Nodes;
using NewHeap.Platform.Common.Models;

namespace NewHeap.Platform.AI.AspNet.Mvc;

/// <summary>
/// The gateway's resources for NewHeap's own code that helps a person build agents: the gateway's own
/// <c>search-resources</c> and <c>describe-resource</c>, with the rights of the person of the current
/// request. The caller's governed call is the one that is authorized and audited, so these never run
/// through the invoker a second time. Its <c>query</c> runs as the gateway tool does: the underlying
/// bridge tool runs through the shared invoker in the current context, which is a person's request or
/// an agent's scope with delegated reads. Registered by <c>EnableGateway</c>.
/// </summary>
internal sealed class NhAiMvcBridgeGatewayResources(
    NhAiMvcBridgeToolCatalog catalog,
    IServiceProvider services) : INhAiGatewayResources
{
    private const string DisabledMessage = "The application's API bridge gateway publishes no resources.";

    public IReadOnlyCollection<string> ToolIds =>
        (IReadOnlyCollection<string>?)catalog.Gateway?.ToolKinds.Keys.ToArray() ?? [];

    public async Task<TaskResult<JsonElement>> SearchAsync(string query, int limit, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        var input = JsonSerializer.SerializeToElement(new Dictionary<string, object> { ["query"] = query, ["limit"] = limit });
        return await RunAsync(input, NhAiMvcBridgeGatewayFunctions.SearchAsync, cancellationToken);
    }

    public async Task<TaskResult<JsonElement>> DescribeAsync(string resource, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(resource);
        var input = JsonSerializer.SerializeToElement(new Dictionary<string, object> { ["resource"] = resource });
        return await RunAsync(input, NhAiMvcBridgeGatewayFunctions.DescribeAsync, cancellationToken);
    }

    public NhAiGatewayQueryShape? ShapeOf(string resource)
    {
        ArgumentNullException.ThrowIfNull(resource);
        if (catalog.Gateway is not { } gateway
            || !gateway.Resources.TryGetValue(resource, out var published)
            || published.Find(NhAiMvcBridgeGatewayKinds.Query) is null)
        {
            return null;
        }

        // The published description after any describer and the redaction, without the rights of a reader.
        var description = NhAiMvcBridgeGatewayFunctions.Describe(published, services, gateway);
        var query = description.Query!;
        return new NhAiGatewayQueryShape(
            published.Resource,
            description.Title,
            query.FilterFields
                .Select(field => new NhAiGatewayFilterField(field.Key, field.Type, field.Operators, field.EnumValues))
                .ToArray(),
            query.OrderFields,
            description.ResultFields.Select(field => field.Key).ToArray());
    }

    public async Task<TaskResult<NhAiGatewayQueryResult>> QueryAsync(NhAiGatewayQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        if (catalog.Gateway is not { } gateway || gateway.ToolIdOf(NhAiMvcBridgeGatewayKinds.Query) is not { } toolId)
        {
            return TaskResult<NhAiGatewayQueryResult>.Failed(NhAiBridgeFailureCodes.ResourceNotFound, DisabledMessage);
        }

        var descriptor = gateway.Descriptors.Single(item => string.Equals(item.Id, toolId, StringComparison.Ordinal));
        var answered = await NhAiMvcBridgeGatewayFunctions.QueryAsync(descriptor, gateway, services, InputOf(query), cancellationToken);
        if (!answered.Success)
        {
            return TaskResult<NhAiGatewayQueryResult>.Failed(answered);
        }

        return TaskResult<NhAiGatewayQueryResult>.Succeeded(ResultOf(answered.Data?.Body));
    }

    /// <summary>The input of the gateway's <c>query</c> tool for <paramref name="query"/>.</summary>
    private static JsonElement InputOf(NhAiGatewayQuery query)
    {
        var input = new JsonObject
        {
            ["resource"] = query.Resource,
            ["countOnly"] = query.CountOnly
        };
        if (!query.CountOnly)
        {
            input["page"] = query.Page;
            input["itemsPerPage"] = query.ItemsPerPage;
            if (query.Fields.Count > 0)
            {
                input["fields"] = new JsonArray(query.Fields.Select(field => (JsonNode?)JsonValue.Create(field)).ToArray());
            }
            if (query.OrderBy.Count > 0)
            {
                input["orderBy"] = new JsonArray(query.OrderBy
                    .Select(order => (JsonNode?)new JsonObject { ["key"] = order.Key, ["direction"] = order.Direction })
                    .ToArray());
            }
        }
        if (query.Filters.Count > 0)
        {
            input["filter"] = new JsonArray(query.Filters
                .Select(filter => (JsonNode?)new JsonObject
                {
                    ["key"] = filter.Key,
                    ["operator"] = filter.Operator,
                    ["value"] = filter.Value
                })
                .ToArray());
        }
        return JsonSerializer.SerializeToElement(input);
    }

    /// <summary>
    /// The items and the count of a shaped gateway result: a collection envelope with <c>items</c> and
    /// <c>totalCount</c>, a count of <c>countOnly</c>, or a plain array.
    /// </summary>
    private static NhAiGatewayQueryResult ResultOf(JsonElement? body)
    {
        if (body is not { } element)
        {
            return new NhAiGatewayQueryResult([], null);
        }
        if (element.ValueKind == JsonValueKind.Array)
        {
            return new NhAiGatewayQueryResult(element.EnumerateArray().Select(item => item.Clone()).ToArray(), null);
        }
        if (element.ValueKind != JsonValueKind.Object)
        {
            return new NhAiGatewayQueryResult([], null);
        }

        var items = element.TryGetProperty("items", out var list) && list.ValueKind == JsonValueKind.Array
            ? list.EnumerateArray().Select(item => item.Clone()).ToArray()
            : [];
        int? total = element.TryGetProperty("totalCount", out var count) && count.ValueKind == JsonValueKind.Number && count.TryGetInt32(out var number)
            ? number
            : null;
        return new NhAiGatewayQueryResult(items, total);
    }

    private async Task<TaskResult<JsonElement>> RunAsync(
        JsonElement input,
        Func<NhAiMvcBridgeGatewayModel, IServiceProvider, JsonElement, CancellationToken, Task<TaskResult<JsonElement?>>> handler,
        CancellationToken cancellationToken)
    {
        if (catalog.Gateway is not { } gateway)
        {
            return TaskResult<JsonElement>.Failed(NhAiBridgeFailureCodes.ResourceNotFound, DisabledMessage);
        }

        var result = await handler(gateway, services, input, cancellationToken);
        if (!result.Success)
        {
            return TaskResult<JsonElement>.Failed(result);
        }

        return result.Data is { } data
            ? TaskResult<JsonElement>.Succeeded(data)
            : TaskResult<JsonElement>.Failed(NhAiBridgeFailureCodes.ResourceNotFound, NhAiMvcBridgeGatewayFunctions.ResourceUnavailableMessage);
    }
}
