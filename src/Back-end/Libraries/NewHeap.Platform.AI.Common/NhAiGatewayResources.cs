using System.Text.Json;
using NewHeap.Platform.Common.Models;

namespace NewHeap.Platform.AI;

/// <summary>
/// The resources of the application's API bridge gateway for NewHeap's own code that helps a person build
/// agents, such as the agent builder: the gateway's own <c>search-resources</c> and
/// <c>describe-resource</c>, run with the rights of the person of the current request, so only the
/// resources and operations that person may use are found and described. The caller's own governed call
/// is the one that is authorized and audited. The gateway registers it (<c>EnableGateway</c>); without a
/// gateway there is none.
/// </summary>
internal interface INhAiGatewayResources
{
    /// <summary>
    /// The ids of the gateway's own tools: <c>search-resources</c>, <c>describe-resource</c>,
    /// <c>query</c> and <c>get</c>.
    /// </summary>
    IReadOnlyCollection<string> ToolIds { get; }

    /// <summary>
    /// The resources whose name, title, summary or field names contain the words of
    /// <paramref name="query"/>, at most <paramref name="limit"/> (1 to 20), with their operations, as
    /// <c>search-resources</c> returns them.
    /// </summary>
    Task<TaskResult<JsonElement>> SearchAsync(string query, int limit, CancellationToken cancellationToken);

    /// <summary>
    /// One resource as <c>describe-resource</c> returns it: its filter, search and order fields, extra
    /// parameters, the id parameter of <c>get</c>, result fields and how results are shaped. A resource
    /// that does not exist or that the person may not use fails as the gateway's own tool does.
    /// </summary>
    Task<TaskResult<JsonElement>> DescribeAsync(string resource, CancellationToken cancellationToken);

    /// <summary>
    /// The query shape the gateway publishes for <paramref name="resource"/> as code declared it, for
    /// every reader alike: its filter fields with their operators, order fields and result fields, after
    /// redaction. <see langword="null"/> for a resource the gateway does not publish or that has no
    /// <c>query</c> operation. It checks no rights: a subject source of the assistant is checked against it
    /// at startup and an administrator's subject set when it is saved (AO-9); reads still authorize.
    /// </summary>
    NhAiGatewayQueryShape? ShapeOf(string resource)
    {
        return null;
    }

    /// <summary>
    /// Runs the gateway's own <c>query</c> on <paramref name="query"/> in the current context: with the
    /// rights of the person of the current request, or, in an agent's scope that allows gateway reads,
    /// with that agent's delegated read credential. The call is the gateway tool's: the underlying bridge
    /// tool runs through the shared invoker, so gate, policies, budget and audit apply. Unknown and
    /// unauthorized resources fail alike with <c>api-bridge-not-found</c>.
    /// </summary>
    Task<TaskResult<NhAiGatewayQueryResult>> QueryAsync(NhAiGatewayQuery query, CancellationToken cancellationToken)
    {
        return Task.FromResult(TaskResult<NhAiGatewayQueryResult>.Failed(
            "api-bridge-not-found",
            "The application's API bridge gateway publishes no resources."));
    }
}

/// <summary>
/// The query shape of one gateway resource, as code declared it (<see cref="INhAiGatewayResources.ShapeOf"/>).
/// </summary>
/// <param name="Resource">The resource's invariant dash-case name.</param>
/// <param name="Title">Its invariant title.</param>
/// <param name="FilterFields">The fields a filter may name, with their operators.</param>
/// <param name="OrderFields">The fields a query may order by.</param>
/// <param name="ResultFields">The keys of the fields of its items, such as <c>id</c> or <c>projectId</c>.</param>
internal sealed record NhAiGatewayQueryShape(
    string Resource,
    string Title,
    IReadOnlyList<NhAiGatewayFilterField> FilterFields,
    IReadOnlyList<string> OrderFields,
    IReadOnlyList<string> ResultFields);

/// <summary>
/// A filter field of a gateway resource: its key, type as the runtime filters it, operators and, for an
/// enum, its values.
/// </summary>
internal sealed record NhAiGatewayFilterField(
    string Key,
    string Type,
    IReadOnlyList<string> Operators,
    IReadOnlyList<string>? EnumValues);

/// <summary>
/// One query of <see cref="INhAiGatewayResources.QueryAsync"/>, as the gateway's <c>query</c> tool takes it.
/// </summary>
/// <param name="Resource">The resource.</param>
/// <param name="Filters">The filters, each a field key, an operator and a value.</param>
/// <param name="OrderBy">The order, each a field key and <c>asc</c> or <c>desc</c>.</param>
/// <param name="Page">The page, from 1.</param>
/// <param name="ItemsPerPage">The items of one page, 1 to 100.</param>
/// <param name="Fields">The result fields to return; empty returns compacted items.</param>
/// <param name="CountOnly">Only the number of items that match.</param>
internal sealed record NhAiGatewayQuery(
    string Resource,
    IReadOnlyList<NhAiGatewayQueryFilter> Filters,
    IReadOnlyList<NhAiGatewayQueryOrder> OrderBy,
    int Page,
    int ItemsPerPage,
    IReadOnlyList<string> Fields,
    bool CountOnly);

/// <summary>A filter of a <see cref="NhAiGatewayQuery"/>.</summary>
internal sealed record NhAiGatewayQueryFilter(string Key, string Operator, string? Value);

/// <summary>An order of a <see cref="NhAiGatewayQuery"/>: <c>asc</c> or <c>desc</c>.</summary>
internal sealed record NhAiGatewayQueryOrder(string Key, string Direction);

/// <summary>
/// The answer of <see cref="INhAiGatewayResources.QueryAsync"/>: the items of the page as the gateway shaped
/// them, and the number of items that match when the API reports it.
/// </summary>
internal sealed record NhAiGatewayQueryResult(IReadOnlyList<JsonElement> Items, int? TotalCount);
