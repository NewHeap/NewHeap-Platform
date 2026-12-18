using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.DependencyInjection;
using NewHeap.Platform.AI.Chat.Entities;
using NewHeap.Platform.AI.Chat.Persistence;
using NewHeap.Platform.Common.Models;

namespace NewHeap.Platform.AI.Chat.AspNet.AgentRuns;

/// <summary>
/// The plan of an import: every part checked as its save checks it, then the whole package once
/// against the host as it would be after the import (PK17).
/// </summary>
internal sealed partial class NhAssistantAgentPackageService
{
    private NhAssistantAgentConfiguration Configuration => services.GetRequiredService<NhAssistantAgentConfiguration>();

    private NhAssistantDataHandOffs HandOffs => services.GetRequiredService<NhAssistantDataHandOffs>();

    private NhAssistantAgentAdministration Administration => services.GetRequiredService<NhAssistantAgentAdministration>();

    private NhAssistantRunConfigurationValidator Validator => services.GetRequiredService<NhAssistantRunConfigurationValidator>();

    private NhAssistantSubjectSets SubjectSets => services.GetRequiredService<NhAssistantSubjectSets>();

    private async Task<(TaskResult? Failure, NhAssistantPackagePlan? Plan)> PlanAsync(
        NhAssistantAgentPackage package,
        NhAssistantAgentPackageImportOptions options,
        string actorId,
        CancellationToken cancellationToken,
        NhAssistantPackagePromotion? promotion = null)
    {
        var checkedPackage = NhAssistantAgentPackageFormat.Check(package);
        if (!checkedPackage.Success)
        {
            return (checkedPackage, null);
        }
        if (Encoding.UTF8.GetByteCount(NhAssistantAgentPackageFormat.Write(package)) > NhAssistantAgentPackageFormat.MaxBytes)
        {
            return (TaskResult.Failed(NhAssistantErrorCodes.PackageTooLarge, "The agent package is larger than 1 MB or holds more than 20 agents."), null);
        }
        if (ValidatePackage(package, options) is { } invalid)
        {
            return (invalid, null);
        }

        await catalog.ListAsync(includeDisabled: true, cancellationToken);
        await configurations.EnsureCurrentAsync(cancellationToken);
        var installed = await packages.FindPackageAsync(package.Package.Id, cancellationToken);
        if (installed is not null && package.Package.Version < installed.Version)
        {
            // A package never goes back to an older version on this host.
            return (NhAssistantValidationErrors.Failed("package.version", NhAssistantFieldErrors.Invalid), null);
        }

        var installedAgents = installed is null ? [] : NhAssistantAgentPackageStore.AgentIdsOf(installed);
        var stored = await runConfiguration.LoadAsync(cancellationToken);
        var agentIds = package.Agents.Select(agent => agent.Id).Concat(installedAgents).Distinct(StringComparer.Ordinal).ToArray();
        var allLinks = await packages.ListLinksAsync(agentIds, cancellationToken);
        var plan = new NhAssistantPackagePlan(package, NhAssistantAgentPackageFormat.HashOf(package), installed)
        {
            Promotion = promotion
        };
        var reason = promotion?.Reason
            ?? "package " + package.Package.Id + "@" + package.Package.Version.ToString(System.Globalization.CultureInfo.InvariantCulture);
        foreach (var source in package.Agents)
        {
            await PlanAgentAsync(plan, source, options, stored, allLinks, installedAgents, actorId, reason, cancellationToken);
        }

        // An agent an upgrade no longer contains stays, unlinked (PK5); a promotion of a variant
        // leaves the package's other agents as they are.
        foreach (var agentId in installedAgents.Where(id => promotion is null && package.Agents.All(agent => agent.Id != id)))
        {
            plan.LeftBehindAgents.Add(agentId);
            plan.Parts.Add(new NhAssistantPlannedPart(agentId, NhAssistantPackagePartKinds.Agent, string.Empty)
            {
                Outcome = NhAssistantPackagePartOutcomes.LeftBehind
            });
        }

        await CheckAgainstHostAsync(plan, stored, cancellationToken);
        PrepareLinks(plan);
        MarkRightsChanges(plan, stored);
        return (null, plan);
    }

    /// <summary>
    /// Says of every part the import creates or changes what it changes of the agent's rights, as saving the part
    /// would. An import keeps the agent's MCP assignments.
    /// </summary>
    private void MarkRightsChanges(NhAssistantPackagePlan plan, NhAssistantStoredRunConfiguration stored)
    {
        foreach (var part in plan.Parts.Where(part => part.Outcome is NhAssistantPackagePartOutcomes.Created or NhAssistantPackagePartOutcomes.Changed))
        {
            part.RightsChanges = part.Row switch
            {
                AssistantAgent row => NhAssistantAgentRights.OfDefinition(part.Current as AssistantAgent, row, null, LendsRights(plan, stored, part.AgentId)),
                AssistantAgentRunConfiguration row => NhAssistantAgentRights.OfRunSettings(part.Current as AssistantAgentRunConfiguration, row),
                AssistantAgentSkillDefinition row => NhAssistantAgentRights.OfSkill(part.Current as AssistantAgentSkillDefinition, row),
                AssistantAgentConsultationDefinition row => NhAssistantAgentRights.OfConsultation(part.Current as AssistantAgentConsultationDefinition, row),
                _ => []
            };
            if (part is { Row: AssistantAgent, Current: AssistantAgent current })
            {
                part.TechnicalAccount = TechnicalAccountOf(plan, stored, current);
            }
        }
    }

    /// <summary>
    /// The technical account the agent answers to after the import: the one an administrator bound, otherwise the one
    /// in code or in the run settings it would have; <see langword="null"/> for an agent that answers to none.
    /// </summary>
    private string? TechnicalAccountOf(NhAssistantPackagePlan plan, NhAssistantStoredRunConfiguration stored, AssistantAgent row)
    {
        if (registration.CodeAgentRuns.TryGetValue(row.Id, out var code))
        {
            return code.Accountability == NhAiAgentAccountability.ServiceAccount
                ? row.ServiceAccountActorId ?? code.ServiceAccountActorId
                : null;
        }

        var settings = plan.PartsOf(row.Id, NhAssistantPackagePartKinds.RunSettings).FirstOrDefault()?.Row as AssistantAgentRunConfiguration
            ?? stored.AgentRuns.FirstOrDefault(item => item.AgentId == row.Id);
        return settings?.Accountability == NhAssistantAccountabilities.ServiceAccount
            ? row.ServiceAccountActorId ?? settings.ServiceAccountActorId
            : null;
    }

    /// <summary>
    /// Whether the agent's runs use another account's rights after the import.
    /// </summary>
    private bool LendsRights(NhAssistantPackagePlan plan, NhAssistantStoredRunConfiguration stored, string agentId)
    {
        if (registration.CodeAgentRuns.TryGetValue(agentId, out var code))
        {
            return code.Accountability != NhAiAgentAccountability.Agent;
        }

        var settings = plan.PartsOf(agentId, NhAssistantPackagePartKinds.RunSettings).FirstOrDefault()?.Row as AssistantAgentRunConfiguration
            ?? stored.AgentRuns.FirstOrDefault(item => item.AgentId == agentId);
        return settings is not null && settings.Accountability != NhAssistantAccountabilities.Agent;
    }

    /// <summary>
    /// The refusal of a plan that changes an agent's rights by a person who may not, with the field errors
    /// <c>parts.{part}.{field}</c>, or that gives an agent that answers to a technical account tools whose rights the
    /// person does not hold.
    /// </summary>
    private async ValueTask<TaskResult?> CheckRightsAsync(NhAssistantPackagePlan plan, string actorId, CancellationToken cancellationToken)
    {
        var changes = plan.Parts
            .SelectMany(part => part.RightsChanges.Select(field => "parts." + part.Part + "." + field))
            .ToArray();
        if (await services.GetRequiredService<INhAssistantAgentRightsGate>()
                .CheckAsync(plan.Package.Package.Id, changes, actorId, cancellationToken) is { } refused)
        {
            return refused;
        }

        var lentTools = services.GetRequiredService<INhAssistantLentToolsCheck>();
        foreach (var part in plan.Parts)
        {
            if (part is not { TechnicalAccount: { } account, Current: AssistantAgent current, Row: AssistantAgent row })
            {
                continue;
            }

            var check = await lentTools.CheckAddedToolsAsync(
                part.AgentId,
                NhAssistantAgentRights.SelectorsOf(current.ToolSelectorsJson),
                NhAssistantAgentRights.SelectorsOf(row.ToolSelectorsJson),
                account,
                actorId,
                cancellationToken);
            if (!check.Success)
            {
                return check;
            }
        }

        return null;
    }

    /// <summary>
    /// The checks of the package and the options that need nothing of the host.
    /// </summary>
    private static TaskResult? ValidatePackage(NhAssistantAgentPackage package, NhAssistantAgentPackageImportOptions options)
    {
        var info = package.Package;
        var ids = package.Agents.Select(agent => agent.Id).ToArray();
        var errors = new NhAssistantValidationErrors()
            .Require(
                info.Id is not null && NhAssistantNames.IsSegment(info.Id) && info.Id.Length <= NhAssistantAgentPackageFormat.MaxIdLength,
                "package.id",
                NhAssistantFieldErrors.Invalid)
            .Require(info.Version >= 1, "package.version", NhAssistantFieldErrors.Invalid)
            .Require(info.Description is not { Length: > NhAssistantAgentPackageFormat.MaxDescriptionLength }, "package.description", NhAssistantFieldErrors.TooLong)
            .Require(ids.Length > 0, "agents", NhAssistantFieldErrors.Required)
            .Require(
                ids.All(id => id is not null && NhAssistantNames.IsSegment(id))
                && ids.Distinct(StringComparer.Ordinal).Count() == ids.Length
                && package.Agents.All(agent => agent.Source is NhAssistantAgentSources.Admin or NhAssistantAgentSources.Code),
                "agents",
                NhAssistantFieldErrors.Invalid)
            .Require(options.Apply is null or NhAssistantSkillApplyModes.Live or NhAssistantSkillApplyModes.Shadow, "apply", NhAssistantFieldErrors.Invalid)
            .Require(
                options.ServiceAccounts is null
                || options.ServiceAccounts.All(item => ids.Contains(item.Key, StringComparer.Ordinal)
                                                       && !string.IsNullOrWhiteSpace(item.Value)
                                                       && item.Value.Trim().Length <= MaxActorIdLength),
                "serviceAccounts",
                NhAssistantFieldErrors.Invalid)
            .Require(
                options.Relink is null
                || options.Relink.All(item => item is not null
                                              && ids.Contains(item.AgentId, StringComparer.Ordinal)
                                              && (item.Part is null || NhAssistantPackagePartKinds.TryParse(item.Part, out _, out _))),
                "relink",
                NhAssistantFieldErrors.Invalid)
            .Require(
                options.Join is null || options.Join.All(id => id is not null && ids.Contains(id, StringComparer.Ordinal)),
                "join",
                NhAssistantFieldErrors.Invalid);
        return errors.IsEmpty ? null : errors.ToResult();
    }

    private async Task PlanAgentAsync(
        NhAssistantPackagePlan plan,
        NhAssistantPackageAgent source,
        NhAssistantAgentPackageImportOptions options,
        NhAssistantStoredRunConfiguration stored,
        IReadOnlyList<AssistantAgentPackageLink> allLinks,
        IReadOnlyList<string> installedAgents,
        string actorId,
        string reason,
        CancellationToken cancellationToken)
    {
        var packageId = plan.Package.Package.Id;
        var hostRow = await admin.FindAgentAsync(source.Id, cancellationToken);
        var installedMember = installedAgents.Contains(source.Id, StringComparer.Ordinal);
        var agent = new NhAssistantPlannedAgent(source, hostRow)
        {
            Member = installedMember || Relinks(options, source.Id, null),
            // An agent the host has outside every package joins it when the import's Join names it (or, as before,
            // relinks it as a whole); an agent in code joins with its first overlay (AO-27).
            Joining = plan.Promotion is null
                      && hostRow is not null
                      && !installedMember
                      && (Joins(options, source.Id) || Relinks(options, source.Id, null) || source.Source == NhAssistantAgentSources.Code),
            PromotedVariantId = plan.Promotion?.VariantId,
            Links = allLinks.Where(link => link.AgentId == source.Id && link.PackageId == packageId).ToArray(),
            HostMetadata = hostRow is null ? [] : await metadataStore.ListAsync(source.Id, cancellationToken)
        };
        plan.Agents.Add(agent);

        var agentPart = new NhAssistantPlannedPart(source.Id, NhAssistantPackagePartKinds.Agent, string.Empty)
        {
            JoinsPackage = agent.Joining
        };
        plan.Parts.Add(agentPart);
        await PlanDefinitionAsync(agent, agentPart, options, allLinks, packageId, actorId, cancellationToken);
        PlanMetadata(plan, agent, options);
        await PlanRunSettingsAsync(plan, agent, options, stored, actorId, reason, cancellationToken);
        await PlanSkillsAsync(plan, agent, options, stored, actorId, reason, cancellationToken);
        PlanSubjectSets(plan, agent, options, stored, actorId, reason);
        PlanTriggers(plan, agent, options, stored, actorId, reason);
        PlanConsultations(plan, agent, options, stored, actorId, reason);
        PlanHandOffs(plan, agent, options, stored, actorId, reason);
        await PlanRuleScriptsAsync(plan, agent, options, stored, actorId, reason, cancellationToken);

        // A part an earlier version linked that this version no longer contains stays, unlinked, unless
        // a promotion keeps the parts its variant does not carry linked (FB33). A metadata part whose entry
        // stays on this host is no part of any package: it is kept, its link ends and it is never reported as
        // left behind (AO-28).
        var carried = PartsOf(source);
        foreach (var link in agent.Links.Where(link => IsHostOwnLink(link) && !carried.Contains(NhAssistantPackagePartKinds.PartOf(link.PartKind, link.PartKey), StringComparer.Ordinal)))
        {
            plan.Parts.Add(new NhAssistantPlannedPart(source.Id, link.PartKind, link.PartKey)
            {
                Outcome = NhAssistantPackagePartOutcomes.KeptLocal,
                HostOwn = true,
                Link = link
            });
        }

        if (plan.Promotion is { RelinkUncarried: true } promotion && promotion.LiveAgentId == source.Id)
        {
            await PlanKeptLinksAsync(plan, source, agentPart, carried, allLinks, cancellationToken);
        }
        else
        {
            foreach (var link in agent.Links.Where(link => !IsHostOwnLink(link)))
            {
                var part = NhAssistantPackagePartKinds.PartOf(link.PartKind, link.PartKey);
                if (!carried.Contains(part, StringComparer.Ordinal) && !(link.PartKind == NhAssistantPackagePartKinds.Agent && agentPart.Linked))
                {
                    plan.Parts.Add(new NhAssistantPlannedPart(source.Id, link.PartKind, link.PartKey)
                    {
                        Outcome = NhAssistantPackagePartOutcomes.LeftBehind,
                        Link = link
                    });
                }
            }
        }

        CheckLocksAndHashes(plan, agent, agentPart);
    }

    /// <summary>
    /// The live agent's linked parts that a promoted variant does not carry, kept linked (FB33): every
    /// link of the live agent, to the variant's package or to the one it belonged to before, whose part
    /// the variant leaves out stays, with its locks and hash, and moves to the variant's package version.
    /// Nothing of the part is written; whether it changed locally is reported as its link reports it.
    /// </summary>
    private async Task PlanKeptLinksAsync(
        NhAssistantPackagePlan plan,
        NhAssistantPackageAgent source,
        NhAssistantPlannedPart agentPart,
        IReadOnlyList<string> carried,
        IReadOnlyList<AssistantAgentPackageLink> allLinks,
        CancellationToken cancellationToken)
    {
        // A metadata part whose entry stays on this host keeps no link (AO-28).
        var uncarried = allLinks
            .Where(link => link.AgentId == source.Id
                           && !IsHostOwnLink(link)
                           && !carried.Contains(NhAssistantPackagePartKinds.PartOf(link.PartKind, link.PartKey), StringComparer.Ordinal)
                           && !(link.PartKind == NhAssistantPackagePartKinds.Agent && agentPart.Linked))
            .ToArray();
        if (uncarried.Length == 0)
        {
            return;
        }

        var current = await links.PartsOfAsync(source.Id, cancellationToken);
        foreach (var link in uncarried)
        {
            var part = NhAssistantPackagePartKinds.PartOf(link.PartKind, link.PartKey);
            plan.Parts.Add(new NhAssistantPlannedPart(source.Id, link.PartKind, link.PartKey)
            {
                Outcome = NhAssistantPackagePartOutcomes.KeptLinked,
                Link = link,
                LockedFields = NhAssistantAgentPackageStore.LockedFieldsOf(link),
                ChangedLocally = current.GetValueOrDefault(part)?.ChangedLocally == true
            });
        }
    }

    private async Task PlanDefinitionAsync(
        NhAssistantPlannedAgent agent,
        NhAssistantPlannedPart part,
        NhAssistantAgentPackageImportOptions options,
        IReadOnlyList<AssistantAgentPackageLink> allLinks,
        string packageId,
        string actorId,
        CancellationToken cancellationToken)
    {
        var source = agent.Source;
        var hostRow = agent.HostRow;
        part.Link = agent.Links.FirstOrDefault(link => link.PartKind == NhAssistantPackagePartKinds.Agent);
        // A promotion takes the live agent out of the package it belonged to (FB11).
        if (agent.PromotedVariantId is null && allLinks.Any(link => link.AgentId == source.Id && link.PackageId != packageId))
        {
            // The agent belongs to another package.
            part.Refuse(TaskResult.Failed(NhAssistantAdminErrorCodes.AgentExists, "An agent with this id already exists."));
            return;
        }

        if (agent.InCode)
        {
            if (!registration.TryGetAgent(source.Id, out _) || hostRow is null || hostRow.Source != NhAssistantAgentSources.Code)
            {
                // The import requires the same agent in code (PK2).
                part.Refuse(TaskResult.Failed(NhAssistantErrorCodes.AgentNotFound, "The agent in code was not found."));
                return;
            }
            if (source.RunSettings is not null)
            {
                part.Refuse("runSettings", NhAssistantFieldErrors.NotAllowed);
            }
            if (source.Definition is not { } overrides)
            {
                part.Current = hostRow;
                part.Row = null;
                part.Outcome = NhAssistantPackagePartOutcomes.Unchanged;
                agent.Row = hostRow;
                return;
            }
            if (KeptLocal(agent, part, exists: true, options))
            {
                agent.Row = hostRow;
                return;
            }

            var codeAutonomyValid = NhAssistantAgentPackageParts.TryReadAutonomy(overrides.Autonomy, out var codeAutonomy);
            var codeInput = NhAssistantAgentPackageParts.CodeInputOf(hostRow, overrides, codeAutonomyValid, codeAutonomy);
            if (await RequiredPolicyMissingAsync(codeInput.RequiredPolicy))
            {
                part.Refuse("requiredPolicy", NhAssistantFieldErrors.NotFound);
            }

            var (codeValidation, _) = await Administration.PrepareChangeAsync(codeInput, cancellationToken);
            if (!codeValidation.Success)
            {
                part.Refuse(codeValidation);
            }
            if (part.Refused)
            {
                return;
            }

            var overridden = (await admin.FindAgentAsync(source.Id, cancellationToken))!;
            Administration.ApplyChange(overridden, codeInput, actorId);
            agent.Input = codeInput;
            agent.Row = overridden;
            Decide(agent, part, hostRow, overridden, NhAssistantPackageFields.Of(hostRow), NhAssistantPackageFields.Of(overridden), [HashOfDefinition(hostRow)], options);
            return;
        }

        if (registration.TryGetAgent(source.Id, out _) || hostRow?.Source == NhAssistantAgentSources.Code || (hostRow is not null && !agent.Member && !agent.Joining))
        {
            // Another agent with the id refuses the whole package (PK5), unless it belongs to no package and the
            // import lets it join (AO-27).
            part.Refuse(TaskResult.Failed(NhAssistantAdminErrorCodes.AgentExists, "An agent with this id already exists."));
            return;
        }
        if (source.Definition is not { } definition)
        {
            part.Refuse("definition", NhAssistantFieldErrors.Required);
            return;
        }

        if (hostRow is not null && KeptLocal(agent, part, exists: true, options))
        {
            agent.Row = hostRow;
            return;
        }

        var autonomyValid = NhAssistantAgentPackageParts.TryReadAutonomy(definition.Autonomy, out var autonomy);
        if (definition.Autonomy is null)
        {
            part.Refuse("autonomy", NhAssistantFieldErrors.Required);
        }

        // The metadata parts are checked one by one; a new agent stores them with its first version, without the
        // values of entries this host keeps for itself (AO-28).
        var carriedMetadata = (source.Metadata ?? new Dictionary<string, JsonElement>())
            .Where(item => !IsHostOwn(item.Key))
            .ToDictionary(item => item.Key, item => item.Value, StringComparer.Ordinal);
        var metadataValid = carriedMetadata.All(item =>
            registration.AgentMetadata.TryGetValue(item.Key, out var entry)
            && item.Value.ValueKind is not (JsonValueKind.Null or JsonValueKind.Undefined)
            && entry.Check(item.Value).Valid);
        var input = NhAssistantAgentPackageParts.AdminInputOf(
            source.Id,
            definition,
            metadataValid && source.Metadata is not null ? carriedMetadata : null,
            autonomyValid,
            autonomy);
        if (await RequiredPolicyMissingAsync(input.RequiredPolicy))
        {
            part.Refuse("requiredPolicy", NhAssistantFieldErrors.NotFound);
        }

        CheckGroups(part, source, definition);
        agent.Input = input;
        if (hostRow is null)
        {
            var (failure, row, metadataRows) = await Administration.PrepareNewAgentAsync(input, actorId, checkShadowVariant: false, cancellationToken);
            if (failure is not null)
            {
                part.Refuse(failure);
                return;
            }

            // The row takes part in the check of the whole package also when the part is refused, so
            // its other parts are checked against it.
            agent.Row = row;
            agent.NewMetadataRows = metadataRows;
            part.Row = row;
            if (!part.Refused)
            {
                part.Outcome = NhAssistantPackagePartOutcomes.Created;
            }

            return;
        }

        // An upgrade changes the definition; whether the agent starts off or in shadow was decided
        // when it was created. Its metadata parts are written with it.
        var change = input with { StartsOff = false, StartsInShadow = false, Metadata = null };
        var (validation, _) = await Administration.PrepareChangeAsync(change, cancellationToken);
        if (!validation.Success)
        {
            part.Refuse(validation);
            agent.Row = hostRow;
            return;
        }

        var changed = (await admin.FindAgentAsync(source.Id, cancellationToken))!;
        Administration.ApplyChange(changed, change, actorId);
        // A variant keeps the live agent it was created for.
        changed.ShadowOfAgentId = hostRow.ShadowOfAgentId;
        agent.Input = change;
        agent.Row = changed;
        Decide(agent, part, hostRow, changed, NhAssistantPackageFields.Of(hostRow), NhAssistantPackageFields.Of(changed), [HashOfDefinition(hostRow)], options);
        if (!string.Equals(definition.ShadowOf, hostRow.ShadowOfAgentId, StringComparison.Ordinal) && definition.ShadowOf is not null)
        {
            part.Refuse("shadowOf", NhAssistantFieldErrors.Invalid);
        }
    }

    /// <summary>
    /// The groups of a new agent: registered, at most the most an agent may be in, none for a
    /// shadow variant. Groups are free (PK9): an upgrade leaves the host's groups as they are.
    /// </summary>
    private void CheckGroups(NhAssistantPlannedPart part, NhAssistantPackageAgent source, NhAssistantPackageAgentDefinition definition)
    {
        var groups = source.Groups ?? [];
        if (groups.Count == 0)
        {
            return;
        }
        if (groups.Count > NhAssistantAgentGroupDefinition.MaxGroups)
        {
            part.Refuse("groups", NhAssistantFieldErrors.TooLong);
        }
        if (groups.Any(group => group is null || !registration.AgentGroups.ContainsKey(group)))
        {
            part.Refuse("groups", NhAssistantFieldErrors.NotFound);
        }
        if (definition.ShadowOf is not null)
        {
            part.Refuse(TaskResult.Failed(NhAssistantErrorCodes.ShadowVariant, "A shadow variant works for administrators only; boards show live agents."));
        }
    }

    private void PlanMetadata(NhAssistantPackagePlan plan, NhAssistantPlannedAgent agent, NhAssistantAgentPackageImportOptions options)
    {
        foreach (var (name, value) in (agent.Source.Metadata ?? new Dictionary<string, JsonElement>()).OrderBy(item => item.Key, StringComparer.Ordinal))
        {
            var part = new NhAssistantPlannedPart(agent.Id, NhAssistantPackagePartKinds.Metadata, name)
            {
                Link = agent.Links.FirstOrDefault(link => link.PartKind == NhAssistantPackagePartKinds.Metadata && link.PartKey == name)
            };
            plan.Parts.Add(part);
            var current = agent.HostMetadata.FirstOrDefault(row => row.Name == name);
            part.Current = current;
            if (!registration.AgentMetadata.TryGetValue(name, out var entry))
            {
                part.Refuse(TaskResult.Failed(NhAssistantAdminErrorCodes.MetadataEntryNotFound, "No agent metadata entry with this name is registered."));
                continue;
            }
            if (entry.HostOwn)
            {
                // The host keeps its own value of an entry it registers with HostOwn(), whatever the package
                // carries, also on relink; the part is never written or linked (AO-28).
                part.Outcome = NhAssistantPackagePartOutcomes.KeptLocal;
                part.HostOwn = true;
                continue;
            }
            if (KeptLocal(agent, part, current is not null, options))
            {
                continue;
            }
            if (value.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined)
            {
                // A package carries values; it never removes one.
                part.Refuse("value", NhAssistantFieldErrors.Required);
                continue;
            }
            if (agent.InCode && !entry.Editable)
            {
                part.Refuse(TaskResult.Failed(NhAssistantAdminErrorCodes.MetadataReadOnly, "The entry of an agent in code is set in code."));
                continue;
            }

            var check = entry.Check(value);
            if (!check.Valid)
            {
                var errors = new NhAssistantValidationErrors();
                check.AddTo(errors, "value");
                part.Refuse(errors.ToResult());
                continue;
            }

            part.Row = check;
            part.ExpectedVersion = current?.Version;
            Decide(
                agent,
                part,
                current,
                check,
                current is null ? null : NhAssistantPackageFields.OfMetadata(current.ValueJson),
                NhAssistantPackageFields.OfMetadata(check.Json),
                current is null ? [] : [NhAssistantAgentPackageFormat.HashOf(NhAssistantAgentPackageParts.MetadataOf(current.ValueJson))],
                options);
        }
    }

    private async Task PlanRunSettingsAsync(
        NhAssistantPackagePlan plan,
        NhAssistantPlannedAgent agent,
        NhAssistantAgentPackageImportOptions options,
        NhAssistantStoredRunConfiguration stored,
        string actorId,
        string reason,
        CancellationToken cancellationToken)
    {
        if (agent.InCode || agent.Source.RunSettings is not { } settings)
        {
            return;
        }

        var part = new NhAssistantPlannedPart(agent.Id, NhAssistantPackagePartKinds.RunSettings, string.Empty)
        {
            Link = agent.Links.FirstOrDefault(link => link.PartKind == NhAssistantPackagePartKinds.RunSettings)
        };
        plan.Parts.Add(part);
        var current = agent.HostRow is null ? null : stored.AgentRuns.FirstOrDefault(item => item.AgentId == agent.Id);
        part.Current = current;
        if (KeptLocal(agent, part, current is not null, options))
        {
            return;
        }

        // The technical account never travels (PK4): the import names it, or an upgrade keeps the host's.
        var serviceAccount = options.ServiceAccounts?.GetValueOrDefault(agent.Id)?.Trim();
        if (settings.Accountability == NhAssistantAccountabilities.ServiceAccount)
        {
            serviceAccount ??= current?.ServiceAccountActorId;
        }
        else
        {
            serviceAccount = null;
        }

        var request = NhAssistantAgentPackageParts.RequestOf(settings, serviceAccount, current?.Version, reason);
        if (Configuration.PrepareRunSettings(agent.Id, request, actorId, out var row) is { } refused)
        {
            part.Refuse(refused);
            return;
        }
        // The importing person names the account its runs act with, so they must be able to act for
        // it, as when the run settings are saved; the tools are the package's, else the host's.
        if (serviceAccount is not null
            && await Configuration.CheckAccountAsync(
                agent.Id,
                agent.Source.Definition?.ToolSelectors
                    ?? (await catalog.FindAsync(agent.Id, includeDisabled: true, cancellationToken))?.Definition.ToolSelectors
                    ?? [],
                serviceAccount,
                actorId,
                bound: string.Equals(current?.ServiceAccountActorId, serviceAccount, StringComparison.Ordinal),
                cancellationToken) is { Success: false } notPermitted)
        {
            part.Refuse(notPermitted);
            return;
        }

        part.Row = row;
        part.ExpectedVersion = current?.Version;
        part.ServiceAccount = serviceAccount;
        Decide(
            agent,
            part,
            current,
            row,
            current is null ? null : NhAssistantPackageFields.Of(current),
            NhAssistantPackageFields.Of(row!),
            current is null ? [] : [NhAssistantAgentPackageFormat.HashOf(NhAssistantAgentPackageParts.RunSettingsOf(current))],
            options);
        if (part.Outcome == NhAssistantPackagePartOutcomes.Unchanged
            && !string.Equals(current?.ServiceAccountActorId, row!.ServiceAccountActorId, StringComparison.Ordinal))
        {
            // Another technical account is a change of the run settings, though not of the package.
            part.Outcome = NhAssistantPackagePartOutcomes.Changed;
        }
    }

    private async Task PlanSkillsAsync(
        NhAssistantPackagePlan plan,
        NhAssistantPlannedAgent agent,
        NhAssistantAgentPackageImportOptions options,
        NhAssistantStoredRunConfiguration stored,
        string actorId,
        string reason,
        CancellationToken cancellationToken)
    {
        var codeSkills = agent.InCode ? Validator.CodeAgent(agent.Id)?.CodeSkillIds ?? [] : [];
        foreach (var skill in agent.Source.Skills ?? [])
        {
            var part = new NhAssistantPlannedPart(agent.Id, NhAssistantPackagePartKinds.Skill, skill.Id ?? string.Empty)
            {
                Link = agent.Links.FirstOrDefault(link => link.PartKind == NhAssistantPackagePartKinds.Skill && link.PartKey == skill.Id)
            };
            plan.Parts.Add(part);
            var versions = stored.Skills.Where(item => item.AgentId == agent.Id && item.SkillId == skill.Id).ToArray();
            var current = agent.HostRow is null ? null : versions.FirstOrDefault(item => item.Status == NhAssistantSkillDefinitionStatuses.Live);
            part.Current = current;
            if (codeSkills.Contains(skill.Id, StringComparer.Ordinal))
            {
                part.Refuse(TaskResult.Failed(NhAssistantErrorCodes.SkillInCode, "The skill is declared in code."));
                continue;
            }
            if (KeptLocal(agent, part, current is not null, options))
            {
                continue;
            }

            var (refused, row, _) = await Configuration.PrepareSkillAsync(
                agent.Id,
                skill.Id ?? string.Empty,
                NhAssistantAgentPackageParts.RequestOf(skill, current?.Version, asCandidate: false, reason),
                actorId,
                cancellationToken);
            if (refused is not null)
            {
                part.Refuse(refused);
                continue;
            }

            part.Row = row;
            part.ExpectedVersion = current?.Version;
            part.StartsOff = current is null && skill.StartsOff == true;
            var hashes = versions
                .Where(item => item.Status is NhAssistantSkillDefinitionStatuses.Live or NhAssistantSkillDefinitionStatuses.Candidate)
                .Select(item => NhAssistantAgentPackageFormat.HashOf(NhAssistantAgentPackageParts.SkillOf(item)))
                .ToArray();
            Decide(agent, part, current, row, current is null ? null : NhAssistantPackageFields.Of(current), NhAssistantPackageFields.Of(row!), hashes, options);
            part.AsCandidate = part.Outcome == NhAssistantPackagePartOutcomes.Changed && options.Apply == NhAssistantSkillApplyModes.Shadow;
        }
    }

    private void PlanTriggers(
        NhAssistantPackagePlan plan,
        NhAssistantPlannedAgent agent,
        NhAssistantAgentPackageImportOptions options,
        NhAssistantStoredRunConfiguration stored,
        string actorId,
        string reason)
    {
        foreach (var trigger in agent.Source.Triggers ?? [])
        {
            var part = new NhAssistantPlannedPart(agent.Id, NhAssistantPackagePartKinds.Trigger, trigger.Id ?? string.Empty)
            {
                Link = agent.Links.FirstOrDefault(link => link.PartKind == NhAssistantPackagePartKinds.Trigger && link.PartKey == trigger.Id)
            };
            plan.Parts.Add(part);
            var versions = stored.Triggers.Where(item => item.Id == trigger.Id).ToArray();
            var current = versions.FirstOrDefault(item => item.AgentId == agent.Id && item.Status == NhAssistantSkillDefinitionStatuses.Live);
            part.Current = current;
            if (trigger.Id is not null && registration.CodeTriggers.ContainsKey(trigger.Id))
            {
                part.Refuse(TaskResult.Failed(NhAssistantErrorCodes.TriggerInCode, "The trigger is registered in code."));
                continue;
            }
            // The trigger ids of a variant that is promoted become the live agent's (FB11).
            if (versions.Any(item => item.AgentId != agent.Id && item.AgentId != agent.PromotedVariantId))
            {
                // Trigger ids stay (PK5): one that belongs to another agent is refused, as a save refuses it.
                part.Refuse("triggerId", NhAssistantFieldErrors.Invalid);
                continue;
            }
            if (KeptLocal(agent, part, current is not null, options))
            {
                continue;
            }

            if (Configuration.PrepareTrigger(
                    agent.Id,
                    trigger.Id ?? string.Empty,
                    NhAssistantAgentPackageParts.RequestOf(trigger, current?.Version, asCandidate: false, reason),
                    actorId,
                    out var row) is { } refused)
            {
                part.Refuse(refused);
                continue;
            }
            // A trigger keeps its source where a webhook is concerned, as a save requires (AO-10).
            if (NhAssistantAgentConfiguration.SourceChangeError(current, row!) is { } sourceChanged)
            {
                part.Refuse(sourceChanged);
                continue;
            }

            part.Row = row;
            part.ExpectedVersion = current?.Version;
            var hashes = versions
                .Where(item => item.Status is NhAssistantSkillDefinitionStatuses.Live or NhAssistantSkillDefinitionStatuses.Candidate)
                .Select(item => NhAssistantAgentPackageFormat.HashOf(NhAssistantAgentPackageParts.TriggerOf(item)))
                .ToArray();
            Decide(agent, part, current, row, current is null ? null : NhAssistantPackageFields.Of(current), NhAssistantPackageFields.Of(row!), hashes, options);
            part.AsCandidate = part.Outcome == NhAssistantPackagePartOutcomes.Changed && options.Apply == NhAssistantSkillApplyModes.Shadow;
        }
    }

    /// <summary>
    /// The subject sets as data the agent's triggers name (AO-9), each checked as a save checks it against this
    /// host's sources and the fields their gateway resources offer: a set whose source this host does not declare
    /// is refused with <c>assistant-subject-source-not-found</c>. A set the host does not have is created; one it
    /// has with the same definition stays and is linked; one with another definition changes only when the
    /// agent's link says the package brought it or the import relinks the part, and is otherwise refused with
    /// <c>assistant-subject-set-conflict</c>, because a set belongs to the application and the import never
    /// overwrites one it did not bring. Two agents of the package that carry a set carry the same definition.
    /// </summary>
    private void PlanSubjectSets(
        NhAssistantPackagePlan plan,
        NhAssistantPlannedAgent agent,
        NhAssistantAgentPackageImportOptions options,
        NhAssistantStoredRunConfiguration stored,
        string actorId,
        string reason)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var subjectSet in agent.Source.SubjectSets ?? [])
        {
            var name = subjectSet?.Name ?? string.Empty;
            var part = new NhAssistantPlannedPart(agent.Id, NhAssistantPackagePartKinds.SubjectSet, name)
            {
                Link = agent.Links.FirstOrDefault(link => link.PartKind == NhAssistantPackagePartKinds.SubjectSet && link.PartKey == name)
            };
            plan.Parts.Add(part);
            if (subjectSet is null || !NhAssistantBlockNames.IsValid(name) || !seen.Add(name))
            {
                part.Refuse(NhAssistantValidationErrors.Failed("subjectSets", NhAssistantFieldErrors.Invalid));
                continue;
            }

            var current = stored.SubjectSets.FirstOrDefault(item => item.Name == name);
            part.Current = current;
            if (SubjectSets.Prepare(name, NhAssistantAgentPackageParts.RequestOf(subjectSet, current?.Version, reason), actorId, out var row) is { } refused)
            {
                part.Refuse(refused);
                continue;
            }

            var fields = NhAssistantPackageFields.Of(row!);
            part.Row = row;
            part.Fields = fields;
            part.ExpectedVersion = current?.Version;
            if (current is null)
            {
                part.Outcome = NhAssistantPackagePartOutcomes.Created;
            }
            else if (SameFields(NhAssistantPackageFields.Of(current), fields))
            {
                part.Outcome = NhAssistantPackagePartOutcomes.Unchanged;
            }
            else if (part.Link is not null || Relinks(options, agent.Id, part.Part))
            {
                part.ChangedLocally = part.Link is not null
                                      && !string.Equals(part.Link.Hash, NhAssistantAgentPackageFormat.HashOf(NhAssistantAgentPackageParts.SubjectSetOf(current)), StringComparison.Ordinal);
                part.Outcome = NhAssistantPackagePartOutcomes.Changed;
            }
            else
            {
                part.Refuse(SubjectSetConflict());
                continue;
            }

            var other = plan.Parts.FirstOrDefault(item => !ReferenceEquals(item, part)
                                                          && item.Kind == NhAssistantPackagePartKinds.SubjectSet
                                                          && item.Key == name
                                                          && item.Fields is not null);
            if (other is not null && !SameFields(other.Fields!, fields))
            {
                part.Refuse(SubjectSetConflict());
            }
        }
    }

    private static bool SameFields(IReadOnlyDictionary<string, string> current, IReadOnlyDictionary<string, string> next)
    {
        return current.Count == next.Count
               && current.All(item => next.TryGetValue(item.Key, out var value) && string.Equals(value, item.Value, StringComparison.Ordinal));
    }

    private static TaskResult SubjectSetConflict()
    {
        return TaskResult.Failed(
            NhAssistantErrorCodes.SubjectSetConflict,
            "This host has a subject set of that name with another definition that the package did not bring.");
    }

    private void PlanConsultations(
        NhAssistantPackagePlan plan,
        NhAssistantPlannedAgent agent,
        NhAssistantAgentPackageImportOptions options,
        NhAssistantStoredRunConfiguration stored,
        string actorId,
        string reason)
    {
        foreach (var consultation in agent.Source.Consultations ?? [])
        {
            var part = new NhAssistantPlannedPart(agent.Id, NhAssistantPackagePartKinds.Consultation, consultation.SubjectType ?? string.Empty)
            {
                Link = agent.Links.FirstOrDefault(link => link.PartKind == NhAssistantPackagePartKinds.Consultation && link.PartKey == consultation.SubjectType)
            };
            plan.Parts.Add(part);
            var current = stored.Consultations.FirstOrDefault(item => item.AgentId == agent.Id && item.SubjectType == consultation.SubjectType);
            part.Current = current;
            if (registration.ConsultationCeilingOf(agent.Id) is not { } ceiling)
            {
                part.Refuse(TaskResult.Failed(NhAssistantErrorCodes.ConsultationsNotAllowed, "The agent may not get consultations defined as data."));
                continue;
            }
            if (registration.CodeAgentRuns.TryGetValue(agent.Id, out var code)
                && code.Consultations.Any(item => string.Equals(item.SubjectType, consultation.SubjectType, StringComparison.Ordinal)))
            {
                part.Refuse(TaskResult.Failed(NhAssistantErrorCodes.ConsultationInCode, "The agent allows consultation about this subject type in code."));
                continue;
            }
            if (KeptLocal(agent, part, current is not null, options))
            {
                continue;
            }

            if (Configuration.PrepareConsultation(
                    agent.Id,
                    consultation.SubjectType ?? string.Empty,
                    NhAssistantAgentPackageParts.RequestOf(consultation, current?.Version, reason),
                    actorId,
                    ceiling,
                    out var row) is { } refused)
            {
                part.Refuse(refused);
                continue;
            }

            part.Row = row;
            part.ExpectedVersion = current?.Version;
            Decide(
                agent,
                part,
                current,
                row,
                current is null ? null : NhAssistantPackageFields.Of(current),
                NhAssistantPackageFields.Of(row!),
                current is null ? [] : [NhAssistantAgentPackageFormat.HashOf(NhAssistantAgentPackageParts.ConsultationOf(current))],
                options);
        }
    }

    private void PlanHandOffs(
        NhAssistantPackagePlan plan,
        NhAssistantPlannedAgent agent,
        NhAssistantAgentPackageImportOptions options,
        NhAssistantStoredRunConfiguration stored,
        string actorId,
        string reason)
    {
        foreach (var handOff in agent.Source.HandOffs ?? [])
        {
            var part = new NhAssistantPlannedPart(agent.Id, NhAssistantPackagePartKinds.HandOff, handOff.SubjectType ?? string.Empty)
            {
                Link = agent.Links.FirstOrDefault(link => link.PartKind == NhAssistantPackagePartKinds.HandOff && link.PartKey == handOff.SubjectType)
            };
            plan.Parts.Add(part);
            var current = stored.HandOffs.FirstOrDefault(item => item.AgentId == agent.Id && item.SubjectType == handOff.SubjectType);
            part.Current = current;
            if (registration.HandOffsAsData is not { } ceiling || !ceiling.AllowsTarget(agent.Id, Validator.IsCreatedInAdministration))
            {
                part.Refuse(TaskResult.Failed(NhAssistantErrorCodes.HandOffsNotAllowed, "The agent may not accept hand-offs defined as data."));
                continue;
            }
            if (registration.CodeAgentRuns.TryGetValue(agent.Id, out var code)
                && code.HandOffs.Any(item => string.Equals(item.SubjectType, handOff.SubjectType, StringComparison.Ordinal)))
            {
                part.Refuse(TaskResult.Failed(NhAssistantErrorCodes.HandOffInCode, "The agent accepts hand-offs about this subject type in code."));
                continue;
            }
            if (KeptLocal(agent, part, current is not null, options))
            {
                continue;
            }

            if (HandOffs.Prepare(
                    agent.Id,
                    handOff.SubjectType ?? string.Empty,
                    NhAssistantAgentPackageParts.RequestOf(handOff, current?.Version, reason),
                    actorId,
                    out var row) is { } refused)
            {
                part.Refuse(refused);
                continue;
            }

            part.Row = row;
            part.ExpectedVersion = current?.Version;
            Decide(
                agent,
                part,
                current,
                row,
                current is null ? null : NhAssistantPackageFields.Of(current),
                NhAssistantPackageFields.Of(row!),
                current is null ? [] : [NhAssistantAgentPackageFormat.HashOf(NhAssistantAgentPackageParts.HandOffOf(current))],
                options);
        }
    }

    /// <summary>
    /// The live rule scripts of the agent (RB-2): each within the importing host's ceiling, for its own
    /// rules or a skill it has or the package brings, at most once; the next version, live, or as the
    /// candidate next to the live version when the ceiling imports rule scripts as candidates or requires
    /// four eyes (AO-18). The part is changed when it differs from the live version, which keeps running, and
    /// unchanged when the package's version already waits as the candidate.
    /// </summary>
    private async Task PlanRuleScriptsAsync(
        NhAssistantPackagePlan plan,
        NhAssistantPlannedAgent agent,
        NhAssistantAgentPackageImportOptions options,
        NhAssistantStoredRunConfiguration stored,
        string actorId,
        string reason,
        CancellationToken cancellationToken)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var ruleScript in agent.Source.RuleScripts ?? [])
        {
            var key = ruleScript?.Skill ?? string.Empty;
            var part = new NhAssistantPlannedPart(agent.Id, NhAssistantPackagePartKinds.RuleScript, key)
            {
                Link = agent.Links.FirstOrDefault(link => link.PartKind == NhAssistantPackagePartKinds.RuleScript && link.PartKey == key)
            };
            plan.Parts.Add(part);
            if (ruleScript is null || !seen.Add(key) || (key.Length > 0 && !NhAssistantNames.IsSegment(key)))
            {
                part.Refuse(NhAssistantValidationErrors.Failed("ruleScripts", NhAssistantFieldErrors.Invalid));
                continue;
            }
            var skillKnown = key.Length == 0
                || registration.RunOptionsOf(agent.Id).Skills.ContainsKey(key)
                || stored.Skills.Any(item => item.AgentId == agent.Id && item.SkillId == key)
                || (agent.Source.Skills ?? []).Any(skill => skill.Id == key);
            if (!skillKnown)
            {
                part.Refuse(TaskResult.Failed(NhAssistantErrorCodes.SkillNotFound, "The skill of the rule script was not found."));
                continue;
            }

            var prepared = await services.GetRequiredService<RuleScripts.NhAssistantRuleScriptService>().PrepareImportAsync(
                agent.Id,
                agent.Source.Source,
                key.Length == 0 ? null : key,
                ruleScript.Script,
                ruleScript.Writes,
                actorId,
                reason,
                cancellationToken);
            if (!prepared.Success)
            {
                part.Refuse(prepared);
                continue;
            }
            if (KeptLocal(agent, part, prepared.Data!.Current is not null, options))
            {
                continue;
            }

            var import = prepared.Data!;
            part.ExpectedVersion = import.ExpectedRevision;
            // The link records the package's version; a candidate an import made of it is no local change, as
            // for a skill or trigger, so a later import compares the link with the live version and the
            // candidate (AO-18).
            var hashes = new[] { import.Current, import.Candidate }
                .OfType<AssistantRuleScriptVersion>()
                .Select(version => NhAssistantAgentPackageFormat.HashOf(NhAssistantAgentPackageParts.RuleScriptOf(version)))
                .ToArray();
            Decide(
                agent,
                part,
                import.Current,
                import.Row,
                import.Current is null ? null : NhAssistantPackageFields.Of(import.Current),
                NhAssistantPackageFields.Of(import.Row),
                hashes,
                options);
            if (import.Row.Status != NhAssistantRuleScriptStatuses.Candidate || part.Refused)
            {
                continue;
            }

            // The package's version may already wait as the candidate, from an earlier import of it: nothing is
            // written then, so the candidate keeps its author, its shadow and its dry runs (AO-18).
            if (part.Writes && import.Candidate is { } waiting && SameFields(NhAssistantPackageFields.Of(waiting), NhAssistantPackageFields.Of(import.Row)))
            {
                part.Outcome = NhAssistantPackagePartOutcomes.Unchanged;
                part.AsCandidate = true;
                continue;
            }

            part.AsCandidate = part.Writes;
        }
    }

    /// <summary>
    /// Whether the part stays as the host has it (PK10): the host has it without a link while the
    /// agent belongs to the package, because an administrator unlinked it, and the import does not
    /// relink it. A kept part is not checked, since nothing of it is imported.
    /// </summary>
    private static bool KeptLocal(NhAssistantPlannedAgent agent, NhAssistantPlannedPart part, bool exists, NhAssistantAgentPackageImportOptions options)
    {
        if (!exists || part.Link is not null || !agent.Member || Relinks(options, agent.Id, part.Part))
        {
            return false;
        }

        part.Outcome = NhAssistantPackagePartOutcomes.KeptLocal;
        return true;
    }

    /// <summary>
    /// The outcome of a part the import applies: <c>created</c> without one on the host, otherwise
    /// <c>unchanged</c> or <c>changed</c> by its fields, and whether the host changed it locally since
    /// the last import.
    /// </summary>
    private static void Decide(
        NhAssistantPlannedAgent agent,
        NhAssistantPlannedPart part,
        object? current,
        object? row,
        IReadOnlyDictionary<string, string>? currentFields,
        IReadOnlyDictionary<string, string> nextFields,
        IReadOnlyList<string> currentHashes,
        NhAssistantAgentPackageImportOptions options)
    {
        _ = agent;
        _ = options;
        if (part.Refused)
        {
            return;
        }

        part.Current = current;
        part.Row = row;
        part.Fields = nextFields;
        if (current is null || currentFields is null)
        {
            part.Outcome = NhAssistantPackagePartOutcomes.Created;
            return;
        }

        part.ChangedLocally = part.Link is not null && !currentHashes.Contains(part.Link.Hash, StringComparer.Ordinal);
        part.Outcome = currentFields.Count == nextFields.Count
                       && currentFields.All(item => nextFields.TryGetValue(item.Key, out var next) && string.Equals(next, item.Value, StringComparison.Ordinal))
            ? NhAssistantPackagePartOutcomes.Unchanged
            : NhAssistantPackagePartOutcomes.Changed;
    }

    /// <summary>
    /// Whether a link is one of a metadata part whose entry this host registers with <c>HostOwn()</c>, which an
    /// import made before the registration said so (AO-28).
    /// </summary>
    private bool IsHostOwnLink(AssistantAgentPackageLink link)
    {
        return link.PartKind == NhAssistantPackagePartKinds.Metadata && IsHostOwn(link.PartKey);
    }

    /// <summary>
    /// Whether the import's <c>Join</c> names the agent (AO-27).
    /// </summary>
    private static bool Joins(NhAssistantAgentPackageImportOptions options, string agentId)
    {
        return options.Join?.Contains(agentId, StringComparer.Ordinal) == true;
    }

    private static bool Relinks(NhAssistantAgentPackageImportOptions options, string agentId, string? part)
    {
        return options.Relink?.Any(item => item is not null
                                           && item.AgentId == agentId
                                           && (item.Part is null || (part is not null && item.Part == part))) == true;
    }

    private async Task<bool> RequiredPolicyMissingAsync(string? policy)
    {
        return policy is not null
               && await services.GetRequiredService<IAuthorizationPolicyProvider>().GetPolicyAsync(policy) is null;
    }

    private static string HashOfDefinition(AssistantAgent row)
    {
        return NhAssistantAgentPackageParts.DefinitionOf(row) is { } definition
            ? NhAssistantAgentPackageFormat.HashOf(definition)
            : string.Empty;
    }

    /// <summary>
    /// Checks the package's locks and hashes of one agent: a lock names a part the agent carries and
    /// fields of its kind; a hash that is given is the hash of its part.
    /// </summary>
    private static void CheckLocksAndHashes(NhAssistantPackagePlan plan, NhAssistantPlannedAgent agent, NhAssistantPlannedPart agentPart)
    {
        var source = agent.Source;
        if (source.Locks is { Count: > 0 } locks)
        {
            var errors = new NhAssistantValidationErrors();
            CheckLocks(source, locks, errors, "locks");
            if (!errors.IsEmpty)
            {
                agentPart.Refuse(errors.ToResult());
            }

            foreach (var part in plan.Parts.Where(item => item.AgentId == agent.Id))
            {
                if (locks.TryGetValue(part.Part, out var fields) && fields is not null)
                {
                    part.LockedFields = fields.ToArray();
                }
            }
        }

        if (source.Hashes is not { Count: > 0 } given)
        {
            return;
        }

        var computed = NhAssistantAgentPackageFormat.HashesOf(source);
        foreach (var (part, hash) in given)
        {
            if (!computed.TryGetValue(part, out var expected))
            {
                agentPart.Refuse("hashes", NhAssistantFieldErrors.Invalid);
                continue;
            }
            if (!string.Equals(expected, hash, StringComparison.Ordinal))
            {
                var planned = plan.Parts.FirstOrDefault(item => item.AgentId == agent.Id && item.Part == part) ?? agentPart;
                planned.Refuse("hash", NhAssistantFieldErrors.Invalid);
            }
        }
    }
}
