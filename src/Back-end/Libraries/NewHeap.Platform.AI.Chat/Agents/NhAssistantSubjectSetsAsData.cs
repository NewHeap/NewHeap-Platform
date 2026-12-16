using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using NewHeap.Platform.AI.Chat.Entities;

namespace NewHeap.Platform.AI.Chat;

/// <summary>
/// The bounds of subject sets an administrator composes over the resources of the application's API
/// bridge gateway (AO-9), and of the sources code declares for them with
/// <see cref="NhAssistantBuilder.AddGatewaySubjectSource"/>.
/// </summary>
public static class NhAssistantSubjectSetLimits
{
    /// <summary>
    /// The default of a source's maximum subjects per tick, as a schedule in code starts at most 100.
    /// </summary>
    public const int DefaultMaxSubjectsPerTick = 100;

    /// <summary>The largest maximum of subjects per tick a source may allow.</summary>
    public const int HardMaxSubjectsPerTick = 500;

    /// <summary>The most filters of one set.</summary>
    public const int MaxFilters = 10;

    /// <summary>The most fields one set orders by.</summary>
    public const int MaxOrderFields = 3;

    /// <summary>The longest value of one filter.</summary>
    public const int MaxFilterValueLength = 200;

    /// <summary>The longest field key or operator of a filter or an order.</summary>
    public const int MaxFieldLength = 64;

    /// <summary>The longest description of a set.</summary>
    public const int MaxDescriptionLength = 300;

    /// <summary>The most subjects a preview lists; it counts them all.</summary>
    public const int MaxPreviewSubjects = 20;

    /// <summary>The longest stored JSON of a set's filters.</summary>
    public const int MaxFiltersJsonLength = 4_000;

    /// <summary>The longest stored JSON of a set's order.</summary>
    public const int MaxOrderJsonLength = 1_000;
}

/// <summary>
/// A gateway resource that code declares as a list of subjects of one type (AO-9): administrators compose
/// subject sets over it, read with the delegated gateway reads of the agent whose schedule uses the set.
/// The source is named after its resource.
/// </summary>
/// <param name="Resource">The gateway resource, lowercase dash-case, such as <c>project</c>.</param>
/// <param name="SubjectType">The registered subject type of the objects the resource lists.</param>
/// <param name="IdField">The result field that holds a subject's id, such as <c>id</c>.</param>
/// <param name="MaxSubjectsPerTick">The most subjects a set over the source may start per tick.</param>
internal sealed record NhAssistantGatewaySubjectSource(
    string Resource,
    string SubjectType,
    string IdField,
    int MaxSubjectsPerTick)
{
    public string Name => Resource;
}

/// <summary>
/// One filter of a subject set as data: a filter field the gateway offers for the source's resource, one
/// of its operators and the value.
/// </summary>
public sealed record NhAssistantSubjectSetFilter(string Key, string Operator, string? Value);

/// <summary>
/// One order of a subject set as data: an order field the gateway offers and <c>asc</c> or <c>desc</c>.
/// </summary>
public sealed record NhAssistantSubjectSetOrder(string Key, string Direction);

/// <summary>
/// The live version of a subject set an administrator composed (AO-9), as the run configuration holds it.
/// </summary>
internal sealed record NhAssistantDataSubjectSet(
    string Name,
    int Version,
    string Description,
    NhAssistantGatewaySubjectSource Source,
    IReadOnlyList<NhAssistantSubjectSetFilter> Filters,
    IReadOnlyList<NhAssistantSubjectSetOrder> OrderBy,
    int MaxSubjectsPerTick);

/// <summary>
/// The directions of a subject set's order.
/// </summary>
public static class NhAssistantSubjectSetDirections
{
    public const string Ascending = "asc";

    public const string Descending = "desc";
}

/// <summary>
/// Reads and writes the stored filters and order of a subject set as data and checks their form; the
/// fields themselves are checked against the gateway's resource.
/// </summary>
internal static partial class NhAssistantSubjectSetQuery
{
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.Never
    };

    /// <summary>
    /// Whether <paramref name="filters"/> and <paramref name="orderBy"/> have the form a set stores: within
    /// their counts, keys and operators of field form, values within their length, directions known and no
    /// field ordered twice.
    /// </summary>
    public static bool IsWellFormed(IReadOnlyList<NhAssistantSubjectSetFilter> filters, IReadOnlyList<NhAssistantSubjectSetOrder> orderBy)
    {
        return filters.Count <= NhAssistantSubjectSetLimits.MaxFilters
               && orderBy.Count <= NhAssistantSubjectSetLimits.MaxOrderFields
               && filters.All(filter => IsField(filter.Key)
                                        && IsOperator(filter.Operator)
                                        && (filter.Value?.Length ?? 0) <= NhAssistantSubjectSetLimits.MaxFilterValueLength)
               && orderBy.All(order => IsField(order.Key)
                                       && order.Direction is NhAssistantSubjectSetDirections.Ascending or NhAssistantSubjectSetDirections.Descending)
               && orderBy.Select(order => order.Key).Distinct(StringComparer.OrdinalIgnoreCase).Count() == orderBy.Count;
    }

    /// <summary>
    /// The stored filters, empty for none, or <see langword="null"/> when the stored value is not a valid list.
    /// </summary>
    public static IReadOnlyList<NhAssistantSubjectSetFilter>? ReadFilters(string? json)
    {
        if (json is null)
        {
            return [];
        }

        var filters = Read<NhAssistantSubjectSetFilter>(json, NhAssistantSubjectSetLimits.MaxFiltersJsonLength);
        return filters is not null && IsWellFormed(filters, []) ? filters : null;
    }

    /// <summary>
    /// The stored order, empty for none, or <see langword="null"/> when the stored value is not a valid list.
    /// </summary>
    public static IReadOnlyList<NhAssistantSubjectSetOrder>? ReadOrder(string? json)
    {
        if (json is null)
        {
            return [];
        }

        var order = Read<NhAssistantSubjectSetOrder>(json, NhAssistantSubjectSetLimits.MaxOrderJsonLength);
        return order is not null && IsWellFormed([], order) ? order : null;
    }

    /// <summary>The value a row stores for <paramref name="filters"/>: <see langword="null"/> for none.</summary>
    public static string? WriteFilters(IReadOnlyList<NhAssistantSubjectSetFilter> filters)
    {
        return filters.Count == 0 ? null : JsonSerializer.Serialize(filters, Options);
    }

    /// <summary>The value a row stores for <paramref name="orderBy"/>: <see langword="null"/> for none.</summary>
    public static string? WriteOrder(IReadOnlyList<NhAssistantSubjectSetOrder> orderBy)
    {
        return orderBy.Count == 0 ? null : JsonSerializer.Serialize(orderBy, Options);
    }

    /// <summary>
    /// An operator as the gateway's collection contract names it, such as <c>==</c>, <c>&gt;=</c> or
    /// <c>NOT IN</c>: printable text without surrounding whitespace.
    /// </summary>
    private static bool IsOperator(string? value)
    {
        return value is { Length: > 0 and <= NhAssistantSubjectSetLimits.MaxFieldLength }
               && value.Trim() == value
               && !value.Any(char.IsControl);
    }

    private static bool IsField(string? value)
    {
        return value is { Length: > 0 and <= NhAssistantSubjectSetLimits.MaxFieldLength } && FieldPattern().IsMatch(value);
    }

    private static IReadOnlyList<T>? Read<T>(string json, int maxLength)
    {
        if (json.Length > maxLength)
        {
            return null;
        }

        try
        {
            var items = JsonSerializer.Deserialize<T[]>(json, Options);
            return items is null || items.Any(item => item is null) ? null : items;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <summary>A field key or operator: letters, digits and the separators of a dotted path.</summary>
    [GeneratedRegex("^[A-Za-z][A-Za-z0-9_.-]*$", RegexOptions.CultureInvariant)]
    private static partial Regex FieldPattern();
}

/// <summary>
/// The sources and subject sets as data of the run configuration: the sources code declares, and the
/// conversion of a stored live version into the set in effect.
/// </summary>
internal static class NhAssistantDataSubjectSets
{
    /// <summary>
    /// The set in effect of a stored live version, or the problem that keeps it out of effect: a source
    /// code no longer declares (<see cref="NhAssistantRunConfigurationProblems.UnknownSubjectSource"/>), a
    /// name code uses for a set of its own (<see cref="NhAssistantRunConfigurationProblems.ConflictsWithCode"/>)
    /// or a stored value out of form (<see cref="NhAssistantRunConfigurationProblems.Invalid"/>). The
    /// fields are checked against the gateway when the set is saved and when it is read.
    /// </summary>
    public static (NhAssistantDataSubjectSet? Set, string? Problem) InEffect(
        AssistantSubjectSetDefinition row,
        NhAssistantRegistrationState registration)
    {
        if (registration.SubjectSets.ContainsKey(row.Name))
        {
            return (null, NhAssistantRunConfigurationProblems.ConflictsWithCode);
        }
        if (!registration.GatewaySubjectSources.TryGetValue(row.SourceName, out var source))
        {
            return (null, NhAssistantRunConfigurationProblems.UnknownSubjectSource);
        }

        var filters = NhAssistantSubjectSetQuery.ReadFilters(row.FiltersJson);
        var order = NhAssistantSubjectSetQuery.ReadOrder(row.OrderByJson);
        if (filters is null || order is null || row.MaxSubjectsPerTick < 1)
        {
            return (null, NhAssistantRunConfigurationProblems.Invalid);
        }

        // A source whose maximum code lowered caps the set's; the set keeps working.
        return (new NhAssistantDataSubjectSet(
            row.Name,
            row.Version,
            row.Description,
            source,
            filters,
            order,
            Math.Min(row.MaxSubjectsPerTick, source.MaxSubjectsPerTick)), null);
    }
}

/// <summary>
/// Checks the names a subject source declares: its gateway resource and id field.
/// </summary>
internal static partial class NhAssistantSubjectSourceNames
{
    public static bool IsValidResource(string? resource)
    {
        return resource is { Length: > 0 and <= NhAssistantBlockNames.MaxLength } && ResourcePattern().IsMatch(resource);
    }

    public static bool IsValidField(string? field)
    {
        return field is { Length: > 0 and <= NhAssistantSubjectSetLimits.MaxFieldLength } && FieldPattern().IsMatch(field);
    }

    [GeneratedRegex("^[a-z0-9]+(?:-[a-z0-9]+)*$", RegexOptions.CultureInvariant)]
    private static partial Regex ResourcePattern();

    [GeneratedRegex("^[A-Za-z][A-Za-z0-9_.-]*$", RegexOptions.CultureInvariant)]
    private static partial Regex FieldPattern();
}

/// <summary>
/// Reads a subject set as data (AO-9) for a tick of a data schedule, with the delegated gateway reads of the
/// agent the schedule starts. The ASP.NET integration implements it over the API bridge gateway.
/// </summary>
internal interface INhAssistantDataSubjectSetReader
{
    /// <summary>
    /// The subjects the set selects now for <paramref name="agentId"/>, in the set's order, each once, at
    /// most <paramref name="maxSubjects"/>; read with the agent's own delegated gateway reads, so only objects
    /// the agent may read are listed. Fails with a code when the agent cannot read the set, its source is
    /// not published, or the gateway refuses the query.
    /// </summary>
    Task<NewHeap.Platform.Common.Models.TaskResult<IReadOnlyList<NhAiSubjectRef>>> ReadAsync(
        NhAssistantDataSubjectSet set,
        string agentId,
        int maxSubjects,
        CancellationToken cancellationToken);
}

/// <summary>
/// The subjects of a tick of a data schedule over a subject set as data, for the paths that read a
/// schedule's subjects without its receipts.
/// </summary>
internal static class NhAssistantDataSubjectSetTicks
{
    public static Func<IServiceProvider, CancellationToken, IAsyncEnumerable<NhAiSubjectRef>> SubjectsOf(
        NhAssistantDataSubjectSet set,
        string agentId)
    {
        return (services, cancellationToken) => ReadAsync(services, set, agentId, cancellationToken);
    }

    private static async IAsyncEnumerable<NhAiSubjectRef> ReadAsync(
        IServiceProvider services,
        NhAssistantDataSubjectSet set,
        string agentId,
        [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancellationToken)
    {
        if (services.GetService(typeof(INhAssistantDataSubjectSetReader)) is not INhAssistantDataSubjectSetReader reader)
        {
            yield break;
        }

        var read = await reader.ReadAsync(set, agentId, set.MaxSubjectsPerTick, cancellationToken);
        if (!read.Success)
        {
            yield break;
        }

        foreach (var subject in read.Data!)
        {
            yield return subject;
        }
    }
}
