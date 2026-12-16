using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using NewHeap.Platform.AI.Chat.Entities;
using NewHeap.Platform.AI.Chat.Governance;
using NewHeap.Platform.AI.Chat.Persistence;
using NewHeap.Platform.AI.Chat.Runs;
using NewHeap.Platform.Common.Models;

namespace NewHeap.Platform.AI.Chat.AspNet.AgentRuns;

/// <summary>
/// Subject sets composed in the administration (AO-9): over a gateway resource that code declares with
/// <see cref="NhAssistantBuilder.AddGatewaySubjectSource"/>, an administrator chooses the filters and order the
/// gateway offers for it and a maximum of subjects per tick. A set has append-only versions and a name that a
/// data schedule uses exactly as it uses a set registered with <c>AddSubjectSet</c>. A tick reads the set with
/// the delegated gateway reads of the agent the schedule starts, so an agent never starts on an object it may
/// not read; an agent that cannot read through the gateway cannot use a set. The administration endpoints
/// under <c>admin/subject-sets</c> and the agent builder use it.
/// </summary>
public interface INhAssistantSubjectSets
{
    /// <summary>
    /// The sources code declares, with what the gateway offers for each, and the subject sets as data with
    /// their live version, whether they are in effect and which data triggers name them.
    /// </summary>
    Task<NhAssistantSubjectSetsDto> GetAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Every version of a subject set as data, newest first; empty for an unknown name.
    /// </summary>
    Task<IReadOnlyList<NhAssistantSubjectSetVersionDto>> GetVersionsAsync(string name, CancellationToken cancellationToken = default);

    /// <summary>
    /// Adds a subject set as data or stores its next version, which takes effect at once for the data
    /// schedules that name it. A name of a set in code fails with <c>assistant-subject-set-in-code</c>, a
    /// source code does not declare or the gateway does not publish with
    /// <c>assistant-subject-source-not-found</c>, a filter or order the gateway does not offer for the
    /// resource with <c>assistant-subject-set-field-invalid</c>, a stale <c>expectedVersion</c> with
    /// <c>assistant-version-conflict</c> and other invalid input with field errors.
    /// </summary>
    Task<TaskResult<NhAssistantSubjectSetDto>> SaveAsync(
        string name,
        NhAssistantSubjectSetRequest request,
        string actorId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Takes a subject set as data out of effect; its versions stay as history. Fails with
    /// <c>assistant-subject-set-in-use</c> while a data trigger names it and with
    /// <c>assistant-subject-set-not-found</c> without a live version.
    /// </summary>
    Task<TaskResult> RemoveAsync(
        string name,
        int? expectedVersion,
        string actorId,
        string? reason = null,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// The objects a set selects now, read through the gateway with the rights of the person of the current
    /// request, never an agent's: how many match its filters, and the first of them in its order, at most
    /// <see cref="NhAssistantSubjectSetLimits.MaxPreviewSubjects"/> and at most its maximum per tick. The
    /// definition is checked as a save checks it.
    /// </summary>
    Task<TaskResult<NhAssistantSubjectSetPreviewDto>> PreviewAsync(
        NhAssistantSubjectSetRequest request,
        CancellationToken cancellationToken = default);
}

/// <param name="Sources">The sources code declares with <c>AddGatewaySubjectSource</c>, ordered by name.</param>
/// <param name="Sets">The subject sets as data with a live version, ordered by name.</param>
public sealed record NhAssistantSubjectSetsDto(
    IReadOnlyList<NhAssistantSubjectSourceDto> Sources,
    IReadOnlyList<NhAssistantSubjectSetDto> Sets)
{
    /// <summary>The most subjects a preview lists.</summary>
    public int MaxPreviewSubjects { get; init; } = NhAssistantSubjectSetLimits.MaxPreviewSubjects;
}

/// <summary>
/// A gateway resource code declares as a source of subject sets, with what the gateway offers for it.
/// </summary>
/// <param name="Name">The source's name: its resource.</param>
/// <param name="SubjectType">The subject type of the objects it lists.</param>
/// <param name="IdField">The result field that holds an object's id.</param>
/// <param name="MaxSubjectsPerTick">The most subjects a set over it may start per tick.</param>
/// <param name="Available">Whether the gateway publishes the resource with a <c>query</c> operation now;
/// sets over a source that is not available read nothing.</param>
/// <param name="Title">The resource's invariant title; <see langword="null"/> when it is not available.</param>
/// <param name="FilterFields">The filter fields the gateway offers, with their operators.</param>
/// <param name="OrderFields">The fields a set may order by.</param>
public sealed record NhAssistantSubjectSourceDto(
    string Name,
    string SubjectType,
    string IdField,
    int MaxSubjectsPerTick,
    bool Available,
    string? Title,
    IReadOnlyList<NhAssistantSubjectSourceFieldDto> FilterFields,
    IReadOnlyList<string> OrderFields);

/// <summary>A filter field of a source: its key, type, operators and, for an enum, its values.</summary>
public sealed record NhAssistantSubjectSourceFieldDto(
    string Key,
    string Type,
    IReadOnlyList<string> Operators,
    IReadOnlyList<string>? EnumValues);

/// <summary>
/// The live version of a subject set as data.
/// </summary>
/// <param name="Source">The source's name.</param>
/// <param name="SubjectType">The subject type of its source; <see langword="null"/> when code no longer
/// declares the source.</param>
/// <param name="InEffect">Whether data schedules may read it now.</param>
/// <param name="Problem">Why it is out of effect, such as <c>unknown-subject-source</c>.</param>
public sealed record NhAssistantSubjectSetDto(
    string Name,
    int Version,
    string Description,
    string Source,
    string? SubjectType,
    IReadOnlyList<NhAssistantSubjectSetFilter> Filters,
    IReadOnlyList<NhAssistantSubjectSetOrder> OrderBy,
    int MaxSubjectsPerTick,
    DateTimeOffset ChangedAt,
    string ChangedBy,
    string? Reason,
    bool InEffect,
    string? Problem)
{
    /// <summary>The data triggers in effect, live or candidate, that name the set.</summary>
    public IReadOnlyList<NhAssistantSubjectSetUseDto> UsedBy { get; init; } = [];
}

/// <summary>A data trigger that names a subject set.</summary>
public sealed record NhAssistantSubjectSetUseDto(string AgentId, string TriggerId);

/// <summary>
/// One version of a subject set as data, for its history.
/// </summary>
/// <param name="Status"><c>live</c> or <c>superseded</c>.</param>
public sealed record NhAssistantSubjectSetVersionDto(
    int Version,
    string Status,
    string Description,
    string Source,
    IReadOnlyList<NhAssistantSubjectSetFilter> Filters,
    IReadOnlyList<NhAssistantSubjectSetOrder> OrderBy,
    int MaxSubjectsPerTick,
    DateTimeOffset CreatedAt,
    string CreatedBy,
    string? Reason);

/// <param name="Description">What the set selects, at most 300 characters; required.</param>
/// <param name="Source">A source code declares with <c>AddGatewaySubjectSource</c>; required.</param>
/// <param name="Filters">Filters the gateway offers for the source's resource, at most 10; every one must
/// match.</param>
/// <param name="OrderBy">The order, at most 3 fields the gateway offers; empty keeps the resource's own.</param>
/// <param name="MaxSubjectsPerTick">The most subjects a tick starts, 1 to the source's maximum; required.</param>
/// <param name="ExpectedVersion">The live version the change was made on; <see langword="null"/> for a new set.</param>
/// <param name="Reason">At most 500 characters.</param>
public sealed record NhAssistantSubjectSetRequest(
    string? Description,
    string? Source,
    IReadOnlyList<NhAssistantSubjectSetFilter>? Filters = null,
    IReadOnlyList<NhAssistantSubjectSetOrder>? OrderBy = null,
    int? MaxSubjectsPerTick = null,
    int? ExpectedVersion = null,
    string? Reason = null);

/// <summary>
/// The objects a subject set selects now, read with the rights of the person who asks.
/// </summary>
/// <param name="Count">How many objects match its filters, as the API counts them; <see langword="null"/> when
/// the API does not count.</param>
/// <param name="MaxSubjectsPerTick">The most a tick starts: the first of them in the set's order.</param>
/// <param name="Subjects">The first objects in the set's order, at most the preview's bound.</param>
public sealed record NhAssistantSubjectSetPreviewDto(
    int? Count,
    int MaxSubjectsPerTick,
    IReadOnlyList<NhAssistantSubjectSetPreviewSubjectDto> Subjects);

/// <summary>An object a subject set selects, with its name when the application describes it.</summary>
public sealed record NhAssistantSubjectSetPreviewSubjectDto(string Type, string Id, string? DisplayName);

internal sealed class NhAssistantSubjectSets(
    NhAssistantRegistrationState registration,
    NhAssistantRunConfigurations configurations,
    NhAssistantRunConfigurationStore store,
    NhAssistantAgentEvents events,
    IServiceProvider services) : INhAssistantSubjectSets
{
    private const int MaxActorIdLength = 256;

    public async Task<NhAssistantSubjectSetsDto> GetAsync(CancellationToken cancellationToken = default)
    {
        await configurations.EnsureCurrentAsync(cancellationToken);
        var gateway = services.GetService<INhAiGatewayResources>();
        var sources = registration.GatewaySubjectSources.Values
            .OrderBy(source => source.Name, StringComparer.Ordinal)
            .Select(source => ToDto(source, gateway?.ShapeOf(source.Resource)))
            .ToArray();
        var uses = await store.ListSubjectSetUsesAsync(cancellationToken);
        var problems = configurations.Problems;
        var sets = (await store.ListLiveSubjectSetsAsync(cancellationToken))
            .Select(row => ToDto(row, problems) with
            {
                UsedBy = uses
                    .Where(use => string.Equals(use.Name, row.Name, StringComparison.Ordinal))
                    .Select(use => new NhAssistantSubjectSetUseDto(use.AgentId, use.TriggerId))
                    .ToArray()
            })
            .ToArray();
        return new NhAssistantSubjectSetsDto(sources, sets);
    }

    public async Task<IReadOnlyList<NhAssistantSubjectSetVersionDto>> GetVersionsAsync(string name, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        return (await store.ListSubjectSetVersionsAsync(name, cancellationToken))
            .Select(row => new NhAssistantSubjectSetVersionDto(
                row.Version,
                row.Status,
                row.Description,
                row.SourceName,
                NhAssistantSubjectSetQuery.ReadFilters(row.FiltersJson) ?? [],
                NhAssistantSubjectSetQuery.ReadOrder(row.OrderByJson) ?? [],
                row.MaxSubjectsPerTick,
                row.CreatedAt,
                row.CreatedBy,
                row.Reason))
            .ToArray();
    }

    public async Task<TaskResult<NhAssistantSubjectSetDto>> SaveAsync(
        string name,
        NhAssistantSubjectSetRequest request,
        string actorId,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (Prepare(name, request, actorId, out var row) is { } refused)
        {
            return TaskResult<NhAssistantSubjectSetDto>.Failed(refused);
        }
        if (await CheckLocksAsync(name, row!, cancellationToken) is { } locked)
        {
            return TaskResult<NhAssistantSubjectSetDto>.Failed(locked);
        }

        var saved = await store.SaveSubjectSetAsync(row!, request.ExpectedVersion, cancellationToken);
        if (!saved.Succeeded)
        {
            return TaskResult<NhAssistantSubjectSetDto>.Failed(NhAssistantAdminErrorCodes.VersionConflict, "The subject set changed in the meantime.");
        }

        await events.SubjectSetDefinitionChangedAsync(
            name,
            saved.Value!.Version,
            request.ExpectedVersion is null ? "created" : "changed",
            actorId,
            cancellationToken);
        await configurations.ReloadAsync(cancellationToken);
        return TaskResult<NhAssistantSubjectSetDto>.Succeeded(ToDto(saved.Value, configurations.Problems));
    }

    /// <summary>
    /// The row a save of the set stores, checked as a save checks it: the name, the description, the source and
    /// the fields its gateway resource offers, and the maximum within the source's; the failure otherwise. An
    /// import of an agent package checks its sets with it (AO-9).
    /// </summary>
    internal TaskResult? Prepare(
        string name,
        NhAssistantSubjectSetRequest request,
        string actorId,
        out AssistantSubjectSetDefinition? row)
    {
        ArgumentNullException.ThrowIfNull(request);
        row = null;
        var reason = request.Reason;
        if (ValidateChange(actorId, ref reason) is { } invalid)
        {
            return invalid;
        }
        if (registration.SubjectSets.ContainsKey(name))
        {
            return TaskResult.Failed(NhAssistantErrorCodes.SubjectSetInCode, "A subject set in code has the name.");
        }

        var errors = new NhAssistantValidationErrors()
            .Require(NhAssistantBlockNames.IsValid(name), "name", NhAssistantFieldErrors.Invalid)
            .Require(!string.IsNullOrWhiteSpace(request.Description), "description", NhAssistantFieldErrors.Required)
            .Require(request.Description is null || request.Description.Trim().Length <= NhAssistantSubjectSetLimits.MaxDescriptionLength, "description", NhAssistantFieldErrors.TooLong);
        var definition = Check(request, errors);
        if (!definition.Success)
        {
            return definition;
        }

        var (source, filters, orderBy, maxSubjects) = definition.Data!;
        row = new AssistantSubjectSetDefinition
        {
            Name = name,
            Description = request.Description!.Trim(),
            SourceName = source.Name,
            FiltersJson = NhAssistantSubjectSetQuery.WriteFilters(filters),
            OrderByJson = NhAssistantSubjectSetQuery.WriteOrder(orderBy),
            MaxSubjectsPerTick = maxSubjects,
            CreatedAt = DateTimeOffset.UtcNow,
            CreatedBy = actorId,
            Reason = reason
        };
        return null;
    }

    /// <summary>
    /// The field errors of a change of a set an agent package locks (AO-9): a locked field may keep its value or
    /// take the package's, never another (<c>{field}: locked</c>), whichever agent of a package carries the set.
    /// </summary>
    private async Task<TaskResult?> CheckLocksAsync(string name, AssistantSubjectSetDefinition next, CancellationToken cancellationToken)
    {
        var links = await services.GetRequiredService<NhAssistantAgentPackageStore>()
            .ListLinksOfPartAsync(NhAssistantPackagePartKinds.SubjectSet, name, cancellationToken);
        if (links.Count == 0)
        {
            return null;
        }

        var live = (await store.ListSubjectSetVersionsAsync(name, cancellationToken))
            .FirstOrDefault(item => item.Status == NhAssistantSkillDefinitionStatuses.Live);
        var before = live is null ? null : NhAssistantPackageFields.Of(live);
        var after = NhAssistantPackageFields.Of(next);
        return links
            .Select(link => NhAssistantPackageLockCheck.Check(link, before, after))
            .FirstOrDefault(refused => refused is not null);
    }

    public async Task<TaskResult> RemoveAsync(
        string name,
        int? expectedVersion,
        string actorId,
        string? reason = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        if (ValidateChange(actorId, ref reason) is { } invalid)
        {
            return invalid;
        }

        // A set an agent package locks stays until an administrator unlinks it (AO-9).
        var links = await services.GetRequiredService<NhAssistantAgentPackageStore>()
            .ListLinksOfPartAsync(NhAssistantPackagePartKinds.SubjectSet, name, cancellationToken);
        if (links.Any(link => NhAssistantAgentPackageStore.LockedFieldsOf(link).Count > 0))
        {
            return NhAssistantPackageLockCheck.Locked();
        }

        var removed = await store.RemoveSubjectSetAsync(name, expectedVersion, actorId, cancellationToken);
        switch (removed.Outcome)
        {
            case NhAssistantStoreOutcome.NotFound:
                return TaskResult.Failed(NhAssistantErrorCodes.SubjectSetNotFound, "No subject set as data has the name.");
            case NhAssistantStoreOutcome.Conflict:
                return TaskResult.Failed(NhAssistantAdminErrorCodes.VersionConflict, "The subject set changed in the meantime.");
            case NhAssistantStoreOutcome.Rejected:
                return TaskResult.Failed(NhAssistantErrorCodes.SubjectSetInUse, "A data trigger names the subject set.");
        }

        await events.SubjectSetDefinitionChangedAsync(name, removed.Value!.Version, "removed", actorId, cancellationToken);
        await configurations.ReloadAsync(cancellationToken);
        return TaskResult.Succeeded();
    }

    public async Task<TaskResult<NhAssistantSubjectSetPreviewDto>> PreviewAsync(
        NhAssistantSubjectSetRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var definition = Check(request, new NhAssistantValidationErrors());
        if (!definition.Success)
        {
            return TaskResult<NhAssistantSubjectSetPreviewDto>.Failed(definition);
        }

        var (source, filters, orderBy, maxSubjects) = definition.Data!;
        var gateway = services.GetRequiredService<INhAiGatewayResources>();
        var gatewayFilters = filters.Select(filter => new NhAiGatewayQueryFilter(filter.Key, filter.Operator, filter.Value)).ToArray();

        // The count first: the API counts what the reading person may see with the filters.
        var counted = await gateway.QueryAsync(
            new NhAiGatewayQuery(source.Resource, gatewayFilters, [], 1, 1, [], CountOnly: true),
            cancellationToken);
        if (!counted.Success)
        {
            return TaskResult<NhAssistantSubjectSetPreviewDto>.Failed(counted);
        }

        var read = await NhAssistantGatewaySubjectSetReader.ReadSubjectsAsync(
            gateway,
            source,
            gatewayFilters,
            orderBy,
            Math.Min(maxSubjects, NhAssistantSubjectSetLimits.MaxPreviewSubjects),
            cancellationToken);
        if (!read.Success)
        {
            return TaskResult<NhAssistantSubjectSetPreviewDto>.Failed(read);
        }

        var access = services.GetRequiredService<NhAssistantSubjectAccessService>();
        var subjects = new List<NhAssistantSubjectSetPreviewSubjectDto>();
        foreach (var subject in read.Data!)
        {
            var described = await access.DescribeAsync(subject, cancellationToken);
            subjects.Add(new NhAssistantSubjectSetPreviewSubjectDto(subject.Type, subject.Id, described?.DisplayName));
        }

        return TaskResult<NhAssistantSubjectSetPreviewDto>.Succeeded(
            new NhAssistantSubjectSetPreviewDto(counted.Data!.TotalCount, maxSubjects, subjects));
    }

    /// <summary>
    /// The checks a save and a preview share: the source and what the gateway offers for its resource now,
    /// the filters, order and maximum. Returns the source and the filters and order with the keys as the
    /// gateway publishes them.
    /// </summary>
    private TaskResult<(NhAssistantGatewaySubjectSource Source, IReadOnlyList<NhAssistantSubjectSetFilter> Filters, IReadOnlyList<NhAssistantSubjectSetOrder> OrderBy, int MaxSubjects)> Check(
        NhAssistantSubjectSetRequest request,
        NhAssistantValidationErrors errors)
    {
        var filters = (request.Filters ?? [])
            .Select(filter => filter is null ? null! : new NhAssistantSubjectSetFilter(filter.Key?.Trim() ?? string.Empty, filter.Operator?.Trim() ?? string.Empty, filter.Value))
            .ToArray();
        var orderBy = (request.OrderBy ?? [])
            .Select(order => order is null ? null! : new NhAssistantSubjectSetOrder(order.Key?.Trim() ?? string.Empty, order.Direction?.Trim().ToLowerInvariant() ?? string.Empty))
            .ToArray();
        var filtersValid = filters.All(filter => filter is not null) && NhAssistantSubjectSetQuery.IsWellFormed(filters, []);
        var orderValid = orderBy.All(order => order is not null) && NhAssistantSubjectSetQuery.IsWellFormed([], orderBy);
        errors
            .Require(!string.IsNullOrWhiteSpace(request.Source), "source", NhAssistantFieldErrors.Required)
            .Require(filtersValid, "filters", NhAssistantFieldErrors.Invalid)
            .Require(orderValid, "orderBy", NhAssistantFieldErrors.Invalid)
            .Require(request.MaxSubjectsPerTick is not null, "maxSubjectsPerTick", NhAssistantFieldErrors.Required);
        if (!errors.IsEmpty)
        {
            return CheckFailed(errors.ToResult());
        }

        if (!registration.GatewaySubjectSources.TryGetValue(request.Source!.Trim(), out var source)
            || services.GetService<INhAiGatewayResources>()?.ShapeOf(source.Resource) is not { } shape)
        {
            return CheckFailed(new NhAssistantValidationErrors()
                .Add("source", NhAssistantFieldErrors.NotFound)
                .ToResult(NhAssistantErrorCodes.SubjectSourceNotFound, "No declared source of subject sets is published by the gateway under that name."));
        }
        if (request.MaxSubjectsPerTick is not { } maxSubjects || maxSubjects < 1 || maxSubjects > source.MaxSubjectsPerTick)
        {
            return CheckFailed(NhAssistantValidationErrors.Failed("maxSubjectsPerTick", NhAssistantFieldErrors.Invalid));
        }

        var fieldErrors = new NhAssistantValidationErrors();
        var publishedFilters = new List<NhAssistantSubjectSetFilter>();
        for (var index = 0; index < filters.Length; index++)
        {
            var filter = filters[index];
            var field = shape.FilterFields.FirstOrDefault(candidate => string.Equals(candidate.Key, filter.Key, StringComparison.OrdinalIgnoreCase));
            if (field is null)
            {
                fieldErrors.Add($"filters[{index}].key", NhAssistantFieldErrors.NotFound);
                continue;
            }

            var @operator = field.Operators.Count == 0
                ? filter.Operator
                : field.Operators.FirstOrDefault(candidate => string.Equals(candidate, filter.Operator, StringComparison.OrdinalIgnoreCase));
            if (@operator is null)
            {
                fieldErrors.Add($"filters[{index}].operator", NhAssistantFieldErrors.NotFound);
                continue;
            }
            if (field.EnumValues is { Count: > 0 } values
                && filter.Value is { } value
                && !values.Contains(value, StringComparer.OrdinalIgnoreCase))
            {
                fieldErrors.Add($"filters[{index}].value", NhAssistantFieldErrors.Invalid);
                continue;
            }

            publishedFilters.Add(new NhAssistantSubjectSetFilter(field.Key, @operator, filter.Value));
        }

        var publishedOrder = new List<NhAssistantSubjectSetOrder>();
        for (var index = 0; index < orderBy.Length; index++)
        {
            var order = orderBy[index];
            var key = shape.OrderFields.FirstOrDefault(candidate => string.Equals(candidate, order.Key, StringComparison.OrdinalIgnoreCase));
            if (key is null)
            {
                fieldErrors.Add($"orderBy[{index}].key", NhAssistantFieldErrors.NotFound);
                continue;
            }

            publishedOrder.Add(new NhAssistantSubjectSetOrder(key, order.Direction));
        }

        if (!fieldErrors.IsEmpty)
        {
            return CheckFailed(fieldErrors.ToResult(
                NhAssistantErrorCodes.SubjectSetFieldInvalid,
                "A filter or order names a field, operator or value the gateway does not offer for the resource."));
        }

        return TaskResult<(NhAssistantGatewaySubjectSource, IReadOnlyList<NhAssistantSubjectSetFilter>, IReadOnlyList<NhAssistantSubjectSetOrder>, int)>.Succeeded(
            (source, publishedFilters, publishedOrder, maxSubjects));
    }

    private static TaskResult<(NhAssistantGatewaySubjectSource Source, IReadOnlyList<NhAssistantSubjectSetFilter> Filters, IReadOnlyList<NhAssistantSubjectSetOrder> OrderBy, int MaxSubjects)> CheckFailed(TaskResult failure)
    {
        return TaskResult<(NhAssistantGatewaySubjectSource Source, IReadOnlyList<NhAssistantSubjectSetFilter> Filters, IReadOnlyList<NhAssistantSubjectSetOrder> OrderBy, int MaxSubjects)>.Failed(failure);
    }

    private static TaskResult? ValidateChange(string actorId, ref string? reason)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(actorId);
        if (actorId.Length > MaxActorIdLength)
        {
            throw new ArgumentOutOfRangeException(nameof(actorId), $"An actor id has at most {MaxActorIdLength} characters.");
        }

        reason = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim();
        return reason?.Length > NhAssistantLimits.MaxStateReasonCharacters
            ? NhAssistantValidationErrors.Failed("reason", NhAssistantFieldErrors.TooLong)
            : null;
    }

    private static NhAssistantSubjectSourceDto ToDto(NhAssistantGatewaySubjectSource source, NhAiGatewayQueryShape? shape)
    {
        return new NhAssistantSubjectSourceDto(
            source.Name,
            source.SubjectType,
            source.IdField,
            source.MaxSubjectsPerTick,
            shape is not null,
            shape?.Title,
            shape?.FilterFields.Select(field => new NhAssistantSubjectSourceFieldDto(field.Key, field.Type, field.Operators, field.EnumValues)).ToArray() ?? [],
            shape?.OrderFields ?? []);
    }

    private NhAssistantSubjectSetDto ToDto(AssistantSubjectSetDefinition row, IReadOnlyList<NhAssistantRunConfigurationProblem> problems)
    {
        var problem = problems.FirstOrDefault(entry => entry.Kind == NhAssistantRunConfigurationProblems.SubjectSetKind
                                                       && entry.Id == row.Name)?.Code;
        return new NhAssistantSubjectSetDto(
            row.Name,
            row.Version,
            row.Description,
            row.SourceName,
            registration.GatewaySubjectSources.GetValueOrDefault(row.SourceName)?.SubjectType,
            NhAssistantSubjectSetQuery.ReadFilters(row.FiltersJson) ?? [],
            NhAssistantSubjectSetQuery.ReadOrder(row.OrderByJson) ?? [],
            row.MaxSubjectsPerTick,
            row.CreatedAt,
            row.CreatedBy,
            row.Reason,
            problem is null,
            problem);
    }
}

/// <summary>
/// Reads a subject set as data for a tick (AO-9): through the gateway's own <c>query</c> in a scope of the
/// agent the schedule starts, with its delegated gateway reads for its technical account, so the API lists
/// only objects that account may read. A tick has no initiator, and the whole application has no responsible
/// person, so only an agent that answers to a technical account can read a set.
/// </summary>
internal sealed class NhAssistantGatewaySubjectSetReader(
    NhAssistantRegistrationState registration,
    NhAssistantAgentCatalog agents,
    NhAssistantSubjectAccessService subjects,
    NhAssistantThreadService threads,
    IServiceProvider services,
    ILogger<NhAssistantGatewaySubjectSetReader> logger) : INhAssistantDataSubjectSetReader
{
    private const int MaxItemsPerPage = 100;

    public async Task<TaskResult<IReadOnlyList<NhAiSubjectRef>>> ReadAsync(
        NhAssistantDataSubjectSet set,
        string agentId,
        int maxSubjects,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(set);
        ArgumentException.ThrowIfNullOrWhiteSpace(agentId);
        if (!registration.AgentRuns.TryGetValue(agentId, out var options) || !NhAssistantRunConfigurationValidator.ReadsSubjectSets(options))
        {
            return Unreadable();
        }
        if (services.GetService<INhAiGatewayResources>() is not { } gateway || gateway.ShapeOf(set.Source.Resource) is null)
        {
            return TaskResult<IReadOnlyList<NhAiSubjectRef>>.Failed(
                NhAssistantErrorCodes.SubjectSourceNotFound,
                "The gateway does not publish the source of the subject set.");
        }

        var agent = await agents.FindAsync(agentId, includeDisabled: true, cancellationToken);
        var whole = await subjects.DescribeAsync(NhAiSystemSubjects.Global, cancellationToken);
        if (agent is null || whole is null || threads.ResolveAccountableOwner(agent, whole) is not { Success: true } accountable)
        {
            return Unreadable();
        }

        // The agent's own scope, as in its headless runs: a gateway read is a delegated read of the
        // account it answers to, bound to the one gateway action and this read; nothing else is allowed.
        var readId = Guid.NewGuid();
        var definition = agent.Definition;
        var scope = new NhAiAgentInvocationScope(
            agentId,
            definition.ActorId,
            definition.Version,
            whole,
            accountable.Data!,
            readId.ToString(),
            NhAssistantInvocationGate.Purpose)
        {
            Accountability = options.Accountability,
            DelegateFromInitiator = false,
            IsRequestTurn = false,
            IsAgentWork = true,
            Grants = options.Grants,
            ElevatedReads = options.ElevatedReads,
            RequireApprovalForEffects = true,
            AllowGatewayReads = true,
            CorrelationId = readId.ToString("N")
        };
        using (NhAiAgentInvocationScopes.Begin(scope))
        {
            var read = await ReadSubjectsAsync(
                gateway,
                set.Source,
                set.Filters.Select(filter => new NhAiGatewayQueryFilter(filter.Key, filter.Operator, filter.Value)).ToArray(),
                set.OrderBy,
                Math.Min(maxSubjects, set.MaxSubjectsPerTick),
                cancellationToken);
            if (!read.Success)
            {
                logger.LogWarning(
                    "The subject set {SetName} could not be read for agent {AgentId} ({Code}).",
                    set.Name,
                    agentId,
                    NhAssistantResults.CodeOf(read) ?? "unknown");
            }
            return read;
        }
    }

    /// <summary>
    /// Pages through the source's resource in the current context, in the set's order, and returns each
    /// object's subject once, at most <paramref name="maxSubjects"/>. Items without an id in the source's id
    /// field are left out.
    /// </summary>
    internal static async Task<TaskResult<IReadOnlyList<NhAiSubjectRef>>> ReadSubjectsAsync(
        INhAiGatewayResources gateway,
        NhAssistantGatewaySubjectSource source,
        IReadOnlyList<NhAiGatewayQueryFilter> filters,
        IReadOnlyList<NhAssistantSubjectSetOrder> orderBy,
        int maxSubjects,
        CancellationToken cancellationToken)
    {
        var found = new List<NhAiSubjectRef>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var order = orderBy.Select(item => new NhAiGatewayQueryOrder(item.Key, item.Direction)).ToArray();
        var itemsPerPage = Math.Clamp(maxSubjects, 1, MaxItemsPerPage);
        var pages = maxSubjects / itemsPerPage + 2;
        for (var page = 1; page <= pages && found.Count < maxSubjects; page++)
        {
            var answered = await gateway.QueryAsync(
                new NhAiGatewayQuery(source.Resource, filters, order, page, itemsPerPage, [source.IdField], CountOnly: false),
                cancellationToken);
            if (!answered.Success)
            {
                return TaskResult<IReadOnlyList<NhAiSubjectRef>>.Failed(answered);
            }

            foreach (var item in answered.Data!.Items)
            {
                if (IdOf(item, source.IdField) is { } id && seen.Add(id))
                {
                    found.Add(new NhAiSubjectRef(source.SubjectType, id));
                    if (found.Count >= maxSubjects)
                    {
                        break;
                    }
                }
            }

            if (answered.Data.Items.Count < itemsPerPage)
            {
                break;
            }
        }

        return TaskResult<IReadOnlyList<NhAiSubjectRef>>.Succeeded((IReadOnlyList<NhAiSubjectRef>)found);
    }

    /// <summary>
    /// The subject id in the item's id field, a key or one dotted level such as <c>project.id</c>: a text or
    /// number that fits a subject id, otherwise <see langword="null"/>.
    /// </summary>
    private static string? IdOf(JsonElement item, string idField)
    {
        var value = item;
        foreach (var part in idField.Split('.'))
        {
            if (value.ValueKind != JsonValueKind.Object || !TryGetProperty(value, part, out value))
            {
                return null;
            }
        }

        var id = value.ValueKind switch
        {
            JsonValueKind.String => value.GetString(),
            JsonValueKind.Number => value.GetRawText(),
            _ => null
        };
        return id is { Length: > 0 and <= NhAiSubjectRef.MaxIdLength } && id.Trim() == id ? id : null;
    }

    private static bool TryGetProperty(JsonElement element, string name, out JsonElement value)
    {
        if (element.TryGetProperty(name, out value))
        {
            return true;
        }

        foreach (var property in element.EnumerateObject())
        {
            if (string.Equals(property.Name, name, StringComparison.OrdinalIgnoreCase))
            {
                value = property.Value;
                return true;
            }
        }

        value = default;
        return false;
    }

    private static TaskResult<IReadOnlyList<NhAiSubjectRef>> Unreadable()
    {
        return TaskResult<IReadOnlyList<NhAiSubjectRef>>.Failed(
            NhAssistantErrorCodes.SubjectSetUnreadable,
            "The agent reads no subject set: it needs gateway reads and a technical account.");
    }
}

/// <summary>
/// Checks the sources code declares with <see cref="NhAssistantBuilder.AddGatewaySubjectSource"/> once the
/// application's pipeline is configured, when the gateway's catalog can be read (AO-9): a registered subject
/// type, a gateway that publishes the resource with a <c>query</c> operation and an id field among its result
/// fields. A gateway that publishes nothing, such as with the bridge switched off, is not checked; sets over
/// its sources read nothing.
/// </summary>
internal sealed class NhAssistantGatewaySubjectSourceCheck(
    IServiceProvider hostServices,
    NhAssistantRegistrationState registration,
    IServiceScopeFactory scopeFactory,
    ILogger<NhAssistantGatewaySubjectSourceCheck> logger) : NhAiStartupCheck(hostServices)
{
    protected override async Task ValidateAsync(CancellationToken cancellationToken)
    {
        if (registration.GatewaySubjectSources.Count == 0)
        {
            return;
        }

        await using var scope = scopeFactory.CreateAsyncScope();
        var provider = scope.ServiceProvider;
        var subjects = provider.GetRequiredService<NhAssistantSubjectAccessService>();
        foreach (var source in registration.GatewaySubjectSources.Values)
        {
            if (!subjects.IsKnownType(source.SubjectType))
            {
                throw new InvalidOperationException(
                    $"AddGatewaySubjectSource(\"{source.Resource}\") lists subjects of type '{source.SubjectType}', which is not registered with AddSubjectType.");
            }
        }

        if (provider.GetService<INhAiGatewayResources>() is not { } gateway)
        {
            throw new InvalidOperationException(
                "AddGatewaySubjectSource needs the API bridge gateway: call EnableGateway on AddNewHeapPlatformAIMvcBridge.");
        }
        if (gateway.ToolIds.Count == 0)
        {
            logger.LogInformation(
                "The API bridge gateway publishes no resources on this host; the {Count} subject sources are not checked and their sets read nothing.",
                registration.GatewaySubjectSources.Count);
            return;
        }

        foreach (var source in registration.GatewaySubjectSources.Values)
        {
            var shape = gateway.ShapeOf(source.Resource)
                ?? throw new InvalidOperationException(
                    $"AddGatewaySubjectSource(\"{source.Resource}\") names a resource the API bridge gateway does not publish with a query operation.");
            var idRoot = source.IdField.Split('.')[0];
            if (shape.ResultFields.Count > 0
                && !shape.ResultFields.Contains(idRoot, StringComparer.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException(
                    $"AddGatewaySubjectSource(\"{source.Resource}\") names id field '{source.IdField}', which is no result field of the resource.");
            }
        }
    }
}
